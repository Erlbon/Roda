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

        /// <summary>The status panel's window (set by the panel): what opens from its rail opens beside the rail.</summary>
        public static Window Rail { get; set; }

        /// <summary>The panel's content beside the rail (StatusColumn.PanelWidth less the rail).</summary>
        private const double ContentDip = StatusColumn.PanelWidth - StatusColumn.RailWidth;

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
                child.Width = OnRail(target) ? ContentDip : WidthDip;
            }
            popup.PlacementTarget = target;
            popup.Placement = PlacementMode.Custom;
            popup.CustomPopupPlacementCallback = (popupSize, targetSize, offset) =>
                OnRail(target) ? BesideRail(target, popupSize) : Place(target, popupSize, targetSize);
        }

        /// <summary>A right-click menu of something on the rail opens beside the rail, as its other menus do.</summary>
        public static void Fit(ContextMenu menu, FrameworkElement target)
        {
            menu.PlacementTarget = target;
            if (!OnRail(target)) return;
            menu.Placement = PlacementMode.Custom;
            menu.CustomPopupPlacementCallback = (popupSize, targetSize, offset) => BesideRail(target, popupSize);
        }

        private static bool OnRail(FrameworkElement target) => Rail != null && ReferenceEquals(Window.GetWindow(target), Rail);

        /// <summary>13 Dec 2026 (Erlend: "all the right-click menus open underneath"): beside the rail, level with the item.
        /// Closed, the rail is at the screen's edge and the menu opens on its left; open, it opens on its right, over the
        /// panel's content, when it fits there. Kept on the screen at the bottom.</summary>
        private static CustomPopupPlacement[] BesideRail(FrameworkElement target, Size popupSize)
        {
            double x = 0, y = 0;
            try
            {
                Point topLeft = target.PointToScreen(new Point(0, 0));
                Point railLeft = Rail.PointToScreen(new Point(0, 0));
                Point railRight = Rail.PointToScreen(new Point(StatusColumn.RailWidth, 0));
                var screen = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point((int)railLeft.X + 1, (int)topLeft.Y + 1));
                // open: over the content when it fits before the screen's edge; a wider menu (the network's) opens on the
                // rail's left. The screen's edge, not the work area's: pinned, the work area ends where the rail begins
                // and every menu went left (13 Dec 2026, Erlend: "When the panel is pinned, I want menus from the full
                // bar to open on the right side")
                bool right = StatusColumn.IsOpen && railRight.X + popupSize.Width <= screen.Bounds.Right;
                x = right ? railRight.X - topLeft.X : railLeft.X - topLeft.X - popupSize.Width;
                y = Math.Min(0, screen.Bounds.Bottom - topLeft.Y - popupSize.Height);
            }
            catch (InvalidOperationException) { }   // not on screen (yet): WPF's own place
            return new[] { new CustomPopupPlacement(new Point(x, y), PopupPrimaryAxis.None) };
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
