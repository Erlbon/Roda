// Roda addition (10 Dec 2026, cards 2613A, 2614B, 2615A). Licensed under the Apache License 2.0, like the rest of this
// tree. The status panel as a column down the whole right side of the screen: the menu bar's right side is its head,
// the window bar's right end its foot, the panel itself the body between them. The rules here are free of WPF so they
// can be tested; the state (is the panel open, is it pinned) is shared by the bars on every screen.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Roda.Common
{
    public static class StatusColumn
    {
        /// <summary>The head, in the menu bar's line: 380 DIP always, as wide as the panel (2614B).</summary>
        public const double HeadWidth = 380;

        /// <summary>The foot, in the window bar's line, with the panel closed: only as wide as its three buttons (2614B).</summary>
        public const double FootClosedWidth = 150;

        /// <summary>The foot with the panel open or pinned: as wide as the panel, so the column is whole (2614B).</summary>
        public const double FootOpenWidth = 380;

        /// <summary>The width one icon takes when it is moved to the menu bar (36 DIP: the icon and the gaps round it).</summary>
        public const double ItemWidth = 36;

        /// <summary>Shown when an item is moved to the menu bar and the head is full (2615A).</summary>
        public const string NoRoomMessage = "No room on the menu bar. Move something to the panel first.";

        /// <summary>2614B: the foot is 150 DIP with the panel closed, 380 DIP while it is open or pinned.</summary>
        public static double FootWidth(bool open, bool pinned) => open || pinned ? FootOpenWidth : FootClosedWidth;

        /// <summary>2614B: the three foot buttons show their words only when the foot is wide enough for them; closed,
        /// they are icons (Show desktop keeps its place in the corner).</summary>
        public static bool FootShowsWords(bool open, bool pinned) => open || pinned;

        /// <summary>2613A: the menu bar's own content (the left side, the desktop button, the front program) ends where the
        /// column begins.</summary>
        public static double MenuBarContentWidth(double barWidth) => Math.Max(0, barWidth - HeadWidth);

        /// <summary>2613A: the window buttons have what the foot leaves. Pinned, the bar loses the foot's open width
        /// instead of its closed one.</summary>
        public static double WindowButtonsWidth(double barWidth, bool open, bool pinned) => Math.Max(0, barWidth - FootWidth(open, pinned));

        /// <summary>2615A: does one more item of <paramref name="added"/> DIP fit in the head, which already holds
        /// <paramref name="used"/> DIP? The head never grows past 380.</summary>
        public static bool HeadHasRoom(double used, double added = ItemWidth) => used + added <= HeadWidth + 0.5;

        /// <summary>How many more items of the usual width the head can take.</summary>
        public static int HeadRoomFor(double used, double each = ItemWidth) =>
            each <= 0 ? 0 : (int)Math.Max(0, Math.Floor((HeadWidth + 0.5 - used) / each));

        /// <summary>Does the column belong on a screen? Only on a screen of the full bar with a free right edge (the
        /// panel lives there, 1797A), with the action centre on, never on a short bar or a feature desktop's bar.</summary>
        public static bool BelongsOn(bool actionCentreOn, bool shortBar, bool featureBar, bool rightEdgeFree) =>
            actionCentreOn && !shortBar && !featureBar && rightEdgeFree;

        /// <summary>1797A: no other screen lies beyond the screen's right edge anywhere along its length, so the pointer
        /// stops there and the panel has its place. Rectangles in device pixels.</summary>
        public static bool RightEdgeIsFree(System.Drawing.Rectangle screen, IEnumerable<System.Drawing.Rectangle> all)
        {
            foreach (System.Drawing.Rectangle other in all)
            {
                if (other == screen) continue;
                bool across = other.Left <= screen.Right && other.Right > screen.Right;
                if (across && screen.Top < other.Bottom && other.Top < screen.Bottom) return false;
            }
            return true;
        }

        /// <summary>The same for the screen with this device name (true when it cannot be found).</summary>
        public static bool RightEdgeIsFreeFor(string deviceName)
        {
            try
            {
                var screens = System.Windows.Forms.Screen.AllScreens;
                var mine = screens.FirstOrDefault(s => string.Equals(s.DeviceName, deviceName, StringComparison.OrdinalIgnoreCase));
                return mine == null || RightEdgeIsFree(mine.Bounds, screens.Select(s => s.Bounds));
            }
            catch { return true; }
        }

        // ---- shared state: the panel's, read by every bar ----

        private static bool _open;
        private static bool _pinned;

        public static bool IsOpen => _open;
        public static bool IsPinned => _pinned;

        /// <summary>Raised on the thread that changed it when the panel opens, closes, or is pinned or unpinned.</summary>
        public static event Action Changed;

        /// <summary>Set by the status panel; each bar widens or narrows its foot.</summary>
        public static void Set(bool open, bool pinned)
        {
            if (_open == open && _pinned == pinned) return;
            _open = open;
            _pinned = pinned;
            Changed?.Invoke();
        }

        /// <summary>Set by the main menu bar: how much of the head is used, so a move to the bar can be refused (2615A).</summary>
        public static Func<double> HeadUsedWidth { get; set; }
    }
}
