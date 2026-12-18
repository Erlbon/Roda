// Roda addition (15 Dec 2026, 3137A). Licensed under the Apache License 2.0.
// The Brightness pop-up: one slider for each screen that answers, and "All screens" first when there is more than one.
// Every move applies at once (written once the slider has stood still for a moment: a monitor's own link is slow).

using Roda.ActionCentre;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Roda.MenuBarExtensions
{
    public sealed class BrightnessFlyout : UserControl
    {
        private readonly StackPanel _rows = new StackPanel { MinHeight = 60 };
        private readonly Dictionary<string, int> _pending = new Dictionary<string, int>();
        private readonly DispatcherTimer _wait;
        private bool _filling;

        /// <summary>Raised on the UI thread with the screens read, or after one was written.</summary>
        public event Action<List<ScreenMonitor>> Read;

        public BrightnessFlyout()
        {
            Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/Roda.MenuBarExtensions;component/RodaControls.xaml") });
            Content = new Roda.Common.FlyoutFrame
            {
                IconData = "M12 8a4 4 0 1 0 0 8a4 4 0 1 0 0-8 M12 2.5v2.5 M12 19v2.5 M2.5 12H5 M19 12h2.5 M5.3 5.3l1.8 1.8 M16.9 16.9l1.8 1.8 M5.3 18.7l1.8-1.8 M16.9 7.1l1.8-1.8",
                Title = "Brightness",
                ShowClose = true,
                Body = _rows,
                Credit = new Roda.Common.CreditLine { Credit = "Monitorian" },
            };
            _wait = new DispatcherTimer(TimeSpan.FromMilliseconds(350), DispatcherPriority.Background, (s, e) => Write(), Dispatcher) { IsEnabled = false };
        }

        /// <summary>Called when the pop-up opens.</summary>
        public async Task ReadAsync()
        {
            List<ScreenMonitor> screens = await Task.Run(ScreenMonitors.Read);
            Read?.Invoke(screens);
            _rows.Children.Clear();
            _filling = true;
            if (screens.Count > 1)
                _rows.Children.Add(Row("All screens", (int)Math.Round(screens.Average(m => m.Percent)), screens.Select(m => m.Id).ToList()));
            foreach (ScreenMonitor m in screens)
                _rows.Children.Add(Row(m.Name, m.Percent, new List<string> { m.Id }));
            _filling = false;
        }

        private FrameworkElement Row(string title, int percent, List<string> ids)
        {
            var name = new TextBlock { Text = title, Margin = new Thickness(0, 0, 0, 4) };
            name.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");
            name.SetResourceReference(TextBlock.FontFamilyProperty, "GlobalFontFamily");
            var value = new TextBlock { Text = percent + " %", Width = 42, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            value.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarMuted");
            value.SetResourceReference(TextBlock.FontFamilyProperty, "GlobalFontFamily");
            var slider = new Slider { Minimum = 0, Maximum = 100, Value = percent, VerticalAlignment = VerticalAlignment.Center };
            slider.SetResourceReference(StyleProperty, "SpeedSlider");
            System.Windows.Automation.AutomationProperties.SetName(slider, title);
            slider.ValueChanged += (s, e) =>
            {
                int p = (int)Math.Round(e.NewValue);
                value.Text = p + " %";
                if (_filling) return;
                foreach (string id in ids) _pending[id] = p;
                if (ids.Count > 1) SyncSingles((Slider)s);
                _wait.Stop();
                _wait.Start();
            };
            var line = new DockPanel();
            DockPanel.SetDock(value, Dock.Right);
            line.Children.Add(value);
            line.Children.Add(slider);
            var box = new StackPanel { Margin = new Thickness(15, 10, 15, 6) };
            box.Children.Add(name);
            box.Children.Add(line);
            return box;
        }

        /// <summary>"All screens" moved: the single sliders follow it.</summary>
        private void SyncSingles(Slider all)
        {
            _filling = true;
            foreach (StackPanel box in _rows.Children.OfType<StackPanel>().Skip(1))
                foreach (Slider s in box.Children.OfType<DockPanel>().SelectMany(d => d.Children.OfType<Slider>()))
                    s.Value = all.Value;
            _filling = false;
        }

        private void Write()
        {
            _wait.Stop();
            var now = new Dictionary<string, int>(_pending);
            _pending.Clear();
            Task.Run(() => { foreach (KeyValuePair<string, int> kv in now) ScreenMonitors.Set(kv.Key, kv.Value); });
        }
    }
}
