// Roda addition (new file, 23 Dec 2026, cards 4224-4226). Licensed under the Apache License 2.0.
// The player in the Games room: a ScummVM game's music and sound effects in the big space above the game (4224A), with a
// switch between the two (4225A) and a tick on each track (4226A). It shows what GameMusic plays. Never in RodaPE.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Roda.Common;
using Roda.Common.Localization;

namespace Roda.FeatureDesktops.Games
{
    /// <summary>What the player asks the host for.</summary>
    public sealed class GameMusicSource
    {
        public GameMusic Player { get; init; }

        /// <summary>A game's sounds, read on another thread.</summary>
        public Func<GameEntry, IReadOnlyList<GameSound>> Sounds { get; init; }

        /// <summary>The first part music written as notes still lacks (its id and name), or null when it can play.</summary>
        public Func<(string Id, string Name)?> MissingPart { get; init; }

        public Action<string> GetPart { get; init; }

        /// <summary>The person's own name for a sound, or null.</summary>
        public Func<GameEntry, GameSound, string> NameOf { get; init; }

        /// <summary>Keeps the person's own name; an empty one gives the game's back.</summary>
        public Action<GameEntry, GameSound, string> Rename { get; init; }

        public Func<GameEntry, GameSound, bool> Skipped { get; init; }
        public Action<GameEntry, GameSound, bool> Skip { get; init; }
    }

    public sealed class GameMusicView : DecoBorder
    {
        private const string PencilIcon = "M3,13 L4,10 L11,3 L13,5 L6,12 Z M10,4 L12,6";
        private const double WedgeWidth = 96, WedgeLow = 6, WedgeHigh = 28;

        private readonly GameMusicSource _source;
        private readonly GameEntry _game;
        private readonly StackPanel _rows = new StackPanel();
        private readonly ScrollViewer _scroll;
        private readonly Button _music, _effects, _play;
        private readonly Path _playIcon = Icon(PlayerIcons.Play);
        private readonly TextBlock _now = Words(), _time = Words();
        private readonly Slider _progress = new Slider { Height = 8, Maximum = 1, SmallChange = 0.05, LargeChange = 0.1, Margin = new Thickness(0, 4, 0, 0), Cursor = Cursors.Hand };
        private readonly DockPanel _note = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
        private readonly Wedge _wedge = new Wedge(percent => SpeakerVolume.Set(percent)) { Margin = new Thickness(12, 0, 0, 0), Cursor = Cursors.Hand, ToolTip = "Volume" };
        private readonly DispatcherTimer _tick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        private readonly Dictionary<GameSound, Button> _lines = new Dictionary<GameSound, Button>();
        private IReadOnlyList<GameSound> _sounds = Array.Empty<GameSound>();
        private GameSound _shown;
        private bool _showEffects, _unreadable, _showing;

