// Roda addition (new file, 25 Dec 2026, 1927A). Licensed under the Apache License 2.0.
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Roda.Common.Localization;

namespace Roda.Common
{
    /// <summary>What plays now: the title and the artist, the player's buttons and its name. The menu bar's item, the rail's and the media room's bar open it.</summary>
    public sealed class NowPlayingFlyout : UserControl
    {
        private readonly TextBlock _title = Words(15, "RodaBarText"), _artist = Words(13, "RodaBarText"), _program = Words(12, "RodaBarMuted");
        private readonly PlayerButtons _buttons = new PlayerButtons(inFlyout: true) { Margin = new Thickness(0, 12, 0, 12) };

        /// <summary>One of the player's buttons was pressed: the player's app id and what it is to do.</summary>
        public event Action<string, MediaCommand> Pressed { add => _buttons.Pressed += value; remove => _buttons.Pressed -= value; }

        public NowPlayingFlyout()
        {
            _title.FontWeight = FontWeights.SemiBold;
            _title.MaxHeight = 64;   // three lines
            _program.TextAlignment = TextAlignment.Center;
            var body = new StackPanel { Margin = new Thickness(14, 12, 14, 12) };
            foreach (UIElement part in new UIElement[] { _title, _artist, _buttons, _program }) body.Children.Add(part);
            Content = new FlyoutFrame { IconData = StatusIcons.NowPlaying, Title = "Now playing", ShowClose = true, Body = body };
        }

        private static TextBlock Words(double size, string brush)
        {
            var words = new TextBlock { FontSize = size, TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis };
            words.SetResourceReference(TextBlock.ForegroundProperty, brush);
            words.SetResourceReference(TextBlock.FontFamilyProperty, "GlobalFontFamily");
            AutoTranslate.SetKeep(words, true);
            return words;
        }

        public void Show(NowPlaying player)
        {
            Fill(_title, player.Media.Title);
            Fill(_artist, player.Media.Artist);
            Fill(_program, player.Program);
            _buttons.Show(player.Media);
        }

        private static void Fill(TextBlock words, string text)
        {
            words.Text = text ?? "";
            words.FlowDirection = DirectionOf(words.Text);
            words.Visibility = words.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        }

        /// <summary>The way a title reads, by its first letter: Hebrew, Arabic and their neighbours from the right.</summary>
        public static FlowDirection DirectionOf(string text) =>
            text.FirstOrDefault(char.IsLetter) is (>= (char)0x590 and <= (char)0x8FF) or (>= (char)0xFB1D and <= (char)0xFEFF)
                ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
    }
}
