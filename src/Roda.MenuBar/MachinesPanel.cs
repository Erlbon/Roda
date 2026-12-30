// Roda addition (13 Dec 2026, roadmap 3aq, slice 1). Licensed under the Apache License 2.0, like the rest of this tree.
// The Machines menu's content in the Programs menu's form (the owner, 13 Dec 2026): a search box, Groups / A to Z, Tools,
// Edit, Add, and columns of boxes: what runs here (Virtual machines, Containers) and where he can go (Other computers).
// At the bottom, outside what scrolls, one bar for each service that someone uses on this PC (23 Dec 2026). What is shown is worked out in Roda.Machines (MachinesPanelModel); this draws it.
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
using Roda.Common.Localization;
using Roda.Machines;
using static Roda.Machines.MachinesText;

namespace Roda.MenuBar
{
    internal sealed class MachinesPanel : UserControl
    {
        private const double ColumnWidth = 300;

        private readonly Action _close;
        private readonly MachinesService _service;
        private readonly string _screen;   // the screen of the bar the panel opens from (2354C)
        private readonly TextBox _search = new TextBox { MinWidth = 220, VerticalAlignment = VerticalAlignment.Center };
        private readonly TextBlock _hint = new TextBlock { Text = L("Type to find a machine"), IsHitTestVisible = false, Margin = new Thickness(3, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        private readonly StackPanel _tagChip = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        private readonly StackPanel _modeButtons = new StackPanel { Orientation = Orientation.Horizontal };
        private readonly Button _groupsButton = new Button { Content = L("Groups") };
        private readonly Button _atoZButton = new Button { Content = L("A to Z") };
        private readonly ScrollViewer _scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        private readonly StackPanel _content = new StackPanel();
        private readonly StackPanel _incoming = new StackPanel { Margin = new Thickness(8, 2, 8, 6) };
        private readonly IncomingBarList _bars = new IncomingBarList();
        private string _barsSignature;
        private readonly Ellipse _toolsMark = new Ellipse { Width = 7, Height = 7, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };

        private readonly ToggleButton _editToggle = new ToggleButton { Content = L("Edit"), Padding = new Thickness(13, 3, 13, 3), Margin = new Thickness(0, 0, 8, 0) };
        private readonly TextBlock _editHint = new TextBlock { Text = L("Drag a box by its heading, or use ▲ ▼. × takes it off the menu. Click a line to change its name, tags and pin, or to take it off the list."), TextWrapping = TextWrapping.Wrap, FontSize = RodaFonts.NoteSize, Margin = new Thickness(12, 0, 10, 4), Visibility = Visibility.Collapsed };

        private readonly MenuBoxSet _set;
        private readonly MenuBoxEditor _boxes;
        private bool _atoZ;
        private bool _editing;   // 2970B: Edit mode; ends when the panel opens again
        private string _editId;   // the line whose editor is open (one at a time)
        private TextBox _editName, _editTags, _editWeb;
        private readonly HashSet<string> _openProjects = new HashSet<string>();   // the projects whose containers show; closed again when the panel opens
        private CheckBox _editPin;
        private string _tag;
        private string _signature;
        private PanelView _view;
        private PanelLine _best;   // the line Enter in the search box takes, lit
        // every line that can be pressed, as drawn: the arrows go between them, and the keyboard finds its line again when they are drawn anew
        private readonly List<(string Key, FrameworkElement Line, Action Act)> _lines = new List<(string, FrameworkElement, Action)>();
        private bool _menuOpen;

        internal MachinesPanel(Action close, MachinesService service, string screen)
        {
            _close = close;
            _service = service;
            _screen = screen;
            _set = new MenuBoxSet(Settings.Instance, "Machines", () => _service.Store.Data.FoldedBoxes.ToArray(), keys => _service.Store.Update(d => d.FoldedBoxes = keys.ToList(), false));
            _boxes = new MenuBoxEditor(_set, AllBoxes, _set.TakeOff, () => { CommitEditor(); Refresh(true); });
            AutoTranslate.SetKeep(this, true);   // Roda's own words come through L; the rest are the user's names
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
            _editToggle.PreviewMouseLeftButtonDown += (s, e) => e.Handled = true;   // the mouse as Press does it; Space and a screen reader's toggle act through Checked below
            _editToggle.PreviewMouseLeftButtonUp += (s, e) => { e.Handled = true; ToggleEdit(); };
            _editToggle.Checked += EditToggled;
            _editToggle.Unchecked += EditToggled;
            AutomationProperties.SetName(_editToggle, L("Edit the panel"));
            DockPanel.SetDock(_editToggle, Dock.Right);
            top.Children.Add(_editToggle);

            var tools = Pill(L("Tools"), null);
            var toolsWord = new StackPanel { Orientation = Orientation.Horizontal };
            toolsWord.Children.Add(new TextBlock { Text = L("Tools"), VerticalAlignment = VerticalAlignment.Center });
            toolsWord.Children.Add(_toolsMark);   // something here needs mending
            tools.Content = toolsWord;
            tools.Margin = new Thickness(0, 0, 8, 0);
            Press(tools, () => ShowToolsMenu(tools));
            DockPanel.SetDock(tools, Dock.Right);
            top.Children.Add(tools);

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
            root.Children.Add(_incoming);
            Content = root;
            AllowDrop = true;
            DragOver += OnRdpDragOver;
            Drop += OnRdpDrop;
            PreviewKeyDown += LineKey;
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
                    if (_best == null) break;
                    e.Handled = true;
                    _lines.First(l => l.Key == KeyOf(_best)).Act();
                    break;
                case Key.Down:
                    e.Handled = true;
                    var first = _best != null ? _lines.First(l => l.Key == KeyOf(_best)) : _lines.FirstOrDefault(l => !l.Key.StartsWith("box:"));
                    (first.Line ?? _lines.FirstOrDefault().Line)?.Focus();   // a box's heading only when every box is folded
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

        /// <summary>The arrows on a line: by where the lines are on screen; Up from the top goes back to the search box.</summary>
        private void LineKey(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key != Key.Up && e.Key != Key.Down && e.Key != Key.Left && e.Key != Key.Right || Keyboard.Modifiers == ModifierKeys.Control) return;   // with Ctrl they move a box
            var at = _lines.FirstOrDefault(l => l.Line.IsKeyboardFocusWithin).Line;
            if (at == null) return;
            e.Handled = true;
            var next = ProgramsMenu.Neighbour(_lines.Select(l => l.Line), at, this, e.Key);
            if (next != null) next.Focus();
            else if (e.Key == Key.Up) _search.Focus();
        }

        private static string KeyOf(PanelLine l) => l.Machine?.Id ?? "peer:" + l.Peer.HostName;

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
        /// on the release (as the Programs menu's buttons do). A press on a button inside the line is that button's.</summary>
        private void Click(FrameworkElement line, string key, Action act)
        {
            static bool OnItsButton(MouseButtonEventArgs e) => TaskWindow.FindUp<ButtonBase>(e.OriginalSource as DependencyObject) != null;
            line.PreviewMouseLeftButtonDown += (s, e) => e.Handled = !OnItsButton(e);
            line.PreviewMouseLeftButtonUp += (s, e) =>
            {
                if (OnItsButton(e)) return;
                e.Handled = true;
                act();
            };
            IconFrame.MakeKeyboardButton(line, act, AutomationProperties.GetName(line));   // 3462: Tab, Enter and Space reach it
            _lines.Add((key, line, act));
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
            Add("New machine...", () => NewMachineWindow.ShowFor(_screen));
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

        /// <summary>What was the Tools box: the programs behind the machines, and what needs mending first.</summary>
        private void ShowToolsMenu(UIElement anchor)
        {
            var menu = new ContextMenu();
            foreach (var l in _view?.Tools ?? new List<PanelLine>())
            {
                var line = l;
                var mi = new MenuItem { Header = l.Text, IsEnabled = l.Tool != null };
                mi.Click += (s, e) => { e.Handled = true; _close(); RunTool(line.Tool.Value, line.ProgramId); };
                menu.Items.Add(mi);
            }
            ShowMenu(menu, anchor);
        }

        // ---- Edit mode (2970B): a click on a line opens its editor under it, one line at a time ----

        private void EditToggled(object sender, RoutedEventArgs e)
        {
            if ((_editToggle.IsChecked == true) != _editing) ToggleEdit();   // ShowEdit ticks it from _editing: that is no new toggle
        }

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
            _editToggle.Content = L(_editing ? "Done" : "Edit");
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
            if (!same) _editName.Focus();
        }

        private UIElement Editor(Machine m)
        {
            _editName = new TextBox { Text = m.DisplayName, Margin = new Thickness(0, 2, 0, 2) };
            _editTags = new TextBox { Text = string.Join(", ", m.Tags), Margin = new Thickness(0, 2, 0, 2), ToolTip = L("Your own labels, separated by commas (for example Work, Home lab)") };
            _editPin = new CheckBox { Content = L("Pin to the top of its box"), IsChecked = _service.Store.Data.Pinned.Contains(m.Id), Margin = new Thickness(0, 4, 0, 2) };
            // a container is not pinned; it has the address of its web page to set instead (3r, 23 Dec 2026)
            _editWeb = m.Kind != MachineKind.Container ? null
                : new TextBox { Text = m.WebAddress ?? "", Margin = new Thickness(0, 2, 0, 2), ToolTip = L("What a click opens, for example http://localhost:8080. Empty: Roda finds it from the container's ports.") };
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
                AutomationProperties.SetName(field, label);   // the tick box has no label, and keeps its own words as its name
                grid.Children.Add(l);
                grid.Children.Add(field);
            }
            Row(0, L("Name"), _editName);
            Row(1, L("Tags"), _editTags);
            if (_editWeb != null) Row(2, L("Web page"), _editWeb);
            else if (!m.IsRemote) Row(2, "", _editPin);
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };
            if (MachineActions.CanRemoveFromList(m))
            {
                var remove = Pill(L("Remove from the list..."), () => { _editId = null; _close(); MachineActions.RemoveFromList(m); });
                remove.Padding = new Thickness(10, 1, 10, 1);
                buttons.Children.Add(remove);
            }
            var done = Pill(L("Done"), () =>
            {
                CommitEditor();
                Refresh(true);
                _lines.FirstOrDefault(l => l.Key == m.Id).Line?.Focus();
            });
            done.Padding = new Thickness(10, 1, 10, 1);
            done.Margin = new Thickness(6, 0, 0, 0);
            buttons.Children.Add(done);
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetRow(buttons, grid.RowDefinitions.Count - 1);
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
            _bars.Clear();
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
            if ((_menuOpen || _editId != null || _boxes.IsCarrying) && !force) return;   // an open editor is not redrawn under the typing, nor a box under the pointer
            var svc = _service;
            DrawIncoming(force);
            var view = MachinesPanelModel.Build(svc.Current, svc.Store.Data, new PanelQuery
            {
                Search = _search.Text,
                Tag = _tag,
                AtoZ = _atoZ,
                ShowHidden = svc.Store.Data.ShowHidden,
                ShowStoppedContainers = svc.Store.Data.ShowStoppedContainers,
                ShowOffline = svc.Store.Data.ShowOffline,
                OpenProjects = _openProjects,
                HyperVManagerPresent = System.IO.File.Exists(HyperV.ManagerPath),
                SpiceViewerFound = svc.Current.QemuMachines.Any(m => m.SpicePort > 0) && QemuFinder.FindSpiceViewer(svc.Current.Qemu) != null,
                ProgramsFound = _programsFound,
                Boxes = _set.InOrder(AllBoxes()).Where(k => !_set.IsOff(k)).Select(Enum.Parse<PanelBoxKind>).ToList(),
                IsFolded = kind => _set.IsFolded(kind.ToString()),
            });
            if (!force && view.Signature == _signature) return;
            _signature = view.Signature;
            _view = view;
            _best = MachinesPanelModel.BestMatch(view, _search.Text);
            Draw(view);
        }

