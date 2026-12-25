// Roda addition (10 Dec 2026, card 2616A). Licensed under the Apache License 2.0, like the rest of this tree. The
// menu bar's left side as icon buttons: about 30 DIP, in a thin box, the name in the tooltip. Desktop build only.
// 12 Dec 2026 (2680A): a setting puts the name beside the icon; off by default.
#if !RODAPE
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using Roda.Common;

namespace Roda.MenuBar
{
    internal static class BarIcons
    {
        /// <summary>The bar is 29 DIP high; a button is 25 with 2 above and below.</summary>
        public const double ButtonHeight = 25;

        private static readonly Thickness ButtonMargin = new Thickness(BarLayout.IconButtonGap / 2, 2, BarLayout.IconButtonGap / 2, 2);

        /// <summary>What a button was made from, so the name can be put beside the icon and taken away again.</summary>
        private sealed class Parts
        {
            public UIElement Icon;
            public string Name;
            public StackPanel Row;
            public UIElement Dot;
        }

        private static readonly ConditionalWeakTable<MenuItem, Parts> Made = new ConditionalWeakTable<MenuItem, Parts>();

        /// <summary>Turns a left-side word menu into an icon button: the named icon alone, from the icon set in use
        /// (IconSets), the name as tooltip and screen-reader name. The menu opens as before. With
        /// <paramref name="showName"/> (2680A) the name stands beside the icon.</summary>
        public static void MakeIconButton(MenuItem item, string name, string icon, bool showName = false) =>
            MakeIconButton(item, name, IconSets.Icon(icon), showName);

        public static void MakeIconButton(MenuItem item, string name, UIElement icon, bool showName = false)
        {
            if (item == null) return;
            Made.AddOrUpdate(item, new Parts { Icon = icon, Name = name });
            StyleButton(item, name);
            ShowName(item, showName);
        }

        /// <summary>The Roda menu's button: the wheel in its button's own colour, like the name beside it. Roda change
        /// (10 Dec 2026, 2593A, replacing 2593B): it was in the highlight colour; the owner, "I thought the roda icon was
        /// going to turn white?", then "Yes, white". Orange is kept for the things that matter. 11 Dec 2026: the
        /// loading screen's wheel with eight spokes, as large as the icons beside it.</summary>
        public static void MakeWheelButton(MenuItem item, string name, bool showName = false)
        {
            if (item == null) return;
            var mark = new WheelMark { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            mark.SetBinding(WheelMark.InkProperty, OwnColour(item));
            var dot = UpdateDot();
            Made.AddOrUpdate(item, new Parts { Icon = new Grid { Children = { mark, dot } }, Name = name, Dot = dot });
            StyleButton(item, name);
            ShowName(item, showName);
        }

        /// <summary>The bar's text colour (2593A), or black enamel on a theme's brass plate (4339A): IconFrame sets it on the button.</summary>
        private static Binding OwnColour(MenuItem item) => new Binding(nameof(Control.Foreground)) { Source = item };

        /// <summary>3024A (13 Dec 2026): the mark on the Roda button while a newer Roda or part is ready.</summary>
        private static UIElement UpdateDot()
        {
            var dot = new System.Windows.Shapes.Ellipse
            {
                Width = 7, Height = 7, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, -3, -4, 0), IsHitTestVisible = false, Visibility = Visibility.Collapsed,
            };
            dot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "RodaAccent");
            return dot;
        }

        public static void SetDot(MenuItem item, bool on)
        {
            if (item != null && Made.TryGetValue(item, out var parts) && parts.Dot != null)
                parts.Dot.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        }

        /// <summary>2680A: the name beside the icon (on), or the icon alone with the name in the tooltip (off). A button
        /// that BarIcons did not make is left as it is.</summary>
        public static void ShowName(MenuItem item, bool show)
        {
            if (item == null || !Made.TryGetValue(item, out var parts)) return;

            item.Header = null;   // the icon can have one parent only
            if (parts.Row != null) parts.Row.Children.Clear();

            if (!show)
            {
                item.Header = parts.Icon;
                item.Width = BarLayout.IconButtonWidth;
                item.Padding = new Thickness(0);
                return;
            }

            var label = new TextBlock { Text = parts.Name, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };
            label.SetBinding(TextBlock.ForegroundProperty, OwnColour(item));
            parts.Row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            parts.Row.Children.Add(parts.Icon);
            parts.Row.Children.Add(label);
            item.Header = parts.Row;
            item.Width = double.NaN;   // as wide as the icon and the name
            item.Padding = new Thickness(5, 0, 8, 0);
        }

        public static void StyleButton(MenuItem item, string name)
        {
            item.ToolTip = name;
            AutomationProperties.SetName(item, name);
            item.Width = BarLayout.IconButtonWidth;
            item.MinWidth = BarLayout.IconButtonWidth;   // a minimum: flat needs room (the owner, 11 Dec 2026)
            item.Height = ButtonHeight;
            item.Padding = new Thickness(0);
            item.Effect = null;   // 16 Dec 2026: the words' engraved shadow (MenuHeaderShadow) thickened the icon's thin line; the rail's icons have none
            item.Margin = ButtonMargin;
            item.HorizontalContentAlignment = HorizontalAlignment.Center;
            item.VerticalContentAlignment = VerticalAlignment.Center;
            FlatMenuButton.Box(item);
        }
    }
}
#endif
