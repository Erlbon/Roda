// Roda addition (16 Dec 2026, 3180A-3185A). Licensed under the Apache License 2.0.
// The CPU and RAM item: two thin vertical bars, CPU then RAM, in one colour (3183B: red only when Vigil says usage stayed
// high, which Vigil cannot yet say). Hovering opens a small list with the exact numbers and the busiest programs by CPU
// and by memory (3182A); a click opens Task Manager. The numbers come from the reader the info stamp shares (3184B).
// The desktop build only.

using ManagedShell.Common.Helpers;
using Roda.ActionCentre;
using Roda.InfoStamp;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;

namespace Roda.MenuBarExtensions
{
    public sealed class MeterMenu : UserControl
    {
        private const double BarHeight = 19, BarWidth = 5;
        private const int Listed = 5;

        private readonly Border _cpuFill = Fill(), _ramFill = Fill();
        private readonly Popup _popup;
        private readonly TextBlock _headline = Text("", 13, true);
        private readonly StackPanel _lists = new StackPanel { Margin = new Thickness(15, 8, 15, 10) };
        private readonly DispatcherTimer _hoverDelay = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
        private readonly DispatcherTimer _listTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        private List<ProcessSample> _before;
        private DateTime _beforeAt;
        private bool _reading, _acquired;

        public MeterMenu()
        {
            var button = new Button
            {
                Content = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Margin = new Thickness(8, 3, 8, 3),
                    Children = { Bar(_cpuFill, 0), Bar(_ramFill, 3) }
                }
            };
            BarObjectUi.UseStripStyle(button);
            AutomationProperties.SetName(button, "CPU and RAM");
            button.Click += (s, e) => { Close(); ShellHelper.StartTaskManager(); };
            button.MouseEnter += (s, e) => _hoverDelay.Start();
            button.MouseLeave += (s, e) => { _hoverDelay.Stop(); Close(); };
            _hoverDelay.Tick += (s, e) => { _hoverDelay.Stop(); Open(button); };
            _listTimer.Tick += (s, e) => ReadPrograms();

            var title = new Border { Child = _headline, Padding = new Thickness(15, 10, 15, 8) };
            title.SetResourceReference(Border.BackgroundProperty, "SearchTitleBackground");
            _headline.SetResourceReference(TextBlock.ForegroundProperty, "SearchTitleText");
            var body = new Border { Child = _lists };
            body.SetResourceReference(Border.BackgroundProperty, "SearchResultBackground1");
            var card = new Border { Width = 260, BorderThickness = new Thickness(1), Child = new StackPanel { Children = { title, body } } };
            card.SetResourceReference(Border.BorderBrushProperty, "SearchResultSubtext");
            _popup = new Popup { PlacementTarget = button, Placement = PlacementMode.Bottom, StaysOpen = true, Child = card };

            Content = button;
            Loaded += (s, e) =>
            {
                if (_acquired) return;
                _acquired = true;
                SystemLoad.Instance.Acquire();
                SystemLoad.Instance.Changed += Changed;
                Update();
            };
            Unloaded += (s, e) =>
            {
                if (!_acquired) return;
                _acquired = false;
                SystemLoad.Instance.Changed -= Changed;
                SystemLoad.Instance.Release();
                _hoverDelay.Stop();
                Close();
            };
        }

        private void Changed() => Dispatcher.BeginInvoke(new Action(Update));

        private void Update()
        {
            SystemLoad load = SystemLoad.Instance;
            double cpu = load.Cpu ?? 0;
            double ram = load.MemoryTotal == 0 ? 0 : (double)load.MemoryUsed / load.MemoryTotal;
            _cpuFill.Height = BarHeight * Math.Clamp(cpu, 0, 1);
            _ramFill.Height = BarHeight * Math.Clamp(ram, 0, 1);
            if (_popup.IsOpen) _headline.Text = Headline(load);
        }