        private static List<string> AllBoxes() => MachinesPanelModel.Movable.Select(k => k.ToString()).ToList();

        internal void MenuClosed() => _set.MenuClosed();

        /// <summary>The words on screen, for the developer tools.</summary>
        internal string[] TextLines() => _view == null ? Array.Empty<string>()
            : _view.Boxes.SelectMany(b => new[] { b.Heading }.Concat(b.Lines.Select(l => l.Text ?? l.Machine?.DisplayName)))
                .Concat(Incoming.Bars(_service.Current.Incoming).Select(b => b.Title + ": " + b.Text)).ToArray();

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
            string keyboardOn = _lines.FirstOrDefault(l => l.Line.IsKeyboardFocusWithin).Key;
            bool hadKeyboard = _content.IsKeyboardFocusWithin;   // a button of Edit's is no line
            _boxes.Begin();
            _lines.Clear();
            _content.Children.Clear();
            bool dark = IsDark();

            bool mend = view.Tools.Any(l => l.IsFix);
            _toolsMark.Visibility = mend ? Visibility.Visible : Visibility.Collapsed;
            _toolsMark.Fill = Amber;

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
            if (_editing && !view.Narrowed)
            {
                var (heading, inside) = _boxes.LeftOut(_set.InOrder(AllBoxes()).Where(_set.IsOff).Select(k => (k, MachinesPanelModel.HeadingOf(Enum.Parse<PanelBoxKind>(k)))), inPanel: true);
                var frame = MenuBoxEditor.Frame(heading, inside);
                frame.Margin = new Thickness(8, 0, 8, 8);
                _content.Children.Add(frame);
                _lines.Add(("box:leftout", heading, null));
            }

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
            if (hadKeyboard) (_lines.FirstOrDefault(l => l.Key == keyboardOn).Line ?? _search).Focus();   // a menu that loses the keyboard closes
            _boxes.End();
        }

