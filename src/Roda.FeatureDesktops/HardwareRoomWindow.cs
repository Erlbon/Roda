// Roda addition (new file, 27 Dec 2026, cards 1967B, 1968A). Licensed under the Apache License 2.0.
// The Hardware room's window: a tile for each reading picked, with a large number, a small graph of the last five minutes and
// a colour as a limit comes near. A line at the bottom offers what is missing for more readings: Spoke-Sincere, the helper
// with administrator rights, the sensor driver. The rules are in HardwareRoom.cs. Reads only while it can be seen. Not in RodaPE.

#if !RODAPE
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using Roda.Common;
using Roda.Common.Loading;
using Roda.Common.Localization;

namespace Roda.FeatureDesktops
{
    public sealed class HardwareRoomWindow : Window
    {
        /// <summary>Installs the sensor driver PawnIO, with the programs' progress window. Set by Program.</summary>
        public static Func<Task> InstallSensorDriver { get; set; }

        private readonly Settings _settings;
        private readonly Func<bool, Task<SensorAnswer>> _ask;
        private readonly DispatcherTimer _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(HardwareRules.SecondsBetween) };
        private readonly WrapPanel _tiles = new WrapPanel { Margin = new Thickness(10) };
        private readonly WaitLine _wait = new WaitLine { Margin = new Thickness(16) };
        private readonly TextBlock _offer = new TextBlock { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
        private readonly Button _offerButton = new Button { Padding = new Thickness(12, 3, 12, 3), Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        private readonly DockPanel _offerLine = new DockPanel { Margin = new Thickness(16, 6, 16, 10), Visibility = Visibility.Collapsed };
        private readonly Button _choose = new Button { Content = "Choose readings...", Padding = new Thickness(12, 3, 12, 3), Margin = new Thickness(16, 10, 16, 0), HorizontalAlignment = HorizontalAlignment.Left, IsEnabled = false };
        private readonly Dictionary<string, Queue<double>> _history = new Dictionary<string, Queue<double>>();
        private SensorAnswer _answer;
        private Func<Task<string>> _offered;
        private bool _asking, _working, _read;

        public HardwareRoomWindow(Settings settings, Func<bool, Task<SensorAnswer>> ask = null)
        {
            _settings = settings;
            _ask = ask ?? SincereClient.AskAsync;
            Title = "Hardware";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowActivated = false;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Width = 800;
            Height = 600;
            FontFamily = RodaFonts.Text;
            SetResourceReference(BackgroundProperty, "MenuBarBackground");
            SetResourceReference(ForegroundProperty, "RodaBarText");
            ButtonLook.Use(this);

            DockPanel.SetDock(_offerButton, Dock.Right);
            _offerLine.Children.Add(_offerButton);
            _offerLine.Children.Add(_offer);
            _offerButton.Click += async (s, e) => await Do(_offered);
            _choose.Click += (s, e) => new HardwarePicker(_answer.Readings, _settings, ShowTiles) { Owner = this }.Show();

            var root = new DockPanel();
            DockPanel.SetDock(_choose, Dock.Top);
            DockPanel.SetDock(_offerLine, Dock.Bottom);
            DockPanel.SetDock(_wait, Dock.Bottom);
            root.Children.Add(_choose);
            root.Children.Add(_offerLine);
            root.Children.Add(_wait);
            root.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _tiles });
            Content = root;

            _wait.Begin("Reading the sensors");
            _timer.Tick += async (s, e) => await Read();
            IsVisibleChanged += async (s, e) => { _timer.IsEnabled = IsVisible; if (IsVisible) await Read(); };
            FeatureDesktopHost.PartsChanged += OnPartsChanged;
            Closed += (s, e) => { _timer.Stop(); FeatureDesktopHost.PartsChanged -= OnPartsChanged; };
        }

        private void OnPartsChanged() => Dispatcher.BeginInvoke(new Action(async () => await Read()));

        internal async Task Read()
        {
            if (_asking || WinApi.IsCloaked(new WindowInteropHelper(this).Handle)) return;   // cloaked: on a desktop that is not shown
            _asking = true;
            try { _answer = await _ask(false); }
            finally { _asking = false; }
            foreach (SensorReading r in _answer?.Readings ?? Array.Empty<SensorReading>())
            {
                if (r.Value is not double value) continue;
                if (!_history.TryGetValue(r.Key, out Queue<double> values)) _history[r.Key] = values = new Queue<double>();
                values.Enqueue(value);
                if (values.Count > HardwareRules.History) values.Dequeue();
            }
            if (_answer != null)   // a reading that is away begins a new graph when it comes back
                foreach (string away in _history.Keys.Except(_answer.Readings.Where(r => r.Value != null).Select(r => r.Key)).ToList()) _history.Remove(away);
            if (!_read) EndWait("");
            _read = true;
            _choose.IsEnabled = _answer != null;
            ShowTiles();
            ShowOffer();
        }

