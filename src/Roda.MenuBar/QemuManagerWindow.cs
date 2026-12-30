// Roda addition (18 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
// The QEMU manager: one window for Roda's QEMU machines in the shape of VirtualBox Manager. The list on the left follows
// MachinesService live; the details, the toolbar's buttons and the snapshots on the right come from QemuManagerModel,
// and every button runs the same MachinesService action the machine's "..." menu runs. Desktop build only.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Roda.Common;
using Roda.Common.Localization;
using Roda.Machines;
using static Roda.Machines.MachinesText;

namespace Roda.MenuBar
{
    internal sealed class QemuManagerWindow : Window
    {
        private static QemuManagerWindow _open;

        private readonly MachinesService _svc = MachinesMenu.Service;
        private readonly ListBox _list = new ListBox { BorderThickness = new Thickness(0, 0, 1, 0), HorizontalContentAlignment = HorizontalAlignment.Stretch };
        private readonly Dictionary<QemuTool, Button> _buttons = new Dictionary<QemuTool, Button>();
        private readonly StackPanel _body = new StackPanel();
        private readonly TextBlock _title = new TextBlock { FontSize = RodaFonts.MediumTitleSize, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
        private readonly TextBlock _subtitle = new TextBlock { Margin = new Thickness(0, 2, 0, 0) };
        private readonly Button _detailsTab = Flat(L("Details"));
        private readonly Button _snapshotsTab = Flat(L("Snapshots"));
        private string _selectedId;
        private bool _snapshotsShown;
        private bool _filling;
        private string _drawn;

        /// <summary>Opens the manager, or brings it forward; <paramref name="selectId"/> picks a machine in it.</summary>
        public static void ShowFor(string selectId = null)
        {
            if (_open == null)
            {
                _open = new QemuManagerWindow();
                _open.Closed += (s, e) => _open = null;
                _open.Show();
            }
            if (selectId != null) _open._selectedId = selectId;
            _open._drawn = null;
            _open.Fill();
            _open.Activate();
        }

        private QemuManagerWindow()
        {
            AutoTranslate.SetKeep(this, true);   // Roda's own words come through L; the rest are the user's names
            Title = L("QEMU machines");
            SetResourceReference(StyleProperty, "RodaDialogWindow");
            Width = 940;
            Height = 600;
            MinWidth = 720;
            MinHeight = 420;
            this.KeepInWorkArea();
            ResizeMode = ResizeMode.CanResizeWithGrip;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ShowInTaskbar = true;

            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(270) });
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var toolbar = BuildToolbar();
            Grid.SetColumnSpan(toolbar, 2);
            root.Children.Add(toolbar);

            _list.SelectionChanged += (s, e) =>
            {
                if (_filling || !(_list.SelectedItem is ListBoxItem item)) return;
                _selectedId = (string)item.Tag;
                Show(Current());
            };
            AutomationProperties.SetName(_list, Title);
            Grid.SetRow(_list, 1);
            root.Children.Add(_list);

