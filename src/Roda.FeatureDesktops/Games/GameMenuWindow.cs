// Roda addition (22 Dec 2026, card 3980A; idea from Vela's Home menu, MIT). Licensed under the Apache License 2.0, like
// the rest of this tree. The menu over a running game: its frames per second when they are counted (4250B),
// Resume, Close game, Volume, Back to the Games room, Sleep the PC.
// It is Roda's own window, so the focus rule for tabs (3703A) lets it have the focus; closing it by Esc, Resume or by
// another program coming up hands the focus back to the game.

using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Roda.Common;
using Roda.Common.Localization;

namespace Roda.FeatureDesktops.Games
{
    public sealed class GameMenuWindow : Window
    {
        private static readonly Brush Back = new SolidColorBrush(Color.FromRgb(0x1d, 0x1f, 0x24));
        private static readonly Brush Text = new SolidColorBrush(Color.FromRgb(0xec, 0xeb, 0xe6));
        private static readonly Brush Chosen = new SolidColorBrush(Color.FromRgb(0x2f, 0x5f, 0x9a));
        private static readonly Brush Edge = new SolidColorBrush(Color.FromRgb(0x44, 0x44, 0x41));

        private sealed class Line
        {
            public Border Box;
            public TextBlock Label;
            public Action Do;
            public bool IsVolume;
        }

        private readonly List<Line> _lines = new List<Line>();
        private int _at;
        private int _percent;
        private bool _acted;

        /// <summary>The menu closed without an action (Esc, or another program came up): the game gets the focus back.</summary>
        public event Action Dismissed;

        public GameMenuWindow(string gameName, Action resume, Action closeGame, Action back, Action sleep, string frames = null)
        {
            Title = "Roda game menu";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            SizeToContent = SizeToContent.WidthAndHeight;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Background = Brushes.Transparent;
            AllowsTransparency = true;
            FontSize = RodaFonts.LargeSize;

            var panel = new StackPanel { MinWidth = 300 };
            panel.Children.Add(new TextBlock { Text = gameName, Foreground = Text, FontWeight = FontWeights.SemiBold, Margin = new Thickness(14, 10, 14, 8), TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 420 });
            AutoTranslate.SetKeep(panel.Children[0], true);
            if (frames != null) panel.Children.Add(new TextBlock { Text = frames, Foreground = Text, Margin = new Thickness(14, 0, 14, 8) });
            Add(panel, "Resume", () => Finish(resume));
            Add(panel, "Close game", () => Finish(closeGame));
            if (SpeakerVolume.Current?.Invoke() is { } level)
            {
                _percent = level.Muted ? 0 : level.Percent;
                Add(panel, "", () => { }, volume: true);
                ShowVolume();
            }
            Add(panel, "Back to the Games room", () => Finish(back));
            Add(panel, "Sleep the PC", () => Finish(sleep));
            Content = new Border
            {
                Background = Back,
                BorderBrush = Edge,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(0, 0, 0, 6),
                Child = panel,
            };
            Mark();

            PreviewKeyDown += OnKey;
            Deactivated += (s, e) => { if (!_acted) { _acted = true; Close(); } };   // someone clicked elsewhere: leave the focus there
            Loaded += (s, e) => Activate();
        }

        private void Add(StackPanel panel, string text, Action act, bool volume = false)
        {
            var line = new Line { Do = act, IsVolume = volume, Label = new TextBlock { Text = text, Foreground = Text } };
            line.Box = new Border { Padding = new Thickness(14, 7, 14, 7), Margin = new Thickness(6, 1, 6, 1), CornerRadius = new CornerRadius(6), Child = line.Label };
            int index = _lines.Count;
            line.Box.MouseLeftButtonUp += (s, e) =>
            {
                _at = index;
                Mark();
                if (!line.IsVolume) line.Do();
            };
            _lines.Add(line);
            panel.Children.Add(line.Box);
        }

        private void Mark()
        {
            for (int i = 0; i < _lines.Count; i++) _lines[i].Box.Background = i == _at ? Chosen : Brushes.Transparent;
        }

        private void ShowVolume()
        {
            Line v = _lines.Find(l => l.IsVolume);
            if (v == null) return;
            int lit = VolumeLogic.LitBars(_percent);
            v.Label.Text = "Volume   " + new string('▮', lit) + new string('▯', VolumeLogic.Bars - lit) + "  " + _percent + " %";
        }

        private void OnKey(object sender, KeyEventArgs e)
        {
            if (Press(e.Key)) e.Handled = true;
        }

        /// <summary>A key, or a pad's press as the key it stands for; true when the menu used it.</summary>
        public bool Press(Key key)
        {
            if (key == Key.Escape) { Dismiss(); return true; }
            if (key == Key.Down) { _at = (_at + 1) % _lines.Count; Mark(); return true; }
            if (key == Key.Up) { _at = (_at + _lines.Count - 1) % _lines.Count; Mark(); return true; }
            if (_lines[_at].IsVolume && (key == Key.Left || key == Key.Right))
            {
                _percent = VolumeLogic.Key(_percent, key.ToString());
                SpeakerVolume.Set(_percent);
                ShowVolume();
                return true;
            }
            if (key == Key.Enter && !_lines[_at].IsVolume) { _lines[_at].Do(); return true; }
            return false;
        }

        private void Finish(Action act)
        {
            if (_acted) return;
            _acted = true;
            Close();
            act();
        }

        private void Dismiss()
        {
            if (_acted) return;
            _acted = true;
            Close();
            Dismissed?.Invoke();
        }
    }
}