        private static string Headline(SystemLoad load)
        {
            string cpu = load.Cpu is double c ? $"{Math.Round(c * 100)} %" : "…";
            if (load.MemoryTotal == 0) return $"CPU {cpu}";
            int ram = (int)Math.Round(100.0 * load.MemoryUsed / load.MemoryTotal);
            return $"CPU {cpu}   RAM {ram} % ({Bytes(load.MemoryUsed)} of {Bytes(load.MemoryTotal)})";
        }

        private void Open(FrameworkElement target)
        {
            _headline.Text = Headline(SystemLoad.Instance);
            _lists.Children.Clear();
            _lists.Children.Add(Text("Reading the programs…", 12, false));
            _before = null;
            _popup.PlacementTarget = target;
            _popup.Placement = ReferenceEquals(Window.GetWindow(this), Roda.Common.PanelColumn.Rail) ? PlacementMode.Left : PlacementMode.Bottom;
            _popup.IsOpen = true;
            Roda.Common.IconFrame.SetOpen(target, true);
            ReadPrograms();
            _listTimer.Start();
        }

        private void Close()
        {
            _listTimer.Stop();
            _popup.IsOpen = false;
            if (_popup.PlacementTarget != null) Roda.Common.IconFrame.SetOpen(_popup.PlacementTarget, false);
        }

        private async void ReadPrograms()
        {
            if (_reading || !_popup.IsOpen) return;
            _reading = true;
            List<ProcessSample> after = await Task.Run(BusiestPrograms.Take);
            DateTime now = DateTime.UtcNow;
            _reading = false;
            if (!_popup.IsOpen) return;
            if (_before != null)
            {
                var (byCpu, byMemory) = BusiestPrograms.Top(_before, after, now - _beforeAt, Environment.ProcessorCount, Listed);
                _lists.Children.Clear();
                AddList("Busiest by CPU", byCpu, p => $"{Math.Round(p.Cpu * 100)} %");
                AddList("Busiest by memory", byMemory, p => Bytes(p.Bytes));
            }
            _before = after;
            _beforeAt = now;
        }

        private void AddList(string heading, List<ProgramUse> programs, Func<ProgramUse, string> value)
        {
            var title = Text(heading, 12, true);
            title.Margin = new Thickness(0, _lists.Children.Count == 0 ? 0 : 8, 0, 2);
            _lists.Children.Add(title);
            foreach (ProgramUse p in programs)
            {
                var name = Text(p.Name, 12, false);
                name.TextTrimming = TextTrimming.CharacterEllipsis;
                var amount = Text(value(p), 12, false);
                Grid.SetColumn(amount, 1);
                _lists.Children.Add(new Grid
                {
                    ColumnDefinitions = { new ColumnDefinition(), new ColumnDefinition { Width = GridLength.Auto } },
                    Children = { name, amount }
                });
            }
        }

        private static Border Fill()
        {
            var fill = new Border { VerticalAlignment = VerticalAlignment.Bottom, Height = 0 };
            fill.SetResourceReference(Border.BackgroundProperty, "MenuItemForeground");
            return fill;
        }

        private static Grid Bar(Border fill, double left)
        {
            var back = new Border { Opacity = 0.25 };
            back.SetResourceReference(Border.BackgroundProperty, "MenuItemForeground");
            return new Grid { Width = BarWidth, Height = BarHeight, Margin = new Thickness(left, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Children = { back, fill } };
        }

        private static TextBlock Text(string text, double size, bool bold)
        {
            var t = new TextBlock { Text = text, FontSize = size, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal };
            t.SetResourceReference(TextBlock.ForegroundProperty, "SearchResultText");
            t.SetResourceReference(TextBlock.FontFamilyProperty, "GlobalFontFamily");
            return t;
        }

        private static string Bytes(ulong bytes)
        {
            double gb = bytes / 1073741824.0;
            return gb >= 1 ? $"{gb:0.#} GB" : $"{Math.Round(bytes / 1048576.0)} MB";
        }
    }
}
