// Roda addition (25 Dec 2026, card 4257A). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Roda.Common;
using Roda.Common.Localization;

namespace Roda.ActionCentre
{
    /// <summary>One line of the slot. Whether a file is a folder, or gone, is asked for outside the window's thread (a share can
    /// take long to answer) and comes in after the line is drawn.</summary>
    internal sealed class DropRow : INotifyPropertyChanged
    {
        private bool _folder;

        public DropRow(DropItem item) { Item = item; }

        public DropItem Item { get; }
        public bool Gone { get; private set; }

        public string Icon => Item.Kind switch
        {
            DropKind.Text => "M5 6h14 M5 10h14 M5 14h14 M5 18h8",
            DropKind.Link => "M9 15l6-6 M11 6l1.5-1.5a4 4 0 0 1 5.7 5.7L16.7 12.7 M13 18l-1.5 1.5a4 4 0 0 1-5.7-5.7L7.3 11.3",
            _ => _folder ? "M3 6h6l2 2h10v11H3z" : "M6 3h8l4 4v14H6z M14 3v4h4"
        };

        public string Title => Item.Kind switch
        {
            DropKind.File => Path.GetFileName(Item.Value) is { Length: > 0 } name ? name : Item.Value,
            DropKind.Text => Item.Value.Trim().Split('\n')[0].TrimEnd(),
            _ => Item.Value
        };

        public string Detail => Item.Kind switch
        {
            DropKind.File => Gone ? DisplayString.Translate($"Gone: it is no longer in {Path.GetDirectoryName(Item.Value)}") : Path.GetDirectoryName(Item.Value),
            DropKind.Text => DisplayString.Translate("A piece of text"),
            _ => DisplayString.Translate("Link")
        };

        public string Whole => Item.Value.Length > 400 ? Item.Value.Substring(0, 400) + "..." : Item.Value;

        public event PropertyChangedEventHandler PropertyChanged;

        public async Task LookAsync()
        {
            if (Item.Kind != DropKind.File) return;
            (_folder, Gone) = await Task.Run(() => Directory.Exists(Item.Value) ? (true, false) : (false, !File.Exists(Item.Value)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
        }
    }

    /// <summary>
    /// The drop edge (4257A): a drag held over the status panel opens this slot beside the rail, and what is let go there or in
    /// the slot is kept. The icon on the rail is there while something is kept, and opens the slot again. Files let go on the name of
    /// a device are sent there (4258A) and not kept.
    /// </summary>
    public partial class DropSlotWindow : Window
    {
        private const string IconPath = "M4 4h16v16H4z M4 14h4l2 3h4l2-3h4";

        private readonly DropSlot _slot;
        private readonly Button _railButton;

        /// <summary>A drag that only passes over the rail opens the slot; this closes it when the drag has left both. The time is for
        /// the way from the top of the rail straight to the slot.</summary>
        private readonly DispatcherTimer _dragLeft = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1500) };

        /// <summary>A phone wakes and a PC is switched off while the slot stands open.</summary>
        private readonly DispatcherTimer _lookAgain = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };

        private CancellationTokenSource _sending;
        private bool _looking;
        /// <summary>A send ended while the slot was closed: its icon stays until the slot has shown how it went.</summary>
        private bool _unseen;
        private Button _marked;

        private bool _openedByDrag, _draggingOut, _ending;
        private DropRow _pressed;
        private Point _pressedAt;

        /// <param name="railButton">The slot's icon on the rail; its icon, visibility and look are kept here.</param>
        public DropSlotWindow(DropSlot slot, Button railButton)
        {
            InitializeComponent();
            _slot = slot;
            _railButton = railButton;
            Frame.IconData = IconPath;
            railButton.Content = BarObjectUi.CreateIcon(IconPath, 22, "RodaIconInk");
            Roda.Common.TitleBarPinCover.Mark(Native.MakeToolWindow(this));
            AcceptDrops(this);
            _dragLeft.Tick += (s, e) => { _dragLeft.Stop(); if (_openedByDrag) Hide(); };
            _slot.Changed += OnSlotChanged;
            SizeChanged += (s, e) => PlaceBesideRail();
            _lookAgain.Tick += (s, e) => _ = LookForPlacesAsync();
            IsVisibleChanged += (s, e) =>
            {
                if (IsVisible)
                {
                    _unseen = false;
                    _lookAgain.Start();
                    _ = LookForPlacesAsync();
                }
                else
                {
                    _lookAgain.Stop();
                    if (_sending == null) Sending.Visibility = Visibility.Collapsed;
                }
                ShowRailButton();
            };
            KeyDown += (s, e) => { if (e.Key == Key.Escape) Hide(); };
            ShowRows();
            ShowRailButton();
        }