        /// <summary>Told by the text, which is one plain colour in every theme; the ground is a picture or a gradient in some
        /// (Metal, Wood), and those read as light before 23 Dec 2026.</summary>
        internal static bool IsDark()
        {
            if (System.Windows.Application.Current?.TryFindResource("RodaBarText") is SolidColorBrush b)
            {
                var c = b.Color;
                return (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255 > 0.5;
            }
            return false;
        }

        private static Brush Amber => Brush(IsDark() ? "#F0C36A" : "#B26A00");

        // ---- who is connected to this PC: one bar for each service, at the bottom (23 Dec 2026) ----

        /// <summary>Draws the bars, when what they say has changed. They are under the part that scrolls, so a long list of
        /// containers does not push them out of sight, and the menu hangs from the top, so a new bar moves nothing above it.</summary>
        private void DrawIncoming(bool force)
        {
            var bars = _bars.Update(Incoming.Bars(_service.Current.Incoming));
            var sharing = _service.Current.Incoming.Sharing;
            string signature = $"{sharing != null}/{sharing?.Window}|" + string.Join("|", bars);
            if (!force && signature == _barsSignature) return;
            _barsSignature = signature;
            _incoming.Children.Clear();
            foreach (var bar in bars.Take(IncomingBarList.Most)) _incoming.Children.Add(IncomingRow(bar));
            int more = bars.Count - IncomingBarList.Most;
            if (more > 0) _incoming.Children.Add(IncomingRow(null, more == 1 ? L("and 1 more service") : L("and {0} more services", more)));
            if (bars.Count == 0) _incoming.Children.Add(IncomingRow(null, L("Nobody is connected to this PC")));
            _incoming.Children.Add(ShareRow(sharing));
            _scroll.MaxHeight = Math.Max(200, SystemParameters.WorkArea.Height - 126 - _incoming.Children.Count * 31);
        }

        /// <summary>4450B: the way to let someone in with Quadrum, under those who are connected already.</summary>
        private UIElement ShareRow(QuadrumSharing sharing)
        {
            string words = sharing == null ? L("Let someone see this PC and help you") : L("This PC is shared with Quadrum");
            var button = sharing == null ? SmallButton(L("Share this PC..."), L("Opens Quadrum's sharing window. You are told when someone wants in."), Share)
                : sharing.Window ? SmallButton(L("Show"), L("Brings Quadrum's sharing window to the front"), Share)
                : null;   // the service has no window to show, and the PC cannot be shared twice: Details
            return IncomingRow(null, words, button, "M1.5,2.5 H14.5 V11 H1.5 Z M5.5,14 H10.5 M8,11 V14");

            void Share()
            {
                _close();
                _service.ShareThisPc();
            }
        }

        private UIElement IncomingRow(IncomingBar bar, string words = null, UIElement ownButton = null, string ownIcon = null)
        {
            var grid = new Grid();
            foreach (var width in new[] { new GridLength(24), GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto })
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
            grid.ColumnDefinitions[1].MinWidth = bar == null ? 0 : 130;

            var icon = new Path
            {
                Data = Geometry.Parse(ownIcon ?? IconOf(bar?.Kind)), StrokeThickness = 1.4, Width = 16, Height = 16, Stretch = Stretch.None,
                VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left,
            };
            if (bar != null && bar.IsControl && !bar.Ended) icon.Stroke = Amber;
            else icon.SetResourceReference(Shape.StrokeProperty, "RodaMuted");
            Put(grid, icon, 0);

            if (bar != null) Put(grid, new TextBlock { Text = bar.Title, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) }, 1);
            // the panel is as wide as its boxes; a long text ends in "..." and never makes it wider
            var text = new TextBlock { Text = bar == null ? words : bar.Ended ? L("{0} (ended)", bar.Text) : bar.Text, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center, Width = 0, HorizontalAlignment = HorizontalAlignment.Left };
            if (bar == null || !bar.IsControl || bar.Ended) text.SetResourceReference(TextBlock.ForegroundProperty, "RodaMuted");
            text.ToolTip = text.Text;
            var room = new Border { Child = text, Background = Brushes.Transparent };
            room.SizeChanged += (s, e) => text.Width = e.NewSize.Width;
            Put(grid, room, 2);

            bool canEnd = bar != null && !bar.Ended && (bar.SessionId > 0 || bar.Visitor != null);
            var button = canEnd && bar.Visitor != null ? SmallButton(L("Disconnect"), L("Ends their connection to this PC"), () => _service.DisconnectIncoming(bar.Visitor))
                : canEnd ? SmallButton(L("Disconnect"), L("Ends the connection; the programs in the session keep running"), () => _service.DisconnectIncoming(bar.SessionId))
                : SmallButton(L("Details"), L("Who is connected, what is open to others, and the last 30 days"), IncomingConnectionsWindow.ShowFor);
            AutomationProperties.SetName(button, bar == null ? L("Details") : bar.Title + ": " + (canEnd ? L("Disconnect") : L("Details")));
            Put(grid, ownButton ?? button, 3);

            var row = new DecoBorder { Child = grid, BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(6, 3, 4, 3), MinHeight = 30 };
            row.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            if (bar != null) AutomationProperties.SetName(row, bar.Title + ": " + text.Text);
            return row;
        }

