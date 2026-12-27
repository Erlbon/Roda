// Roda addition (21 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
// The Tasks menu's content, in the Programs and Machines menus' form: three small graphs on top (CPU, memory, disk, the last
// minute) and under each the busiest programs, each in a box that folds; Edit moves them (MenuBoxEditor). The numbers come from Roda.InfoStamp (SystemLoad, TaskSampler, and DiskLoad,
// ported from NABIZ, MIT: THIRD-PARTY-NOTICES.md). Built in code. Desktop build only.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using System.Threading.Tasks;
using Roda.Common;
using Roda.Common.Loading;
using Roda.Common.Localization;
using Roda.InfoStamp;

namespace Roda.MenuBar
{
    internal sealed class TaskPanel : UserControl
    {
        private const double UsualWidth = 640;   // fixed: a long program name is cut short, it does not widen the menu
        private const int Rows = 6;
        private const double QuietDisk = 100_000;   // bytes a second; every program writes a little all the time

        private readonly Action _openWindowsTaskManager;
        private readonly Action _openTasks;
        private readonly Sparkline _cpu = new Sparkline(60), _memory = new Sparkline(60), _disk = new Sparkline(60);
        private readonly Dictionary<Sparkline, string> _now = new Dictionary<Sparkline, string>();   // each graph's last value, at its heading
        private readonly Dictionary<Sparkline, Separator> _headings = new Dictionary<Sparkline, Separator>();
        private readonly StackPanel _byCpu = new StackPanel(), _byMemory = new StackPanel(), _byDisk = new StackPanel();
        private readonly DispatcherTimer _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        private readonly (string Key, string Title, FrameworkElement Inside)[] _parts;
        private readonly MenuBoxSet _set = new MenuBoxSet(Settings.Instance, "Tasks");
        private readonly MenuBoxEditor _boxes;
        private readonly Grid _columns = new Grid { Margin = new Thickness(4, 6, 4, 0) };
        private readonly ContentControl _leftOut = new ContentControl { Focusable = false };
        private readonly TextBlock _editHint = Muted("");
        private readonly ToggleButton _editToggle = new ToggleButton { Padding = new Thickness(13, 3, 13, 3), Margin = new Thickness(8, 4, 0, 8) };
        private bool _editing;
        private TaskSampler _sampler;
        private bool _reading, _hasRates;

        internal TaskPanel(Action openWindowsTaskManager, Action openTasks)
        {
            Width = UsualWidth;
            _openWindowsTaskManager = openWindowsTaskManager;
            _openTasks = openTasks;
            ButtonLook.Use(this);
            SetResourceReference(FontFamilyProperty, "GlobalFontFamily");
            SetResourceReference(FontSizeProperty, "MediumFontSize");
            SetResourceReference(ForegroundProperty, "MenuItemForeground");
            FontWeight = FontWeights.Normal;

            _parts = new (string, string, FrameworkElement)[]
            {
                ("cpu", T("CPU"), _cpu), ("memory", T("Memory"), _memory), ("disk", T("Disk"), _disk),
                ("busycpu", T("Busiest by CPU"), _byCpu), ("busymemory", T("Busiest by memory"), _byMemory), ("busydisk", T("Busiest by disk"), _byDisk),
            };
            foreach (var part in _parts) part.Inside.Margin = new Thickness(8, 0, 8, 2);
            foreach (Sparkline graph in new[] { _cpu, _memory, _disk }) graph.Height = 54;
            _boxes = new MenuBoxEditor(_set, () => AllBoxes, _set.TakeOff, Draw);

            Button Footer(string text, Action act)
            {
                var b = new Button { Content = T(text), Padding = new Thickness(13, 3, 13, 3), Margin = new Thickness(6, 4, 0, 8) };
                b.SetResourceReference(StyleProperty, "RodaButton");
                AutomationProperties.SetName(b, T(text));
                Press(b, act);
                return b;
            }
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 8, 0) };
            buttons.Children.Add(Footer("Open Windows Task Manager", _openWindowsTaskManager));
            buttons.Children.Add(Footer("Open all tasks", _openTasks));
            _editToggle.SetResourceReference(StyleProperty, "RodaToggle");
            _editToggle.PreviewMouseLeftButtonDown += (s, e) => e.Handled = true;   // the mouse as Press does it; Space and a screen reader's toggle come through Checked
            _editToggle.PreviewMouseLeftButtonUp += (s, e) => { e.Handled = true; _editToggle.IsChecked = !_editing; };
            _editToggle.Checked += (s, e) => Edit(true);
            _editToggle.Unchecked += (s, e) => Edit(false);
            var footer = new DockPanel();
            DockPanel.SetDock(_editToggle, Dock.Left);
            footer.Children.Add(_editToggle);
            footer.Children.Add(buttons);
            _editHint.Text = T("Drag a box by its heading, or use ▲ ▼. × takes it off the menu.");
            _editHint.FontSize = RodaFonts.NoteSize;
            _editHint.Margin = new Thickness(12, 6, 10, 0);

