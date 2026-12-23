// Roda addition (13 Dec 2026, roadmap 3aq, slice 1). Licensed under the Apache License 2.0, like the rest of this tree.
// The Machines menu's content in the Programs menu's form (Erlend, 13 Dec 2026): a search box, Groups / A to Z, Add, a
// band of the running machines, and columns of boxes, each box a kind of thing (Virtual machines, Outgoing connections,
// Incoming connections, Tools). What is shown is worked out in Roda.Machines (MachinesPanelModel); this draws it.
// Built in code, not XAML: the lines are made from the model each time it changes. Desktop build only.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Roda.Common;
using Roda.Machines;
using static Roda.Machines.MachinesText;

namespace Roda.MenuBar
{
    internal sealed class MachinesPanel : UserControl
    {
        private const double ColumnWidth = 300;

        private readonly Action _close;
        private readonly MachinesService _service;
        private readonly TextBox _search = new TextBox { MinWidth = 220, VerticalAlignment = VerticalAlignment.Center };
        private readonly TextBlock _hint = new TextBlock { Text = L("Type to find a machine"), IsHitTestVisible = false, Margin = new Thickness(3, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        private readonly StackPanel _tagChip = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        private readonly StackPanel _modeButtons = new StackPanel { Orientation = Orientation.Horizontal };
        private readonly Button _groupsButton = new Button { Content = L("Groups") };
        private readonly Button _atoZButton = new Button { Content = L("A to Z") };
        private readonly ScrollViewer _scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        private readonly StackPanel _content = new StackPanel();

        private readonly ToggleButton _editToggle = new ToggleButton { Content = L("Edit"), Padding = new Thickness(13, 3, 13, 3), Margin = new Thickness(0, 0, 8, 0) };
        private readonly TextBlock _editHint = new TextBlock { Text = L("Edit: click a line to change its name, tags and pin, or to take it off the list. A click no longer connects."), TextWrapping = TextWrapping.Wrap, FontSize = 11.5, Margin = new Thickness(12, 0, 10, 4), Visibility = Visibility.Collapsed };

        private bool _atoZ;
        private bool _editing;   // 2970B: Edit mode; ends when the panel opens again
        private string _editId;   // the line whose editor is open (one at a time)
        private TextBox _editName, _editTags, _editWeb;
        private readonly HashSet<string> _openProjects = new HashSet<string>();   // the projects whose containers show; closed again when the panel opens
        private CheckBox _editPin;
        private string _tag;
        private string _signature;
        private PanelView _view;
        private bool _menuOpen;

        internal MachinesPanel(Action close, MachinesService service)
        {
            _close = close;
            _service = service;
            ButtonLook.Use(this);
            MinWidth = 640;
            SetResourceReference(FontFamilyProperty, "GlobalFontFamily");
            SetResourceReference(FontSizeProperty, "MediumFontSize");
            SetResourceReference(ForegroundProperty, "MenuItemForeground");
            FontWeight = FontWeights.Normal;

            var top = new DockPanel { Margin = new Thickness(10, 6, 10, 4), LastChildFill = false };
            var add = Pill(L("Add"), null);
            Press(add, () => ShowAddMenu(add));
            DockPanel.SetDock(add, Dock.Right);
            top.Children.Add(add);

            // 2970B: the Edit toggle is made like the Programs menu's
            _editToggle.SetResourceReference(StyleProperty, "RodaToggle");
            Press(_editToggle, ToggleEdit);
            AutomationProperties.SetName(_editToggle, L("Edit the panel"));
            DockPanel.SetDock(_editToggle, Dock.Right);
            top.Children.Add(_editToggle);

            var mode = new DecoBorder { BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Margin = new Thickness(0, 0, 10, 0), Child = _modeButtons };
            mode.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            mode.SetResourceReference(Border.BackgroundProperty, "RodaBarActive");
            _modeButtons.Children.Add(ModeButton(_groupsButton, false));
            _modeButtons.Children.Add(ModeButton(_atoZButton, true));
            DockPanel.SetDock(mode, Dock.Right);
            top.Children.Add(mode);

            top.Children.Add(SearchBox());
            top.Children.Add(_tagChip);

            _scroll.Content = _content;
            var root = new StackPanel();
            root.Children.Add(top);
            _editHint.SetResourceReference(TextBlock.ForegroundProperty, "RodaMuted");
            root.Children.Add(_editHint);
            root.Children.Add(_scroll);
            Content = root;
            AllowDrop = true;
            DragOver += OnRdpDragOver;
            Drop += OnRdpDrop;
            ShowMode();
        }

        // 2571A: an .rdp file dropped on the Machines panel becomes a saved computer (no password is read)
        private static void OnRdpDragOver(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop)
                && e.Data.GetData(DataFormats.FileDrop) is string[] files
                && files.Any(f => f.EndsWith(".rdp", StringComparison.OrdinalIgnoreCase)))
            {
                e.Effects = DragDropEffects.Copy;
                e.Handled = true;
            }
        }

        private void OnRdpDrop(object sender, DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(DataFormats.FileDrop) || e.Data.GetData(DataFormats.FileDrop) is not string[] files) return;
            bool added = false;
            foreach (string f in files.Where(f => f.EndsWith(".rdp", StringComparison.OrdinalIgnoreCase)))
                if (MachineActions.ImportRdpFileIntoStore(f)) added = true;
            if (added) { e.Handled = true; Refresh(true); }
        }

        // ---- the top row ----