        public void Toggle()
        {
            if (IsVisible) { Hide(); return; }
            _openedByDrag = false;
            Open();
            Activate();
        }

        /// <summary>The status panel is closing for good, and a send with it. Any other close (Alt+F4) only hides the slot.</summary>
        public void End()
        {
            _ending = true;
            _sending?.Cancel();
            Close();
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            base.OnClosing(e);
            if (_ending) return;
            e.Cancel = true;
            Hide();
        }

        /// <summary>Beside the rail, level with the slot's icon; again when the rail moves or the slot grows.</summary>
        public void PlaceBesideRail()
        {
            if (!IsVisible) return;
            Matrix toDevice = PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice;
            if (!(PanelColumn.WindowLeftOfRail(_railButton, new Size(ActualWidth * toDevice.M11, ActualHeight * toDevice.M22)) is Point at)) return;
            Left = Math.Round(at.X / toDevice.M11);
            Top = Math.Round(at.Y / toDevice.M22);
        }

        /// <summary>Files, text and links dropped on <paramref name="target"/> go into the slot. Everything else is left to the
        /// target's own handlers.</summary>
        public void AcceptDrops(UIElement target)
        {
            target.AllowDrop = true;
            target.PreviewDragOver += (s, e) =>
            {
                if (OverPlaces(e, out Button place))
                {
                    Mark(place);
                    _dragLeft.Stop();
                    return;
                }
                Mark(null);
                if (!Answer(e)) return;
                _dragLeft.Stop();
                if (IsVisible) return;
                _openedByDrag = true;
                Open();
            };
            target.PreviewDragLeave += (s, e) => { Mark(null); _dragLeft.Start(); };
            target.PreviewDrop += (s, e) =>
            {
                if (OverPlaces(e, out Button place))
                {
                    Mark(null);
                    if (place == null) return;
                    _dragLeft.Stop();
                    _openedByDrag = false;
                    if (_draggingOut) e.Effects = DragDropEffects.None;   // out of the slot's own list: only what a program takes leaves it
                    _ = SendAsync((SendPlace)place.DataContext, (string[])e.Data.GetData(DataFormats.FileDrop));
                    return;
                }
                if (!Answer(e)) return;
                _dragLeft.Stop();
                _openedByDrag = false;
                IReadOnlyList<DropItem> dropped = DropSlot.Read(e.Data);
                _slot.Add(dropped);
                foreach (DropRow row in List.Items)
                    if (dropped.Contains(row.Item)) List.SelectedItems.Add(row);
            };
        }

        /// <summary>Answers the drag; true when it can be let go here.</summary>
        private bool Answer(DragEventArgs e)
        {
            if (!DropSlot.Takes(e.Data)) return false;
            e.Effects = _draggingOut ? DragDropEffects.None : DropSlot.Answer(e.AllowedEffects);
            e.Handled = true;
            return e.Effects != DragDropEffects.None;
        }

        /// <summary>A drag over the names is answered here: files, on a device that can be reached, while nothing else is sent.</summary>
        private bool OverPlaces(DragEventArgs e, out Button place)
        {
            place = null;
            if (!(e.OriginalSource is Visual over) || !PlacesBox.IsAncestorOf(over)) return false;
            if (_sending == null && e.Data.GetDataPresent(DataFormats.FileDrop))
                for (DependencyObject up = over; up != PlacesBox && place == null; up = VisualTreeHelper.GetParent(up)) place = up as Button;
            e.Effects = place == null ? DragDropEffects.None
                : e.AllowedEffects.HasFlag(DragDropEffects.Copy) ? DragDropEffects.Copy : DropSlot.Answer(e.AllowedEffects);
            e.Handled = true;
            return true;
        }

        private void Mark(Button place)
        {
            if (_marked == place) return;
            if (_marked != null) _marked.Tag = null;
            if (place != null) place.Tag = "on";
            _marked = place;
        }

