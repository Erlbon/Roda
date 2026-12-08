// Roda addition (7 Dec 2026, card 2360A). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace Roda.Common
{
    /// <summary>
    /// 2360A: what opens from the menu bar's icons (right side: volume, Wi-Fi, keyboard, the screen grabber, the clock,
    /// the search box) and from the action centre takes the action centre's column: exactly its width (380 px), right
    /// edge to the screen's right edge, top under the menu bar (or under the item, inside the action centre).
    /// Erlend: "they should not take more space than the action centre does. It needs to be aligned."
    /// </summary>
    public static class PanelColumn
    {
        /// <summary>The action centre's width (PanelWindow.PanelWidthDip).</summary>
        public const double WidthDip = 380;

        /// <summary>The item's own menu (its template's "SubMenuPopup") opens in the column.</summary>
        public static void Follow(MenuItem item)
        {
            if (item == null) return;
            FlatMenuButton.Apply(item);   // the same items are flat until hovered or open (7 Dec 2026)
            // set once the template is there, so the first opening already lands in the column; again on each opening
            item.Loaded += (s, e) => Fit(item.Template?.FindName("SubMenuPopup", item) as Popup, item);
            item.SubmenuOpened += (s, e) =>
            {
                if (!ReferenceEquals(e.OriginalSource, item)) return;   // a submenu further down keeps its place
                Fit(item.Template?.FindName("SubMenuPopup", item) as Popup, item);
            };
        }

        /// <summary>Puts a popup in the column under <paramref name="target"/>. Call before or as it opens.</summary>
        public static void Fit(Popup popup, FrameworkElement target)
        {
            if (popup == null || target == null) return;
            if (popup.Child is FrameworkElement child)
            {
                // the frame's own margin on the right (room for a shadow) would leave a gap at the screen edge
                Thickness m = child.Margin;
                if (m.Right != 0) child.Margin = new Thickness(m.Left, m.Top, 0, m.Bottom);
                child.Width = WidthDip;
            }
            popup.PlacementTarget = target;
            popup.Placement = PlacementMode.Custom;
            popup.CustomPopupPlacementCallback = (popupSize, targetSize, offset) => Place(target, popupSize, targetSize);
        }

        // Device pixels, relative to the target's top-left corner.
        private static CustomPopupPlacement[] Place(FrameworkElement target, Size popupSize, Size targetSize)
        {
            double x = 0, y = targetSize.Height;
            try
            {
                Point topLeft = target.PointToScreen(new Point(0, 0));
                var screen = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point((int)topLeft.X + 1, (int)topLeft.Y + 1));
                x = screen.Bounds.Right - topLeft.X - popupSize.Width;

                // on a menu bar (a short window), the popup starts at the bar's lower edge
                Window w = Window.GetWindow(target);
                if (w != null && w.ActualHeight > 0 && w.ActualHeight < 80)
                {
                    Point barBottom = w.PointToScreen(new Point(0, w.ActualHeight));
                    y = Math.Max(y, barBottom.Y - topLeft.Y);
                }
            }
            catch (InvalidOperationException) { }   // not on screen (yet): WPF's own place
            return new[] { new CustomPopupPlacement(new Point(x, y), PopupPrimaryAxis.Horizontal) };
        }
    }
}