        private DecoBorder SearchBox()
        {
            var magnifier = new Path
            {
                Data = Geometry.Parse("M6.5,1.5 a5,5 0 1 1 -0.01,0 z M10.2,10.2 L14.5,14.5"), StrokeThickness = 1.5, Width = 16, Height = 16,
                Stretch = Stretch.None, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0),
            };
            magnifier.SetResourceReference(Shape.StrokeProperty, "RodaBarMuted");
            _hint.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarMuted");
            _search.SetResourceReference(StyleProperty, "RodaSearchBox");
            AutomationProperties.SetName(_search, L("Type to find a machine"));
            _search.TextChanged += (s, e) =>
            {
                _hint.Visibility = _search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
                Refresh(true);
            };
            _search.PreviewKeyDown += SearchKey;

            var field = new Grid { VerticalAlignment = VerticalAlignment.Center };
            field.Children.Add(_hint);
            field.Children.Add(_search);
            var inner = new DockPanel();
            DockPanel.SetDock(magnifier, Dock.Left);
            inner.Children.Add(magnifier);
            inner.Children.Add(field);
            var box = new DecoBorder { Height = 30, CornerRadius = new CornerRadius(8), Padding = new Thickness(11, 0, 11, 0), BorderThickness = new Thickness(1), Cursor = Cursors.IBeam, Child = inner, Margin = new Thickness(0, 0, 8, 0) };
            box.SetResourceReference(Border.BackgroundProperty, "RodaBarRise");
            box.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            // a click anywhere in the box, the magnifier too, goes to the text
            box.PreviewMouseLeftButtonDown += (s, e) =>
            {
                if (_search.IsMouseOver) return;
                _search.Focus();
                e.Handled = true;
            };
            return box;
        }

        private void SearchKey(object sender, System.Windows.Input.KeyEventArgs e)
        {
            switch (e.Key)
            {
                case Key.Enter:
                    var first = _view?.Boxes.SelectMany(b => b.Lines).FirstOrDefault(l => l.Machine != null)?.Machine;
                    if (first != null)
                    {
                        e.Handled = true;
                        if (first.Kind == MachineKind.Container) { OpenContainer(first, _search); break; }
                        _close();
                        _service.Connect(first);
                    }
                    break;
                case Key.Escape:
                    if (_search.Text.Length > 0)
                    {
                        e.Handled = true;
                        _search.Text = "";
                    }
                    break;
            }
        }

        private Button ModeButton(Button b, bool atoZ)
        {
            b.SetResourceReference(StyleProperty, "RodaSegment");
            AutomationProperties.SetName(b, (string)b.Content);
            Press(b, () => { _atoZ = atoZ; ShowMode(); Refresh(true); });
            return b;
        }

        private void ShowMode()
        {
            _groupsButton.Tag = _atoZ ? null : "sel";
            _atoZButton.Tag = _atoZ ? "sel" : null;
        }

        private Button Pill(string text, Action act)
        {
            var pill = new Button { Content = text, Padding = new Thickness(13, 3, 13, 3) };
            pill.SetResourceReference(StyleProperty, "RodaButton");
            AutomationProperties.SetName(pill, text);
            if (act != null) Press(pill, act);
            return pill;
        }

        /// <summary>The menu item around the panel takes the mouse, so the press is handled here and the action runs on the
        /// release; Enter and Space reach the same action through Click.</summary>
        private static void Press(ButtonBase button, Action act)
        {
            button.PreviewMouseLeftButtonDown += (s, e) => e.Handled = true;
            button.PreviewMouseLeftButtonUp += (s, e) => { e.Handled = true; act(); };
            button.Click += (s, e) => act();
        }

        /// <summary>The menu item around the panel takes the mouse, so the press is handled here and the action runs
        /// on the release (as the Programs menu's buttons do).</summary>
        private static void Click(FrameworkElement element, Action act)
        {
            element.PreviewMouseLeftButtonDown += (s, e) => e.Handled = true;
            element.PreviewMouseLeftButtonUp += (s, e) => { e.Handled = true; act(); };
            IconFrame.MakeKeyboardButton(element, act, AutomationProperties.GetName(element));   // 3462: Tab, Enter and Space reach it
        }

        private void ShowAddMenu(UIElement anchor)
        {
            var svc = _service;
            var snap = svc.Current;
            var menu = new ContextMenu { PlacementTarget = anchor, Placement = PlacementMode.Bottom };
            void Add(string text, Action act)
            {
                var mi = new MenuItem { Header = L(text) };
                mi.Click += (s, e) => { e.Handled = true; _close(); act(); };
                menu.Items.Add(mi);
            }
            // 2931A: one Add button lists what can be added; 2911A: New machine is always there, also with no engine on the PC
            Add("New machine...", () => NewMachineWindow.ShowFor());
            Add("Add a remote desktop...", () => AddRemoteComputerWindow.ShowFor(svc.Store, null, "rdp"));
            Add("Add an SSH computer...", () => AddRemoteComputerWindow.ShowFor(svc.Store, null, "ssh"));
            Add("Add a VNC computer...", () => AddRemoteComputerWindow.ShowFor(svc.Store, null, "vnc"));
            Add("Add a Quadrum computer...", () => AddRemoteComputerWindow.ShowFor(svc.Store, null, "quadrum"));
            Add("Add a TailRemote computer...", () => AddRemoteComputerWindow.ShowFor(svc.Store, null, "tailremote"));
            Add("Add a database...", () => AddServerWindow.ShowFor(svc.Store, true));   // 2976A
            Add("Add a file server...", () => AddServerWindow.ShowFor(svc.Store, false));   // 2981A
            Add("Add a Citrix (ICA) entry...", () => AddIcaWindow.ShowFor(svc.Store));   // 2935D
            menu.IsOpen = true;
        }

        // ---- Edit mode (2970B): a click on a line opens its editor under it, one line at a time ----

        private void ToggleEdit()
        {
            CommitEditor();
            _editing = !_editing;
            ShowEdit();
            Refresh(true);
        }

        private void ShowEdit()
        {
            _editHint.Visibility = _editing ? Visibility.Visible : Visibility.Collapsed;
            _editToggle.IsChecked = _editing;
        }

        /// <summary>Keeps what is typed in the open editor (name, tags, pin) and closes it.</summary>
        private void CommitEditor()
        {
            if (_editId == null) return;
            var m = _view?.Boxes.SelectMany(b => b.Lines).Select(l => l.Machine).FirstOrDefault(x => x != null && x.Id == _editId);
            string name = _editName?.Text, tags = _editTags?.Text, web = _editWeb?.Text;
            bool pinned = _editPin?.IsChecked == true;
            _editId = null;
            if (m != null) MachineActions.SaveEdit(m, name, tags, pinned, web);
        }

        private void OpenEditor(Machine m)
        {
            bool same = _editId == m.Id;
            CommitEditor();
            if (!same) _editId = m.Id;
            Refresh(true);
        }

        private UIElement Editor(Machine m)
        {
            _editName = new TextBox { Text = m.DisplayName, MinWidth = 220, Margin = new Thickness(0, 2, 0, 2) };
            _editTags = new TextBox { Text = string.Join(", ", m.Tags), MinWidth = 220, Margin = new Thickness(0, 2, 0, 2), ToolTip = L("Your own labels, separated by commas (for example Work, Home lab)") };
            _editPin = new CheckBox { Content = L("Pin to the band"), IsChecked = _service.Store.Data.Pinned.Contains(m.Id), Margin = new Thickness(0, 4, 0, 2), Visibility = m.IsRemote ? Visibility.Collapsed : Visibility.Visible };
            // a container is never in the band; it has the address of its web page to set instead (3r, 23 Dec 2026)
            _editWeb = m.Kind != MachineKind.Container ? null
                : new TextBox { Text = m.WebAddress ?? "", MinWidth = 220, Margin = new Thickness(0, 2, 0, 2), ToolTip = L("What a click opens, for example http://localhost:8080. Empty: Roda finds it from the container's ports.") };
            foreach (var box in new[] { _editName, _editTags, _editWeb }.Where(b => b != null))
            {
                box.SetResourceReference(TextBox.ForegroundProperty, "RodaBarText");
                box.SetResourceReference(TextBox.CaretBrushProperty, "RodaBarText");
                box.SetResourceReference(TextBox.BackgroundProperty, "RodaBarActive");
                box.SetResourceReference(TextBox.BorderBrushProperty, "RodaBarLine");
            }
            _editPin.SetResourceReference(CheckBox.ForegroundProperty, "RodaBarText");
            var grid = new Grid { Margin = new Thickness(18, 2, 6, 4) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            void Row(int r, string label, UIElement field)
            {
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var l = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
                l.SetResourceReference(TextBlock.ForegroundProperty, "RodaMuted");
                Grid.SetRow(l, r);
                Grid.SetRow(field, r);
                Grid.SetColumn(field, 1);
                grid.Children.Add(l);
                grid.Children.Add(field);
            }
            Row(0, L("Name"), _editName);
            Row(1, L("Tags"), _editTags);
            if (_editWeb != null) Row(2, L("Web page"), _editWeb); else Row(2, "", _editPin);
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };
            if (MachineActions.CanRemoveFromList(m))
            {
                var remove = Pill(L("Remove from the list..."), () => { _editId = null; _close(); MachineActions.RemoveFromList(m); });
                remove.Padding = new Thickness(10, 1, 10, 1);
                buttons.Children.Add(remove);
            }
            var done = Pill(L("Done"), () => { CommitEditor(); Refresh(true); });
            done.Padding = new Thickness(10, 1, 10, 1);
            done.Margin = new Thickness(6, 0, 0, 0);
            buttons.Children.Add(done);
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetRow(buttons, 3);
            Grid.SetColumn(buttons, 1);
            grid.Children.Add(buttons);
            return grid;
        }

        // ---- opening and updating ----

        /// <summary>Called when the menu opens: a clean search, and the keyboard in it.</summary>
        internal void Reset()
        {
            _search.Text = "";
            SetTag(null, false);
            _editing = false;   // Edit mode ends when the panel closes, as the Programs menu's does
            _editId = null;
            _openProjects.Clear();
            ShowEdit();
            _scroll.MaxHeight = Math.Max(200, SystemParameters.WorkArea.Height - 120);
            Refresh(true);
            FindProgramsInBackground();
            // after the menu has taken the keyboard, so typing right after opening lands in the box
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, new Action(() =>
            {
                _search.Focus();
                Keyboard.Focus(_search);
            }));
        }

        // The disk walk that finds the programs runs off the UI thread; the Tools lines appear when it is done.
        private HashSet<string> _programsFound = new HashSet<string>();

        private void FindProgramsInBackground()
        {
            System.Threading.Tasks.Task.Run(() => ClientPrograms.Several.Where(ClientPrograms.IsOnThisPc).Select(p => p.Id).ToHashSet())
                .ContinueWith(t => Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (t.Result.SetEquals(_programsFound)) return;
                    _programsFound = t.Result;
                    Refresh(false);
                })), System.Threading.Tasks.TaskContinuationOptions.OnlyOnRanToCompletion);
        }

        /// <summary>Draws again from the service's last reading; with <paramref name="force"/> false, only when something
        /// shown has changed, so the lists do not jump (2925B).</summary>
        internal void Refresh(bool force)
        {
            if ((_menuOpen || _editId != null) && !force) return;   // an open editor is not redrawn under the typing
            var svc = _service;
            var view = MachinesPanelModel.Build(svc.Current, svc.Store.Data, new PanelQuery
            {
                Search = _search.Text,
                Tag = _tag,
                AtoZ = _atoZ,
                ShowHidden = svc.Store.Data.ShowHidden,
                ShowStoppedContainers = svc.Store.Data.ShowStoppedContainers,
                OpenProjects = _openProjects,
                HyperVManagerPresent = System.IO.File.Exists(HyperV.ManagerPath),
                SpiceViewerFound = svc.Current.QemuMachines.Any(m => m.SpicePort > 0) && QemuFinder.FindSpiceViewer(svc.Current.Qemu) != null,
                ProgramsFound = _programsFound,
            });
            if (!force && view.Signature == _signature) return;
            _signature = view.Signature;
            _view = view;
            Draw(view);
        }

        /// <summary>The words on screen, for the developer tools.</summary>
        internal string[] TextLines() => _view == null ? Array.Empty<string>()
            : _view.Boxes.SelectMany(b => new[] { b.Heading }.Concat(b.Lines.Select(l => l.Text ?? l.Machine?.DisplayName))).ToArray();

        private void SetTag(string tag, bool refresh)
        {
            _tag = tag;
            _tagChip.Children.Clear();
            if (tag != null)
            {
                var chip = Chip(tag + "  ✕", () => SetTag(null, true), true);
                AutomationProperties.SetName(chip, L("Show all machines"));
                _tagChip.Children.Add(chip);
            }
            if (refresh) Refresh(true);
        }

        // ---- drawing ----

        private void Draw(PanelView view)
        {
            _content.Children.Clear();
            bool dark = IsDark();

            if (view.Band.Count > 0)
            {
                var tiles = new WrapPanel();
                foreach (var m in view.Band) tiles.Children.Add(Tile(m));
                var band = new DecoBorder { Child = tiles, CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1), Padding = new Thickness(8, 2, 8, 2), Margin = new Thickness(8, 4, 8, 4), HorizontalAlignment = HorizontalAlignment.Left };
                band.SetResourceReference(Border.BackgroundProperty, "RodaBarRise");
                band.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
                _content.Children.Add(band);
            }

            if (view.Boxes.Count == 0 && view.Narrowed)
            {
                var none = new TextBlock { Text = L("No machine matches."), Margin = new Thickness(14, 8, 8, 10) };
                none.SetResourceReference(TextBlock.ForegroundProperty, "RodaMuted");
                _content.Children.Add(none);
            }

            var columns = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 4, 4, 0) };
            foreach (var column in MachinesPanelModel.Columns(view.Boxes))
            {
                var stack = new StackPanel { Width = ColumnWidth };
                foreach (var box in column) stack.Children.Add(Box(box, dark));
                columns.Children.Add(stack);
            }
            _content.Children.Add(columns);

            if (view.HiddenCount > 0 && !view.Narrowed)
            {
                bool showing = _service.Store.Data.ShowHidden;
                var toggle = new Button
                {
                    Content = showing ? L("Hide other programs' ones") : L("Show hidden ones ({0})", view.HiddenCount),
                    ToolTip = L("Distributions that belong to other programs, such as Docker Desktop's"),
                    Margin = new Thickness(14, 0, 8, 8), HorizontalAlignment = HorizontalAlignment.Left,
                };
                toggle.SetResourceReference(StyleProperty, "RodaLinkButton");
                Press(toggle, () => _service.Store.Update(d => d.ShowHidden = !d.ShowHidden));
                _content.Children.Add(toggle);
            }
        }

        internal static bool IsDark()
        {
            if (System.Windows.Application.Current?.TryFindResource("RodaBarRise") is SolidColorBrush b)
            {
                var c = b.Color;
                return (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255 < 0.5;
            }
            return false;
        }

        private UIElement Box(PanelBox box, bool dark)
        {
            var heading = new TextBlock { Text = box.Heading, FontWeight = FontWeights.Bold, FontSize = 14, VerticalAlignment = VerticalAlignment.Center };
            var count = new TextBlock { Margin = new Thickness(8, 1, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            if (box.Count > 0) count.Text = box.Count.ToString();
            count.SetResourceReference(TextBlock.ForegroundProperty, "RodaMuted");
            var arrow = new TextBlock { Text = box.Folded ? "▸" : "▾", Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
            arrow.SetResourceReference(TextBlock.ForegroundProperty, "RodaMuted");
            var head = new StackPanel { Orientation = Orientation.Horizontal };
            head.Children.Add(arrow);
            head.Children.Add(heading);
            head.Children.Add(count);
            // a click on the heading folds the box to its heading and count, and opens it again
            var headRow = Row(head, true);
            headRow.Margin = new Thickness(0, 0, 0, 2);
            headRow.Cursor = Cursors.Hand;
            headRow.ToolTip = box.Folded ? L("Show the lines") : L("Fold the box");
            AutomationProperties.SetName(headRow, box.Heading);
            Click(headRow, () => ToggleFold(box.Kind));

            var stack = new StackPanel();
            stack.Children.Add(headRow);
            if (!box.Folded) foreach (var line in box.Lines) stack.Children.Add(Line(line, dark));

            var frame = new DecoBorder { Child = stack, CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1), Padding = new Thickness(4, 4, 4, 6), Margin = new Thickness(4, 0, 4, 8) };
            Paint(BoxColourSet.Of(_service.Store.Data, box.Kind), frame, heading, dark);
            return frame;
        }

        private void ToggleFold(PanelBoxKind kind)
        {
            string name = kind.ToString();
            _service.Store.Update(d => { if (!d.FoldedBoxes.Remove(name)) d.FoldedBoxes.Add(name); }, false);
            Refresh(true);
        }

        /// <summary>The box's colour (2980A: the one chosen in Settings, else its default: Outgoing green, Incoming purple,
        /// Tools neutral, File transfer blue); the heading is always words as well. The tints sit on the theme's own ground,
        /// so they hold in light and dark.</summary>
        private static void Paint(BoxColour colour, DecoBorder frame, TextBlock heading, bool dark)
        {
            if (colour != null)
            {
                var (back, line, text) = dark ? colour.Dark : colour.Light;
                frame.Background = Brush(back);
                frame.BorderBrush = Brush(line);
                heading.Foreground = Brush(text);
                return;
            }
            frame.SetResourceReference(Border.BackgroundProperty, "RodaBarRise");
            frame.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            heading.SetResourceReference(TextBlock.ForegroundProperty, "RodaAccent");
        }

        private static SolidColorBrush Brush(string hex) => new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));

        private UIElement Line(PanelLine l, bool dark)
        {
            if (l.Machine != null) return MachineLine(l);
            if (l.Peer != null) return PeerLine(l);
            if (l.Incoming) return IncomingLine(l);
            if (l.Project != null) return ProjectLine(l);
            return ToolLine(l, dark);
        }

        /// <summary>A compose project of several containers (3r, 23 Dec 2026): one light and the name; a click opens its parts
        /// under it.</summary>
        private UIElement ProjectLine(PanelLine l)
        {
            var grid = new Grid();
            for (int i = 0; i < 4; i++) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = i == 2 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
            Put(grid, Dot(DotBrush(l.Project.Light), true), 0);
            Put(grid, new TextBlock { Text = l.Text, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center, MaxWidth = 170 }, 1);
            var arrow = new TextBlock { Text = l.IsOpen ? "▾" : "▸", Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            arrow.SetResourceReference(TextBlock.ForegroundProperty, "RodaMuted");
            Put(grid, arrow, 2);
            if (l.Note != null) Put(grid, Note(l.Note), 3);

            var row = Row(grid, true);
            row.Cursor = Cursors.Hand;
            row.ToolTip = string.Join(", ", new[] { l.Project.Engine, L("{0} of {1} running", l.Project.Running, l.Project.Containers.Count) });
            AutomationProperties.SetName(row, l.Note == null ? l.Text : l.Text + ", " + l.Note);
            Click(row, () =>
            {
                if (!_openProjects.Remove(l.Project.Key)) _openProjects.Add(l.Project.Key);
                Refresh(true);
            });
            OnMenu(row, () => ShowMenu(MachineActions.MenuFor(l.Project, _close), row));
            return row;
        }

        /// <summary>A click on a container: its web page where it has one that can answer, else what can be done with it. A
        /// stopped one is never started by a click.</summary>
        private void OpenContainer(Machine m, UIElement anchor)
        {
            if (m.State == MachineState.Running && ContainerWeb.Candidates(m).Count > 0)
            {
                _close();
                _service.Connect(m);
            }
            else ShowMachineMenu(m, anchor);
        }

        private static TextBlock Note(string text)
        {
            var note = new TextBlock { Text = text, FontSize = 11.5, FontFamily = RodaFonts.Small, Margin = new Thickness(10, 0, 2, 0), VerticalAlignment = VerticalAlignment.Center };
            note.SetResourceReference(TextBlock.ForegroundProperty, "RodaMuted");
            return note;
        }

        /// <summary>The right button, and on the keyboard the menu key or Shift+F10: a line without "..." has its menu here.</summary>
        private static void OnMenu(FrameworkElement row, Action show)
        {
            row.PreviewMouseRightButtonUp += (s, e) => { e.Handled = true; show(); };
            row.PreviewKeyDown += (s, e) =>
            {
                if (e.Key != Key.Apps && !(e.SystemKey == Key.F10 && Keyboard.Modifiers == ModifierKeys.Shift)) return;
                e.Handled = true;
                show();
            };
        }

        /// <summary>A line of a box; one that can be pressed is lit under the pointer.</summary>
        private static DecoBorder Row(UIElement child, bool pressable)
        {
            var row = new DecoBorder { Child = child, CornerRadius = new CornerRadius(4), Padding = new Thickness(4, 2, 4, 2), MinHeight = 24, Background = Brushes.Transparent };
            if (pressable)
            {
                row.MouseEnter += (s, e) => row.SetResourceReference(Border.BackgroundProperty, "MenuItemHoverGradient");
                row.MouseLeave += (s, e) => row.Background = Brushes.Transparent;
            }
            return row;
        }

        private static Ellipse Dot(Brush fill, bool visible) =>
            new Ellipse { Width = 8, Height = 8, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center, Fill = fill, Visibility = visible ? Visibility.Visible : Visibility.Hidden };

        private UIElement MachineLine(PanelLine l)
        {
            var m = l.Machine;
            var grid = new Grid();
            for (int i = 0; i < 6; i++) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = i == 1 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });

            // a remote computer has a dot only while a Remote Desktop or SSH window to it is open (10 Dec 2026)
            Put(grid, Dot(l.On is bool online ? DotBrush(online ? MachineState.Running : MachineState.Off) : DotBrush(m.State), l.HasDot), 0);
            Put(grid, new TextBlock { Text = l.Text ?? m.DisplayName, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center }, 1);
            bool container = m.Kind == MachineKind.Container;

            var chips = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var mark in l.Marks) chips.Children.Add(Chip(mark));
            foreach (var tag in m.Tags)
            {
                string t = tag;
                var chip = Chip(t, _editing ? null : () => SetTag(t, true), true);
                chip.SetResourceReference(Border.BackgroundProperty, "RodaBarActive");
                chips.Children.Add(chip);
            }
            Put(grid, chips, 2);

            string state = m.IsConnected ? L("connected") : StateWord(m.State);
            if (state.Length > 0)
            {
                var word = new TextBlock { Text = state, Opacity = 0.6, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
                Put(grid, word, 3);
            }
            else if (l.Note != null) Put(grid, Note(l.Note), 3);

            if (!_editing && !container)
            {
                // 2974A, 2975A: the ways in that Roda can vouch for, as small bordered words
                var buttons = new StackPanel { Orientation = Orientation.Horizontal };
                foreach (var button in l.Buttons) buttons.Children.Add(SmallButton(m, button));
                Put(grid, buttons, 4);

                var more = new Button { Content = "…", FontWeight = FontWeights.Bold, Padding = new Thickness(7, 0, 5, 2), VerticalAlignment = VerticalAlignment.Center, ToolTip = L("More") };
                more.SetResourceReference(StyleProperty, "RodaSegment");
                AutomationProperties.SetName(more, L("More"));
                Press(more, () => ShowMachineMenu(m, more));
                Put(grid, more, 5);
            }

            var row = Row(grid, true);
            row.ToolTip = Tip(m);
            if (l.IsPart) row.Margin = new Thickness(18, 0, 0, 0);
            AutomationProperties.SetName(row, l.Note == null ? m.DisplayName : m.DisplayName + ", " + l.Note);
            if (_editing)
            {
                // 2970B: in Edit mode a click opens the line's editor instead of connecting
                row.MouseLeftButtonUp += (s, e) => { e.Handled = true; OpenEditor(m); };
                if (_editId != m.Id) return row;
                var open = new StackPanel();
                open.Children.Add(row);
                open.Children.Add(Editor(m));
                return open;
            }
            if (container)
            {
                row.Cursor = Cursors.Hand;
                Click(row, () => OpenContainer(m, row));
                OnMenu(row, () => ShowMachineMenu(m, row));
                return row;
            }
            // a plain click on the line connects (1931A); the chips and the buttons above are their own
            row.MouseLeftButtonUp += (s, e) => { e.Handled = true; _close(); _service.Connect(m); };
            row.PreviewMouseRightButtonUp += (s, e) => { e.Handled = true; ShowMachineMenu(m, row); };
            return row;
        }

        private Button SmallButton(Machine m, LineButton button)
        {
            switch (button)
            {
                case LineButton.Screen:
                    return SmallButton(L("Screen"), L("Open the screen of this machine in the SPICE viewer"), () => _service.OpenSpiceViewer(m));
                case LineButton.Quadrum:
                    return SmallButton("Quadrum", L("Open this machine in Quadrum"), () => _service.OpenQemuInQuadrum(m));
                default:
                    return SmallButton(L("Files"), m.Kind == MachineKind.Wsl ? L("Open the files of this distribution in Explorer") : L("Open the files of this computer in a file program"),
                        () => MachineActions.OpenFiles(m));
            }
        }

        private Button SmallButton(string text, string tip, Action act)
        {
            var b = new Button
            {
                Content = new TextBlock { Text = text, FontSize = 11.5, FontFamily = RodaFonts.Small },
                Padding = new Thickness(6, 1, 6, 1), MinHeight = 0, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, ToolTip = tip,
            };
            b.SetResourceReference(StyleProperty, "RodaButton");
            AutomationProperties.SetName(b, text);
            Press(b, () => { _close(); act(); });
            return b;
        }

        private static void Put(Grid grid, UIElement element, int column)
        {
            Grid.SetColumn(element, column);
            grid.Children.Add(element);
        }

        private void ShowMachineMenu(Machine m, UIElement anchor) => ShowMenu(MachineActions.MenuFor(m, _close), anchor);

        private void ShowMenu(ContextMenu menu, UIElement anchor)
        {
            menu.PlacementTarget = anchor;
            menu.Placement = PlacementMode.Bottom;
            _menuOpen = true;
            menu.Closed += (s, e) => { _menuOpen = false; Refresh(false); };
            menu.IsOpen = true;
        }

        /// <summary>A computer on the tailnet that is not saved by hand. Roda cannot tell whether it has Remote Desktop or
        /// SSH on (2930A), so a click offers both, and to save it.</summary>
        private UIElement PeerLine(PanelLine l)
        {
            var peer = l.Peer;
            var grid = new Grid();
            for (int i = 0; i < 3; i++) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = i == 1 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
            Put(grid, Dot(DotBrush(peer.Online ? MachineState.Running : MachineState.Off), true), 0);
            Put(grid, new TextBlock { Text = peer.HostName, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center }, 1);
            var chips = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var mark in l.Marks) chips.Children.Add(Chip(mark));
            Put(grid, chips, 2);
            var row = Row(grid, true);
            row.Cursor = Cursors.Hand;
            row.ToolTip = peer.Address;
            AutomationProperties.SetName(row, peer.HostName);
            Click(row, () => ShowPeerMenu(peer, row));
            return row;
        }

        private void ShowPeerMenu(TailscalePeer peer, UIElement anchor)
        {
            var store = _service.Store;
            var menu = new ContextMenu { PlacementTarget = anchor, Placement = PlacementMode.Bottom };
            RemoteComputer Computer(string protocol) => new RemoteComputer { Protocol = protocol, Name = peer.HostName, Address = peer.Address };
            void Add(string text, Action act)
            {
                var mi = new MenuItem { Header = L(text) };
                mi.Click += (s, e) => { e.Handled = true; _close(); act(); };
                menu.Items.Add(mi);
            }
            void Open(string protocol, string title)
            {
                var pc = Computer(protocol);
                MachinesMenu.Run(() => ClientPrograms.Open(pc, ClientPrograms.Choose(pc, store.Data, ClientPrograms.IsOnThisPc)), title);
            }
            Add("Open with Remote Desktop", () => Open("rdp", L("Remote Desktop")));
            Add("Open an SSH session", () => Open("ssh", L("SSH")));
            Add("Open with TailRemote", () => MachinesMenu.Run(() => ClientPrograms.OpenTailRemote(Computer("tailremote"), null), "TailRemote"));
            menu.Items.Add(new Separator());
            Add("Add as a remote desktop", () => store.Update(d => d.Computers.Add(Computer("rdp"))));
            Add("Add as an SSH computer", () => store.Update(d => d.Computers.Add(Computer("ssh"))));
            Add("Add as a TailRemote computer", () => store.Update(d => d.Computers.Add(Computer("tailremote"))));
            Add("Copy address", () => Clipboard.SetText(peer.Address));
            menu.IsOpen = true;
        }

        private UIElement IncomingLine(PanelLine l)
        {
            var grid = new Grid();
            for (int i = 0; i < 3; i++) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = i == 1 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
            Put(grid, Dot(l.On == true ? DotBrush(MachineState.Running) : DotBrush(MachineState.Off), true), 0);
            Put(grid, new TextBlock { Text = l.Text, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center }, 1);
            var chips = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var mark in l.Marks) chips.Children.Add(Chip(mark));
            Put(grid, chips, 2);
            var row = Row(grid, l.Tool != null);
            if (l.Tool is PanelTool tool)
            {
                // Windows' Remote Desktop line opens its setup (2934B)
                row.Cursor = Cursors.Hand;
                row.ToolTip = tool == PanelTool.IncomingHistory ? L("Connections into this PC...") : L("Set up Remote Desktop");
                AutomationProperties.SetName(row, l.Text);
                Click(row, () => { _close(); RunTool(tool, null); });
            }
            return row;
        }

        private UIElement ToolLine(PanelLine l, bool dark)
        {
            var text = new TextBlock { Text = l.Text, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
            if (l.Tool == null && !l.IsFix) { text.FontStyle = FontStyles.Italic; text.Opacity = 0.75; }
            var row = Row(text, l.Tool != null);
            if (l.IsFix) text.Foreground = Brush(dark ? "#F0C36A" : "#8A5A0B");
            if (l.Tool is PanelTool tool)
            {
                row.Cursor = Cursors.Hand;
                AutomationProperties.SetName(row, l.Text);
                Click(row, () => { _close(); RunTool(tool, l.ProgramId); });
            }
            return row;
        }

        private static void RunTool(PanelTool tool, string programId)
        {
            switch (tool)
            {
                case PanelTool.SwitchOnWhpx: MachinesMenu.SwitchOnWhpx(); break;
                case PanelTool.AllowHyperV: MachinesMenu.AllowHyperV(); break;
                case PanelTool.RodaQemu: Roda.MenuBar.Spokes.SpokeManager.ShowPage?.Invoke("qemu"); break;   // 2628A: the Spokes page at QEMU
                case PanelTool.QemuManager: QemuManagerWindow.ShowFor(); break;
                case PanelTool.QemuSettings: QemuSettingsWindow.ShowFor(); break;   // 2630A, until it moves to the Spokes page
                case PanelTool.HyperVManager: MachinesMenu.Run(() => HyperV.OpenManager(), L("Hyper-V Manager")); break;
                case PanelTool.RemoteDesktopSetup: RemoteDesktopSetupWindow.ShowFor(MachinesMenu.Service.Store); break;
                case PanelTool.IncomingHistory: IncomingConnectionsWindow.ShowFor(); break;   // 2573A
                case PanelTool.Program:
                    var program = ClientPrograms.ById(programId);
                    MachinesMenu.Run(() => ClientPrograms.StartProgram(program), program.Name);
                    break;
                case PanelTool.StartContainerProgram: MachinesMenu.Service.StartContainerProgram(programId); break;   // 1956A
                case PanelTool.ToggleStoppedContainers: MachinesMenu.Service.Store.Update(d => d.ShowStoppedContainers = !d.ShowStoppedContainers); break;   // 1955C
            }
        }

        private UIElement Tile(Machine m)
        {
            var stack = new StackPanel { Width = 150, Margin = new Thickness(2, 4, 2, 4) };
            stack.Children.Add(new TextBlock { Text = m.DisplayName, FontWeight = FontWeights.SemiBold, TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
            var info = new TextBlock { TextAlignment = TextAlignment.Center, FontSize = 11, FontFamily = RodaFonts.Small, Text = string.Join("  ", new[] { MachinesPanelModel.MarkOf(m), m.State == MachineState.Off ? L("off") : StateWord(m.State) }.Where(s => !string.IsNullOrEmpty(s))) };
            info.SetResourceReference(TextBlock.ForegroundProperty, "RodaMuted");
            stack.Children.Add(info);
            // 2924C: how long it has run and the memory it holds, where the engine tells
            string running = RunningText.Of(m, DateTime.Now);
            if (running.Length > 0)
            {
                var more = new TextBlock { TextAlignment = TextAlignment.Center, FontSize = 11, FontFamily = RodaFonts.Small, Text = running };
                more.SetResourceReference(TextBlock.ForegroundProperty, "RodaMuted");
                stack.Children.Add(more);
            }

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 3, 0, 0) };
            if (!MachinesPanelModel.IsUp(m))
            {
                // 2972B: a pinned machine that is off stays in the band, dimmed, with Start (a WSL distribution starts by opening it)
                stack.Opacity = 0.7;
                if (m.State != MachineState.Unknown)
                {
                    var start = Pill(L("Start"), () => { _close(); if (m.Kind == MachineKind.Wsl) _service.Connect(m); else _service.StartOnly(m); });
                    start.Padding = new Thickness(10, 1, 10, 1);
                    buttons.Children.Add(start);
                }
                stack.Children.Add(buttons);
                return stack;
            }
            var show = Pill(L("Show"), () => { _close(); _service.Connect(m); });
            show.Padding = new Thickness(10, 1, 10, 1);
            buttons.Children.Add(show);
            string stopWord = m.State == MachineState.Starting || m.Kind == MachineKind.Wsl || m.Kind == MachineKind.Sandbox ? L("Stop") : m.Kind == MachineKind.QemuOutside ? L("End it") : L("Shut down");
            var stop = Pill(stopWord, () =>
            {
                _close();
                if (m.State == MachineState.Starting) _service.StopStarting(m);
                else if (m.Kind == MachineKind.Sandbox) MachineActions.ConfirmSandboxStop(m);
                else if (m.Kind == MachineKind.QemuOutside) MachineActions.ConfirmEndOutside(m);
                else _service.ShutDown(m);
            });
            stop.Padding = new Thickness(10, 1, 10, 1);
            stop.Margin = new Thickness(6, 0, 0, 0);
            buttons.Children.Add(stop);
            stack.Children.Add(buttons);
            return stack;
        }

        private FrameworkElement Chip(string text, Action click = null, bool tag = false)
        {
            var label = new TextBlock { Text = text, FontSize = 10.5, FontFamily = RodaFonts.Small, VerticalAlignment = VerticalAlignment.Center };
            if (click != null)
            {
                var b = new Button { Content = label, Padding = new Thickness(4, 0, 4, 1), MinHeight = 0, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
                b.SetResourceReference(StyleProperty, "RodaSegment");
                AutomationProperties.SetName(b, text);
                if (tag) b.ToolTip = L("Show only these");
                Press(b, click);
                return b;
            }
            label.SetResourceReference(TextBlock.ForegroundProperty, "RodaMuted");
            var chip = new DecoBorder { Child = label, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(3), Padding = new Thickness(4, 0, 4, 1), Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            chip.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            return chip;
        }

        private static string Tip(Machine m)
        {
            string what = MachineActions.EngineWord(m);
            string tip = m.DisplayName != m.InternalName ? $"{m.InternalName} ({what})" : what;
            if (m.IsConnected && m.Kind == MachineKind.Rdp) return tip + Environment.NewLine + L("Connected: click to show the window");
            if (m.IsConnected) return tip + Environment.NewLine + L("Connected: click to open another SSH session");
            if (m.IsRemote) return tip;
            if (m.Kind == MachineKind.Container)
                return $"{tip}, {m.Container.Image}" + Environment.NewLine + (m.State == MachineState.Running && ContainerWeb.Candidates(m).Count > 0
                    ? L("Click to open its web page, right-click for more") : L("Click for what can be done with it"));
            return tip + Environment.NewLine + (m.State == MachineState.Off || m.State == MachineState.Saved ? L("Click to connect (starts it first)") : L("Click to connect"));
        }

        internal static Brush DotBrush(MachineState s) => s switch
        {
            MachineState.Running => new SolidColorBrush(Color.FromRgb(0x3F, 0xB9, 0x50)),
            MachineState.Starting or MachineState.Stopping or MachineState.Saving => new SolidColorBrush(Color.FromRgb(0xE3, 0xA0, 0x08)),
            MachineState.Saved or MachineState.Paused => new SolidColorBrush(Color.FromRgb(0x4A, 0x90, 0xE2)),
            _ => new SolidColorBrush(Color.FromArgb(0x80, 0x90, 0x90, 0x90)),
        };

        private static string StateWord(MachineState s) => s switch
        {
            MachineState.Starting => L("starting"),
            MachineState.Stopping => L("stopping"),
            MachineState.Saving => L("saving"),
            MachineState.Saved => L("saved"),
            MachineState.Paused => L("paused"),
            _ => "",
        };
    }
}
#endif
