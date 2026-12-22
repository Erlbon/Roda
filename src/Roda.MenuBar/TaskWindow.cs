// Roda addition (21 Dec 2026, cards 3960A-3968A). Licensed under the Apache License 2.0, like the rest of this tree. Desktop build only.
// The task manager window: every task as a tree (tasks and the tasks they started) or a flat list, sorted by a column,
// searched by name or number; End task (gentle) and End now (force); the administrator retry; Run new task and the
// administrator prompt. The readings and the actions are Roda.InfoStamp's TaskSampler, TaskTree and TaskActions.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Roda.Common.Localization;
using Roda.InfoStamp;

namespace Roda.MenuBar
{
    internal sealed class TaskWindow : Window
    {
        private static TaskWindow _open;

        private sealed class Line
        {
            public string Key { get; set; }
            public string Name { get; set; }
            public string Pid { get; set; }
            public string Cpu { get; set; }
            public string Memory { get; set; }
            public string Disk { get; set; }
            public string Running { get; set; }
            public string Started { get; set; }
            public RunningTask Task;
            public bool Fold;
        }

        private readonly TaskSampler _sampler = new TaskSampler();
        private readonly DispatcherTimer _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        private readonly HashSet<string> _expanded = new HashSet<string>();
        private readonly ListView _list = new ListView { BorderThickness = new Thickness(0), SelectionMode = SelectionMode.Single };
        private readonly TextBox _search = new TextBox { Width = 170, Margin = new Thickness(0, 0, 8, 0), VerticalContentAlignment = VerticalAlignment.Center };
        private readonly Button _flatTree = Flat(T("Flat list"));
        private readonly TextBlock _status = new TextBlock { Margin = new Thickness(10, 4, 10, 6) };
        private readonly Dictionary<TaskColumn, GridViewColumn> _columns = new Dictionary<TaskColumn, GridViewColumn>();
        private readonly HashSet<TaskColumn> _shown = new HashSet<TaskColumn> { TaskColumn.Name, TaskColumn.Cpu, TaskColumn.Memory, TaskColumn.Disk, TaskColumn.RunningFor };
        private List<RunningTask> _tasks = new List<RunningTask>();
        private TaskColumn _sort = TaskColumn.Cpu;
        private bool _descending = true;
        private bool _tree = true;
        private bool _reading;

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
            Height = 600;
            MinWidth = 640;
            MinHeight = 360;
            ResizeMode = ResizeMode.CanResizeWithGrip;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ShowInTaskbar = true;

            var root = new DockPanel();
            var bar = new WrapPanel { Margin = new Thickness(8, 6, 8, 6) };
            DockPanel.SetDock(bar, Dock.Top);
            _search.ToolTip = T("Search by name or number");
            System.Windows.Automation.AutomationProperties.SetName(_search, T("Search by name or number"));
            _search.TextChanged += (s, e) => Redraw();
            bar.Children.Add(_search);
            bar.Children.Add(Tool(T("End task"), T("Asks the program to close, as its close button does"), EndTask));
            bar.Children.Add(Tool(T("End now"), T("Stops the program at once; unsaved work is lost"), () => EndNow(false)));
            _flatTree.Click += (s, e) => { _tree = !_tree; _flatTree.Content = T(_tree ? "Flat list" : "Tree"); Redraw(); };
            bar.Children.Add(_flatTree);
            bar.Children.Add(Tool(T("Run new task"), T("Start a program, with or without administrator rights"), RunNewTask));
            bar.Children.Add(Tool(T("Admin prompt"), T("Opens PowerShell with administrator rights"), () => TaskActions.OpenAdministratorPrompt()));
            root.Children.Add(bar);

            DockPanel.SetDock(_status, Dock.Bottom);
            _status.SetResourceReference(TextBlock.ForegroundProperty, "SettingsMutedText");
            root.Children.Add(_status);