        private void ShowTiles()
        {
            IReadOnlyList<SensorReading> shown = _answer == null ? Array.Empty<SensorReading>() : HardwareRules.Shown(HardwareRules.Picked(_settings.HardwareReadings), _answer.Readings);
            while (_tiles.Children.Count > shown.Count) _tiles.Children.RemoveAt(shown.Count);
            while (_tiles.Children.Count < shown.Count) _tiles.Children.Add(new HardwareTile());
            for (int i = 0; i < shown.Count; i++)
                ((HardwareTile)_tiles.Children[i]).Show(shown[i], _history.TryGetValue(shown[i].Key, out Queue<double> values) ? values : new Queue<double>());
        }

        /// <summary>The one thing that would give more readings now, if any.</summary>
        private void ShowOffer()
        {
            if (_working) return;
            if (SincereClient.Exe == null)
                Offer("Spoke-Sincere reads the sensors. It is not on this PC.", "Get Spoke-Sincere...", GetSincere);
            else if (SincereClient.TooOld)
                Offer("This Spoke-Sincere is too old to give Roda its readings.", "Update Spoke-Sincere...", GetSincere);
            else if (_answer == null)
                Offer("Spoke-Sincere does not answer.", null, null);
            else if (!_answer.Admin)
                Offer("Windows gives Roda only some of the sensors. A helper with administrator rights reads the rest.", "Turn on all the sensors", TurnOnHelper);
            else if (_answer.Driver == null)
                Offer("The processor's and the mainboard's sensors need PawnIO, a small driver made by others.", "Install the sensor driver", InstallDriver);
            else if (SincereClient.HelperIsOlder)
                Offer("The helper that reads the sensors is of another version than Spoke-Sincere.", "Renew the helper", RenewHelper);
            else
                Offer("", null, null);
        }

        private void Offer(string text, string button, Func<Task<string>> act)
        {
            _offerLine.Visibility = text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            _offer.Text = text;
            _offerButton.Content = button;
            _offerButton.Visibility = button == null ? Visibility.Collapsed : Visibility.Visible;
            _offered = act;
        }

        private static Task<string> GetSincere()
        {
            FeatureDesktopHost.GetPart(SincereClient.PartId);
            return Task.FromResult("");
        }

        private static async Task<string> InstallDriver()
        {
            await InstallSensorDriver();
            return "";
        }

        private Task<string> TurnOnHelper() => ChangeHelper("Turning on all the sensors. Windows asks for administrator rights first.", "The helper was not turned on:", SincereClient.TurnOnHelperAsync);

        private Task<string> RenewHelper() => ChangeHelper("Renewing the helper. Windows asks for administrator rights first.", "The helper was not renewed:", SincereClient.TurnOnHelperAsync);

        /// <summary>From the room's menu.</summary>
        internal Task TurnOffHelper() => Do(() => ChangeHelper("Turning off the sensor helper. Windows asks for administrator rights first.", "The helper was not turned off:", SincereClient.TurnOffHelperAsync));

        private async Task<string> ChangeHelper(string wait, string failed, Func<Task<string>> change)
        {
            BeginWait(wait);
            string problem = await change();
            return problem == null ? "" : AutoTranslate.Text(failed) + " " + problem;
        }

        private void BeginWait(string text)
        {
            _wait.Visibility = Visibility.Visible;
            _wait.Begin(text);
        }

        private void EndWait(string text)
        {
            _wait.End(text);
            _wait.Visibility = text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        }

