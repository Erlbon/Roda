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
    /// The owner: "they should not take more space than the action centre does. It needs to be aligned."
    /// </summary>
    public static class PanelColumn
    {
        /// <summary>The action centre's width (PanelWindow.PanelWidthDip).</summary>
        public const double WidthDip = 380;

        /// <summary>The status panel's window (set by the panel): what opens from its rail opens beside the rail.</summary>
        public static Window Rail { get; set; }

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
                // beside the rail too the menu bar's width: at the content's 320 DIP the Wi-Fi list, the camera's keys
                // and the search box were cut (14 Dec 2026)
                child.Width = WidthDip;
            }
            popup.PlacementTarget = target;
            popup.Placement = PlacementMode.Custom;
            popup.CustomPopupPlacementCallback = (popupSize, targetSize, offset) =>
                OnRail(target) ? BesideRail(target, popupSize) : Place(target, popupSize, targetSize);
        }

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ContextMenu, object> _fitted = new();

        /// <summary>A right-click menu of something on the rail opens beside the rail, as its other menus do.</summary>
        public static void Fit(ContextMenu menu, FrameworkElement target)
        {
            menu.PlacementTarget = target;
            if (!_fitted.TryGetValue(menu, out _))   // Fit runs on every ContextMenuOpening: the handlers are added once (card 3446)
            {
                _fitted.Add(menu, null);
                menu.Opened += (s, e) => { if (menu.PlacementTarget is FrameworkElement t) IconFrame.SetOpen(t, true); };
                menu.Closed += (s, e) => { if (menu.PlacementTarget is FrameworkElement t) IconFrame.SetOpen(t, false); };
            }
            if (!OnRail(target)) return;
            menu.Placement = PlacementMode.Custom;
            menu.CustomPopupPlacementCallback = (popupSize, targetSize, offset) => BesideRail(target, popupSize);
        }

        private static bool OnRail(FrameworkElement target) => Rail != null && ReferenceEquals(Window.GetWindow(target), Rail);

        /// <summary>3063 (14 Dec 2026, the owner: "Be sure to have their menus open so that the rail is not disturbed"): on the
        /// rail's left, open or closed, the top level with the item, moved up when it would leave the screen. The rail
        /// stays free, so the next icon is one click away.</summary>
        private static CustomPopupPlacement[] BesideRail(FrameworkElement target, Size popupSize)
        {
            Vector offset = LeftOfRail(target, popupSize) is (Point topLeft, Point at) ? at - topLeft : new Vector();   // not on screen (yet): WPF's own place
            return new[] { new CustomPopupPlacement((Point)offset, PopupPrimaryAxis.None) };
        }

        /// <summary>The top-left corner, in device pixels, for a window of <paramref name="sizePx"/> opened from
        /// <paramref name="item"/> on the rail (the clipboard history, 3063); null when the item is not on the rail.</summary>
        public static Point? WindowLeftOfRail(FrameworkElement item, Size sizePx) =>
            item != null && OnRail(item) && LeftOfRail(item, sizePx) is (Point, Point at) ? at : (Point?)null;

        /// <summary>The item's top-left corner and where the menu's goes, both on the screen (device pixels).</summary>
        private static (Point item, Point at)? LeftOfRail(FrameworkElement item, Size sizePx)
        {
            try
            {
                Point topLeft = item.PointToScreen(new Point(0, 0));
                Point railLeft = Rail.PointToScreen(new Point(0, 0));
                var screen = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point((int)railLeft.X + 1, (int)topLeft.Y + 1));
                (double x, double y) = StatusColumn.OnLeft
                    // the rail is the window's right-hand column: its right edge is the window's right edge
                    ? StatusColumn.RightOfRail(Rail.PointToScreen(new Point(Rail.ActualWidth, 0)).X, topLeft.X, topLeft.Y, sizePx.Height,
                                               screen.Bounds.Top, screen.Bounds.Bottom)
                    : StatusColumn.LeftOfRail(railLeft.X, topLeft.X, topLeft.Y, sizePx.Width, sizePx.Height,
                                              screen.Bounds.Top, screen.Bounds.Bottom);
                return (topLeft, new Point(topLeft.X + x, topLeft.Y + y));
            }
            catch (InvalidOperationException) { return null; }   // not on screen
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
