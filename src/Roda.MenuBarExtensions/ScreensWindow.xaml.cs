// Roda addition (25 Dec 2026, card 4276A; screens off and on 4316A). Licensed under the Apache License 2.0, like the rest of this tree.
// The Screens window. Where a screen can stand is ScreenLayout's, the change and its way back are ScreenChange's (both
// Roda.ActionCentre); this file draws the screens and turns drags, keys and choices into the setup that is wanted.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using Microsoft.Win32;
using Roda.ActionCentre;
using Roda.Common;
using Roda.Common.Localization;

namespace Roda.MenuBarExtensions
{
    public partial class ScreensWindow : Window
    {
        private const double MagnetDip = 10, StartOfDragDip = 4;

        private static ScreensWindow _open;

        private readonly IScreenControl _control;
        private readonly ScreenChange _change;
        private readonly Action<string> _saveSets;
        private readonly Dictionary<string, List<ScreenState>> _sets;
        private readonly Dictionary<string, ScreenState> _known = new Dictionary<string, ScreenState>();   // how each screen last stood: Windows does not tell of one that is off
        private readonly DispatcherTimer _clock = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
        private List<LiveScreen> _live = new List<LiveScreen>();
        private List<ScreenState> _now = new List<ScreenState>(), _wanted = new List<ScreenState>();
        private string _chosen;
        private bool _busy, _filling, _closeWhenBack;

        // the drawing: pixels to units, and where the desktop's leftmost and topmost pixel is drawn
        private double _zoom, _left, _top;
        private Point? _pressed;

        public static void ShowOne()
        {
            if (_open == null)
            {
                Settings settings = Settings.Instance;
                _open = new ScreensWindow(new WindowsScreens(), new ScreenChange(), settings.ScreenSets, sets => settings.ScreenSets = sets);
                _open.Closed += (s, e) => _open = null;
                _open.Show();
            }
            _open.Activate();
        }

        internal ScreensWindow(IScreenControl control, ScreenChange change, string sets, Action<string> saveSets)
        {
            _control = control;
            _change = change;
            _sets = ScreenSets.Read(sets);
            foreach (ScreenState s in _sets.Values.SelectMany(set => set).OrderByDescending(s => s.Off)) _known[s.Id] = s;   // the sets where it is on have the last word
            _saveSets = saveSets;
            InitializeComponent();
            this.KeepInWorkArea();
            _clock.Tick += (s, e) => ShowTimeLeft();
            _change.TimeUp += back => Dispatcher.InvokeAsync(() => WentBackAsync(back));
            Loaded += async (s, e) =>
            {
                SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
                await ReadAsync();
            };
            Closed += (s, e) =>
            {
                SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
                _clock.Stop();
            };
        }

        private bool AtRest => !_busy && !_change.Waiting;

        private void OnDisplaySettingsChanged(object sender, EventArgs e) => Dispatcher.InvokeAsync(async () =>
        {
            if (!AtRest)
            {
                WorkAreaFit.Fit(this);   // its own screen may have been pulled out, and Keep and Go back now must be seen
                return;
            }
            List<LiveScreen> screens = await Task.Run(_control.Read);
            // Windows tells of more than the screens here: what has not been tried yet stays as long as they stand as before
            if (AtRest && (screens == null || !ScreenSets.SameSetup(screens.Select(s => s.State), _now) || !ScreenSets.SameScreens(screens.Select(s => s.State), _now))) Show(screens);
        });

        private async Task ReadAsync()
        {
            Show(await Task.Run(_control.Read));
        }

        internal void Show(List<LiveScreen> screens)
        {
            if (screens == null || screens.TrueForAll(s => s.State.Off))
            {
                Line.End("Windows does not say how the screens stand.");
                Refresh();
                return;
            }
            // a screen keeps its number when it goes off or on
            _live = screens.OrderBy(s => _live.FindIndex(l => l.State.Id == s.State.Id) is >= 0 and int at ? at : int.MaxValue).Select(WithKnown).ToList();
            foreach (LiveScreen s in _live) _known[s.State.Id] = s.State;
            _now = ScreenLayout.Stand(_live.Select(s => s.State).ToList());
            _wanted = _now;
            if (!_now.Exists(s => s.Id == _chosen)) _chosen = _now.Find(s => s.IsMain)?.Id;
            Refresh();
        }