        private static string IconOf(IncomingKind? kind) => kind switch
        {
            IncomingKind.RemoteDesktop or IncomingKind.Quadrum or IncomingKind.Vnc or IncomingKind.TailRemote => "M1.5,2.5 H14.5 V11 H1.5 Z M5.5,14 H10.5 M8,11 V14",
            IncomingKind.Ssh or IncomingKind.RemotePowerShell => "M1.5,2.5 H14.5 V13.5 H1.5 Z M4,6 L6.5,8 L4,10 M8,10.5 H11.5",
            IncomingKind.SharedFolders => "M1.5,3.5 H6 L7.5,5.5 H14.5 V13 H1.5 Z",
            IncomingKind.Ftp => "M5,13.5 V2.5 M2,5.5 L5,2.5 L8,5.5 M11,2.5 V13.5 M8,10.5 L11,13.5 L14,10.5",
            IncomingKind.Containers => "M8,1.5 L14,4.5 V11.5 L8,14.5 L2,11.5 V4.5 Z M2,4.5 L8,7.5 L14,4.5 M8,7.5 V14.5",
            IncomingKind.Programs => "M1.5,2.5 H14.5 V13.5 H1.5 Z M1.5,5.5 H14.5",
            _ => "M7,2.5 H13.5 V13.5 H7 M1.5,8 H9.5 M6.5,5 L9.5,8 L6.5,11",
        };