        private async Task LookForPlacesAsync()
        {
            if (SendPlaces.Read == null || _looking) return;
            _looking = true;
            try
            {
                Task<IReadOnlyList<SendPlace>> reading = SendPlaces.Read();
                if (!reading.IsCompleted && !Places.HasItems)
                {
                    Looking.Begin(SendPlaces.T("Looking for your devices"));
                    Looking.Visibility = SendArea.Visibility = Visibility.Visible;
                }
                IReadOnlyList<SendPlace> places = await reading;
                // only a change is drawn anew: a drag or the keyboard can be on a name
                if (!places.Select(p => (p.Name, p.State, p.Address)).SequenceEqual(Places.Items.Cast<SendPlace>().Select(p => (p.Name, p.State, p.Address))))
                    Places.ItemsSource = places;
            }
            finally
            {
                _looking = false;
                Looking.End("");
                Looking.Visibility = Visibility.Collapsed;
                SendArea.Visibility = Places.HasItems || Sending.Visibility == Visibility.Visible ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private void Place_Click(object sender, RoutedEventArgs e)
        {
            string[] files = List.SelectedItems.Cast<DropRow>().Where(r => r.Item.Kind == DropKind.File).Select(r => r.Item.Value).ToArray();
            if (files.Length > 0) _ = SendAsync((SendPlace)((Button)sender).DataContext, files);
            else
            {
                Sending.End(SendPlaces.T("Choose the files to send first."));
                Sending.Visibility = Visibility.Visible;
            }
        }

        private async Task SendAsync(SendPlace place, IReadOnlyList<string> files)
        {
            using var sending = new CancellationTokenSource();
            _sending = sending;
            Places.IsEnabled = false;
            Sending.Begin("");
            Sending.Visibility = StopSending.Visibility = Visibility.Visible;
            string said = await SendPlaces.SendAsync(place, files, Sending.Step, sending.Token);
            _sending = null;
            Places.IsEnabled = true;
            Sending.End(said);
            StopSending.Visibility = Visibility.Collapsed;
            _unseen = !IsVisible;
            ShowRailButton();
        }

        private void StopSending_Click(object sender, RoutedEventArgs e) => _sending.Cancel();

        private void Open()
        {
            foreach (DropRow row in List.Items) _ = row.LookAsync();
            Opacity = 0;   // not seen before it is in its place
            Show();
            UpdateLayout();
            PlaceBesideRail();
            Opacity = 1;
        }

        private void OnSlotChanged()
        {
            ShowRows();
            ShowRailButton();
            if (_slot.Items.Count == 0) Hide();
        }

        private void ShowRailButton()
        {
            _railButton.Visibility = IsVisible || _slot.Items.Count > 0 || _sending != null || _unseen ? Visibility.Visible : Visibility.Collapsed;
            IconFrame.SetOpen(_railButton, IsVisible);
        }

        private void ShowRows()
        {
            List<DropRow> rows = _slot.Items.Select(i => new DropRow(i)).ToList();
            List.ItemsSource = rows;
            foreach (DropRow row in rows) _ = row.LookAsync();
            Empty.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            List.Visibility = Foot.Visibility = rows.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        }

        private void Clear_Click(object sender, RoutedEventArgs e) => _slot.Clear();

        private void List_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            _pressed = (ItemsControl.ContainerFromElement(List, (DependencyObject)e.OriginalSource) as ListBoxItem)?.DataContext as DropRow;
            _pressedAt = e.GetPosition(List);
            // the list would drop the other chosen lines at the press, before it can become a drag of them all
            if (_pressed != null && Keyboard.Modifiers == ModifierKeys.None && List.SelectedItems.Contains(_pressed)) e.Handled = true;
        }

        private void List_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (_pressed != null && Keyboard.Modifiers == ModifierKeys.None) List.SelectedItem = _pressed;
            _pressed = null;
        }

        /// <summary>Drags out the pressed line; a file takes the other chosen files along. What was taken leaves the slot.</summary>
        private async void List_PreviewMouseMove(object sender, MouseEventArgs e)
        {
            if (_pressed == null || e.LeftButton != MouseButtonState.Pressed) return;
            Vector moved = e.GetPosition(List) - _pressedAt;
            if (Math.Abs(moved.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(moved.Y) < SystemParameters.MinimumVerticalDragDistance) return;
            DropRow pressed = _pressed;
            _pressed = null;
            bool files = pressed.Item.Kind == DropKind.File;
            List<DropRow> rows = List.SelectedItems.Cast<DropRow>().Where(r => files && r != pressed && r.Item.Kind == DropKind.File).Prepend(pressed).ToList();
            await Task.WhenAll(rows.Select(r => r.LookAsync()));
            if (pressed.Gone || Mouse.LeftButton != MouseButtonState.Pressed) return;

            List<DropItem> items = rows.Where(r => !r.Gone).Select(r => r.Item).ToList();
            DragDropEffects taken;
            _draggingOut = true;
            try
            {
                taken = DragDrop.DoDragDrop(List, DropSlot.ToDrag(items),
                    files ? DragDropEffects.Copy | DragDropEffects.Move | DragDropEffects.Link : DragDropEffects.Copy | DragDropEffects.Link);
            }
            finally { _draggingOut = false; }
            if (taken != DragDropEffects.None) _slot.Remove(items);
        }
    }
}