        /// <summary>A screen that is off, as it last stood when that is known; its own resolution can still be chosen.</summary>
        private LiveScreen WithKnown(LiveScreen live)
        {
            if (!live.State.Off || !_known.TryGetValue(live.State.Id, out ScreenState known)) return live;
            return new LiveScreen(known with { Name = live.State.Name, Off = true },
                live.Modes.Append(new ScreenMode(known.Width, known.Height, known.Hz)).Distinct().ToList(), known.Scale == 0 ? live.Scales : new List<int> { known.Scale });
        }

        private ScreenState Chosen => _wanted.Find(s => s.Id == _chosen);

        /// <summary>Everything in the window follows what is wanted, what is, and whether a change waits.</summary>
        private void Refresh()
        {
            DrawMap();
            FillChoices();
            Waiting.Visibility = _change.Waiting ? Visibility.Visible : Visibility.Collapsed;
            StaysOff.Visibility = _now.Exists(s => s.Off) ? Visibility.Visible : Visibility.Collapsed;
            Choices.Visibility = Hint.Visibility = _change.Waiting ? Visibility.Collapsed : Visibility.Visible;
            Choices.IsEnabled = Map.IsEnabled = AtRest && _wanted.Count > 0;
            _clock.IsEnabled = _change.Waiting;
            ShowTimeLeft();
        }

        // ---- the screens ----

        private void Map_SizeChanged(object sender, SizeChangedEventArgs e) => DrawMap();

        private void DrawMap()
        {
            bool hadKeyboard = Map.IsKeyboardFocusWithin;
            _pressed = null;
            Map.Children.Clear();
            if (_wanted.Count == 0 || Map.ActualWidth == 0) return;
            double minX = _wanted.Min(s => s.X), minY = _wanted.Min(s => s.Y);
            double width = _wanted.Max(s => s.Right) - minX, height = _wanted.Max(s => s.Bottom) - minY;
            _zoom = Math.Min(Map.ActualWidth * 0.8 / width, Map.ActualHeight * 0.8 / height);   // the rest is room to drag to
            _left = (Map.ActualWidth - width * _zoom) / 2 - minX * _zoom;
            _top = (Map.ActualHeight - height * _zoom) / 2 - minY * _zoom;
            for (int i = 0; i < _wanted.Count; i++)
            {
                RadioButton tile = Tile(_wanted[i], i + 1);
                Map.Children.Add(tile);
                if (hadKeyboard && tile.IsChecked == true) tile.Focus();
            }
        }