        private UIElement Box(PanelBox box, bool dark)
        {
            Separator heading;
            BoxColour colour = BoxColourSet.Of(_service.Store.Data, box.Kind);   // 2980A: the one chosen in Settings, else the theme's own ground
            bool movable = _editing && !_view.Narrowed && MachinesPanelModel.Movable.Contains(box.Kind);
            string key = box.Kind.ToString();
            if (_view.Narrowed)   // what a search or a tag finds always shows
            {
                heading = new Separator();
                heading.SetResourceReference(StyleProperty, MenuItem.SeparatorStyleKey);
                MenuBoxes.SetInBox(heading, true);
                MenuBoxes.SetTitle(heading, box.Heading);
            }
            else
            {
                heading = _boxes.HeadingInPanel(key, box.Heading, movable);
                _lines.Add(("box:" + key, heading, null));
            }
            if (box.Count > 0 && !movable) MenuBoxes.SetCount(heading, box.Count.ToString());
            if (colour != null) MenuBoxes.SetHeadingBrush(heading, Brush((dark ? colour.Dark : colour.Light).text));
            var parts = new List<UIElement> { heading, movable ? _boxes.Starts(key) : null };
            if (!box.Folded) parts.AddRange(box.Lines.Select(line => Line(line, dark)));

            var frame = MenuBoxEditor.Frame(parts.ToArray());
            if (colour != null)
            {
                frame.Background = Brush((dark ? colour.Dark : colour.Light).back);
                frame.BorderBrush = Brush((dark ? colour.Dark : colour.Light).line);
            }
            return _view.Narrowed ? frame : _boxes.Part(frame, key);
        }