        /// <summary>One step, which returns the words to leave standing. What is offered next comes from readings asked for after it.</summary>
        internal async Task Do(Func<Task<string>> step)
        {
            if (_working) return;
            _working = true;
            _offerLine.Visibility = Visibility.Collapsed;
            string words = "";
            try
            {
                words = await step();
                BeginWait("Reading the sensors");
                while (_asking) await Task.Delay(100);
                await Read();
            }
            finally
            {
                _working = false;
                EndWait(words);
            }
            ShowOffer();
        }
    }

    /// <summary>One reading: its name, a large number, the graph, and which part it is of.</summary>
    internal sealed class HardwareTile : DecoBorder
    {
        private readonly TextBlock _name = Words(RodaFonts.MediumSize), _part = Words(RodaFonts.SmallSize), _unit = Words(RodaFonts.LargeSize);
        private readonly TextBlock _number = new TextBlock { FontSize = RodaFonts.LargeTitleSize };
        private readonly TextBlock _heat = new TextBlock { FontSize = RodaFonts.SmallSize, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        private readonly Sparkline _graph = new Sparkline(HardwareRules.History) { Height = 40, Margin = new Thickness(0, 4, 0, 4) };

        public HardwareTile()
        {
            Width = 210;
            Margin = new Thickness(6);
            Padding = new Thickness(12, 8, 12, 8);
            BorderThickness = new Thickness(1);
            _unit.Margin = new Thickness(5, 0, 0, 5);
            _unit.VerticalAlignment = VerticalAlignment.Bottom;
            _part.Opacity = 0.7;
            foreach (TextBlock given in new[] { _name, _part, _number, _unit }) AutoTranslate.SetKeep(given, true);   // the sensor's own names

            var value = new DockPanel();
            value.Children.Add(_number);
            value.Children.Add(_unit);
            value.Children.Add(_heat);
            var rows = new StackPanel();
            rows.Children.Add(_name);
            rows.Children.Add(value);
            rows.Children.Add(_graph);
            rows.Children.Add(_part);
            Child = rows;
        }

        private static TextBlock Words(double size) => new TextBlock { FontSize = size, TextTrimming = TextTrimming.CharacterEllipsis };

        public void Show(SensorReading r, IReadOnlyCollection<double> history)
        {
            Heat heat = HardwareRules.HeatOf(r);
            string ink = heat switch { Heat.Over => "SettingsBad", Heat.Near => "SettingsWarning", _ => "RodaBarText" };
            _name.Text = r.Name;
            _name.ToolTip = r.Name;
            _part.Text = r.Hardware;
            _part.ToolTip = r.Hardware;
            _number.Text = HardwareRules.NumberOf(r);
            _unit.Text = r.Value == null ? "" : HardwareRules.UnitOf(r.Kind);
            _heat.Text = heat switch { Heat.Over => "Too high", Heat.Near => "Near its limit", _ => "" };
            foreach (TextBlock t in new[] { _number, _unit, _heat }) t.SetResourceReference(TextBlock.ForegroundProperty, ink);
            _graph.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty, ink);
            SetResourceReference(BorderBrushProperty, heat == Heat.Fine ? "RodaBarLine" : ink);
            _graph.Values = HardwareRules.Heights(r.Kind, history);
            AutomationProperties.SetName(this, $"{r.Name}, {r.Hardware}: {_number.Text} {_unit.Text}");
        }
    }

    /// <summary>All the readings of this PC, part by part, with a tick for each that has a tile, also for a tile whose reading is away.
    /// A tick counts at once.</summary>
    internal sealed class HardwarePicker : Window
    {
        public HardwarePicker(IReadOnlyList<SensorReading> all, Settings settings, Action changed)
        {
            Title = "Choose readings";
            SetResourceReference(StyleProperty, "RodaDialogWindow");
            Width = 460;
            Height = 560;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ShowInTaskbar = false;

            var list = new StackPanel { Margin = new Thickness(14) };
            IReadOnlyList<SensorReading> tiles = HardwareRules.Shown(HardwareRules.Picked(settings.HardwareReadings), all);
            HashSet<string> shown = tiles.Select(r => r.Key).ToHashSet();
            foreach (IGrouping<string, SensorReading> part in all.Where(HardwareRules.CanBeATile).Concat(tiles.Except(all)).GroupBy(r => r.Hardware))
            {
                var heading = new TextBlock { Text = part.Key, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 10, 0, 4) };
                AutoTranslate.SetKeep(heading, true);
                list.Children.Add(heading);
                foreach (SensorReading r in part)
                {
                    var words = new TextBlock { Text = $"{r.Name}   {HardwareRules.NumberOf(r)} {(r.Value == null ? "" : HardwareRules.UnitOf(r.Kind))}" };
                    AutoTranslate.SetKeep(words, true);
                    var tick = new CheckBox { Content = words, IsChecked = shown.Contains(r.Key), Margin = new Thickness(8, 2, 0, 2) };
                    void Pick(object s, RoutedEventArgs e)
                    {
                        List<PickedSensor> picked = HardwareRules.Picked(settings.HardwareReadings) ?? HardwareRules.Suggested(all).Select(PickedSensor.Of).ToList();
                        if (tick.IsChecked == true) picked.Add(PickedSensor.Of(r));
                        else picked.RemoveAll(p => p.Key == r.Key);
                        settings.HardwareReadings = System.Text.Json.JsonSerializer.Serialize(picked);
                        changed();
                    }
                    tick.Checked += Pick;
                    tick.Unchecked += Pick;
                    list.Children.Add(tick);
                }
            }
            var close = new Button { Content = "Close", IsCancel = true, MinWidth = 80, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(14) };
            close.Click += (s, e) => Close();
            var root = new DockPanel();
            DockPanel.SetDock(close, Dock.Bottom);
            root.Children.Add(close);
            root.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = list });
            Content = root;
        }
    }
}
#endif