            var root = new StackPanel();
            root.Children.Add(_editHint);
            root.Children.Add(_columns);
            root.Children.Add(_leftOut);
            root.Children.Add(footer);
            root.Children.Add(new CreditLine { Credit = "NABIZ", Margin = new Thickness(12, 0, 10, 6) });
            Content = root;

            _timer.Tick += (s, e) => Refresh();
        }

        private List<string> AllBoxes => _parts.Select(p => p.Key).ToList();

        private void Edit(bool on)
        {
            _editing = on;
            Draw();
        }

        /// <summary>The boxes in up to three columns, each next one under the shortest so far, as the Machines menu's.</summary>
        private void Draw()
        {
            _boxes.Begin();
            Width = _editing ? 800 : UsualWidth;   // Edit's buttons need more room beside a title
            _editToggle.Content = T(_editing ? "Done" : "Edit");
            _editHint.Visibility = _editing ? Visibility.Visible : Visibility.Collapsed;
            if (_columns.IsKeyboardFocusWithin || _leftOut.IsKeyboardFocusWithin) _editToggle.Focus();   // a menu that loses the keyboard closes
            foreach (var part in _parts) (part.Inside.Parent as Panel)?.Children.Remove(part.Inside);
            _headings.Clear();
            _columns.Children.Clear();
            _columns.ColumnDefinitions.Clear();

            List<string> order = _set.InOrder(AllBoxes), shown = order.Where(k => !_set.IsOff(k)).ToList();
            var stacks = Enumerable.Range(0, Math.Min(3, shown.Count)).Select(_ => new StackPanel()).ToList();
            var heights = new double[stacks.Count];
            foreach (StackPanel stack in stacks)
            {
                Grid.SetColumn(stack, _columns.ColumnDefinitions.Count);
                _columns.ColumnDefinitions.Add(new ColumnDefinition());
                _columns.Children.Add(stack);
            }
            foreach (string key in shown)
            {
                int at = Array.IndexOf(heights, heights.Min());
                stacks[at].Children.Add(Box(key));
                heights[at] += 38 + (_set.IsFolded(key) ? 0 : InsideOf(key) is Sparkline graph ? graph.Height : Rows * 20);   // 38: the heading
            }

            _leftOut.Content = null;
            if (_editing)
            {
                var (heading, inside) = _boxes.LeftOut(order.Where(_set.IsOff).Select(k => (k, _parts.First(p => p.Key == k).Title)), inPanel: true);
                DecoBorder frame = MenuBoxEditor.Frame(heading, inside);
                frame.Margin = new Thickness(8, 0, 8, 4);
                _leftOut.Content = frame;
            }
            _boxes.End();
        }

        private FrameworkElement InsideOf(string key) => _parts.First(p => p.Key == key).Inside;

        private DecoBorder Box(string key)
        {
            FrameworkElement inside = InsideOf(key);
            Separator heading = _boxes.HeadingInPanel(key, _parts.First(p => p.Key == key).Title, _editing);
            if (inside is Sparkline graph)
            {
                _headings[graph] = heading;
                if (!_editing) MenuBoxes.SetCount(heading, _now.GetValueOrDefault(graph, ""));
            }
            return _boxes.Part(MenuBoxEditor.Frame(heading, _editing ? _boxes.Starts(key) : null, _set.IsFolded(key) ? null : inside), key);
        }

        /// <summary>The menu opened: draw what the reader holds now, and keep the picture moving once a second.</summary>
        internal void Open()
        {
            _sampler = new TaskSampler();
            _hasRates = false;
            _editToggle.IsChecked = false;   // Edit ends when the menu opens again, as in the other menus
            Draw();
            ShowLoading(_byCpu);
            ShowLoading(_byMemory);
            ShowLoading(_byDisk);
            Refresh();
            _timer.Start();
        }

        internal void Close()
        {
            _timer.Stop();
            _set.MenuClosed();
        }

        private async void Refresh()
        {
            var load = SystemLoad.Instance;
            Show(_cpu, load.CpuHistory());
            Show(_memory, load.MemoryHistory());
            Show(_disk, load.DiskHistory());
            if (_reading) return;
            _reading = true;
            TaskSampler sampler = _sampler;
            try
            {
                var tasks = await Task.Run(() =>
                {
                    List<RunningTask> read = sampler.Read();
                    TaskPrograms.Fill(read, Array.Empty<OwnTaskGroup>());
                    return read;
                });
                if (sampler != _sampler) return;   // closed and opened again meanwhile
                Fill(_byMemory, TaskTree.Busiest(tasks, TaskColumn.Memory, Rows).Select(p => (p.Task.Title, Size(p.Memory))));
                if (_hasRates)   // CPU and disk use need two readings
                {
                    Fill(_byCpu, TaskTree.Busiest(tasks, TaskColumn.Cpu, Rows).Where(p => p.Cpu > 0).Select(p => (p.Task.Title, Percent(p.Cpu))));
                    Fill(_byDisk, TaskTree.Busiest(tasks, TaskColumn.Disk, Rows).Where(p => p.Disk >= QuietDisk).Select(p => (p.Task.Title, Rate(p.Disk))));
                    if (_byDisk.Children.Count == 0) _byDisk.Children.Add(Muted(T("Nothing is using the disk")));
                }
                _hasRates = true;
            }
            catch (InvalidOperationException)
            {
                // Windows gives no task list: the graphs still show
            }
            finally
            {
                _reading = false;
            }
        }

        private void Show(Sparkline graph, double[] history)
        {
            graph.Values = history;
            _now[graph] = history.Length == 0 ? "" : Percent(history[history.Length - 1]);
            if (!_editing && _headings.TryGetValue(graph, out Separator heading)) MenuBoxes.SetCount(heading, _now[graph]);
        }

        private static void ShowLoading(StackPanel list)
        {
            list.Children.Clear();
            var wheel = new RodaWheel { Width = 18, Height = 18, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 4, 0, 4) };
            list.Children.Add(wheel);
        }

        private static void Fill(StackPanel list, IEnumerable<(string Name, string Value)> rows)
        {
            list.Children.Clear();
            foreach (var (name, value) in rows)
            {
                var grid = new Grid { Margin = new Thickness(0, 1, 0, 1) };
                grid.ColumnDefinitions.Add(new ColumnDefinition());
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var n = new TextBlock { Text = name, TextTrimming = TextTrimming.CharacterEllipsis };
                AutoTranslate.SetKeep(n, true);
                var v = new TextBlock { Text = value, Margin = new Thickness(10, 0, 0, 0) };
                v.SetResourceReference(TextBlock.ForegroundProperty, "RodaMuted");
                Grid.SetColumn(v, 1);
                grid.Children.Add(n);
                grid.Children.Add(v);
                list.Children.Add(grid);
            }
        }

        private static string Rate(double bytesPerSecond)
        {
            double mb = bytesPerSecond / (1 << 20);
            return (mb < 10 ? $"{mb:0.0}" : $"{mb:0}") + " MB/s";
        }

        internal static string Percent(double share) => share > 0 && share < 0.01 ? "<1 %" : $"{Math.Round(share * 100):0} %";

        internal static string Size(ulong bytes) =>
            bytes >= 1UL << 30 ? $"{bytes / (double)(1UL << 30):0.0} GB" : $"{bytes / (double)(1UL << 20):0} MB";

        private static string T(string english) => DisplayString.Translate(english);

        private static TextBlock Muted(string text)
        {
            var t = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap };
            t.SetResourceReference(TextBlock.ForegroundProperty, "RodaMuted");
            return t;
        }

        /// <summary>The menu item around the panel takes the mouse, so the press is handled here and the action runs on the
        /// release; Enter and Space reach the same action through Click.</summary>
        private static void Press(ButtonBase button, Action act)
        {
            button.PreviewMouseLeftButtonDown += (s, e) => e.Handled = true;
            button.PreviewMouseLeftButtonUp += (s, e) => { e.Handled = true; act(); };
            button.Click += (s, e) => act();
        }
    }
}
#endif