            var itemStyle = new Style(typeof(ListViewItem));
            itemStyle.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch));
            _list.ItemContainerStyle = itemStyle;
            BuildColumns();
            _list.ContextMenu = BuildRowMenu();
            _list.MouseDoubleClick += (s, e) => ToggleSelected();
            _list.KeyDown += (s, e) =>
            {
                if (e.Key == Key.Delete) EndNow(false);
                else if (e.Key == Key.Right || e.Key == Key.Left) { Fold(e.Key == Key.Right); e.Handled = true; }
            };
            root.Children.Add(_list);
            Content = root;

            _timer.Tick += (s, e) => Refresh();
            Loaded += (s, e) => { Refresh(); _timer.Start(); };
            Closed += (s, e) => _timer.Stop();
        }

        private static Button Flat(string text) => new Button
        {
            Content = text,
            Style = (Style)System.Windows.Application.Current.FindResource("RodaSegment"),
            Margin = new Thickness(0, 0, 4, 0),
            Padding = new Thickness(12, 4, 12, 4),
        };

        private static Button Tool(string text, string tip, Action act)
        {
            Button b = Flat(text);
            b.ToolTip = tip;
            b.Click += (s, e) => act();
            return b;
        }

        // ---- columns: Name, CPU, Memory, Disk, Running for; the rest on the header's right-click (3962A) ----

        private void BuildColumns()
        {
            var view = new GridView { AllowsColumnReorder = false };
            void Add(TaskColumn c, string header, string path, double width, bool right)
            {
                var col = new GridViewColumn { Header = T(header), Width = width };
                if (c == TaskColumn.Name)
                {
                    col.CellTemplate = NameCell();
                }
                else
                {
                    var cell = new DataTemplate();
                    var text = new FrameworkElementFactory(typeof(TextBlock));
                    text.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(path));
                    text.SetValue(TextBlock.TextAlignmentProperty, right ? TextAlignment.Right : TextAlignment.Left);
                    text.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Stretch);
                    cell.VisualTree = text;
                    col.CellTemplate = cell;
                }
                _columns[c] = col;
            }
            Add(TaskColumn.Name, "Name", nameof(Line.Name), 300, false);
            Add(TaskColumn.Pid, "PID", nameof(Line.Pid), 70, true);
            Add(TaskColumn.Cpu, "CPU", nameof(Line.Cpu), 70, true);
            Add(TaskColumn.Memory, "Memory", nameof(Line.Memory), 100, true);
            Add(TaskColumn.Disk, "Disk", nameof(Line.Disk), 90, true);
            Add(TaskColumn.RunningFor, "Running for", nameof(Line.Running), 110, true);
            Add(TaskColumn.Started, "Started", nameof(Line.Started), 150, false);
            _list.View = view;
            ApplyColumns();

            _list.AddHandler(System.Windows.Controls.Primitives.ButtonBase.ClickEvent, new RoutedEventHandler((s, e) =>
            {
                if (!(e.OriginalSource is GridViewColumnHeader h) || h.Column == null) return;
                TaskColumn c = _columns.First(x => x.Value == h.Column).Key;
                _descending = c == _sort ? !_descending : c != TaskColumn.Name && c != TaskColumn.Started;
                _sort = c;
                Redraw();
            }));
            _list.AddHandler(UIElement.PreviewMouseRightButtonUpEvent, new MouseButtonEventHandler((s, e) =>
            {
                if (!(FindUp<GridViewColumnHeader>(e.OriginalSource as DependencyObject) is GridViewColumnHeader)) return;
                var menu = new ContextMenu();
                foreach (TaskColumn c in new[] { TaskColumn.Pid, TaskColumn.Started })
                {
                    TaskColumn column = c;
                    var item = new MenuItem { Header = T(column == TaskColumn.Pid ? "PID" : "Started"), IsCheckable = true, IsChecked = _shown.Contains(column) };
                    item.Click += (a, b) => { if (item.IsChecked) _shown.Add(column); else _shown.Remove(column); ApplyColumns(); };
                    menu.Items.Add(item);
                }
                menu.IsOpen = true;
                e.Handled = true;
            }));
        }

        private DataTemplate NameCell()
        {
            var cell = new DataTemplate();
            var text = new FrameworkElementFactory(typeof(TextBlock));
            text.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(Line.Name)));
            text.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
            cell.VisualTree = text;
            return cell;
        }

        private void ApplyColumns()
        {
            var view = (GridView)_list.View;
            view.Columns.Clear();
            foreach (TaskColumn c in new[] { TaskColumn.Name, TaskColumn.Pid, TaskColumn.Cpu, TaskColumn.Memory, TaskColumn.Disk, TaskColumn.RunningFor, TaskColumn.Started })
                if (_shown.Contains(c)) view.Columns.Add(_columns[c]);
        }

        private static T FindUp<T>(DependencyObject d) where T : DependencyObject
        {
            while (d != null && !(d is T)) d = VisualTreeHelper.GetParent(d) ?? LogicalTreeHelper.GetParent(d);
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
            return menu;
        }

        // ---- reading and drawing ----

        private async void Refresh()
        {
            if (_reading) return;
            _reading = true;
            try
            {
                _tasks = await System.Threading.Tasks.Task.Run(() => _sampler.Read());
                Redraw();
            }
            catch (InvalidOperationException e)
            {
                _status.Text = e.Message;
            }
            finally
            {
                _reading = false;
            }
        }

        private Line Selected => _list.SelectedItem as Line;

        private void Redraw()
        {
            string keep = Selected?.Key;
            var scroll = FindDown<ScrollViewer>(_list);
            double offset = scroll?.VerticalOffset ?? 0;
            DateTime now = DateTime.Now;
            var rows = TaskTree.Build(_tasks, _tree, _sort, _descending, _search.Text, _expanded);
            var lines = rows.Select(r => new Line
            {
                Key = TaskTree.KeyOf(r.Task),
                Name = new string(' ', r.Depth * 4) + (r.Below > 0 && _tree && string.IsNullOrWhiteSpace(_search.Text) ? (r.Expanded ? "▾ " : "▸ ") : "") + r.Task.Name
                       + (r.Below > 0 && !r.Expanded && _tree && string.IsNullOrWhiteSpace(_search.Text) ? " (" + (r.Below + 1) + ")" : "")
                       + (r.Task.NotResponding ? "  (" + T("not responding") + ")" : ""),
                Pid = r.Task.Pid.ToString(),
                Cpu = (r.Cpu * 100).ToString("0.0") + " %",
                Memory = Bytes(r.Memory),
                Disk = r.Task.IoBytes.HasValue || r.Below > 0 ? Bytes((ulong)r.Disk) + "/s" : "-",
                Running = r.Task.Started.HasValue ? Span(now - r.Task.Started.Value) : "-",
                Started = r.Task.Started.HasValue ? r.Task.Started.Value.ToString("d MMM HH:mm") : "-",
                Task = r.Task,
                Fold = r.Below > 0,
            }).ToList();
            _list.ItemsSource = lines;
            _list.SelectedItem = lines.FirstOrDefault(l => l.Key == keep);
            _list.UpdateLayout();
            FindDown<ScrollViewer>(_list)?.ScrollToVerticalOffset(offset);
            _status.Text = $"{_tasks.Count} {T("tasks")}, {Math.Round(_tasks.Sum(t => t.CpuShare) * 100)} % CPU";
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

        private static string Bytes(ulong b) =>
            b >= 1UL << 30 ? (b / (double)(1UL << 30)).ToString("0.0") + " GB"
            : b >= 1UL << 20 ? (b / (double)(1UL << 20)).ToString("0") + " MB"
            : (b / 1024.0).ToString("0") + " KB";

        private static string Span(TimeSpan s) =>
            s.TotalDays >= 1 ? (int)s.TotalDays + " d " + s.Hours + " h"
            : s.TotalHours >= 1 ? (int)s.TotalHours + " h " + s.Minutes + " m"
            : s.TotalMinutes >= 1 ? (int)s.TotalMinutes + " m " + s.Seconds + " s"
            : (int)s.TotalSeconds + " s";

        // ---- folding ----

        private void ToggleSelected()
        {
            Line line = Selected;
            if (line == null || !line.Fold) return;
            if (!_expanded.Remove(line.Key)) _expanded.Add(line.Key);
            Redraw();
        }

        private void Fold(bool open)
        {
            Line line = Selected;
            if (line == null || !line.Fold || _expanded.Contains(line.Key) == open) return;
            ToggleSelected();
        }

        // ---- ending tasks (3963A, 3964A, 3965A) ----

        private void EndTask()
        {
            Line line = Selected;
            if (line == null || !Allowed(new[] { line.Task }, "End task")) return;
            if (!TaskActions.EndGently(line.Task))
                Info(T("This program has no window to close. Use End now to stop it; unsaved work is lost."));
        }

        private void EndNow(bool tree)
        {
            Line line = Selected;
            if (line == null) return;
            List<RunningTask> targets = tree ? TaskTree.WithDescendants(_tasks, line.Task) : new List<RunningTask> { line.Task };
            if (!Allowed(targets, tree ? "End the whole tree" : "End now")) return;
            var denied = new List<RunningTask>();
            foreach (RunningTask t in targets)
            {
                EndResult r = TaskActions.EndNow(t, false);
                if (r == EndResult.Denied) denied.Add(t);
                else if (r == EndResult.Replaced) Info(T("That number now belongs to another program. Nothing was ended."));
            }
            if (denied.Count > 0 && MessageBox.Show(this, T("Windows would not let Roda end this task. Try as administrator?"), T("Tasks"), MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                TaskActions.EndAsAdministrator(denied);
            Refresh();
        }

        private bool Allowed(IReadOnlyCollection<RunningTask> targets, string what)
        {
            EndRisk risk = TaskActions.Classify(targets, Process.GetCurrentProcess().Id);
            if (risk == EndRisk.Core)
            {
                Info(T("This is part of Windows. Ending it would stop Windows, so Roda does not offer it."));
                return false;
            }
            if (risk == EndRisk.Normal) return true;
            string question = risk == EndRisk.Roda
                ? T("This is Roda itself: the desktop and the bars. Ending it ends your desktop. Continue?")
                : T("This is a Windows service or system task. Ending it can make Windows or programs stop working. Continue?");
            return MessageBox.Show(this, question, T(what), MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes;
        }

        private void Info(string text) => MessageBox.Show(this, text, T("Tasks"), MessageBoxButton.OK, MessageBoxImage.Information);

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