        private RadioButton Tile(ScreenState screen, int number)
        {
            var words = new StackPanel();
            words.Children.Add(new TextBlock { Text = number.ToString(), FontSize = 28, HorizontalAlignment = HorizontalAlignment.Center });
            string shown = AutoTranslate.Text(screen.Name) + (screen.Off ? ", " + AutoTranslate.Text("off") : "");
            words.Children.Add(new TextBlock { Text = shown, TextTrimming = TextTrimming.CharacterEllipsis, HorizontalAlignment = HorizontalAlignment.Center });
            if (screen.IsMain) words.Children.Add(new TextBlock { Text = AutoTranslate.Text("Main screen"), Opacity = 0.7, TextTrimming = TextTrimming.CharacterEllipsis, HorizontalAlignment = HorizontalAlignment.Center });
            var tile = new RadioButton { Style = (Style)Resources["ScreenTile"], Content = words, Width = screen.Width * _zoom, Height = screen.Height * _zoom, IsChecked = screen.Id == _chosen, Opacity = screen.Off ? 0.5 : 1 };
            string name = $"{number}, {shown}, {screen.Width} × {screen.Height}";
            AutomationProperties.SetName(tile, screen.IsMain ? $"{name}, {AutoTranslate.Text("Main screen")}" : name);
            Canvas.SetLeft(tile, _left + screen.X * _zoom);
            Canvas.SetTop(tile, _top + screen.Y * _zoom);
            tile.Checked += (s, e) => Choose(screen.Id);
            tile.PreviewKeyDown += Tile_PreviewKeyDown;
            tile.PreviewMouseLeftButtonDown += (s, e) =>
            {
                e.Handled = true;   // the tile takes the mouse itself: a button would keep it for a click
                tile.IsChecked = true;
                tile.Focus();
                Panel.SetZIndex(tile, 1);
                _pressed = e.GetPosition(Map);
                tile.CaptureMouse();
            };
            tile.PreviewMouseMove += (s, e) =>
            {
                if (_pressed is not Point from || !tile.IsMouseCaptured) return;
                Vector moved = e.GetPosition(Map) - from;
                Canvas.SetLeft(tile, _left + screen.X * _zoom + moved.X);
                Canvas.SetTop(tile, _top + screen.Y * _zoom + moved.Y);
            };
            tile.PreviewMouseLeftButtonUp += (s, e) =>
            {
                if (_pressed is not Point from) return;
                e.Handled = true;
                _pressed = null;
                Vector moved = e.GetPosition(Map) - from;
                tile.ReleaseMouseCapture();
                if (moved.Length < StartOfDragDip) DrawMap();
                else Want(ScreenLayout.Drop(_wanted, screen.Id, screen.X + (int)(moved.X / _zoom), screen.Y + (int)(moved.Y / _zoom), (int)(MagnetDip / _zoom)));
            };
            tile.LostMouseCapture += (s, e) =>
            {
                if (_pressed != null) DrawMap();   // another window took the mouse: the screen goes back to its place
            };
            return tile;
        }

        private void Tile_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            (int right, int down) = e.Key switch { Key.Left => (-1, 0), Key.Right => (1, 0), Key.Up => (0, -1), Key.Down => (0, 1), _ => (0, 0) };
            if (right == 0 && down == 0) return;
            e.Handled = true;
            Want(ScreenLayout.Nudge(_wanted, _chosen, right, down));
        }

        private void Choose(string id)
        {
            _chosen = id;
            FillChoices();
        }

        private void Want(List<ScreenState> wanted)
        {
            _wanted = wanted;
            Line.End("");
            Refresh();
        }

        // ---- the chosen screen ----

        private void FillChoices()
        {
            if (Chosen is not { } chosen) return;
            LiveScreen live = _live.Find(s => s.State.Id == chosen.Id);
            _filling = true;
            ChosenName.Text = $"{_wanted.IndexOf(chosen) + 1}  {AutoTranslate.Text(chosen.Name)}";
            UseText.Text = AutoTranslate.Text($"{AutoTranslate.Text(chosen.Name)} is in use");
            bool last = !chosen.Off && _wanted.Count(s => !s.Off) == 1;
            UseSwitch.IsChecked = !chosen.Off;
            UseSwitch.IsEnabled = !last && !live.Shared;
            UseSwitch.ToolTip = last ? "The last screen that is on cannot be switched off" : live.Shared ? "Two screens that show the same picture are switched off in Windows' own page" : null;
            Fill(Resolution, live.Modes.Select(m => (m.Width, m.Height)).Distinct().OrderByDescending(m => m.Width * m.Height), m => $"{m.Width} × {m.Height}", (chosen.Width, chosen.Height));
            Fill(Rate, RatesFor(live, chosen.Width, chosen.Height), hz => $"{hz} Hz", chosen.Hz);
            Fill(ScaleBox, live.Scales, percent => $"{percent} %", chosen.Scale);
            Resolution.IsEnabled &= !chosen.Off;
            Rate.IsEnabled &= !chosen.Off;
            ScaleBox.IsEnabled &= !chosen.Off;
            HdrSwitch.IsEnabled = !chosen.Off;
            HdrSwitch.IsChecked = chosen.Hdr == true;
            NoHdr.Text = live.State.Off ? "Not known while the screen is off" : "Not on this screen";
            HdrSwitch.Visibility = chosen.Hdr != null ? Visibility.Visible : Visibility.Collapsed;
            NoHdr.Visibility = chosen.Hdr == null ? Visibility.Visible : Visibility.Collapsed;
            MainButton.IsEnabled = !chosen.IsMain && !chosen.Off;
            bool changed = !ScreenSets.SameSetup(_wanted, _now);
            TryButton.IsEnabled = changed;
            SaveAs.IsEnabled = !changed;   // a set holds what has been seen to work
            FillSets();
            _filling = false;
        }

