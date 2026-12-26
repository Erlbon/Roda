// Roda addition (21 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
// The Tasks menu's content, in the Programs and Machines menus' form: three small graphs on top (CPU, memory, disk, the last
// minute) and under each the busiest programs. The numbers come from Roda.InfoStamp (SystemLoad, TaskSampler, and DiskLoad,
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
        private const int Rows = 6;
        private const double QuietDisk = 100_000;   // bytes a second; every program writes a little all the time

        private readonly Action _openWindowsTaskManager;
        private readonly Action _openTasks;
        private readonly Sparkline _cpu = new Sparkline(60), _memory = new Sparkline(60), _disk = new Sparkline(60);
        private readonly TextBlock _cpuValue = Value(), _memoryValue = Value(), _diskValue = Value();
        private readonly StackPanel _byCpu = new StackPanel(), _byMemory = new StackPanel(), _byDisk = new StackPanel();
        private readonly DispatcherTimer _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        private TaskSampler _sampler;
        private bool _reading, _hasRates;

        internal TaskPanel(Action openWindowsTaskManager, Action openTasks)
        {
            _openWindowsTaskManager = openWindowsTaskManager;
            _openTasks = openTasks;
            ButtonLook.Use(this);
            Width = 640;   // fixed: a long program name is cut short, it does not widen the menu
            SetResourceReference(FontFamilyProperty, "GlobalFontFamily");
            SetResourceReference(FontSizeProperty, "MediumFontSize");
            SetResourceReference(ForegroundProperty, "MenuItemForeground");
            FontWeight = FontWeights.Normal;

            var tiles = new UniformGrid { Columns = 3, Margin = new Thickness(6, 6, 6, 2) };
            tiles.Children.Add(Tile(T("CPU"), _cpuValue, _cpu));
            tiles.Children.Add(Tile(T("Memory"), _memoryValue, _memory));
            tiles.Children.Add(Tile(T("Disk"), _diskValue, _disk));

            var lists = new UniformGrid { Columns = 3, Margin = new Thickness(6, 4, 6, 2) };
            lists.Children.Add(ListTile(T("Busiest by CPU"), _byCpu));
            lists.Children.Add(ListTile(T("Busiest by memory"), _byMemory));
            lists.Children.Add(ListTile(T("Busiest by disk"), _byDisk));

            Button Footer(string text, Action act)
            {
                var b = new Button { Content = T(text), Padding = new Thickness(13, 3, 13, 3), Margin = new Thickness(6, 4, 0, 8) };
                b.SetResourceReference(StyleProperty, "RodaButton");
                AutomationProperties.SetName(b, T(text));
                Press(b, act);
                return b;
            }
            var footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 8, 0) };
            footer.Children.Add(Footer("Open Windows Task Manager", _openWindowsTaskManager));
            footer.Children.Add(Footer("Open all tasks", _openTasks));

            var root = new StackPanel();
            root.Children.Add(tiles);
            root.Children.Add(lists);
            root.Children.Add(footer);
            Content = root;

            _timer.Tick += (s, e) => Refresh();
        }

        /// <summary>The menu opened: draw what the reader holds now, and keep the picture moving once a second.</summary>
        internal void Open()
        {
            _sampler = new TaskSampler();
            _hasRates = false;
            ShowLoading(_byCpu);
            ShowLoading(_byMemory);
            ShowLoading(_byDisk);
            Refresh();
            _timer.Start();
        }

        internal void Close() => _timer.Stop();

        private async void Refresh()
        {
            var load = SystemLoad.Instance;
            Show(_cpu, _cpuValue, load.CpuHistory());
            Show(_memory, _memoryValue, load.MemoryHistory());
            Show(_disk, _diskValue, load.DiskHistory());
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

        private static void Show(Sparkline graph, TextBlock value, double[] history)
        {
            graph.Values = history;
            value.Text = history.Length == 0 ? "" : Percent(history[history.Length - 1]);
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

        private static TextBlock Value()
        {
            var v = new TextBlock { FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Right };
            return v;
        }

        private static TextBlock Muted(string text)
        {
            var t = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap };
            t.SetResourceReference(TextBlock.ForegroundProperty, "RodaMuted");
            return t;
        }

        private static DecoBorder Frame(UIElement child)
        {
            var frame = new DecoBorder { Child = child, CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1), Padding = new Thickness(10, 6, 10, 8), Margin = new Thickness(2) };
            frame.SetResourceReference(Border.BackgroundProperty, "RodaBarRise");
            frame.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            return frame;
        }

        private static DecoBorder Tile(string title, TextBlock value, Sparkline graph)
        {
            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
            DockPanel.SetDock(value, Dock.Right);
            var name = new TextBlock { Text = title };
            name.SetResourceReference(TextBlock.ForegroundProperty, "RodaMuted");
            head.Children.Add(value);
            head.Children.Add(name);
            graph.Height = 54;
            var stack = new StackPanel();
            stack.Children.Add(head);
            stack.Children.Add(graph);
            return Frame(stack);
        }

        private static DecoBorder ListTile(string title, StackPanel rows)
        {
            var name = new TextBlock { Text = title, Margin = new Thickness(0, 0, 0, 4) };
            name.SetResourceReference(TextBlock.ForegroundProperty, "RodaMuted");
            var stack = new StackPanel();
            stack.Children.Add(name);
            stack.Children.Add(rows);
            return Frame(stack);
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