        public GameMusicView(GameMusicSource source, GameEntry game)
        {
            _source = source;
            _game = game;
            CornerRadius = new CornerRadius(8);
            BorderThickness = new Thickness(1);
            Padding = new Thickness(14, 10, 14, 12);
            Margin = new Thickness(24, 60, 24, 20);   // under the room's own switch, which lies over the corner
            SetResourceReference(BackgroundProperty, "RodaBarPanel");
            SetResourceReference(BorderBrushProperty, "RodaBarLine");

            var title = Words(RodaFonts.MediumTitleSize);
            title.Text = game.Name;
            AutoTranslate.SetKeep(title, true);
            AutoTranslate.SetKeep(_now, true);
            title.FontWeight = FontWeights.SemiBold;
            title.TextTrimming = TextTrimming.CharacterEllipsis;
            _music = Segment("Music", () => ShowKind(false));
            _effects = Segment("Effects", () => ShowKind(true));
            var head = new DockPanel();
            foreach (Button b in new[] { _effects, _music })
            {
                DockPanel.SetDock(b, Dock.Right);
                head.Children.Add(b);
            }
            head.Children.Add(title);
            var headBox = new DecoBorder { Child = head, Padding = new Thickness(0, 0, 0, 10), BorderThickness = new Thickness(0, 0, 0, 1), RuleEdge = Dock.Bottom };
            headBox.SetResourceReference(BorderBrushProperty, "RodaBarLine");
            headBox.SetResourceReference(RuleProperty, "RodaBarLine");

            _scroll = new ScrollViewer { Content = _rows, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false };
            var list = new DecoBorder { Child = _scroll, BorderThickness = new Thickness(1), Margin = new Thickness(0, 10, 0, 0) };
            list.SetResourceReference(BackgroundProperty, "RodaBarDial");
            list.SetResourceReference(BorderBrushProperty, "RodaBarLine");

            _play = Pressed(_playIcon, "Play", PlayOrPause);
            var transport = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
            foreach (Button b in new[] { Pressed(Icon(PlayerIcons.Previous), "Previous", () => Step(-1)), _play, Pressed(Icon(PlayerIcons.Next), "Next", () => Step(1)) }) transport.Children.Add(b);
            DockPanel.SetDock(_wedge, Dock.Right);
            transport.Children.Add(_wedge);
            transport.Children.Add(Display());
            _wedge.PreviewMouseLeftButtonDown += (s, e) => { _wedge.CaptureMouse(); SetVolume(e); };   // the slider takes the press itself and marks it handled
            _wedge.MouseMove += (s, e) => { if (_wedge.IsMouseCaptured) SetVolume(e); };
            _wedge.MouseLeftButtonUp += (s, e) => _wedge.ReleaseMouseCapture();
            _progress.ValueChanged += (s, e) => { if (!_showing) _source.Player.Position = _source.Player.Length * e.NewValue; };   // a click, a key or a screen reader's command
            System.Windows.Automation.AutomationProperties.SetName(_progress, AutoTranslate.Text("Position"));
            System.Windows.Automation.AutomationProperties.SetName(_wedge, AutoTranslate.Text("Volume"));

            var all = new DockPanel();
            DockPanel.SetDock(headBox, Dock.Top);
            DockPanel.SetDock(transport, Dock.Bottom);
            DockPanel.SetDock(_note, Dock.Bottom);
            all.Children.Add(headBox);
            all.Children.Add(transport);
            all.Children.Add(_note);
            all.Children.Add(list);
            Child = all;

            _tick.Tick += (s, e) => { ShowTime(); if (_wedge.IsVisible) ShowVolume(); };   // with no speaker it is not asked for all the time
            // each game picked takes the player out and puts it back; Loaded can then come twice
            Loaded += (s, e) => { _source.Player.Changed -= ShowPlaying; _source.Player.Changed += ShowPlaying; _tick.Start(); ShowPlaying(); };
            Unloaded += (s, e) => { _source.Player.Changed -= ShowPlaying; _tick.Stop(); };
            Read();
        }

        private async void Read()
        {
            try { _sounds = await System.Threading.Tasks.Task.Run(() => _source.Sounds(_game)); }
            catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception or System.Text.Json.JsonException)
            {
                ManagedShell.Common.Logging.ShellLogger.Warning($"Games: the sounds of {_game.Name} could not be read: {e.Message}");
                _unreadable = true;
            }
            ShowKind(_source.Player.Game?.Path == _game.Path && !_source.Player.Sound.Music);
        }

        private List<GameSound> Kind => _sounds.Where(s => s.Music != _showEffects).ToList();

        private void ShowKind(bool effects)
        {
            _showEffects = effects;
            _music.Tag = effects ? null : "sel";
            _effects.Tag = effects ? "sel" : null;
            _rows.Children.Clear();
            _lines.Clear();
            foreach (GameSound s in Kind) _rows.Children.Add(Row(s));
            _scroll.ScrollToTop();
            _shown = null;
            ShowPlaying();
        }

        private UIElement Row(GameSound sound)
        {
            var row = new DockPanel { Margin = new Thickness(6, 1, 6, 1) };
            if (sound.Music)
            {
                var tick = new CheckBox { IsChecked = !_source.Skipped(_game, sound), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 6, 0), ToolTip = "Play this track in the list" };
                tick.SetResourceReference(StyleProperty, "RodaCheckBox");
                RoutedEventHandler tickChanged = (s, e) => _source.Skip(_game, sound, tick.IsChecked != true);   // not Click: a screen reader's toggle raises none
                tick.Checked += tickChanged;
                tick.Unchecked += tickChanged;
                row.Children.Add(tick);
            }
            var pencil = new Button { Content = Icon(PencilIcon, "RodaIconInk"), Width = 28, Height = 26, ToolTip = "Rename" };
            pencil.SetResourceReference(StyleProperty, "RodaIconButton");
            DockPanel.SetDock(pencil, Dock.Right);
            row.Children.Add(pencil);