        private static SolidColorBrush Brush(string hex) => new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));

        private UIElement Line(PanelLine l, bool dark)
        {
            if (l.Machine != null) return MachineLine(l);
            if (l.Peer != null) return PeerLine(l);
            if (l.IsCaption) return Caption(l.Text);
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
            Click(row, l.Project.Key, () =>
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
            var note = new TextBlock { Text = text, FontSize = RodaFonts.SmallSize, FontFamily = RodaFonts.Small, Margin = new Thickness(10, 0, 2, 0), VerticalAlignment = VerticalAlignment.Center };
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

        private static UIElement Caption(string text)
        {
            var caption = new TextBlock { Text = text, FontSize = RodaFonts.SmallSize, FontFamily = RodaFonts.Small, Margin = new Thickness(4, 5, 4, 1) };
            caption.SetResourceReference(TextBlock.ForegroundProperty, "RodaMuted");
            return caption;
        }

        /// <summary>The name, and under it the quiet line of what runs or is connected.</summary>
        private static UIElement NameAndLive(string name, string live)
        {
            var word = new TextBlock { Text = name, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
            if (string.IsNullOrEmpty(live)) return word;
            var under = new TextBlock { Text = live, FontSize = RodaFonts.SmallSize, FontFamily = RodaFonts.Small, TextTrimming = TextTrimming.CharacterEllipsis };
            under.SetResourceReference(TextBlock.ForegroundProperty, "RodaMuted");
            var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            stack.Children.Add(word);
            stack.Children.Add(under);
            return stack;
        }

        /// <summary>Another computer's light: green while this PC is connected to it, an empty ring when it can be reached, grey
        /// when it is offline.</summary>
        private static Ellipse OtherDot(PanelLine l)
        {
            if (!l.IsRing) return Dot(DotBrush(l.On == true ? MachineState.Running : MachineState.Off), l.HasDot);
            var ring = Dot(Brushes.Transparent, true);
            ring.StrokeThickness = 1.5;
            ring.SetResourceReference(Shape.StrokeProperty, "RodaMuted");
            return ring;
        }

        /// <summary>A line of a box; one that can be pressed is lit under the pointer, and the one Enter takes is lit at rest.</summary>
        private static DecoBorder Row(UIElement child, bool pressable, bool best = false)
        {
            var row = new DecoBorder { Child = child, CornerRadius = new CornerRadius(4), Padding = new Thickness(4, 2, 4, 2), MinHeight = 24, Background = Brushes.Transparent };
            void Light() => row.SetResourceReference(Border.BackgroundProperty, "MenuItemHoverGradient");
            if (best) Light();
            else if (pressable)
            {
                row.MouseEnter += (s, e) => Light();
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

            Put(grid, m.IsRemote ? OtherDot(l) : Dot(DotBrush(m.State), l.HasDot), 0);
            Put(grid, NameAndLive(l.Text ?? m.DisplayName, l.Live), 1);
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

            string state = m.IsRemote ? "" : StateWord(m.State);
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
                AutomationProperties.SetName(more, AccessibleNames.Escape(m.DisplayName) + ": " + L("More"));
                Press(more, () => ShowMachineMenu(m, more));
                Put(grid, more, 5);
            }

            var row = Row(grid, true, l == _best);
            row.ToolTip = Tip(m) + (l.IsRing ? Environment.NewLine + L("Tailscale says it is online") : "");
            if (l.IsPart) row.Margin = new Thickness(18, 0, 0, 0);
            AutomationProperties.SetName(row, string.Join(", ", new[] { m.DisplayName, l.Live, l.Note }.Where(s => !string.IsNullOrEmpty(s))));
            if (_editing)
            {
                // 2970B: in Edit mode a click opens the line's editor instead of connecting
                Click(row, m.Id, () => OpenEditor(m));
                if (_editId != m.Id) return row;
                var open = new StackPanel();
                open.Children.Add(row);
                open.Children.Add(Editor(m));
                return open;
            }
            if (container)
            {
                row.Cursor = Cursors.Hand;
                Click(row, m.Id, () => OpenContainer(m, row));
                OnMenu(row, () => ShowMachineMenu(m, row));
                return row;
            }
            // a plain click on the line connects (1931A); the chips and the buttons above are their own
            Click(row, m.Id, () => { _close(); _service.Connect(m, _screen); });
            OnMenu(row, () => ShowMachineMenu(m, row));
            return row;
        }

        private Button SmallButton(Machine m, LineButton button)
        {
            switch (button)
            {
                case LineButton.Show:
                    return SmallButton(L("Show"), m.IsRemote ? L("Bring the open window to the front") : L("Open the screen or the terminal of this machine"), () => _service.Connect(m, _screen));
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
                Content = new TextBlock { Text = text, FontSize = RodaFonts.SmallSize, FontFamily = RodaFonts.Small },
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

        private void ShowMachineMenu(Machine m, UIElement anchor) => ShowMenu(MachineActions.MenuFor(m, _close, _screen), anchor);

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
            for (int i = 0; i < 4; i++) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = i == 1 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
            Put(grid, OtherDot(l), 0);
            Put(grid, NameAndLive(peer.HostName, l.Live), 1);
            var chips = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var mark in l.Marks) chips.Children.Add(Chip(mark));
            Put(grid, chips, 2);
            if (l.Buttons.Contains(LineButton.Show))
            {
                var open = peer.OpenConnection;
                Put(grid, SmallButton(L("Show"), L("Bring the open window to the front"), () => Remote.ShowConnection(open)), 3);
            }
            var row = Row(grid, true, l == _best);
            row.Cursor = Cursors.Hand;
            row.ToolTip = string.Join(", ", new[] { peer.Address, peer.Os }.Where(s => !string.IsNullOrEmpty(s)));
            AutomationProperties.SetName(row, l.Live == null ? peer.HostName : peer.HostName + ", " + l.Live);
            Click(row, KeyOf(l), () => ShowPeerMenu(peer, row));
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
                Click(row, l.Text, () => { _close(); RunTool(tool, l.ProgramId); });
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
                case PanelTool.Program:
                    var program = ClientPrograms.ById(programId);
                    MachinesMenu.Run(() => ClientPrograms.StartProgram(program), program.Name);
                    break;
                case PanelTool.StartContainerProgram: MachinesMenu.Service.StartContainerProgram(programId); break;   // 1956A
                case PanelTool.ToggleStoppedContainers: MachinesMenu.Service.Store.Update(d => d.ShowStoppedContainers = !d.ShowStoppedContainers); break;   // 1955C
                case PanelTool.ToggleOffline: MachinesMenu.Service.Store.Update(d => d.ShowOffline = !d.ShowOffline); break;
            }
        }

        private FrameworkElement Chip(string text, Action click = null, bool tag = false)
        {
            var label = new TextBlock { Text = text, FontSize = RodaFonts.SmallSize, FontFamily = RodaFonts.Small, VerticalAlignment = VerticalAlignment.Center };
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
