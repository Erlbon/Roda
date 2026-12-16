// Roda addition (16 Dec 2026, 3150A). Licensed under the Apache License 2.0.
// The title strip at the top of a flyout: the same look as the one Bluetooth, Mouse and keyboard and Keyboard layout
// already have, for the flyouts that had none.
using System.Windows;
using System.Windows.Controls;

namespace Roda.MenuBarExtensions
{
    internal static class FlyoutTitle
    {
        /// <summary>A strip with the flyout's name. <paramref name="background"/> and <paramref name="foreground"/> are theme brush keys.</summary>
        public static FrameworkElement Create(string text, string background, string foreground)
        {
            var label = new TextBlock { Text = Roda.Common.Localization.AutoTranslate.Text(text), Margin = new Thickness(15, 12, 15, 10) };
            label.SetResourceReference(TextBlock.ForegroundProperty, foreground);
            label.SetResourceReference(TextBlock.FontSizeProperty, "LargeFontSize");
            label.SetResourceReference(TextBlock.FontFamilyProperty, "GlobalFontFamily");
            var strip = new Border { Child = label };
            strip.SetResourceReference(Border.BackgroundProperty, background);
            return strip;
        }
    }
}
