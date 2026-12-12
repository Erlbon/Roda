// Roda addition (10 Dec 2026, card 2616A). Licensed under the Apache License 2.0, like the rest of this tree. The
// menu bar's left side as icon buttons: about 30 DIP, in a thin box, the name in the tooltip. Desktop build only.
#if !RODAPE
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Roda.Common;

namespace Roda.MenuBar
{
    internal static class BarIcons
    {
        /// <summary>The bar is 29 DIP high; a button is 25 with 2 above and below.</summary>
        public const double ButtonHeight = 25;

        private static readonly Thickness ButtonMargin = new Thickness(BarLayout.IconButtonGap / 2, 2, BarLayout.IconButtonGap / 2, 2);

        /// <summary>Turns a left-side word menu into an icon button: the named icon alone, from the icon set in use
        /// (IconSets), the name as tooltip and screen-reader name. The menu opens as before.</summary>
        public static void MakeIconButton(MenuItem item, string name, string icon)
        {
            if (item == null) return;
            item.Header = IconSets.Icon(icon);
            StyleButton(item, name);
        }

        /// <summary>The Roda menu's button: the wheel in the menu bar's text colour (MenuItemForeground), like the words. Roda change
        /// (10 Dec 2026, 2593A, replacing 2593B): it was in the highlight colour; Erlend, "I thought the roda icon was
        /// going to turn white?", then "Yes, white". Orange is kept for the things that matter. 11 Dec 2026: the
        /// loading screen's wheel with eight spokes, as large as the icons beside it.</summary>
        public static void MakeWheelButton(MenuItem item, string name)
        {
            if (item == null) return;
            var mark = new WheelMark { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            mark.SetResourceReference(WheelMark.InkProperty, "MenuItemForeground");   // the bar's text colour (2593A)
            mark.SetResourceReference(WheelMark.HubProperty, "Icon.WheelHub");   // only the coloured set has one
            item.Header = mark;
            StyleButton(item, name);
        }

        public static void StyleButton(MenuItem item, string name)
        {
            item.ToolTip = name;
            AutomationProperties.SetName(item, name);
            item.Width = BarLayout.IconButtonWidth;
            item.MinWidth = BarLayout.IconButtonWidth;   // a minimum: flat needs room (Erlend, 11 Dec 2026)
            item.Height = ButtonHeight;
            item.Padding = new Thickness(0);
            item.Margin = ButtonMargin;
            item.HorizontalContentAlignment = HorizontalAlignment.Center;
            item.VerticalContentAlignment = VerticalAlignment.Center;
            FlatMenuButton.Box(item);
        }
    }
}
#endif
