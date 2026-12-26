// Roda addition (10 Dec 2026, cards 2613A, 2615A; the rail 12 Dec 2026, 2788B, 2789C). Licensed under the Apache License
// 2.0, like the rest of this tree. The status panel as one long part down the whole right side of the screen, over the
// ends of the menu bar and the window bar. The rules here are free of WPF so they can be tested; the state (is the
// panel open, is it pinned) is shared by the bars on every screen.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Roda.Common
{
    public static class StatusColumn
    {
        /// <summary>2789C (12 Dec 2026): the rail's width. The status panel is one window from the screen's top edge to
        /// its bottom edge; closed, only this rail shows, and the menu bar and the window bar end where it begins.</summary>
        public const double RailWidth = 60;

        /// <summary>The open panel: the rail and the content (320 DIP) on its right.</summary>
        public const double PanelWidth = 380;

        /// <summary>The menu bar's height (1803A; was 23).</summary>
        public const double MenuBarHeight = 29;

        /// <summary>How tall the time's plate at the corner is, with <paramref name="bars"/> DIP of bars along the screen's
        /// top: the menu bar's own line, not a room's bar under it too (the time stood on the border between the two, half
        /// covered); 24 where no bar lies there.</summary>
        public static double TimeHeight(double bars) => Math.Max(24, Math.Min(MenuBarHeight, bars));

        /// <summary>The most the menu bar's right side may hold (2615A): its items never grow past this.</summary>
        public const double HeadWidth = 380;

        /// <summary>The width one icon takes when it is moved to the menu bar (36 DIP: the icon and the gaps round it).</summary>
        public const double ItemWidth = 36;

        /// <summary>Shown when an item is moved to the menu bar and the head is full (2615A).</summary>
        public const string NoRoomMessage = "No room on the menu bar. Move something to the panel first.";

        /// <summary>2615A: does one more item of <paramref name="added"/> DIP fit in the head, which already holds
        /// <paramref name="used"/> DIP? The head never grows past 380, and a narrow screen leaves it less
        /// (<paramref name="room"/>).</summary>
        public static bool HeadHasRoom(double used, double added = ItemWidth, double room = HeadWidth) =>
            used + added <= Math.Min(HeadWidth, room) + 0.5;

        /// <summary>How many more items of the usual width the head can take.</summary>
        public static int HeadRoomFor(double used, double each = ItemWidth) =>
            each <= 0 ? 0 : (int)Math.Max(0, Math.Floor((HeadWidth + 0.5 - used) / each));

        /// <summary>Does the column belong on a screen? Only on the full bar of the screen the panel stands on
        /// (<see cref="PanelIsOn"/>), with the action centre on, never on a short bar or a feature desktop's bar.</summary>
        public static bool BelongsOn(bool actionCentreOn, bool shortBar, bool featureBar, bool panelHere) =>
            actionCentreOn && !shortBar && !featureBar && panelHere;

        /// <summary>1797A: no other screen lies beyond the screen's right edge anywhere along its length, so the pointer
        /// stops there and the panel has its place. Rectangles in device pixels.</summary>
        private static bool RightEdgeIsFree(System.Drawing.Rectangle screen, IEnumerable<System.Drawing.Rectangle> all)
        {
            foreach (System.Drawing.Rectangle other in all)
            {
                if (other == screen) continue;
                bool across = other.Left <= screen.Right && other.Right > screen.Right;
                if (across && screen.Top < other.Bottom && other.Top < screen.Bottom) return false;
            }
            return true;
        }

        /// <summary>The mirror of <see cref="RightEdgeIsFree"/>: no other screen lies beyond the screen's left edge.</summary>
        private static bool LeftEdgeIsFree(System.Drawing.Rectangle screen, IEnumerable<System.Drawing.Rectangle> all)
        {
            foreach (System.Drawing.Rectangle other in all)
            {
                if (other == screen) continue;
                bool across = other.Right >= screen.Left && other.Left < screen.Left;
                if (across && screen.Top < other.Bottom && other.Top < screen.Bottom) return false;
            }
            return true;
        }

        /// <summary>The one screen the panel and its rail stand on (2788B), of those that are not rooms (1964B): the main
        /// screen or else the first whose edge on the panel's side is free (1797A). None is free: the main screen.</summary>
        public static System.Drawing.Rectangle PanelScreen(IEnumerable<System.Drawing.Rectangle> mayStand, IEnumerable<System.Drawing.Rectangle> all, bool onLeft)
        {
            var mainFirst = mayStand.OrderByDescending(s => s.Location.IsEmpty).ToList();   // Windows' main screen starts at 0,0
            return mainFirst.FirstOrDefault(s => onLeft ? LeftEdgeIsFree(s, all) : RightEdgeIsFree(s, all), mainFirst[0]);
        }

        private static string _panelScreen;

        /// <summary>Set by the status panel: the device name of the screen it stands on.</summary>
        public static void SetPanelScreen(string deviceName)
        {
            if (_panelScreen == deviceName) return;
            _panelScreen = deviceName;
            Changed?.Invoke();
        }

        /// <summary>Does the panel stand on this screen? The bars are made before the panel has said where it is: until then
        /// it is where it stands when no screen is a room.</summary>
        public static bool PanelIsOn(string deviceName)
        {
            if (_panelScreen != null) return _panelScreen == deviceName;
            var screens = System.Windows.Forms.Screen.AllScreens;
            var all = screens.Select(s => s.Bounds).ToList();
            return screens.First(s => s.Bounds == PanelScreen(all, all, OnLeft)).DeviceName == deviceName;
        }

        /// <summary>Swap left and right: the status panel and its rail stand on the left edge (and the program panel on the
        /// right). Read by every bar and panel; set once at start and when the setting changes.</summary>
        public static bool OnLeft { get; private set; }

        /// <summary>Sets <see cref="OnLeft"/>; the bars, which listen to <see cref="Changed"/>, make their ends again.</summary>
        public static void SetOnLeft(bool onLeft)
        {
            if (OnLeft == onLeft) return;
            OnLeft = onLeft;
            Changed?.Invoke();
        }

        /// <summary>3890C (20 Dec 2026): the menu bar lies along the top and stays there (not at the bottom, not hiding
        /// itself), so the status panel starts under it and only the time keeps its corner.</summary>
        public static bool UnderBar { get; private set; }

        /// <summary>Sets <see cref="UnderBar"/>; the bars, which listen to <see cref="Changed"/>, make their ends again.</summary>
        public static void SetUnderBar(bool underBar)
        {
            if (UnderBar == underBar) return;
            UnderBar = underBar;
            Changed?.Invoke();
        }

        /// <summary>21 Dec 2026 (the owner: the clock takes "as much width as the system panel in unfolded setting"): over the
        /// open panel the time's plate is as wide as the panel, where the bar has the room.</summary>
        public static bool ClockSpansPanel { get; private set; }

        /// <summary>Set by the status panel when it is placed: the width (DIP) of the screen it stands on.</summary>
        public static void SetPanelScreenWidth(double width)
        {
            bool spans = ClockCanSpan(width);
            if (ClockSpansPanel == spans) return;
            ClockSpansPanel = spans;
            Changed?.Invoke();
        }

        /// <summary>Each half of the bar holds the open panel's width and a full head, with the desktop button (about 240) in
        /// the middle. On a narrower screen the time keeps its own width, so the bar's buttons stay (3890C).</summary>
        public static bool ClockCanSpan(double screenWidth) => screenWidth >= 2 * (PanelWidth + HeadWidth) + 240;

        /// <summary>How wide an end of the menu bar the status panel and its rail take (DIP): closed, the time's width; open,
        /// the panel's, but on a narrow screen under the bar still only the time's (3890C).</summary>
        public static double BarEndTakes(bool open) => open && (!UnderBar || ClockSpansPanel) ? PanelWidth : CornerWidth;

        // ---- shared state: the panel's, read by every bar ----

        private static bool _open;
        private static bool _pinned;

        public static bool IsOpen => _open;
        public static bool IsPinned => _pinned;

        /// <summary>Raised on the thread that changed it when the panel opens, closes, or is pinned or unpinned.</summary>
        public static event Action Changed;

        /// <summary>Raised when a bar's place in the stacking order changed (it took the focus, or a popup of its own lifted
        /// it): the status panel's rail goes back on top of the bars' ends (2788B).</summary>
        public static event Action BarRestacked;

        /// <summary>The bars' windows, as their window procedures report in: the rail goes back on top of these, and only
        /// of these, so a menu or tooltip that opened over the rail stays in front of it (13 Dec 2026).</summary>
        public static IReadOnlyCollection<IntPtr> Bars => _bars;

        private static readonly HashSet<IntPtr> _bars = new HashSet<IntPtr>();

        /// <summary>For the bars' window procedures: raises <see cref="BarRestacked"/> on a WM_WINDOWPOSCHANGED that moved the
        /// bar in the stacking order.</summary>
        public static void BarMessage(IntPtr hwnd, int msg, IntPtr lParam)
        {
            const int WM_WINDOWPOSCHANGED = 0x0047;
            const int WM_DESTROY = 0x0002;
            const int SWP_NOZORDER = 0x0004;
            if (msg == WM_DESTROY) { _bars.Remove(hwnd); return; }
            if (msg != WM_WINDOWPOSCHANGED) return;
            _bars.Add(hwnd);
            if (BarRestacked == null) return;
            int flags = System.Runtime.InteropServices.Marshal.ReadInt32(lParam, 2 * IntPtr.Size + 16);   // WINDOWPOS.flags
            if ((flags & SWP_NOZORDER) == 0) BarRestacked();
        }

        /// <summary>Set by the status panel; the menu bar's arrow follows it (2795B).</summary>
        public static void Set(bool open, bool pinned)
        {
            if (_open == open && _pinned == pinned) return;
            _open = open;
            _pinned = pinned;
            StandsOpen &= open;
            Changed?.Invoke();
        }

        /// <summary>The panel has finished sliding open and covers <see cref="PanelWidth"/>; false again as soon as it starts to close.</summary>
        public static bool StandsOpen { get; private set; }

        /// <summary>Set by the status panel at the end of its slide.</summary>
        public static void SetStandsOpen()
        {
            StandsOpen = true;
            Changed?.Invoke();
        }

        /// <summary>3063 (14 Dec 2026): where a menu opened from the rail goes, as an offset from the item's top-left corner
        /// (device pixels): its right edge on the rail's left edge, its top level with the item, moved up when it would run
        /// off the screen's bottom (never above its top).</summary>
        public static (double x, double y) LeftOfRail(double railLeft, double itemLeft, double itemTop, double menuWidth, double menuHeight,
                                                      double screenTop, double screenBottom)
        {
            double top = Math.Max(screenTop, Math.Min(itemTop, screenBottom - menuHeight));
            return (railLeft - itemLeft - menuWidth, top - itemTop);
        }

        /// <summary>The mirror of <see cref="LeftOfRail"/> for a rail on the left edge: the menu's left edge on the rail's
        /// right edge, the top as there.</summary>
        public static (double x, double y) RightOfRail(double railRight, double itemLeft, double itemTop, double menuHeight,
                                                       double screenTop, double screenBottom)
        {
            double top = Math.Max(screenTop, Math.Min(itemTop, screenBottom - menuHeight));
            return (railRight - itemLeft, top - itemTop);
        }

        /// <summary>14 Dec 2026: the rail's bell opens and closes the panel, but leaves a pinned, open panel open and pinned
        /// (it closed the panel and dropped the pin).</summary>
        public static bool BellKeepsOpen(bool open, bool pinned) => open && pinned;

        /// <summary>23 Dec 2026 (the owner: "we should be able to pin it closed"): the pin is in when it holds the panel as it
        /// is now. A panel pinned closed can still be opened by the bell or its key; the pin is out until it closes.</summary>
        public static bool PinIsIn(bool open, bool pinned, bool pinnedClosed) => pinned || (pinnedClosed && !open);

        /// <summary>2950 (13 Dec 2026): how wide the time at the screen's top-right corner is (DIP, at least the rail's
        /// width). Closed, the menu bar's right side ends where it begins.</summary>
        public static double CornerWidth { get; private set; } = RailWidth;

        /// <summary>Set by the corner clock when its text changes width.</summary>
        public static void SetCornerWidth(double width)
        {
            width = Math.Max(RailWidth, width);
            if (Math.Abs(CornerWidth - width) < 0.5) return;
            CornerWidth = width;
            Changed?.Invoke();
        }

        /// <summary>Set by the main menu bar: how much of the head is used, so a move to the bar can be refused (2615A).</summary>
        public static Func<double> HeadUsedWidth { get; set; }

        /// <summary>Set by the main menu bar: the head's room on this screen, with the panel as it rests (pinned or closed).</summary>
        public static Func<double> HeadRoom { get; set; }
    }
}
