// Roda addition (21 Dec 2026, cards 3960A-3968A; the look, the groups and the graphs 23 Dec 2026, 4213-4216). Licensed under the
// Apache License 2.0, like the rest of this tree. Desktop build only.
// The task manager window: the groups with their totals, every task as a tree (tasks and the tasks they started) or a flat
// list, sorted by a column, searched by name or number; at the foot the chosen task or group with its last five minutes, End
// task (gentle) and End now (force); the administrator retry; Run new task and the administrator prompt. The readings and the
// actions are Roda.InfoStamp's TaskSampler, TaskTree, TaskHistory and TaskActions.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Shell;
using System.Windows.Threading;
using Roda.Common;
using Roda.Common.Localization;
using Roda.InfoStamp;

namespace Roda.MenuBar
{
    internal sealed class TaskWindow : Window
    {
        private const int Readings = 150;   // five minutes, one every two seconds
        private const double BarWidth = 50;
        private const double TileWidth = 136;   // the least a group's tile takes; past that the tiles scroll

        // the person's groups by number; none is close to Roda's accent or Windows' grey in any theme
        private static readonly Brush[] OwnColours = new[] { "#4E8A5B", "#8E5C94", "#A8693A", "#2F8C94", "#B0524A", "#8C8A3A" }
            .Select(c => { var b = (Brush)new BrushConverter().ConvertFromString(c); b.Freeze(); return b; }).ToArray();

        private static TaskWindow _open;

        private sealed class Line
        {
            public string Key { get; set; }
            public string Name { get; set; }
            /// <summary>After the name: how many tasks a folded row holds, or that the task does not answer.</summary>
            public string Note { get; set; }
            public string File { get; set; }
            public ImageSource Icon { get; set; }
            public string Group { get; set; }
            public Brush OwnColour { get; set; }
            public Thickness Indent { get; set; }
            public bool Fold { get; set; }
            public bool Expanded { get; set; }
            public string Path { get; set; }
            public string User { get; set; }
            public string Publisher { get; set; }
            public string Pid { get; set; }
            public string Cpu { get; set; }
            public double CpuBar { get; set; }
            public string Memory { get; set; }
            public double MemoryBar { get; set; }
            public string Disk { get; set; }
            public double DiskBar { get; set; }
            public string Running { get; set; }
            public string Started { get; set; }
            public RunningTask Task;
            public override string ToString() => $"{Name} {Note}".Trim();   // what a screen reader calls its row
        }

        /// <summary>A group as the window shows it; Key null is every task.</summary>
        private sealed class Group
        {
            public string Key { get; init; }
            public string Name { get; init; }
            public Brush OwnColour { get; init; }
            public Tile Tile;
        }

        /// <summary>One group's tile: how many tasks it has and what they use together. A press shows only that group.</summary>
        private sealed class Tile : Button
        {
            private readonly TextBlock _count = Muted(), _cpu = new TextBlock(), _memory = new TextBlock(), _disk = new TextBlock();

            public Tile(string name)
            {
                SetResourceReference(StyleProperty, "TaskGroupTile");
                AutoTranslate.SetKeep(this, true);   // Roda's own words come through T; a group can have the person's own name
                AutomationProperties.SetName(this, name);
                var rows = new StackPanel();
                void Row(TextBlock left, TextBlock right)
                {
                    DockPanel.SetDock(right, Dock.Right);
                    rows.Children.Add(new DockPanel { Children = { right, left } });
                }
                Row(new TextBlock { Text = name, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 0, 6, 0) }, _count);
                Row(Muted(T("CPU")), _cpu);
                Row(Muted(T("Memory")), _memory);
                Row(Muted(T("Disk")), _disk);
                Content = rows;
            }

            public void Show(IReadOnlyCollection<RunningTask> tasks)
            {
                _count.Text = tasks.Count.ToString();
                _cpu.Text = Percent(tasks.Sum(t => t.CpuShare));
                _memory.Text = Bytes(tasks.Sum(t => (double)t.PrivateBytes));
                _disk.Text = Rate(tasks.Sum(t => t.DiskBytesPerSecond));
            }
        }

        /// <summary>One of the foot's graphs: the use now, and the highest in the time shown, which is the graph's top.</summary>
        private sealed class Graph : DecoBorder
        {
            private readonly TextBlock _now = new TextBlock(), _highest = Muted();
            private readonly Sparkline _line = new Sparkline(Readings) { Height = 32, Margin = new Thickness(0, 3, 0, 0) };
            private readonly double _least;
            private readonly Func<double, string> _write;

            /// <param name="least">The lowest top the graph takes, so that next to nothing does not look like a peak.</param>
            public Graph(string title, double least, Func<double, string> write)
            {
                _least = least;
                _write = write;
                CornerRadius = new CornerRadius(4);
                BorderThickness = new Thickness(1);
                Padding = new Thickness(8, 3, 8, 5);
                Margin = new Thickness(3, 0, 3, 0);
                ToolTip = T("The last five minutes, from when this window opened");
                SetResourceReference(BackgroundProperty, "RodaBarRise");
                SetResourceReference(BorderBrushProperty, "RodaBarLine");
                _line.SetResourceReference(TextElement.ForegroundProperty, "RodaBarText");
                TextBlock name = Muted(title);
                name.Margin = new Thickness(0, 0, 8, 0);
                DockPanel.SetDock(_highest, Dock.Right);
                Child = new StackPanel { Children = { new DockPanel { Children = { _highest, name, _now } }, _line } };
            }

