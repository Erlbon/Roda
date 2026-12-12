// Roda addition (10 Dec 2026, card 2616A). Licensed under the Apache License 2.0, like the rest of this tree. The
// menu bar's left side as icon buttons: about 30 DIP, in a thin box, the name in the tooltip. Desktop build only.
#if !RODAPE
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Roda.Common;

namespace Roda.MenuBar
{
    internal static class BarIcons
    {
        /// <summary>The bar is 29 DIP high; a button is 25 with 2 above and below.</summary>
        public const double ButtonHeight = 25;

        /// <summary>These icons are drawn on a 16 grid and shown 1.2 times as large (1.4 until 12 Dec 2026: the boxes
        /// were cramped).</summary>
        private const double IconScale = 1.2;

        private static readonly Thickness ButtonMargin = new Thickness(BarLayout.IconButtonGap / 2, 2, BarLayout.IconButtonGap / 2, 2);

        /// <summary>Turns a left-side word menu into an icon button: its drawn icon alone (the icon the theme may have
        /// hidden shows now), the name as tooltip and screen-reader name. The menu opens as before.</summary>
        public static void MakeIconButton(MenuItem item, string name)
        {
            if (item == null) return;
            Path icon = FirstPath(item.Header);
            if (icon == null) return;
            if (icon.Parent is Panel parent) parent.Children.Remove(icon);
            icon.ClearValue(UIElement.VisibilityProperty);
            icon.Margin = new Thickness(0);
            // round like the wheel and the gear beside them (11 Dec 2026)
            icon.StrokeLineJoin = PenLineJoin.Round;
            icon.StrokeStartLineCap = icon.StrokeEndLineCap = PenLineCap.Round;
            icon.HorizontalAlignment = HorizontalAlignment.Center;
            icon.VerticalAlignment = VerticalAlignment.Center;
            // the thin set (12 Dec 2026): scaled here, set on whole screen pixels (was a LayoutTransform, which blurred)
            IconLine.Sharpen(icon, IconScale);
            item.Header = icon;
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

        private static Path FirstPath(object header)
        {
            if (header is Path p) return p;
            if (header is Panel panel)
                foreach (UIElement child in panel.Children)
                    if (child is Path found) return found;
            return null;
        }

        private static void BindStroke(Shape shape)
        {
            shape.SetBinding(Shape.StrokeProperty, new System.Windows.Data.Binding("Foreground")
            {
                RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.FindAncestor, typeof(MenuItem), 1),
            });
        }
    }
}
#endif
