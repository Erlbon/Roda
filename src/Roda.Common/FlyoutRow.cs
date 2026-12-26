// Roda addition (16 Dec 2026, 3151A). Licensed under the Apache License 2.0, like the rest of this tree.
using System.Windows;
using System.Windows.Controls;
using Roda.Common.Localization;

namespace Roda.Common
{
    /// <summary>One row of a flyout's body (3151A): at least 36 high, 14 either side, text at the left, a detail at the right, a thin line under it.</summary>
    public static class FlyoutRow
    {
        public static FrameworkElement Create(string text, string detail = null, bool quiet = false)
        {
            var grid = new Grid { MinHeight = 36 };
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var name = Label(text, quiet ? "RodaBarMuted" : "RodaBarText", RodaFonts.MediumSize, new Thickness(14, 0, 8, 0));
            grid.Children.Add(name);
            if (detail != null)
            {
                TextBlock right = Label(detail, "RodaBarMuted", RodaFonts.NoteSize, new Thickness(0, 0, 14, 0));
                Grid.SetColumn(right, 1);
                grid.Children.Add(right);
            }
            var line = new Border { Height = 1, Opacity = 0.55 };
            line.SetResourceReference(Border.BackgroundProperty, "RodaBarLine");
            var row = new StackPanel();
            row.Children.Add(grid);
            row.Children.Add(line);
            return row;
        }

        private static TextBlock Label(string text, string brush, double size, Thickness margin)
        {
            var t = new TextBlock { Text = AutoTranslate.Text(text), FontSize = size, Margin = margin, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            t.SetResourceReference(TextBlock.ForegroundProperty, brush);
            t.SetResourceReference(TextBlock.FontFamilyProperty, "GlobalFontFamily");
            return t;
        }
    }
}