            public void Show(IReadOnlyList<double> values)
            {
                bool any = values != null && values.Count > 0;
                double highest = any ? values.Max() : 0, top = Math.Max(_least, highest);
                _now.Text = any ? _write(values[values.Count - 1]) : "";
                _highest.Text = any ? string.Format(T("highest {0}"), _write(highest)) : "";
                _line.Values = any ? values.Select(v => v / top).ToArray() : new double[0];
            }
        }

        private readonly TaskSampler _sampler = new TaskSampler();
        private readonly TaskHistory _history = new TaskHistory(Readings);
        private readonly DispatcherTimer _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        private readonly HashSet<string> _expanded = new HashSet<string>();
        private readonly ListView _list = new ListView { BorderThickness = new Thickness(0, 1, 0, 1), Padding = new Thickness(0), SelectionMode = SelectionMode.Single };
        private readonly TextBox _search = new TextBox { Width = 190, VerticalContentAlignment = VerticalAlignment.Center };
        private readonly Button _treeView = Segment("Tree"), _flatView = Segment("Flat list");
        private readonly TextBlock _problem = Muted();
        private readonly TextBlock _chosen = new TextBlock { FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
        private readonly TextBlock _chosenNote = Muted();
        private readonly StackPanel _endButtons = new StackPanel { Orientation = Orientation.Horizontal };
        private readonly Graph _cpu = new Graph(T("CPU"), 0.05, Percent), _memory = new Graph(T("Memory"), 1 << 20, Bytes), _disk = new Graph(T("Disk"), 1 << 20, Rate);
        private readonly DockPanel _tiles = new DockPanel { Margin = new Thickness(7, 0, 7, 8) };
        private readonly ScrollViewer _tileScroll = new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false };
        private readonly List<Group> _groups = new List<Group>();
        private List<OwnTaskGroup> _own = OwnTaskGroups.Read(Settings.Instance.TaskGroups);
        private readonly Dictionary<TaskColumn, GridViewColumn> _columns = new Dictionary<TaskColumn, GridViewColumn>();
        private readonly Dictionary<TaskColumn, string> _headers = new Dictionary<TaskColumn, string>();
        private readonly HashSet<TaskColumn> _shown = new HashSet<TaskColumn> { TaskColumn.Name, TaskColumn.Pid, TaskColumn.Cpu, TaskColumn.Memory, TaskColumn.Disk, TaskColumn.RunningFor };
        private List<RunningTask> _tasks = new List<RunningTask>();
        private string _group;   // null shows every task
        private TaskColumn _sort = TaskColumn.Cpu;
        private bool _descending = true;
        private bool _tree = true;
        private bool _reading, _hasRates, _drawing;

        private static string T(string english) => DisplayString.Translate(english);

        /// <summary>Opens the window, or brings it forward.</summary>
        public static void ShowFor()
        {
            if (_open == null)
            {
                _open = new TaskWindow();
                _open.Closed += (s, e) => _open = null;
                _open.Show();
            }
            _open.Activate();
        }

        private TaskWindow()
        {
            Title = T("Tasks");
            SetResourceReference(StyleProperty, "RodaDialogWindow");
            Width = 880;
            Height = 700;
            MinWidth = 640;
            MinHeight = 440;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ShowInTaskbar = true;
            UseLayoutRounding = true;
            // Roda draws the title bar; Windows still moves, snaps, maximises and resizes the window
            WindowChrome.SetWindowChrome(this, new WindowChrome
            {
                CaptionHeight = 34, ResizeBorderThickness = new Thickness(6), GlassFrameThickness = new Thickness(0, 0, 0, 1),
                CornerRadius = new CornerRadius(0), UseAeroCaptionButtons = false,
            });
            Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/Roda.MenuBar;component/TaskWindowStyles.xaml") });

            var root = new DockPanel();
            void Put(UIElement part, Dock side)
            {
                DockPanel.SetDock(part, side);
                root.Children.Add(part);
            }
            Put(TitleBar(), Dock.Top);
            Put(Tools(), Dock.Top);
            Put(_tiles, Dock.Top);
            _tiles.SizeChanged += (s, e) => SizeTiles();
            BuildTiles();
            Put(Foot(), Dock.Bottom);
            BuildList();
            root.Children.Add(_list);

            var frame = new Border { Child = root, BorderThickness = new Thickness(1) };
            frame.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            Content = frame;
            StateChanged += (s, e) => frame.Margin = WindowState == WindowState.Maximized ? Overhang() : new Thickness(0);
            this.KeepInWorkArea();
            _tileScroll.PreviewMouseWheel += (s, e) =>
            {
                _tileScroll.ScrollToHorizontalOffset(_tileScroll.HorizontalOffset - e.Delta);
                e.Handled = true;
            };

            View(true);
            _timer.Tick += (s, e) => Refresh();
            Loaded += (s, e) => { Refresh(); _timer.Start(); };
            Closed += (s, e) => _timer.Stop();
        }