            var name = Words();
            AutoTranslate.SetKeep(name, true);
            var time = Words();
            time.Text = sound.Seconds is double seconds ? Time(TimeSpan.FromSeconds(seconds)) : "";
            time.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarMuted");
            DockPanel.SetDock(time, Dock.Right);
            var words = new DockPanel();
            words.Children.Add(time);
            words.Children.Add(name);
            Button line = Segment(words, () => Play(sound));
            line.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            line.Margin = new Thickness(0);
            _lines[sound] = line;
            row.Children.Add(line);
            void ShowName()
            {
                name.Text = NameOf(sound);
                AccessibleNames.Say(line, NameOf(sound), time);
            }
            ShowName();
            pencil.Click += (s, e) => EditName(row, line, sound, name, ShowName);
            return row;
        }

        /// <summary>The pencil: the name becomes a box. Enter or leaving it keeps the name, Escape does not.</summary>
        private void EditName(DockPanel row, Button line, GameSound sound, TextBlock name, Action showName)
        {
            var box = new TextBox { Text = name.Text };
            box.SetResourceReference(StyleProperty, "RodaTextBox");
            bool done = false;
            void Done(bool keep)
            {
                if (done) return;
                done = true;
                if (keep && box.Text.Trim() != name.Text) _source.Rename(_game, sound, box.Text.Trim());
                showName();
                row.Children.Remove(box);
                row.Children.Add(line);
                ShowPlaying();
            }
            box.LostKeyboardFocus += (s, e) => Done(true);
            box.KeyDown += (s, e) =>
            {
                if (e.Key is not (Key.Enter or Key.Escape)) return;
                e.Handled = true;
                Done(e.Key == Key.Enter);
            };
            row.Children.Remove(line);
            row.Children.Add(box);
            box.Focus();
            box.SelectAll();
        }

        private string NameOf(GameSound s) => NameOf(_game, s);

        private string NameOf(GameEntry game, GameSound s) => _source.NameOf(game, s) ?? s.Name
            ?? string.Format(CultureInfo.InvariantCulture, AutoTranslate.Text(s.Music ? "Track {0}" : "Sound {0}"), s.Number);

        private void Play(GameSound sound)
        {
            if (sound.Midi && _source.MissingPart() is (string id, _)) { _source.GetPart(id); return; }
            _source.Player.Play(_game, Kind, sound);
        }

        private void PlayOrPause()
        {
            if (_source.Player.Playing) _source.Player.Pause();
            else if (_source.Player.Sound != null) _source.Player.Resume();
            else if (Kind.FirstOrDefault(s => !_source.Skipped(_game, s)) is GameSound first) Play(first);
        }

        private void Step(int step)
        {
            if (_source.Player.Sound != null) _source.Player.Step(step);
        }

        /// <summary>Shows what plays now, and what is still missing to play it.</summary>
        public void ShowPlaying()
        {
            GameMusic player = _source.Player;
            bool here = player.Game?.Path == _game.Path;
            foreach (var (sound, line) in _lines) line.Tag = here && sound == player.Sound ? "sel" : null;
            if (here && player.Sound != _shown && player.Sound != null && _lines.TryGetValue(player.Sound, out Button current)) current.BringIntoView();
            _shown = player.Sound;
            _playIcon.Data = Geometry.Parse(player.Playing ? PlayerIcons.Pause : PlayerIcons.Play);
            _play.ToolTip = player.Playing ? "Pause" : "Play";
            _now.Text = player.Sound == null ? "" : here ? NameOf(player.Sound) : player.Game.Name + ": " + NameOf(player.Game, player.Sound);
            ShowVolume();
            ShowNote();
            ShowTime();
        }

        private void ShowNote()
        {
            _note.Children.Clear();
            var missing = _sounds.Any(s => s.Midi) ? _source.MissingPart() : null;
            string text = _unreadable ? "The game's files could not be read."
                : (_source.Player.Playing || _source.Player.Failed) && SpeakerVolume.Available && _wedge.Visibility != Visibility.Visible ? "No speakers or headphones are connected, so nothing is heard."
                : _source.Player.Failed ? "This one could not be played."
                : missing is (_, string part) ? string.Format(CultureInfo.InvariantCulture, "This game's music is written as notes, and {0} is needed to play them. It is a separate download.", part)
                : null;
            if (text == null) return;
            if (missing is (string id, string name) && !_unreadable && !_source.Player.Failed)
            {
                Button get = Raised(string.Format(CultureInfo.InvariantCulture, "Get {0}...", name), () => _source.GetPart(id));
                DockPanel.SetDock(get, Dock.Right);
                _note.Children.Add(get);
            }
            TextBlock words = Words();
            words.Text = text;
            words.TextWrapping = TextWrapping.Wrap;
            _note.Children.Add(words);
        }

        private void ShowTime()
        {
            GameMusic player = _source.Player;
            TimeSpan at = player.Position, length = player.Length;
            _time.Text = player.Sound == null ? "" : Time(at) + " / " + Time(length);
            _showing = true;   // the bar follows the sound; that is not a move of the person's
            _progress.Value = length > TimeSpan.Zero ? Math.Min(1, at / length) : 0;
            _showing = false;
        }

        private static string Time(TimeSpan t) => string.Format(CultureInfo.InvariantCulture, "{0}:{1:00}", (int)t.TotalMinutes, t.Seconds);

        #region Volume: the PC's own, as the volume menu's stepped wedge

        private void ShowVolume()
        {
            var level = SpeakerVolume.Current?.Invoke();
            _wedge.Visibility = level == null ? Visibility.Collapsed : Visibility.Visible;
            if (level is var (percent, muted)) _wedge.Show(muted ? 0 : percent);
        }

        private void SetVolume(MouseEventArgs e) => _wedge.Value = VolumeLogic.PercentAt(e.GetPosition(_wedge).X / WedgeWidth);

        /// <summary>A slider, so the keys and a screen reader move it; drawn as the stepped wedge.</summary>
        internal sealed class Wedge : Slider
        {
            private readonly Action<int> _asked;
            private bool _showing;

            public Wedge(Action<int> asked)
            {
                _asked = asked;
                Maximum = 100;
                SmallChange = VolumeLogic.StepPercent(false);   // the volume menu's keys: 2 a step, 10 a page
                LargeChange = 10;
                Width = WedgeWidth;
                Height = WedgeHigh;
                Template = new ControlTemplate();   // not the theme's slider: drawn below
                SetResourceReference(ForegroundProperty, "RodaBarAmber");   // the lit bars
                SetResourceReference(BackgroundProperty, "RodaBarLine");    // the others
                SetResourceReference(FocusVisualStyleProperty, "RodaKeyFocus");
            }

            /// <summary>Shows the speaker's level. Unlike a move of the person's, it is not asked of the speaker.</summary>
            public void Show(int percent)
            {
                _showing = true;
                Value = percent;
                _showing = false;
            }

            protected override void OnValueChanged(double oldValue, double newValue)
            {
                base.OnValueChanged(oldValue, newValue);
                InvalidateVisual();
                if (!_showing) _asked((int)Math.Round(newValue));
            }

            protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
            {
                base.OnPropertyChanged(e);
                if (e.Property == ForegroundProperty || e.Property == BackgroundProperty) InvalidateVisual();   // the theme changed
            }

            protected override void OnRender(DrawingContext dc)
            {
                dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));   // all of it takes the mouse
                int lit = VolumeLogic.LitBars((int)Value);
                double step = WedgeWidth / VolumeLogic.Bars;
                for (int i = 0; i < VolumeLogic.Bars; i++)
                {
                    double height = VolumeLogic.BarHeight(i, WedgeLow, WedgeHigh);
                    dc.PushOpacity(i < lit ? 1 : 0.5);
                    dc.DrawRectangle(i < lit ? Foreground : Background, null, new Rect(i * step, WedgeHigh - height, step - 2, height));
                    dc.Pop();
                }
            }
        }

        #endregion

        private UIElement Display()
        {
            DockPanel.SetDock(_time, Dock.Right);
            _now.TextTrimming = TextTrimming.CharacterEllipsis;
            var words = new DockPanel();
            words.Children.Add(_time);
            words.Children.Add(_now);
            _progress.SetResourceReference(StyleProperty, "RodaSeekBar");
            var inside = new StackPanel();
            inside.Children.Add(words);
            inside.Children.Add(_progress);
            var display = new DecoBorder { Child = inside, CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(1), Padding = new Thickness(10, 4, 10, 6) };
            display.SetResourceReference(BackgroundProperty, "RodaBarDial");
            display.SetResourceReference(BorderBrushProperty, "RodaBarLine");
            return display;
        }

        private static TextBlock Words(double size = RodaFonts.LargeSize)
        {
            var t = new TextBlock { FontSize = size, VerticalAlignment = VerticalAlignment.Center };
            t.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");
            return t;
        }

        private static Path Icon(string shape, string ink = "RodaBarText")
        {
            var icon = new Path { Data = Geometry.Parse(shape), StrokeThickness = IconLine.Width, Width = 16, Height = 16 };
            icon.SetResourceReference(Shape.StrokeProperty, ink);
            return icon;
        }

        private static Button Segment(object content, Action click) => Styled("RodaSegment", content, click);

        private static Button Raised(object content, Action click) => Styled("RodaButton", content, click);

        private static Button Pressed(Path icon, string english, Action click)
        {
            Button b = Raised(icon, click);
            b.Width = 40;
            b.Height = 36;
            b.Padding = new Thickness(0);
            b.Margin = new Thickness(0, 0, 6, 0);
            b.ToolTip = english;
            return b;
        }

        private static Button Styled(string style, object content, Action click)
        {
            var b = new Button { Content = content, Margin = new Thickness(6, 0, 0, 0), MinHeight = 30 };
            b.SetResourceReference(StyleProperty, style);
            b.Click += (s, e) => click();
            return b;
        }
    }
}
#endif
