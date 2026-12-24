// Roda addition (16 Dec 2026, 3151A). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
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
            var name = Label(text, quiet ? "RodaBarMuted" : "RodaBarText", 13, new Thickness(14, 0, 8, 0));
            grid.Children.Add(name);
            if (detail != null)
            {
                TextBlock right = Label(detail, "RodaBarMuted", 12, new Thickness(0, 0, 14, 0));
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

        /// <summary>A row that is pressed: lighter under the pointer, an amber frame with the keyboard, Enter and Space press it.
        /// With <paramref name="closes"/> the mouse's press goes on to the menu around the flyout, which closes as after a line of its own.</summary>
        public static Border Pressable(FrameworkElement row, string name, Action act, bool closes = false)
        {
            row.Margin = new Thickness(-1);   // the frame takes no room
            var button = new Border { Child = row, Background = Brushes.Transparent, BorderBrush = Brushes.Transparent, BorderThickness = new Thickness(1), Cursor = Cursors.Hand };
            button.MouseEnter += (s, e) => button.SetResourceReference(Border.BackgroundProperty, "RodaBarRise");
            button.MouseLeave += (s, e) => button.Background = Brushes.Transparent;
            button.MouseLeftButtonUp += (s, e) => { e.Handled = !closes; act(); };
            IconFrame.MakeKeyboardButton(button, act, name);
            return button;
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
