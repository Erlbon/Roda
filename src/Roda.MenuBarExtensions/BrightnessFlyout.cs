// Roda addition (15 Dec 2026, 3137A). Licensed under the Apache License 2.0.
// The Brightness pop-up: one slider for each screen that answers, and "All screens" first when there is more than one.
// Every move applies at once (written once the slider has stood still for a moment: a monitor's own link is slow).
// 4273A (24 Dec 2026): under the screens, Night light: a switch, how warm, how much dimmer than the screen can go by itself,
// and when (Roda's own evening and night, or hours set here). The rules and the engine are NightLight and NightLightService.

using Roda.ActionCentre;
using Roda.Common;
using Roda.Common.Localization;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Roda.MenuBarExtensions
{
    public sealed class BrightnessFlyout : UserControl
    {
        private readonly StackPanel _rows = new StackPanel();
        private readonly Dictionary<string, int> _pending = new Dictionary<string, int>();
        private readonly DispatcherTimer _wait;
        private bool _filling;

        // Night light
        private readonly CheckBox _nightOn = new CheckBox { IsHitTestVisible = false, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) };
        private readonly StackPanel _details = new StackPanel { Margin = new Thickness(0, 0, 0, 6) };   // what goes dim while the switch is off
        private readonly StackPanel _hours = new StackPanel();     // From and To, while "Hours I set" is chosen
        private readonly StackPanel _notes = new StackPanel();
        private readonly TextBlock _warmthValue, _dimValue, _fromValue, _toValue;
        private readonly Slider _warmth, _dim, _from, _to;
        private readonly RadioButton _rodasDay, _setHours;
        private List<ScreenColour> _colours = new List<ScreenColour>();
        private bool _nightTouched;

        /// <summary>Raised on the UI thread with the screens read, or after one was written.</summary>
        public event Action<List<ScreenMonitor>> Read;

        /// <summary>"Screens" was pressed; the item closes the flyout and opens the window (4276A).</summary>
        public event Action ScreensRequested;

        public BrightnessFlyout()
        {
            Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/Roda.MenuBarExtensions;component/RodaControls.xaml") });
            Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/Roda.Common;component/Flyout.xaml") });
            _nightOn.SetResourceReference(StyleProperty, "RodaSwitch");

            _warmthValue = Readout();
            _dimValue = Readout();
            _fromValue = Readout();
            _toValue = Readout();
            _warmth = NightSlider("Warmth", "Cooler", "Warmer", 100, _warmthValue, v => v + " %");
            _dim = NightSlider("Dim further", "Brighter", "Darker", 100, _dimValue, v => v + " %");
            _from = NightSlider("From", "Earlier", "Later", 23, _fromValue, Hour);
            _to = NightSlider("To", "Earlier", "Later", 23, _toValue, Hour);
            _warmth.ToolTip = "100 % is the warmest colour Windows lets a program set.";
            _dim.ToolTip = "100 % is as dark as Windows lets a program set.";
            string evening = DayCycle.EveningStarts.ToString("00"), dawn = DayCycle.DawnStarts.ToString("00");
            _rodasDay = Choice($"Roda's evening and night, {evening} to {dawn}");
            _setHours = Choice("Hours I set");
            _rodasDay.Checked += (s, e) => ChooseHours(false);
            _setHours.Checked += (s, e) => ChooseHours(true);

            _hours.Children.Add(SliderBox("From", _from, _fromValue));
            _hours.Children.Add(SliderBox("To", _to, _toValue));
            _details.Children.Add(SliderBox("Warmth", _warmth, _warmthValue));
            _details.Children.Add(SliderBox("Dim further", _dim, _dimValue));
            _details.Children.Add(Muted("When", RodaFonts.MediumSize, new Thickness(15, 10, 15, 2), "RodaBarText"));
            _details.Children.Add(_rodasDay);
            _details.Children.Add(_setHours);
            _details.Children.Add(_hours);

            var night = new StackPanel();
            night.Children.Add(NightHeader());
            night.Children.Add(_details);
            night.Children.Add(_notes);

            var windowsPage = new Button { Style = (Style)FindResource("FlyoutButton"), HorizontalAlignment = HorizontalAlignment.Left, Content = "Open Windows' Night light settings" };
            windowsPage.Click += (s, e) => OpenWindowsPage();
            var screens = new Button { Style = (Style)FindResource("FlyoutButton"), Content = "Screens", ToolTip = "Resolution, order and saved sets" };
            FlyoutFrame.OnRelease(screens, () => ScreensRequested?.Invoke());
            var foot = new WrapPanel { Children = { screens, windowsPage } };
            var body = new StackPanel();
            body.Children.Add(_rows);
            body.Children.Add(night);

            Content = new Roda.Common.FlyoutFrame
            {
                IconData = "M12 8a4 4 0 1 0 0 8a4 4 0 1 0 0-8 M12 2.5v2.5 M12 19v2.5 M2.5 12H5 M19 12h2.5 M5.3 5.3l1.8 1.8 M16.9 16.9l1.8 1.8 M5.3 18.7l1.8-1.8 M16.9 7.1l1.8-1.8",
                Title = "Brightness",
                ShowClose = true,
                Body = body,
                Foot = foot,
                Credit = new Roda.Common.CreditLine { Credit = "Monitorian" },
            };
            _wait = new DispatcherTimer(TimeSpan.FromMilliseconds(350), DispatcherPriority.Background, (s, e) => Write(), Dispatcher) { IsEnabled = false };
        }

        /// <summary>Called when the pop-up opens.</summary>
        public async Task ReadAsync()
        {
            Task<List<ScreenColour>> looking = Task.Run(() => new WindowsScreenColours().Screens());
            List<ScreenMonitor> screens = await Task.Run(ScreenMonitors.Read);
            _colours = await looking ?? new List<ScreenColour>();
            Read?.Invoke(screens);
            _rows.Children.Clear();
            _filling = true;
            if (screens.Count > 1)
                _rows.Children.Add(Row("All screens", (int)Math.Round(screens.Average(m => m.Percent)), screens.Select(m => m.Id).ToList()));
            foreach (ScreenMonitor m in screens)
                _rows.Children.Add(Row(m.Name, m.Percent, new List<string> { m.Id }));
            _filling = false;
            LoadNight();
        }

        private FrameworkElement Row(string title, int percent, List<string> ids)
        {
            var value = Readout();
            value.Text = percent + " %";
            var slider = new Slider { Minimum = 0, Maximum = 100, Value = percent, VerticalAlignment = VerticalAlignment.Center };
            slider.Tag = new[] { AutoTranslate.Text("Darker"), AutoTranslate.Text("Brighter") };
            slider.SetResourceReference(StyleProperty, "SpeedSlider");
            AutomationProperties.SetName(slider, title);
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
            return SliderBox(title, slider, value);
        }

        /// <summary>The name above, then the slider with its reading at the right.</summary>
        private static StackPanel SliderBox(string title, Slider slider, TextBlock value)
        {
            var name = new TextBlock { Text = title, Margin = new Thickness(0, 0, 0, 4) };
            name.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");
            name.SetResourceReference(TextBlock.FontFamilyProperty, "GlobalFontFamily");
            var line = new DockPanel();
            DockPanel.SetDock(value, Dock.Right);
            line.Children.Add(value);
            line.Children.Add(slider);
            var box = new StackPanel { Margin = new Thickness(15, 10, 15, 6) };
            box.Children.Add(name);
            box.Children.Add(line);
            return box;
        }

        private static TextBlock Readout()
        {
            var value = new TextBlock { Width = 42, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            value.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarMuted");
            value.SetResourceReference(TextBlock.FontFamilyProperty, "GlobalFontFamily");
            return value;
        }

        private static TextBlock Muted(string text, double size, Thickness margin, string brush)
        {
            var t = new TextBlock { Text = text, FontSize = size, Margin = margin, TextWrapping = TextWrapping.Wrap };
            t.SetResourceReference(TextBlock.ForegroundProperty, brush);
            t.SetResourceReference(TextBlock.FontFamilyProperty, "GlobalFontFamily");
            return t;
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
            ApplyNight();
        }

        // ---- Night light ----

        /// <summary>The header row: "Night light" and the switch, with a line above that sets the part off from the screens.</summary>
        private FrameworkElement NightHeader()
        {
            var grid = new Grid { MinHeight = 36, Background = Brushes.Transparent, Cursor = Cursors.Hand };
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var label = Muted("Night light", RodaFonts.MediumSize, new Thickness(14, 0, 8, 0), "RodaBarText");
            label.VerticalAlignment = VerticalAlignment.Center;
            grid.MouseEnter += (s, e) => grid.SetResourceReference(Panel.BackgroundProperty, "RodaBarRise");
            grid.MouseLeave += (s, e) => grid.Background = Brushes.Transparent;
            // The row takes the click and the switch only the keyboard: a real switch grabs the mouse on press, which closes a menu flyout (as in the power plan flyout)
            grid.MouseLeftButtonUp += (s, e) =>
            {
                _nightOn.IsChecked = _nightOn.IsChecked != true;
                e.Handled = true;
            };
            AutomationProperties.SetName(_nightOn, "Night light");
            _nightOn.SetResourceReference(FocusVisualStyleProperty, "RodaSwitchFocus");
            _nightOn.Checked += (s, e) => SwitchNight();
            _nightOn.Unchecked += (s, e) => SwitchNight();
            Grid.SetColumn(_nightOn, 1);
            grid.Children.Add(label);
            grid.Children.Add(_nightOn);
            var top = new Border { Height = 1, Margin = new Thickness(0, 6, 0, 0), Opacity = 0.55 };
            top.SetResourceReference(Border.BackgroundProperty, "RodaBarLine");
            var bottom = new Border { Height = 1, Opacity = 0.55 };
            bottom.SetResourceReference(Border.BackgroundProperty, "RodaBarLine");
            var header = new StackPanel();
            header.Children.Add(top);
            header.Children.Add(grid);
            header.Children.Add(bottom);
            return header;
        }

        private Slider NightSlider(string name, string less, string more, int maximum, TextBlock readout, Func<int, string> text)
        {
            var slider = new Slider { Minimum = 0, Maximum = maximum, VerticalAlignment = VerticalAlignment.Center };
            slider.Tag = new[] { AutoTranslate.Text(less), AutoTranslate.Text(more) };
            slider.SetResourceReference(StyleProperty, "SpeedSlider");
            AutomationProperties.SetName(slider, name);
            slider.ValueChanged += (s, e) =>
            {
                readout.Text = text((int)Math.Round(e.NewValue));
                if (_filling) return;
                _nightTouched = true;
                _wait.Stop();
                _wait.Start();
            };
            return slider;
        }

        private static string Hour(int hour) => hour.ToString("00") + ":00";

        private static RadioButton Choice(string text)
        {
            var radio = new RadioButton { Content = text, GroupName = "NightLightWhen", Margin = new Thickness(15, 3, 15, 3), MinHeight = 24, FontSize = RodaFonts.MediumSize };
            radio.SetResourceReference(StyleProperty, "RodaRadioButton");
            radio.SetResourceReference(FontFamilyProperty, "GlobalFontFamily");
            return radio;
        }

        /// <summary>Fills the Night light part from the settings, and from what the screens say about HDR.</summary>
        private void LoadNight()
        {
            Settings settings = Settings.Instance;
            (int From, int To)? hours = NightLight.ParseHours(settings.NightLightHours);
            _filling = true;
            _nightOn.IsChecked = settings.NightLightOn;
            _warmth.Value = settings.NightLightWarmth;
            _dim.Value = settings.NightLightDim;
            _from.Value = hours?.From ?? DayCycle.EveningStarts;
            _to.Value = hours?.To ?? DayCycle.DawnStarts;
            _rodasDay.IsChecked = hours == null;
            _setHours.IsChecked = hours != null;
            _filling = false;
            RefreshNight();
        }

        /// <summary>The switch was flipped: by a click on its row, by a key or by a screen reader.</summary>
        private void SwitchNight()
        {
            if (_filling) return;
            Settings.Instance.NightLightOn = _nightOn.IsChecked == true;
            RefreshNight();
        }

        /// <summary>"Roda's evening and night" or "Hours I set" was picked: the hours are saved at once.</summary>
        private void ChooseHours(bool own)
        {
            if (_filling) return;
            Settings settings = Settings.Instance;
            settings.NightLightHours = own ? NightLight.HoursText((int)_from.Value, (int)_to.Value) : "";
            RefreshNight();
        }

        /// <summary>The parts that depend on the switch and the hours, and the lines under them.</summary>
        private void RefreshNight()
        {
            Settings settings = Settings.Instance;
            bool on = settings.NightLightOn;
            _details.IsEnabled = on;
            _details.Opacity = on ? 1 : 0.45;
            _hours.Visibility = _setHours.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            _notes.Children.Clear();
            if (!on) return;

            (int From, int To)? hours = NightLight.ParseHours(settings.NightLightHours);
            DateTime now = DateTime.Now;
            DateTime? change = NightLight.NextChange(now, hours);
            string at = change?.ToString("HH:mm");
            if (NightLight.IsWarm(now, hours))
                Note(change == null ? "Warm now, all day." : $"Warm now, until {at}.");
            else
                Note($"Normal now. Warm from {at}.");

            string advanced = string.Join(", ", _colours.Where(c => c.Advanced).Select(c => c.Name));
            if (advanced.Length > 0) Note($"Left as it is, in HDR or wide colour: {advanced}.");
            string refused = string.Join(", ", NightLightService.Instance?.NotTaken ?? Array.Empty<string>());
            if (refused.Length > 0) Note($"Does not take colour changes: {refused}.");
            Note("Windows' own night light adds to this one.");
        }

        private void Note(string text) => _notes.Children.Add(Muted(text, RodaFonts.NoteSize, new Thickness(14, 4, 14, 4), "RodaBarMuted"));

        /// <summary>The sliders stood still: the settings follow, and the screens show it for a few seconds even outside the warm hours.</summary>
        private void ApplyNight()
        {
            if (!_nightTouched) return;
            _nightTouched = false;
            Settings settings = Settings.Instance;
            bool slid = settings.NightLightWarmth != (int)_warmth.Value || settings.NightLightDim != (int)_dim.Value;
            settings.NightLightWarmth = (int)_warmth.Value;
            settings.NightLightDim = (int)_dim.Value;
            if (_setHours.IsChecked == true) settings.NightLightHours = NightLight.HoursText((int)_from.Value, (int)_to.Value);
            if (slid) NightLightService.Instance?.Preview();
            RefreshNight();
        }

        private static void OpenWindowsPage()
        {
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:nightlight") { UseShellExecute = true }); }
            catch (Exception ex) { ManagedShell.Common.Logging.ShellLogger.Warning("Night light: could not open Windows' Night light settings: " + ex.Message); }
        }
    }
}