            var right = new DockPanel { Margin = new Thickness(18, 14, 18, 14) };
            var head = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
            head.Children.Add(_title);
            _subtitle.SetResourceReference(TextBlock.ForegroundProperty, "SettingsMutedText");
            head.Children.Add(_subtitle);
            var tabs = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 8) };
            _detailsTab.Click += (s, e) => { _snapshotsShown = false; Show(Current()); };
            _snapshotsTab.Click += (s, e) => { _snapshotsShown = true; Show(Current()); };
            tabs.Children.Add(_detailsTab);
            tabs.Children.Add(_snapshotsTab);
            var top = new StackPanel();
            top.Children.Add(head);
            top.Children.Add(tabs);
            DockPanel.SetDock(top, Dock.Top);
            right.Children.Add(top);
            right.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _body });
            Grid.SetRow(right, 1);
            Grid.SetColumn(right, 1);
            root.Children.Add(right);

            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var credit = new CreditLine { Credit = "QEMU", Margin = new Thickness(12, 0, 10, 6) };
            Grid.SetRow(credit, 2);
            Grid.SetColumnSpan(credit, 2);
            root.Children.Add(credit);
            Content = root;

            _svc.Updated += OnUpdated;
            Closed += (s, e) => _svc.Updated -= OnUpdated;
            Fill();
        }

        // ---- toolbar: flat at rest, raised under the pointer ----

        private static Button Flat(string text) => new Button
        {
            Content = text,
            Style = (Style)System.Windows.Application.Current.FindResource("RodaSegment"),
            Margin = new Thickness(0, 0, 2, 0),
            Padding = new Thickness(12, 4, 12, 4),
        };

        private Border BuildToolbar()
        {
            var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 6, 8, 6) };
            void Gap() => bar.Children.Add(new Border { Width = 1, Margin = new Thickness(6, 4, 8, 4), Opacity = 0.35, Background = Brushes.Gray });
            void Add(QemuTool tool, Action<Machine> act)
            {
                var b = Flat(tool.ToString());
                ToolTipService.SetShowOnDisabled(b, true);
                b.Click += (s, e) => { var m = Current(); if (m != null) act(m); };
                _buttons[tool] = b;
                bar.Children.Add(b);
            }

            var neu = Flat(L("New"));
            neu.Click += (s, e) => NewMachineWindow.ShowFor();
            bar.Children.Add(neu);
            Add(QemuTool.Settings, m => QemuMachineSettingsWindow.ShowFor(m));
            Gap();
            Add(QemuTool.Start, m => _svc.StartOnly(m));
            Add(QemuTool.Show, ShowScreen);
            Add(QemuTool.ShutDown, m => { if (m.State == MachineState.Starting) _svc.StopStarting(m); else _svc.ShutDown(m); });
            Add(QemuTool.Save, m => _svc.Save(m));
            Gap();
            Add(QemuTool.StartFresh, MachineActions.ConfirmStartFresh);
            Add(QemuTool.TurnOff, MachineActions.ConfirmTurnOff);
            Add(QemuTool.Delete, m => { if (m.AddedFolder) MachineActions.RemoveFromList(m); else MachineActions.ConfirmDelete(m); });

            var frame = new Border { Child = bar, BorderThickness = new Thickness(0, 0, 0, 1) };
            frame.SetResourceReference(Border.BorderBrushProperty, "SettingsButtonBorder");
            return frame;
        }

        private bool ImgFound => _svc.Current.Qemu?.Img != null;

        private bool SpiceViewerFound => QemuFinder.FindSpiceViewer(_svc.Current.Qemu) != null;

        // Show: QEMU's own window, as the panel's Show does; a machine with a Quadrum console or SPICE gets the choice
        private void ShowScreen(Machine m)
        {
            var screens = QemuManagerModel.Screens(m, SpiceViewerFound);
            void Open(QemuScreen s)
            {
                if (s == QemuScreen.Quadrum) _svc.OpenQemuInQuadrum(m);
                else if (s == QemuScreen.Spice) _svc.OpenSpiceViewer(m);
                else _svc.Connect(m);
            }
            if (screens.Count <= 1) { Open(QemuScreen.QemuWindow); return; }
            var menu = new ContextMenu { PlacementTarget = _buttons[QemuTool.Show], Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
            foreach (var screen in screens)
            {
                var s = screen;
                var item = new MenuItem { Header = QemuManagerModel.ScreenName(s) };
                item.Click += (a, b) => Open(s);
                menu.Items.Add(item);
            }
            menu.IsOpen = true;
        }

        // ---- the list ----

        private void OnUpdated(object sender, EventArgs e) =>
            System.Windows.Application.Current?.Dispatcher.BeginInvoke(new Action(Fill));

        private Machine Current() => _svc.Current.QemuMachines.FirstOrDefault(m => m.Id == _selectedId);

        /// <summary>Reads Roda's QEMU machines again into the list, keeping the selected one.</summary>
        private void Fill()
        {
            var machines = _svc.Current.QemuMachines.OrderBy(m => m.DisplayName, StringComparer.CurrentCultureIgnoreCase).ToList();
            if (_selectedId == null || machines.All(m => m.Id != _selectedId)) _selectedId = machines.FirstOrDefault()?.Id;
            // Roda reads the machines every few seconds; draw again only when something shown has changed, so the
            // scroll position and an open menu stay
            string drawn = Signature(machines, machines.FirstOrDefault(m => m.Id == _selectedId)) + _snapshotsShown;
            if (drawn == _drawn) return;
            _drawn = drawn;
            _filling = true;
            try
            {
                _list.Items.Clear();
                foreach (var m in machines)
                {
                    var item = new ListBoxItem { Tag = m.Id, Content = Line(m), Padding = new Thickness(8, 6, 8, 6) };
                    AutomationProperties.SetName(item, $"{m.DisplayName}, {QemuManagerModel.StateWord(m.State)}");
                    _list.Items.Add(item);
                    if (m.Id == _selectedId) _list.SelectedItem = item;
                }
            }
            finally { _filling = false; }
            Show(Current());
        }

        private string Signature(List<Machine> machines, Machine selected)
        {
            var parts = machines.Select(m => $"{m.Id} {m.DisplayName} {m.State} {QemuManagerModel.GuestMark(m.Qemu)}").ToList();
            if (selected != null)
            {
                parts.Add(RunningText.Of(selected, DateTime.Now));
                parts.AddRange(QemuManagerModel.Sections(selected, DateTime.Now, SpiceViewerFound, ImgFound).SelectMany(sec => sec.Rows.Select(r => r.Label + r.Value)));
                parts.AddRange(QemuManagerModel.Toolbar(selected).Select(t => $"{t.Label} {t.Enabled}"));
                parts.AddRange((selected.Snapshots ?? new List<QemuSnapshot>()).Select(x => $"{x.Tag} {x.Name} {x.HasRunningState}"));
            }
            return string.Join("\n", parts);
        }

        private static UIElement Line(Machine m)
        {
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var dot = new System.Windows.Shapes.Ellipse { Width = 10, Height = 10, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center, Fill = MachinesPanel.DotBrush(m.State) };
            grid.Children.Add(dot);
            var text = new StackPanel();
            text.Children.Add(new TextBlock { Text = m.DisplayName, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
            var info = new TextBlock { Text = $"{QemuManagerModel.StateWord(m.State)}  {QemuManagerModel.GuestMark(m.Qemu)}".TrimEnd(), FontSize = RodaFonts.SmallSize };
            info.SetResourceReference(TextBlock.ForegroundProperty, "SettingsMutedText");
            text.Children.Add(info);
            Grid.SetColumn(text, 1);
            grid.Children.Add(text);
            return grid;
        }

        // ---- the machine on the right ----

        private void Show(Machine m)
        {
            foreach (var (tool, button) in _buttons)
            {
                var state = m == null ? null : QemuManagerModel.Tool(m, tool);
                button.Content = state?.Label ?? QemuManagerModel.Tool(new Machine { Kind = MachineKind.Qemu }, tool).Label;
                button.IsEnabled = state?.Enabled ?? false;
                button.ToolTip = state?.Why;
            }
            _body.Children.Clear();
            Grid.SetIsSharedSizeScope(_body, true);
            if (m == null)
            {
                _title.Text = L("No QEMU machines");
                _subtitle.Text = L("New makes one.");
                _detailsTab.Visibility = _snapshotsTab.Visibility = Visibility.Collapsed;
                return;
            }
            _detailsTab.Visibility = _snapshotsTab.Visibility = Visibility.Visible;
            _title.Text = m.DisplayName;
            string running = RunningText.Of(m, DateTime.Now);
            _subtitle.Text = running.Length > 0 ? $"{QemuManagerModel.StateWord(m.State)}, {running}" : QemuManagerModel.StateWord(m.State);
            Mark(_detailsTab, !_snapshotsShown);
            Mark(_snapshotsTab, _snapshotsShown);
            if (_snapshotsShown) ShowSnapshots(m); else ShowDetails(m);
        }

        private static void Mark(Button tab, bool on)
        {
            if (on) tab.SetResourceReference(Control.BackgroundProperty, "MenuHeaderButtonSunken");
            else tab.Background = Brushes.Transparent;
        }

        private void ShowDetails(Machine m)
        {
            foreach (var section in QemuManagerModel.Sections(m, DateTime.Now, SpiceViewerFound, ImgFound))
            {
                var title = new TextBlock { Text = section.Title, FontWeight = FontWeights.SemiBold, FontSize = RodaFonts.LargeSize, Margin = new Thickness(0, 12, 0, 4) };
                _body.Children.Add(title);
                var rows = new DialogRows();
                rows.Grid.ColumnDefinitions[0].SharedSizeGroup = "label";   // one value column for every section
                foreach (var row in section.Rows)
                    rows.Row(row.Label, new TextBlock { Text = row.Value, TextWrapping = TextWrapping.Wrap, MaxWidth = 460, VerticalAlignment = VerticalAlignment.Center });
                _body.Children.Add(rows.Grid);
            }
        }

        private void ShowSnapshots(Machine m)
        {
            var take = QemuManagerModel.Tool(m, QemuTool.TakeSnapshot);
            var takeButton = new Button { Content = take.Label + "...", IsEnabled = take.Enabled, ToolTip = take.Why, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 10) };
            ToolTipService.SetShowOnDisabled(takeButton, true);
            takeButton.Click += (s, e) => { var now = Current(); if (now != null) MachineActions.TakeSnapshot(now); };
            _body.Children.Add(takeButton);

            if (m.Snapshots == null)
            {
                _body.Children.Add(new TextBlock { Text = QemuManagerModel.SnapshotsUnread(m, ImgFound), FontStyle = FontStyles.Italic, Opacity = 0.75 });
                return;
            }
            if (m.Snapshots.Count == 0)
            {
                _body.Children.Add(new TextBlock { Text = L("There are no snapshots of this machine yet."), Opacity = 0.75 });
                return;
            }
            foreach (var snapshot in m.Snapshots)
            {
                var snap = snapshot;
                var row = new Grid { Margin = new Thickness(0, 0, 0, 6) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var text = new StackPanel();
                text.Children.Add(new TextBlock { Text = snap.Name, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
                var info = new TextBlock { Text = snap.Taken.ToString("d MMM yyyy HH:mm") + "  " + (snap.HasRunningState ? L("with the running machine") : L("disk only")), FontSize = RodaFonts.SmallSize };
                info.SetResourceReference(TextBlock.ForegroundProperty, "SettingsMutedText");
                text.Children.Add(info);
                row.Children.Add(text);

                var buttons = new StackPanel { Orientation = Orientation.Horizontal };
                Button Make(string label, QemuRule rule, Action<Machine> act)
                {
                    var b = Flat(label);
                    b.IsEnabled = rule.Enabled;
                    b.ToolTip = rule.Why;
                    ToolTipService.SetShowOnDisabled(b, true);
                    b.Click += (s, e) => { var now = Current(); if (now != null) act(now); };
                    return b;
                }
                buttons.Children.Add(Make(L("Go back"), QemuManagerModel.GoBack(m, snap), now => MachineActions.ConfirmGoBack(now, snap)));
                buttons.Children.Add(Make(L("Rename"), new QemuRule { Enabled = true }, now => MachineActions.RenameSnapshot(now, snap)));
                buttons.Children.Add(Make(L("Delete"), QemuManagerModel.DeleteSnapshot(m), now => MachineActions.ConfirmDeleteSnapshot(now, snap)));
                Grid.SetColumn(buttons, 1);
                row.Children.Add(buttons);
                _body.Children.Add(row);
            }
        }
    }
}
#endif
