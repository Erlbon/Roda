// Roda addition (22 Dec 2026, card 3982A). Licensed under the Apache License 2.0, like the rest of this tree.
// A game's page: description, what players think, players now, what it needs, screenshots and news, read from Steam's
// public pages (GameInfo). Opened from the game's line in the library; Esc closes it.

using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Roda.Common.Localization;

namespace Roda.FeatureDesktops.Games
{
    public sealed class GamePageWindow : Window
    {
        private static readonly Brush Back = new SolidColorBrush(Color.FromRgb(0x0e, 0x14, 0x20));
        private static readonly Brush Text = new SolidColorBrush(Color.FromRgb(0xdf, 0xe6, 0xf2));
        private static readonly Brush Dim = new SolidColorBrush(Color.FromRgb(0x9f, 0xb0, 0xcc));

        private readonly StackPanel _body = new StackPanel { Margin = new Thickness(24, 18, 24, 24) };

        public GamePageWindow(string gameName, Window owner)
        {
            AutoTranslate.SetKeep(this, true);   // Roda's own words come through Text; the rest is the game's name and Steam's page
            Title = gameName;
            SetResourceReference(StyleProperty, "RodaWindow");
            Owner = owner;
            Width = 760;
            Height = 680;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = Back;
            Foreground = Text;
            FontSize = Roda.Common.RodaFonts.LargeSize;
            Content = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _body };
            PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape) Close(); };
            Add(gameName, Roda.Common.RodaFonts.MediumTitleSize, FontWeights.SemiBold, Text);
            Add(AutoTranslate.Text("Looking up game information..."), Roda.Common.RodaFonts.LargeSize, FontWeights.Normal, Dim);
        }

        /// <summary>Replaces what is shown: the page for <paramref name="info"/>, or only <paramref name="why"/> when there is none.</summary>
        public void Fill(string gameName, GameInfo info, string why)
        {
            _body.Children.Clear();
            Add(gameName, Roda.Common.RodaFonts.MediumTitleSize, FontWeights.SemiBold, Text);
            if (info == null)
            {
                Add(AutoTranslate.Text(why), Roda.Common.RodaFonts.LargeSize, FontWeights.Normal, Dim);
                return;
            }
            string facts = string.Join(" · ", Array.FindAll(new[] { info.Developers, info.Release, info.Genres }, s => !string.IsNullOrEmpty(s)));
            if (facts.Length > 0) Add(facts, Roda.Common.RodaFonts.MediumSize, FontWeights.Normal, Dim);
            string players = string.Join("   ", Array.FindAll(new[]
            {
                info.PlayersNow == null ? null : info.PlayersNow.Value.ToString("N0", CultureInfo.InvariantCulture) + " playing now",
                info.Recommendations == null ? null : info.Recommendations.Value.ToString("N0", CultureInfo.InvariantCulture) + " recommendations",
                info.Metacritic == null ? null : "Metacritic " + info.Metacritic.Value,
            }, s => s != null));
            if (players.Length > 0) Add(players, Roda.Common.RodaFonts.LargeSize, FontWeights.SemiBold, Text, 10);
            if (!string.IsNullOrEmpty(info.Short)) Add(info.Short, Roda.Common.RodaFonts.LargeSize, FontWeights.Normal, Text, 12);
            if (info.Screenshots.Count > 0)
            {
                var row = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
                foreach (string url in info.Screenshots.GetRange(0, Math.Min(3, info.Screenshots.Count)))
                    row.Children.Add(new Image { Source = new BitmapImage(new Uri(url)), Width = 220, Margin = new Thickness(0, 0, 8, 8) });
                _body.Children.Add(row);
            }
            if (!string.IsNullOrEmpty(info.Minimum)) Add(AutoTranslate.Text("Needs"), Roda.Common.RodaFonts.LargeSize, FontWeights.SemiBold, Text, 12);
            if (!string.IsNullOrEmpty(info.Minimum)) Add(info.Minimum, Roda.Common.RodaFonts.MediumSize, FontWeights.Normal, Dim, 2);
            if (info.News.Count > 0) Add(AutoTranslate.Text("Latest news"), Roda.Common.RodaFonts.LargeSize, FontWeights.SemiBold, Text, 14);
            foreach (NewsItem item in info.News)
            {
                Add(item.Title + " · " + item.Date.ToLocalTime().ToString("d MMM yyyy", CultureInfo.InvariantCulture), Roda.Common.RodaFonts.MediumSize, FontWeights.SemiBold, Text, 8);
                if (!string.IsNullOrEmpty(item.Text)) Add(item.Text, Roda.Common.RodaFonts.MediumSize, FontWeights.Normal, Dim, 2);
            }
            Add("From Steam's public pages, updated " + info.Fetched.ToLocalTime().ToString("d MMM yyyy HH:mm", CultureInfo.InvariantCulture), Roda.Common.RodaFonts.NoteSize, FontWeights.Normal, Dim, 18);
        }

        private void Add(string text, double size, FontWeight weight, Brush brush, double top = 0) =>
            _body.Children.Add(new TextBlock { Text = text, FontSize = size, FontWeight = weight, Foreground = brush, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, top, 0, 0) });
    }
}