        /// <summary>Windows lays a maximised window a little past the work area on every side; the content stays inside it.</summary>
        private Thickness Overhang()
        {
            Point corner = PresentationSource.FromVisual(this).CompositionTarget.TransformFromDevice.Transform(PointToScreen(new Point()));
            Rect area = this.WorkArea();
            double x = Math.Max(0, area.Left - corner.X), y = Math.Max(0, area.Top - corner.Y);
            return new Thickness(x, y, x, y);
        }

        // ---- the parts around the list ----

        private UIElement TitleBar()
        {
            var buttons = new StackPanel { Orientation = Orientation.Horizontal };
            DockPanel.SetDock(buttons, Dock.Right);
            void Add(string name, UIElement picture, Action act)
            {
                var b = new Button { Content = picture, Width = 34, Height = 24, Margin = new Thickness(4, 0, 0, 0), ToolTip = T(name) };
                b.SetResourceReference(StyleProperty, "RodaIconButton");
                AutomationProperties.SetName(b, T(name));
                WindowChrome.SetIsHitTestVisibleInChrome(b, true);
                b.Click += (s, e) => act();
                buttons.Children.Add(b);
            }
            UIElement Mark(string shape)
            {
                var mark = new Path { Data = Geometry.Parse(shape), StrokeThickness = 1.1, Width = 11, Height = 11 };
                mark.SetResourceReference(Shape.StrokeProperty, "RodaIconInk");
                return mark;
            }
            Add("Minimise", Mark("M0,9 H10 M0,10 H0"), () => WindowState = WindowState.Minimized);
            Add("Maximise", Mark("M0,0 H10 V10 H0 Z"), () => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized);
            Add("Close", ButtonLook.Cross(10, 1.1), Close);

            var title = new TextBlock { Text = Title, FontWeight = FontWeights.Bold, FontSize = RodaFonts.LargeSize, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            _problem.VerticalAlignment = VerticalAlignment.Center;
            var bar = new Border { Height = 36, Padding = new Thickness(12, 0, 8, 0), BorderThickness = new Thickness(0, 0, 0, 1), Child = new DockPanel { Children = { buttons, title, _problem } } };
            bar.SetResourceReference(Border.BackgroundProperty, "RodaBarBack");
            bar.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            return bar;
        }

        private UIElement Tools()
        {
            TextBlock hint = Muted(T("Name or number"));
            hint.IsHitTestVisible = false;
            hint.VerticalAlignment = VerticalAlignment.Center;
            hint.Margin = new Thickness(9, 0, 0, 0);
            AutomationProperties.SetName(_search, T("Search by name or number"));
            _search.TextChanged += (s, e) =>
            {
                hint.Visibility = _search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
                Redraw();
            };
            _treeView.Click += (s, e) => View(true);
            _flatView.Click += (s, e) => View(false);
            var actions = new StackPanel { Orientation = Orientation.Horizontal };
            actions.Children.Add(Tool("Run new task", "Start a program, with or without administrator rights", RunNewTask));
            actions.Children.Add(Tool("Admin prompt", "Opens PowerShell with administrator rights", () => TaskActions.OpenAdministratorPrompt()));
            DockPanel.SetDock(actions, Dock.Right);
            var find = new StackPanel { Orientation = Orientation.Horizontal, Children = { new Grid { Children = { _search, hint }, Margin = new Thickness(0, 0, 10, 0) }, _treeView, _flatView } };
            return new DockPanel { Margin = new Thickness(10, 8, 10, 8), Children = { actions, find } };
        }

        // ---- the groups (4215) and those the person makes (4216) ----

        /// <summary>Every group's tile. Everything stays at the left; the others and "+" scroll sideways when there are too many.</summary>
        private void BuildTiles()
        {
            _groups.Clear();
            _tiles.Children.Clear();
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            Tile Add(string key, string name, Brush colour = null)
            {
                var group = new Group { Key = key, Name = name, OwnColour = colour };
                group.Tile = new Tile(name) { DataContext = group };
                group.Tile.Click += (s, e) =>
                {
                    _group = key;
                    _list.SelectedItem = null;
                    Redraw();
                };
                _groups.Add(group);
                return group.Tile;
            }
            Tile all = Add(null, T("Everything"));
            all.VerticalAlignment = VerticalAlignment.Top;   // not down beside the scroll bar
            DockPanel.SetDock(all, Dock.Left);
            _tiles.Children.Add(all);
            row.Children.Add(Add(TaskGroup.Yours, T("Your programs")));
            row.Children.Add(Add(TaskGroup.Roda, "Roda"));
            row.Children.Add(Add(TaskGroup.Windows, "Windows"));
            foreach (OwnTaskGroup own in _own)
            {
                Tile tile = Add(own.Key, own.Name, OwnColours[own.Id % OwnColours.Length]);
                var rename = new MenuItem { Header = T("Rename...") };
                rename.Click += (s, e) => AskName(T("What should the group be called?"), T("Rename"), own.Name, name => SaveGroups(OwnTaskGroups.Renamed(_own, own.Id, name)));
                var remove = new MenuItem { Header = T("Remove") };
                remove.Click += (s, e) => Ask(string.Format(T("Remove the group \"{0}\"? Its programs keep running and go back to the groups they came from."), own.Name), T("Tasks"), T("Remove"), () => Remove(own));
                tile.ContextMenu = new ContextMenu { Items = { rename, remove } };
                row.Children.Add(tile);
            }
            var plus = new Button { Content = "+", FontSize = RodaFonts.MediumTitleSize, Width = 34, Margin = new Thickness(3, 0, 3, 0) };
            plus.ToolTip = T("New group");
            plus.SetResourceReference(StyleProperty, "RodaButton");
            AutomationProperties.SetName(plus, T("New group"));
            plus.Click += (s, e) => NewGroup(null);
            row.Children.Add(plus);
            _tileScroll.Content = row;
            _tiles.Children.Add(_tileScroll);
            SizeTiles();
        }

        /// <summary>The tiles share the width, down to their least.</summary>
        private void SizeTiles()
        {
            double each = Math.Max(TileWidth, Math.Floor((_tiles.ActualWidth - 40) / _groups.Count));
            foreach (Group g in _groups) g.Tile.Width = each - 6;
        }

        private void SaveGroups(List<OwnTaskGroup> groups)
        {
            _own = groups;
            Settings.Instance.TaskGroups = OwnTaskGroups.ToSave(groups);
            TaskPrograms.Fill(_tasks, _own);
            BuildTiles();
            Redraw();
        }

        private void Remove(OwnTaskGroup group)
        {
            if (_group == group.Key) _group = null;
            _history.ForgetGroup(group.Key);
            SaveGroups(_own.Where(g => g.Id != group.Id).ToList());
        }

        /// <summary>Asks for a name and makes the group, with the program in it when one is given.</summary>
        private void NewGroup(string program) => AskName(T("What should the group be called?"), T("New group"), "", name =>
        {
            var groups = _own.ToList();
            OwnTaskGroup added = OwnTaskGroups.Add(groups, name);
            SaveGroups(program == null ? groups : OwnTaskGroups.Put(groups, program, added.Id));
            _tileScroll.UpdateLayout();
            _tileScroll.ScrollToRightEnd();
        });

        private static void AskName(string question, string title, string now, Action<string> named)
        {
            var input = new Roda.Common.MessageControls.Input();
            input.Initialize(now);
            RodaMessage.ShowControl(question, title, RodaMessageImage.Information, input, null, null, answer =>
            {
                if (answer == true && !string.IsNullOrWhiteSpace(input.Text)) named(input.Text);
            });
        }

        /// <summary>The groups the chosen program can be in: the one its file belongs to and the person's own.</summary>
        private void FillPutMenu(MenuItem put)
        {
            put.Items.Clear();
            put.IsEnabled = Selected != null;
            if (Selected == null) return;
            RunningTask task = Selected.Task;
            void Add(string name, bool here, Action act, bool can = true)
            {
                var item = new MenuItem { Header = new TextBlock { Text = name }, IsChecked = here, IsEnabled = can };
                AutoTranslate.SetKeep(item, true);
                item.Click += (s, e) => act();
                put.Items.Add(item);
            }
            string usual = TaskPrograms.UsualGroup(task);
            Add(_groups.First(g => g.Key == usual).Name, task.Group == usual, () => SaveGroups(OwnTaskGroups.Put(_own, task.Title, null)),
                can: task.Group == usual || _own.Any(g => g.Programs.Contains(task.Title, StringComparer.OrdinalIgnoreCase)));   // one that came along with another program cannot leave it alone
            foreach (OwnTaskGroup own in _own)
                Add(own.Name, task.Group == own.Key, () => SaveGroups(OwnTaskGroups.Put(_own, task.Title, own.Id)));
            put.Items.Add(new Separator());
            Add(T("New group..."), false, () => NewGroup(task.Title));
        }

        /// <summary>The chosen task or group, what can be done with a task, and what it used the last five minutes.</summary>
        private UIElement Foot()
        {
            _endButtons.Children.Add(Tool("End task", "Asks the program to close, as its close button does", EndTask));
            _endButtons.Children.Add(Tool("End now", "Stops the program at once; unsaved work is lost", () => EndNow(false)));
            DockPanel.SetDock(_endButtons, Dock.Right);
            DockPanel.SetDock(_chosenNote, Dock.Right);
            _chosenNote.Margin = new Thickness(10, 0, 0, 0);
            AutoTranslate.SetKeep(_chosen, true);
            var name = new DockPanel { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Children = { _chosenNote, _chosen } };
            var graphs = new UniformGrid { Rows = 1, Margin = new Thickness(-3, 8, -3, 0), Children = { _cpu, _memory, _disk } };
            return new StackPanel { Margin = new Thickness(10, 8, 10, 10), Children = { new DockPanel { Children = { _endButtons, name } }, graphs } };
        }

        private static TextBlock Muted(string text = "")
        {
            var t = new TextBlock { Text = text };
            t.SetResourceReference(TextBlock.ForegroundProperty, "RodaMuted");
            return t;
        }

        private static Button Segment(string text)
        {
            var b = new Button { Content = T(text), MinHeight = 26 };
            b.SetResourceReference(StyleProperty, "RodaSegment");
            return b;
        }

        private static Button Tool(string text, string tip, Action act)
        {
            var b = new Button { Content = T(text), ToolTip = T(tip), Margin = new Thickness(6, 0, 0, 0), Padding = new Thickness(12, 3, 12, 3) };
            b.SetResourceReference(StyleProperty, "RodaButton");
            b.Click += (s, e) => act();
            return b;
        }

        private void View(bool tree)
        {
            _tree = tree;
            _treeView.Tag = tree ? "sel" : null;
            _flatView.Tag = tree ? null : "sel";
            Redraw();
        }

        // ---- the list; its columns: Name, PID, CPU, Memory, Disk, Running for; PID and the rest are ticks on the header's right-click (3962D) ----

        private void BuildList()
        {
            _list.SetResourceReference(BackgroundProperty, "SettingsTextBoxBackground");
            _list.SetResourceReference(BorderBrushProperty, "RodaBarLine");
            _list.Resources[SystemColors.ControlBrushKey] = Brushes.Transparent;   // the corner between two scroll bars
            _list.ItemContainerStyle = (Style)Resources["TaskLine"];
            BuildColumns();
            _list.ContextMenu = BuildRowMenu();
            _list.SizeChanged += (s, e) => FillWidth();
            _list.SelectionChanged += (s, e) => { if (!_drawing) ShowChosen(); };
            _list.PreviewMouseLeftButtonDown += (s, e) =>
            {
                // a second click on the chosen row lets go of it, and the foot shows the group again
                var row = FindUp<ListViewItem>(e.OriginalSource as DependencyObject);
                if (e.ClickCount != 1 || row == null || !row.IsSelected || FindUp<Button>(e.OriginalSource as DependencyObject) != null) return;
                _list.SelectedItem = null;
                e.Handled = true;
            };
            _list.MouseDoubleClick += (s, e) => { if (FindUp<Button>(e.OriginalSource as DependencyObject) == null) Toggle(Selected); };
            _list.KeyDown += (s, e) =>
            {
                if (e.Key == Key.Delete) EndNow(false);
                else if (e.Key == Key.Right || e.Key == Key.Left)
                {
                    if (Selected is Line line && line.Expanded != (e.Key == Key.Right)) Toggle(line);
                    e.Handled = true;
                }
            };
        }

        private void BuildColumns()
        {
            var view = new GridView { AllowsColumnReorder = false, ColumnHeaderContainerStyle = (Style)Resources["TaskHeader"] };
            void Add(TaskColumn c, string header, DataTemplate cell, double width)
            {
                _headers[c] = T(header);
                _columns[c] = new GridViewColumn { Width = width, CellTemplate = cell, HeaderContainerStyle = (Style)Resources[IsText(c) ? "TaskHeader" : "TaskHeaderRight"] };
            }
            Add(TaskColumn.Name, "Name", (DataTemplate)Resources["TaskName"], 300);
            Add(TaskColumn.Pid, "PID", Figure(nameof(Line.Pid)), 70);
            Add(TaskColumn.Cpu, "CPU", Figure(nameof(Line.Cpu), nameof(Line.CpuBar)), 80);
            Add(TaskColumn.Memory, "Memory", Figure(nameof(Line.Memory), nameof(Line.MemoryBar)), 90);
            Add(TaskColumn.Disk, "Disk", Figure(nameof(Line.Disk), nameof(Line.DiskBar)), 90);
            Add(TaskColumn.RunningFor, "Running for", Figure(nameof(Line.Running)), 110);
            Add(TaskColumn.Started, "Started", Figure(nameof(Line.Started)), 120);
            Add(TaskColumn.Path, "Path", Text(nameof(Line.Path)), 300);
            Add(TaskColumn.User, "User", Text(nameof(Line.User)), 120);
            Add(TaskColumn.Publisher, "Publisher", Text(nameof(Line.Publisher)), 170);
            _list.View = view;
            ApplyColumns();
            ShowSort();

            _list.AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler((s, e) =>
            {
                if (e.OriginalSource is Button { DataContext: Line folded }) Toggle(folded);
                if (!(e.OriginalSource is GridViewColumnHeader h) || h.Column == null) return;
                TaskColumn c = _columns.First(x => x.Value == h.Column).Key;
                _descending = c == _sort ? !_descending : !IsText(c) && c != TaskColumn.Started;
                _sort = c;
                ShowSort();
                Redraw();
            }));
            _list.AddHandler(PreviewMouseRightButtonUpEvent, new MouseButtonEventHandler((s, e) =>
            {
                if (FindUp<GridViewColumnHeader>(e.OriginalSource as DependencyObject) == null) return;
                var menu = new ContextMenu();
                foreach (TaskColumn c in new[] { TaskColumn.Pid, TaskColumn.Started, TaskColumn.Path, TaskColumn.User, TaskColumn.Publisher })
                {
                    TaskColumn column = c;
                    var item = new MenuItem { Header = _headers[column], IsCheckable = true, IsChecked = _shown.Contains(column) };
                    item.OnTick(() => ShowColumn(column, item.IsChecked));
                    menu.Items.Add(item);
                }
                menu.IsOpen = true;
                e.Handled = true;
            }));
        }