        private static IEnumerable<int> RatesFor(LiveScreen live, int width, int height) =>
            live.Modes.Where(m => m.Width == width && m.Height == height).Select(m => m.Hz).Distinct().OrderByDescending(hz => hz);

        private static void Fill<T>(ComboBox box, IEnumerable<T> values, Func<T, string> text, T chosen)
        {
            box.Items.Clear();
            foreach (T value in values)
                box.Items.Add(new ComboBoxItem { Content = text(value), Tag = value, IsSelected = value.Equals(chosen) });
            box.IsEnabled = box.Items.Count > 0;
        }

        private void Resolution_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (_filling || Resolution.SelectedItem is not ComboBoxItem { Tag: (int width, int height) }) return;
            int hz = RatesFor(_live.Find(s => s.State.Id == _chosen), width, height).MinBy(rate => Math.Abs(rate - Chosen.Hz));
            Want(ScreenLayout.Resize(_wanted, _chosen, new ScreenMode(width, height, hz)));
        }

        private void Rate_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (!_filling && Rate.SelectedItem is ComboBoxItem { Tag: int hz }) WantChosen(Chosen with { Hz = hz });
        }

        private void Scale_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (!_filling && ScaleBox.SelectedItem is ComboBoxItem { Tag: int percent }) WantChosen(Chosen with { Scale = percent });
        }

        private void Hdr_Changed(object sender, RoutedEventArgs e)
        {
            if (!_filling) WantChosen(Chosen with { Hdr = HdrSwitch.IsChecked == true });
        }

        private void WantChosen(ScreenState chosen) => Want(_wanted.Select(s => s.Id == chosen.Id ? chosen : s).ToList());

        private void Use_Changed(object sender, RoutedEventArgs e)
        {
            if (!_filling) Want(ScreenLayout.Switch(_wanted, _chosen, UseSwitch.IsChecked == true));
        }

        private void Main_Click(object sender, RoutedEventArgs e) => Want(ScreenLayout.MakeMain(_wanted, _chosen));

        // ---- the saved sets ----

        private void FillSets()
        {
            Sets.Children.Clear();
            foreach (string name in ScreenSets.Names)
            {
                bool saved = _sets.TryGetValue(name, out List<ScreenState> set), inUse = saved && ScreenSets.SameSetup(set, _now);
                var button = new Button { Content = name, MinWidth = 72, Margin = new Thickness(0, 0, 6, 0), IsEnabled = saved, ToolTip = inUse ? "In use" : saved ? "Puts the screens as they were when it was saved" : "Nothing is saved here yet" };
                ToolTipService.SetShowOnDisabled(button, true);
                if (inUse) button.SetResourceReference(StyleProperty, "RodaButtonHot");
                button.Click += async (s, e) => await UseAsync(name, set);
                Sets.Children.Add(button);
            }
        }

        private async Task UseAsync(string name, List<ScreenState> set)
        {
            string shown = AutoTranslate.Text(name);
            string away = Names(ScreenSets.Missing(set, _now)), extra = Names(ScreenSets.Unknown(set, _now));
            if (away.Length > 0) Line.End($"{shown} was saved with a screen that is not connected now: {away}. Nothing was changed.");
            else if (extra.Length > 0) Line.End($"{shown} was saved without a screen that is in use now: {extra}. Nothing was changed.");
            else if (ScreenSets.SameSetup(set, _now)) Want(_now);
            else await TryAsync(set);
        }

        private static string Names(IEnumerable<ScreenState> screens) => string.Join(", ", screens.Select(s => AutoTranslate.Text(s.Name)));

        private void SaveAs_Click(object sender, RoutedEventArgs e)
        {
            var menu = new ContextMenu { PlacementTarget = SaveAs, Placement = PlacementMode.Bottom };
            foreach (string name in ScreenSets.Names)
            {
                string shown = AutoTranslate.Text(name);
                var item = new MenuItem { Header = _sets.ContainsKey(name) ? $"{shown}, in place of the saved one" : shown };
                item.Click += (s, a) => Save(name);
                menu.Items.Add(item);
            }
            menu.IsOpen = true;
        }

        private void Save(string name)
        {
            _sets[name] = _wanted;   // the same setup as now, with those that are off where the person put them
            _saveSets(ScreenSets.Text(_sets));
            FillSets();
            Line.End($"Saved as {AutoTranslate.Text(name)}.");
        }

        // ---- the change ----

        private async void Try_Click(object sender, RoutedEventArgs e) => await TryAsync(_wanted);

        private async Task TryAsync(List<ScreenState> wanted)
        {
            foreach (ScreenState s in wanted.Where(s => s.Off)) _known[s.Id] = s;   // it stays where it is drawn now
            string words = await WorkAsync("Changing the screens...", () => _change.Try(wanted));
            Line.End(words);
            if (!_change.Waiting) return;
            WorkAreaFit.Fit(this);   // the screen it stood on may be smaller now, or stand elsewhere
            Activate();
            BackNow.Focus();   // not Keep: a key pressed blindly must not keep a picture nobody can see
        }

        private void ShowTimeLeft() => TimeLeft.Text = $"{Math.Ceiling(_change.Left.TotalSeconds)} s";

        private async void Keep_Click(object sender, RoutedEventArgs e)
        {
            Line.End(await WorkAsync("Keeping the screens like this...", _change.Keep));
        }

        private async void Back_Click(object sender, RoutedEventArgs e) => await BackAsync();

        private async Task BackAsync()
        {
            WayBack back = await WorkAsync("Putting the screens back...", _change.GoBack);
            if (back != WayBack.Nothing) await WentBackAsync(back);
            else if (_closeWhenBack) Close();   // the time ran out, or Windows had not taken the change
        }

        private async Task WentBackAsync(WayBack back)
        {
            if (back == WayBack.NotYet)   // the change tries again, and tells
            {
                if (!_busy) Line.End(ScreenChange.Words(back));
                return;
            }
            if (!_busy) await ReadAsync();
            WorkAreaFit.Fit(this);
            Line.End(ScreenChange.Words(back));
            if (_closeWhenBack && back == WayBack.Back) Close();
            _closeWhenBack = false;
        }

        /// <summary>The work off the UI thread, with the wheel and the time; then the screens are read again.</summary>
        private async Task<T> WorkAsync<T>(string words, Func<T> work)
        {
            _busy = true;
            Refresh();
            Line.Begin(words);
            T answer = await Task.Run(work);
            List<LiveScreen> screens = await Task.Run(_control.Read);
            _busy = false;
            Line.End("");
            Show(screens);
            return answer;
        }

        // Escape is Go back while a change is made or waits, and Close otherwise
        private async void Window_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Escape || AtRest) return;
            e.Handled = true;
            await BackAsync();
        }

        private async void Window_Closing(object sender, CancelEventArgs e)
        {
            if (AtRest) return;
            e.Cancel = true;
            _closeWhenBack = true;
            await BackAsync();
        }

        private void Close_Click(object sender, RoutedEventArgs e) => Close();
    }
}
