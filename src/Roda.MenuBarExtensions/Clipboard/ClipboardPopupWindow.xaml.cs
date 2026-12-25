// Roda addition (13 Dec 2026, ROADMAP 1643A, 2920A-2926A). Licensed under the Apache License 2.0.
using Roda.Clipboard;
using Roda.Common;
using Roda.Common.Localization;
using Roda.SupportingClasses;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Roda.MenuBarExtensions.Clipboard
{
    public partial class ClipboardPopupWindow : Window
    {
        private readonly ClipboardService _service;
        private readonly PreviewImageCache<string, BitmapImage> _thumbnails = new PreviewImageCache<string, BitmapImage>(capacity: 64);
        private ClipboardFilter _filter = ClipboardFilter.All;
        private bool _suppressDeactivate;
        private IntPtr _pasteTargetHwnd;

        internal ClipboardPopupWindow(ClipboardService service)
        {
            _service = service ?? throw new ArgumentNullException(nameof(service));
            InitializeComponent();

            PreviewKeyDown += OnWindowPreviewKeyDown;
            Deactivated += OnWindowDeactivated;
            this.HideInsteadOfClose(Dismiss);
            UpdateFilterChips();
        }

        internal void ShowPopup(IntPtr pasteTargetHwnd, bool nearPointer, FrameworkElement from = null)
        {
            _pasteTargetHwnd = pasteTargetHwnd;
            _suppressDeactivate = true;
            pnlNotice.Visibility = Visibility.Collapsed;
            UpdatePauseButton();
            RefreshList(selectFirst: true);

            if (!IsVisible)
            {
                Opacity = 0;
                Show();
            }

            UpdateLayout();
            if (!BesideRail(from)) PositionWindow(nearPointer);
            Opacity = 1;
            MenuKeyboard.Take(this);
            txtSearch.Focus();
            txtSearch.SelectAll();

            Dispatcher.BeginInvoke(new Action(() => _suppressDeactivate = false), System.Windows.Threading.DispatcherPriority.Background);
        }

        internal void RefreshIfVisible()
        {
            if (!IsVisible) return;
            UpdatePauseButton();
            RefreshList(selectFirst: false);
        }

        /// <summary>Hides it and gives the keyboard back to the program it came from; before it is hidden, or Windows picks a window itself.</summary>
        internal void Dismiss()
        {
            MenuKeyboard.GiveBack();
            HidePopup();
        }

        internal void HidePopup()
        {
            if (IsVisible)
            {
                Hide();
            }
        }

        /// <summary>3063 (14 Dec 2026): opened from the status panel's rail, the window opens on the rail's left, level with
        /// the button, not at the pointer over the rail and the panel. False when <paramref name="from"/> is not on the rail.</summary>
        private bool BesideRail(FrameworkElement from)
        {
            PresentationSource src = PresentationSource.FromVisual(this);
            if (from == null || src?.CompositionTarget == null) return false;
            Matrix toDevice = src.CompositionTarget.TransformToDevice;
            Size sizePx = new Size(ActualWidth * toDevice.M11, ActualHeight * toDevice.M22);
            if (!(Roda.Common.PanelColumn.WindowLeftOfRail(from, sizePx) is Point at)) return false;
            Left = Math.Round(at.X / toDevice.M11);
            Top = Math.Round(at.Y / toDevice.M22);
            return true;
        }

        private void PositionWindow(bool nearPointer)
        {
            System.Drawing.Point cursor = System.Windows.Forms.Control.MousePosition;
            var screen = System.Windows.Forms.Screen.FromPoint(cursor);
            System.Drawing.Rectangle work = screen.WorkingArea;

            double dpiX = 1.0, dpiY = 1.0;
            PresentationSource src = PresentationSource.FromVisual(this);
            if (src?.CompositionTarget != null)
            {
                Matrix m = src.CompositionTarget.TransformFromDevice;
                dpiX = m.M11;
                dpiY = m.M22;
            }

            double workLeft = work.Left * dpiX;
            double workTop = work.Top * dpiY;
            double workRight = work.Right * dpiX;
            double workBottom = work.Bottom * dpiY;

            double winW = ActualWidth > 0 ? ActualWidth : Width;
            double winH = ActualHeight > 0 ? ActualHeight : 420;

            double left;
            double top;
            if (nearPointer)
            {
                left = cursor.X * dpiX + 12;
                top = cursor.Y * dpiY + 12;
            }
            else
            {
                left = workLeft + (workRight - workLeft - winW) / 2.0;
                top = workTop + (workBottom - workTop - winH) / 2.0;
            }

            const double pad = 10;
            if (left + winW > workRight - pad) left = workRight - winW - pad;
            if (top + winH > workBottom - pad) top = workBottom - winH - pad;
            if (left < workLeft + pad) left = workLeft + pad;
            if (top < workTop + pad) top = workTop + pad;

            Left = Math.Round(left);
            Top = Math.Round(top);
        }

        private void RefreshList(bool selectFirst)
        {
            string selectedId = (lstItems.SelectedItem as ClipboardRowView)?.Entry.Id;
            string query = txtSearch.Text ?? "";
            txtSearchPlaceholder.Visibility = string.IsNullOrEmpty(query) ? Visibility.Visible : Visibility.Collapsed;

            IReadOnlyList<ClipboardEntry> matches = _service.Store.Search(query, _filter);
            var rows = new List<ClipboardRowView>(matches.Count);
            DateTimeOffset now = DateTimeOffset.UtcNow;

            foreach (ClipboardEntry entry in matches)
            {
                rows.Add(BuildRowView(entry, now));
            }

            lstItems.ItemsSource = rows;
            txtCount.Text = rows.Count == 1 ? AutoTranslate.Text("1 item") : $"{rows.Count} {AutoTranslate.Text("items")}";

            if (rows.Count == 0)
            {
                txtEmpty.Text = AutoTranslate.Text(string.IsNullOrWhiteSpace(query) && _filter == ClipboardFilter.All
                    ? "No clipboard items yet."
                    : "No items match this filter.");
                txtEmpty.Visibility = Visibility.Visible;
            }
            else
            {
                txtEmpty.Visibility = Visibility.Collapsed;
                if (selectFirst || string.IsNullOrEmpty(selectedId))
                {
                    lstItems.SelectedIndex = 0;
                }
                else
                {
                    int idx = rows.FindIndex(r => r.Entry.Id == selectedId);
                    lstItems.SelectedIndex = idx >= 0 ? idx : 0;
                }
            }

            if (!_service.Store.CanUndo)
            {
                pnlUndo.Visibility = Visibility.Collapsed;
            }
        }

        private ClipboardRowView BuildRowView(ClipboardEntry entry, DateTimeOffset nowUtc)
        {
            BitmapImage thumb = null;
            string display;
            string sizeLabel;

            switch (entry.Kind)
            {
                case ClipboardItemKind.Image:
                {
                    string path = _service.Store.GetBlobFullPath(entry);
                    if (!string.IsNullOrEmpty(path))
                    {
                        if (!_thumbnails.TryGet(path, out thumb))
                        {
                            try
                            {
                                thumb = WpfClipboardImageCodec.LoadThumbnail(path, 56);
                                if (thumb != null) _thumbnails.Set(path, thumb);
                            }
                            catch { thumb = null; }
                        }
                    }
                    display = AutoTranslate.Text($"Image ({entry.Preview})");
                    sizeLabel = FormatBytes(entry.Size);
                    break;
                }
                case ClipboardItemKind.Files:
                {
                    var paths = _service.Store.GetFilePaths(entry);
                    string[] names = paths.Take(3).Select(p => Path.GetFileName(p.TrimEnd('\\', '/'))).Where(n => !string.IsNullOrEmpty(n)).ToArray();
                    string joined = names.Length > 0 ? string.Join(", ", names) : entry.Preview;
                    display = paths.Count > 3 ? $"{joined} (+{paths.Count - 3})" : joined;
                    sizeLabel = entry.Size == 1 ? AutoTranslate.Text("1 file") : $"{entry.Size} {AutoTranslate.Text("files")}";
                    break;
                }
                default:
                {
                    display = NormalizeSingleBlockPreview(entry.Preview);
                    sizeLabel = FormatBytes(entry.Size);
                    break;
                }
            }

            var metaParts = new List<string>(4);
            if (!string.IsNullOrEmpty(entry.SourceApp)) metaParts.Add(entry.SourceApp);
            metaParts.Add(AutoTranslate.Text(FormatRelativeTime(entry.LastAccessedUtc, nowUtc)));
            metaParts.Add(sizeLabel);
            if (entry.Pinned) metaParts.Add(AutoTranslate.Text("Pinned"));

            return new ClipboardRowView
            {
                Entry = entry,
                DisplayText = display,
                MetaLine = string.Join(" · ", metaParts),
                PinLabel = AutoTranslate.Text(entry.Pinned ? "Unpin" : "Pin"),
                Thumbnail = thumb,
                ThumbnailVisibility = thumb != null ? Visibility.Visible : Visibility.Collapsed
            };
        }

        private static string NormalizeSingleBlockPreview(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            string trimmed = raw.Trim();
            if (trimmed.Length > 260) trimmed = trimmed.Substring(0, 260);
            return trimmed.Replace("\r\n", "\n").Replace('\r', '\n');
        }

        private static string FormatRelativeTime(DateTimeOffset thenUtc, DateTimeOffset nowUtc)
        {
            TimeSpan span = nowUtc - thenUtc;
            if (span.TotalSeconds < 45) return "Just now";
            if (span.TotalMinutes < 60) return $"{(int)span.TotalMinutes} min ago";
            if (span.TotalHours < 24) return $"{(int)span.TotalHours} h ago";
            if (span.TotalDays < 7) return $"{(int)span.TotalDays} d ago";
            return thenUtc.ToLocalTime().ToString("d MMM", CultureInfo.CurrentCulture);
        }

        private static string FormatBytes(long bytes)
        {
            if (bytes < 1024) return $"{bytes} B";
            if (bytes < 1024 * 1024) return $"{bytes / 1024.0:0.#} KB";
            return $"{bytes / (1024.0 * 1024.0):0.#} MB";
        }

        private void UpdatePauseButton()
        {
            bool paused = _service.Store.IsPaused;
            swCapture.IsChecked = !paused;
        }

        private void UpdateFilterChips()
        {
            StyleChip(btnFilterAll, _filter == ClipboardFilter.All);
            StyleChip(btnFilterPinned, _filter == ClipboardFilter.Pinned);
            StyleChip(btnFilterImages, _filter == ClipboardFilter.Images);
            StyleChip(btnFilterFiles, _filter == ClipboardFilter.Files);
        }

        private static void StyleChip(Button btn, bool active)
        {
            btn.FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal;
            btn.SetResourceReference(BorderBrushProperty, active ? "RodaBarAmber" : "RodaBarLine");
            btn.SetResourceReference(BackgroundProperty, active ? "RodaBarActive" : "RodaBarRise");
            AutomationProperties.SetItemStatus(btn, AutoTranslate.Text(active ? "Selected" : ""));
        }

        private void ShowNotice(string text)
        {
            txtNotice.Text = AutoTranslate.Text(text);
            pnlNotice.Visibility = Visibility.Visible;
        }

        private void OnWindowDeactivated(object sender, EventArgs e)
        {
            if (_suppressDeactivate) return;
            // 3153A: hiding inside the click that took the focus (a click on another rail icon) cancels that click, so the
            // icon needed a second one; hide once the click is done
            Dispatcher.BeginInvoke(new Action(() => { if (!IsActive) HidePopup(); }), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        }

        private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                if (!string.IsNullOrEmpty(txtSearch.Text))
                {
                    txtSearch.Clear();
                }
                else
                {
                    Dismiss();
                }
                e.Handled = true;
                return;
            }

            if (e.Key == Key.Down)
            {
                MoveSelection(1);
                e.Handled = true;
                return;
            }

            if (e.Key == Key.Up)
            {
                MoveSelection(-1);
                e.Handled = true;
                return;
            }

            // a button with the focus keeps Enter, Delete and Ctrl+Z for itself
            bool onButton = Keyboard.FocusedElement is System.Windows.Controls.Primitives.ButtonBase;
            if (e.Key == Key.Enter)
            {
                if (!onButton && lstItems.SelectedItem is ClipboardRowView row)
                {
                    bool copyOnly = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
                    ActivateEntry(row.Entry, paste: !copyOnly);
                    e.Handled = true;
                }
                return;
            }

            if (e.Key == Key.Delete && !txtSearch.IsFocused && !onButton)
            {
                if (lstItems.SelectedItem is ClipboardRowView row)
                {
                    DeleteEntry(row.Entry);
                    e.Handled = true;
                }
                return;
            }

            if (e.Key == Key.Z && (Keyboard.Modifiers & ModifierKeys.Control) != 0 && !txtSearch.IsFocused && !onButton && _service.Store.CanUndo)
            {
                PerformUndo();
                e.Handled = true;
            }
        }

        private void MoveSelection(int delta)
        {
            int count = lstItems.Items.Count;
            if (count == 0) return;
            int next = lstItems.SelectedIndex + delta;
            if (next < 0) next = count - 1;
            else if (next >= count) next = 0;
            lstItems.SelectedIndex = next;
            lstItems.ScrollIntoView(lstItems.SelectedItem);
        }

        private void ActivateEntry(ClipboardEntry entry, bool paste)
        {
            var (ok, error) = _service.RestoreEntry(entry, paste, _pasteTargetHwnd);
            if (!ok)
            {
                ShowNotice($"Could not write to clipboard: {AutoTranslate.Text(error)}");
                return;
            }

            if (paste)
            {
                HidePopup();
            }
            else
            {
                ShowNotice("Copied to clipboard.");
                RefreshList(selectFirst: false);
            }
        }

        private void DeleteEntry(ClipboardEntry entry)
        {
            if (_service.Store.Delete(entry.Id))
            {
                txtUndoMessage.Text = AutoTranslate.Text("Item removed.");
                pnlUndo.Visibility = Visibility.Visible;
                RefreshList(selectFirst: false);
            }
        }

        private void PerformUndo()
        {
            int restored = _service.Store.Undo();
            pnlUndo.Visibility = Visibility.Collapsed;
            if (restored > 0)
            {
                RefreshList(selectFirst: false);
            }
        }

        private void OnSearchTextChanged(object sender, TextChangedEventArgs e) => RefreshList(selectFirst: true);

        private void OnFilterAllClick(object sender, RoutedEventArgs e) { _filter = ClipboardFilter.All; UpdateFilterChips(); RefreshList(selectFirst: true); }
        private void OnFilterPinnedClick(object sender, RoutedEventArgs e) { _filter = ClipboardFilter.Pinned; UpdateFilterChips(); RefreshList(selectFirst: true); }
        private void OnFilterImagesClick(object sender, RoutedEventArgs e) { _filter = ClipboardFilter.Images; UpdateFilterChips(); RefreshList(selectFirst: true); }
        private void OnFilterFilesClick(object sender, RoutedEventArgs e) { _filter = ClipboardFilter.Files; UpdateFilterChips(); RefreshList(selectFirst: true); }

        private void OnPauseChanged(object sender, RoutedEventArgs e) => _service.Store.IsPaused = swCapture.IsChecked != true;

        private void OnClearAllClick(object sender, RoutedEventArgs e)
        {
            int removed = _service.Store.ClearAll(includePinned: false);
            if (removed > 0)
            {
                txtUndoMessage.Text = AutoTranslate.Text(removed == 1 ? "Cleared 1 item." : $"Cleared {removed} items.");
                pnlUndo.Visibility = Visibility.Visible;
                RefreshList(selectFirst: true);
            }
            else
            {
                ShowNotice("No unpinned items to clear.");
            }
        }

        private void OnUndoClick(object sender, RoutedEventArgs e) => PerformUndo();

        private void OnDismissUndoClick(object sender, RoutedEventArgs e)
        {
            _service.Store.DismissUndo();
            pnlUndo.Visibility = Visibility.Collapsed;
        }

        private void OnItemClick(object sender, MouseButtonEventArgs e)
        {
            if (e.OriginalSource is DependencyObject dep)
            {
                if (FindParentButton(dep) != null) return;
                ListBoxItem item = FindParent<ListBoxItem>(dep);
                if (item?.DataContext is ClipboardRowView row)
                {
                    ActivateEntry(row.Entry, paste: true);
                    e.Handled = true;
                }
            }
        }

        private static T FindParent<T>(DependencyObject obj) where T : DependencyObject
        {
            while (obj != null)
            {
                if (obj is T match) return match;
                obj = VisualTreeHelper.GetParent(obj);
            }
            return null;
        }

        private static Button FindParentButton(DependencyObject obj) => FindParent<Button>(obj);

        private void OnRowPasteClick(object sender, RoutedEventArgs e)
        {
            if (sender is Button b && b.Tag is ClipboardRowView row)
            {
                ActivateEntry(row.Entry, paste: true);
                e.Handled = true;
            }
        }

        private void OnRowCopyClick(object sender, RoutedEventArgs e)
        {
            if (sender is Button b && b.Tag is ClipboardRowView row)
            {
                ActivateEntry(row.Entry, paste: false);
                e.Handled = true;
            }
        }

        private void OnRowPinClick(object sender, RoutedEventArgs e)
        {
            if (sender is Button b && b.Tag is ClipboardRowView row)
            {
                _service.Store.TogglePin(row.Entry.Id);
                RefreshList(selectFirst: false);
                e.Handled = true;
            }
        }

        private void OnRowDeleteClick(object sender, RoutedEventArgs e)
        {
            if (sender is Button b && b.Tag is ClipboardRowView row)
            {
                DeleteEntry(row.Entry);
                e.Handled = true;
            }
        }

        internal sealed class ClipboardRowView
        {
            public ClipboardEntry Entry { get; init; }
            public string DisplayText { get; init; }
            public string MetaLine { get; init; }
            public string PinLabel { get; init; }
            public BitmapImage Thumbnail { get; init; }
            public Visibility ThumbnailVisibility { get; init; }

            public string PasteName => ButtonName("Paste");
            public string CopyName => ButtonName("Copy");
            public string PinName => $"{PinLabel}: {AccessibleNames.Escape(DisplayText)}";
            public string DeleteName => ButtonName("Delete");

            /// <summary>What a screen reader calls a row's button: its word, and what it works on.</summary>
            private string ButtonName(string word) => $"{AutoTranslate.Text(word)}: {AccessibleNames.Escape(DisplayText)}";

            /// <summary>What a screen reader calls the row.</summary>
            public override string ToString() => $"{DisplayText}, {MetaLine}";
        }
    }
}