        private static bool IsText(TaskColumn c) => c is TaskColumn.Name or TaskColumn.Path or TaskColumn.User or TaskColumn.Publisher;

        private void ShowColumn(TaskColumn column, bool show)
        {
            if (show) _shown.Add(column);
            else _shown.Remove(column);
            if (!show && column == _sort)   // a hidden user or publisher is not read, so nothing could be sorted by it
            {
                (_sort, _descending) = (TaskColumn.Cpu, true);
                ShowSort();
            }
            ApplyColumns();
            Refresh();
        }

        /// <summary>A text from the left of its column; what does not fit is in the tooltip.</summary>
        private static DataTemplate Text(string path)
        {
            var text = new FrameworkElementFactory(typeof(TextBlock));
            text.SetBinding(TextBlock.TextProperty, new Binding(path));
            text.SetBinding(ToolTipProperty, new Binding(path));
            text.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
            text.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
            text.SetResourceReference(TextBlock.ForegroundProperty, "RodaMuted");
            return new DataTemplate { VisualTree = text };
        }

        /// <summary>A figure to the right of its column, with a thin bar under it when the row's figure stands out.</summary>
        private static DataTemplate Figure(string path, string bar = null)
        {
            var text = new FrameworkElementFactory(typeof(TextBlock));
            text.SetBinding(TextBlock.TextProperty, new Binding(path));
            text.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Right);
            text.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
            text.SetResourceReference(TextBlock.ForegroundProperty, bar == null ? "RodaMuted" : "RodaBarText");
            var cell = new FrameworkElementFactory(typeof(Grid));
            cell.AppendChild(text);
            if (bar != null)
            {
                var line = new FrameworkElementFactory(typeof(Rectangle));
                line.SetBinding(WidthProperty, new Binding(bar));
                line.SetValue(HeightProperty, 2.0);
                line.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Right);
                line.SetValue(VerticalAlignmentProperty, VerticalAlignment.Bottom);
                line.SetValue(MarginProperty, new Thickness(0, 0, 0, 3));
                line.SetValue(OpacityProperty, 0.45);
                line.SetResourceReference(Shape.FillProperty, "RodaBarText");
                cell.AppendChild(line);
            }
            return new DataTemplate { VisualTree = cell };
        }

        private void ApplyColumns()
        {
            var view = (GridView)_list.View;
            view.Columns.Clear();
            foreach (TaskColumn c in new[] { TaskColumn.Name, TaskColumn.Pid, TaskColumn.Cpu, TaskColumn.Memory, TaskColumn.Disk, TaskColumn.RunningFor, TaskColumn.Started, TaskColumn.Path, TaskColumn.User, TaskColumn.Publisher })
                if (_shown.Contains(c)) view.Columns.Add(_columns[c]);
            FillWidth();
        }

        /// <summary>The name takes the width the figures and the scroll bar leave.</summary>
        private void FillWidth() =>
            _columns[TaskColumn.Name].Width = Math.Max(160, _list.ActualWidth - _shown.Where(c => c != TaskColumn.Name).Sum(c => _columns[c].Width) - SystemParameters.VerticalScrollBarWidth - 12);

        private void ShowSort()
        {
            foreach (var (c, column) in _columns)
                column.Header = c != _sort ? _headers[c] : _headers[c] + (_descending ? " ▾" : " ▴");
        }

        internal static T FindUp<T>(DependencyObject d) where T : DependencyObject
        {
            while (d != null && !(d is T)) d = d is Visual ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
            return d as T;
        }

        private ContextMenu BuildRowMenu()
        {
            var menu = new ContextMenu();
            void Add(string header, Action act)
            {
                var item = new MenuItem { Header = T(header) };
                item.Click += (s, e) => act();
                menu.Items.Add(item);
            }
            Add("End task", EndTask);
            Add("End now", () => EndNow(false));
            Add("End the whole tree", () => EndNow(true));
            var put = new MenuItem { Header = T("Put in group") };
            menu.Items.Add(new Separator());
            menu.Items.Add(put);
            menu.Opened += (s, e) => FillPutMenu(put);
            return menu;
        }

        private void Toggle(Line line)
        {
            if (line == null || !line.Fold) return;
            if (!_expanded.Remove(line.Key)) _expanded.Add(line.Key);
            Redraw();
        }

        // ---- reading and drawing ----

        private async void Refresh()
        {
            if (_reading) return;
            _reading = true;
            List<OwnTaskGroup> own = _own;
            bool users = _shown.Contains(TaskColumn.User), publishers = _shown.Contains(TaskColumn.Publisher);
            try
            {
                _tasks = await System.Threading.Tasks.Task.Run(() =>
                {
                    List<RunningTask> tasks = _sampler.Read();
                    TaskPrograms.Fill(tasks, own);
                    TaskPrograms.FillDetails(tasks, users, publishers);
                    foreach (RunningTask t in tasks) TaskPrograms.Icon(t.File);   // read here, so that drawing only looks them up
                    if (_hasRates) _history.Add(tasks);   // CPU and disk use need two readings
                    _hasRates = true;
                    return tasks;
                });
                if (own != _own) TaskPrograms.Fill(_tasks, _own);   // changed during the reading
                _problem.Text = "";
                Redraw();
            }
            catch (InvalidOperationException e)
            {
                _problem.Text = e.Message;
            }
            finally
            {
                _reading = false;
            }
        }

        private Line Selected => _list.SelectedItem as Line;

        private bool Folding => _tree && string.IsNullOrWhiteSpace(_search.Text);

        private void Redraw()
        {
            string keep = Selected?.Key;
            double offset = FindDown<ScrollViewer>(_list)?.VerticalOffset ?? 0;
            DateTime now = DateTime.Now;
            foreach (Group g in _groups)
            {
                g.Tile.Tag = g.Key == _group ? "sel" : null;
                AutomationProperties.SetItemStatus(g.Tile, g.Key == _group ? T("Selected") : "");
                g.Tile.Show(InGroup(g.Key));
            }

            var rows = TaskTree.Build(InGroup(_group), _tree, _sort, _descending, _search.Text, _expanded);
            double mostCpu = rows.Select(r => r.Cpu).DefaultIfEmpty().Max(), mostDisk = rows.Select(r => r.Disk).DefaultIfEmpty().Max();
            double mostMemory = rows.Select(r => (double)r.Memory).DefaultIfEmpty().Max();
            double Bar(double value, double most, double least) => value < least ? 0 : value / most * BarWidth;
            var lines = rows.Select(r => new Line
            {
                Key = TaskTree.KeyOf(r.Task),
                Name = r.Task.Title,
                Note = (r.Below > 0 && !r.Expanded ? (r.Below + 1).ToString() : "") + (r.Task.NotResponding ? " (" + T("not responding") + ")" : ""),
                File = r.Task.File ?? r.Task.Name,
                Icon = TaskPrograms.Icon(r.Task.File),
                Group = r.Task.Group,
                OwnColour = _groups.Find(g => g.Key == r.Task.Group)?.OwnColour,
                Indent = new Thickness(r.Depth * 18, 0, 0, 0),
                Fold = r.Below > 0,
                Expanded = r.Expanded,
                Path = r.Task.File,
                User = r.Task.User,
                Publisher = r.Task.Publisher,
                Pid = r.Task.Pid.ToString(),
                Cpu = Percent(r.Cpu),
                CpuBar = Bar(r.Cpu, mostCpu, 0.01),
                Memory = Bytes(r.Memory),
                MemoryBar = Bar(r.Memory, mostMemory, 200 << 20),
                Disk = Rate(r.Disk),
                DiskBar = Bar(r.Disk, mostDisk, 1 << 20),
                Running = r.Task.Started.HasValue ? Span(now - r.Task.Started.Value) : "-",
                Started = r.Task.Started.HasValue ? r.Task.Started.Value.ToString("d MMM HH:mm") : "-",
                Task = r.Task,
            }).ToList();
            _drawing = true;
            _list.ItemsSource = lines;
            _list.SelectedItem = lines.FirstOrDefault(l => l.Key == keep);
            _drawing = false;
            _list.UpdateLayout();
            FindDown<ScrollViewer>(_list)?.ScrollToVerticalOffset(offset);
            ShowChosen();
        }

        private IReadOnlyList<RunningTask> InGroup(string group) => group == null ? _tasks : _tasks.Where(t => t.Group == group).ToList();

        private void ShowChosen()
        {
            Line line = Selected;
            _endButtons.Visibility = line == null ? Visibility.Hidden : Visibility.Visible;
            _chosen.Text = line == null ? _groups.First(g => g.Key == _group).Name : line.Name;
            int count = InGroup(_group).Count;
            _chosenNote.Text = line != null ? $"PID {line.Pid}" : count == 1 ? T("1 task") : string.Format(T("{0} tasks"), count);
            // the same figures as the row or the tile
            TaskHistory.Use use = line == null ? _history.OfGroup(_group) : _history.OfTask(line.Task, Folding, _group != null);
            _cpu.Show(use?.Cpu);
            _memory.Show(use?.Memory);
            _disk.Show(use?.Disk);
        }

        private static T FindDown<T>(DependencyObject d) where T : DependencyObject
        {
            if (d is T found) return found;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++)
            {
                T r = FindDown<T>(VisualTreeHelper.GetChild(d, i));
                if (r != null) return r;
            }
            return null;
        }

        private static string Percent(double share) => share < 0.0005 ? "0 %" : (share * 100).ToString("0.0") + " %";

        private static string Rate(double bytesPerSecond) => bytesPerSecond < 1024 ? "-" : Bytes(bytesPerSecond) + "/s";

        private static string Bytes(double b) =>
            b >= 1L << 30 ? (b / (1L << 30)).ToString("0.0") + " GB"
            : b >= 1L << 20 ? (b / (1L << 20)).ToString("0") + " MB"
            : (b / 1024).ToString("0") + " KB";

        private static string Span(TimeSpan s) =>
            s.TotalDays >= 1 ? (int)s.TotalDays + " d " + s.Hours + " h"
            : s.TotalHours >= 1 ? (int)s.TotalHours + " h " + s.Minutes + " m"
            : s.TotalMinutes >= 1 ? (int)s.TotalMinutes + " m " + s.Seconds + " s"
            : (int)s.TotalSeconds + " s";

        // ---- ending tasks (3963A, 3964A, 3965A) ----

        private void EndTask()
        {
            Line line = Selected;
            if (line == null) return;
            IfAllowed(new[] { line.Task }, "End task", () =>
            {
                if (!TaskActions.EndGently(line.Task))
                    Info(T("This program has no window to close. Use End now to stop it; unsaved work is lost."));
            });
        }

        private void EndNow(bool tree)
        {
            Line line = Selected;
            if (line == null) return;
            List<RunningTask> targets = tree ? TaskTree.WithDescendants(_tasks, line.Task) : new List<RunningTask> { line.Task };
            IfAllowed(targets, tree ? "End the whole tree" : "End now", () =>
            {
                var denied = new List<RunningTask>();
                foreach (RunningTask t in targets)
                {
                    EndResult r = TaskActions.EndNow(t, false);
                    if (r == EndResult.Denied) denied.Add(t);
                    else if (r == EndResult.Replaced) Info(T("That number now belongs to another program. Nothing was ended."));
                }
                if (denied.Count > 0)
                    Ask(T("Windows would not let Roda end this task. Try as administrator?"), T("Tasks"), T("Try as administrator"), () => TaskActions.EndAsAdministrator(denied));
                Refresh();
            });
        }

        /// <summary>Ends an ordinary program at once; asks first for Roda itself and for Windows' services; refuses Windows' core.</summary>
        private void IfAllowed(IReadOnlyCollection<RunningTask> targets, string what, Action end)
        {
            EndRisk risk = TaskActions.Classify(targets, Process.GetCurrentProcess().Id);
            if (risk == EndRisk.Normal) end();
            else if (risk == EndRisk.Core) Info(T("This is part of Windows. Ending it would stop Windows, so Roda does not offer it."));
            else
                Ask(risk == EndRisk.Roda
                    ? T("This is Roda itself: the desktop and the bars. Ending it ends your desktop. Continue?")
                    : T("This is a Windows service or system task. Ending it can make Windows or programs stop working. Continue?"), T(what), T(what), end);
        }

        private void Ask(string question, string title, string yes, Action act) =>
            RodaMessage.ShowOkCancel(this, question, title, RodaMessageImage.Warning, yes, null, answer => { if (answer == true) act(); });

        private static void Info(string text) => RodaMessage.Show(text, T("Tasks"), RodaMessageImage.Information);

        // ---- Run new task (3966C) ----

        private void RunNewTask()
        {
            var box = new TextBox { MinWidth = 360, Margin = new Thickness(0, 6, 0, 8) };
            var admin = new CheckBox { Content = T("Run as administrator"), Margin = new Thickness(0, 0, 0, 10) };
            var ok = new Button { Content = T("Run"), IsDefault = true, MinWidth = 80, Margin = new Thickness(0, 0, 6, 0) };
            var cancel = new Button { Content = T("Cancel"), IsCancel = true, MinWidth = 80 };
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            buttons.Children.Add(ok);
            buttons.Children.Add(cancel);
            var panel = new StackPanel { Margin = new Thickness(14) };
            panel.Children.Add(new TextBlock { Text = T("Type the name of a program, folder or file to open") });
            panel.Children.Add(box);
            panel.Children.Add(admin);
            panel.Children.Add(buttons);
            var dialog = new Window
            {
                Title = T("Run new task"), Content = panel, Owner = this, SizeToContent = SizeToContent.WidthAndHeight,
                WindowStartupLocation = WindowStartupLocation.CenterOwner, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false,
            };
            dialog.SetResourceReference(StyleProperty, "RodaDialogWindow");
            ok.Click += (s, e) => dialog.DialogResult = true;
            dialog.Loaded += (s, e) => box.Focus();
            if (dialog.ShowDialog() != true) return;
            if (!TaskActions.RunTask(box.Text, admin.IsChecked == true) && !string.IsNullOrWhiteSpace(box.Text) && admin.IsChecked != true)
                Info(T("Windows could not start that."));
        }
    }
}
#endif
