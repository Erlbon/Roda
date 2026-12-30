// Roda addition (new file, 27 Dec 2026, 2531A, 2532A, 4386A-4391A). Licensed under the Apache License 2.0.
// Rooms in a window (RoomWindow), on the host's side. Such a room is a screen of its own to the guard and the layouts: its
// programs are the ones that went into it, wherever the window stands. They are never taken inside Roda's window (2159A):
// Roda lays them over it, moves them along, and keeps them right above it, so another window lies over the whole room or
// under it. The cross ends the room only; the programs stay where they are and get their title bars back (4391A).

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;
using System.Windows.Controls;
using System.Windows.Interop;
using ManagedShell.Common.Logging;
using Roda.Common;
using Roda.VirtualDesktops;
using Rectangle = System.Drawing.Rectangle;

namespace Roda.FeatureDesktops
{
    public sealed partial class FeatureDesktopHost
    {
        private readonly Dictionary<FeatureDesktop, RoomWindow> _roomWindows = new Dictionary<FeatureDesktop, RoomWindow>();

        /// <summary>The windows that are in a room in a window, and which room.</summary>
        private readonly Dictionary<IntPtr, FeatureDesktop> _inRoom = new Dictionary<IntPtr, FeatureDesktop>();

        /// <summary>The programs' windows that went down with their room.</summary>
        private readonly HashSet<IntPtr> _downWithRoom = new HashSet<IntPtr>();

        /// <summary>The rooms whose screen is unplugged: they stand elsewhere until it is back (1969B).</summary>
        private readonly HashSet<FeatureDesktop> _roomsAway = new HashSet<FeatureDesktop>();

        private DispatcherTimer _roomsBack;

        /// <summary>Rooms opened at Roda's start whose programs are not in them yet: Windows hides those of another desktop until one is
        /// there.</summary>
        private readonly HashSet<FeatureDesktop> _notFilled = new HashSet<FeatureDesktop>();

        /// <summary>Rooms opened at Roda's start that were on another screen's own desktop, until those desktops are there.</summary>
        private readonly HashSet<FeatureDesktop> _notPlaced = new HashSet<FeatureDesktop>();

        /// <summary>It goes to its desktop in a moment; one whose screen is away stands on the main screen meanwhile.</summary>
        private bool GoesSoon(FeatureDesktop d) => _notPlaced.Contains(d) && HomeOf(d) != null;

        /// <summary>Its screen is unplugged, or only just back (<see cref="RoomsBack"/>).</summary>
        private bool IsAway(FeatureDesktop d) => _roomsAway.Contains(d) || HomeOf(d) == null;

        /// <summary>The other screens' own desktops, null while they have none.</summary>
        private static IScreenDesktops OtherScreens => ScreenDesktops.Current is { Active: true } screens ? screens : null;

        /// <summary>A drag of a room's window: where it and its programs stood when it began, or when they were last laid out.</summary>
        private (Rectangle Room, Dictionary<IntPtr, Rectangle> Windows)? _drag;
        private DateTime _laidOutInDrag;

        /// <summary>The screen's key a window is on; for a window in a room that is a window, that room's key.</summary>
        private string PlaceOf(IntPtr hwnd) => _inRoom.TryGetValue(hwnd, out FeatureDesktop d) ? d.MonitorId : MonitorIdOf(Native.ScreenOf(hwnd).Device);

        /// <summary>The room's window for one of its programs or for itself, zero for any other window (the window bar, 4390A).</summary>
        private IntPtr RoomWindowOf(IntPtr hwnd) =>
            _inRoom.TryGetValue(hwnd, out FeatureDesktop d) ? _roomWindows[d].Handle : _roomWindows.Values.Any(w => w.Handle == hwnd) ? hwnd : IntPtr.Zero;

        /// <summary>The keys of the rooms in a window that are on the desktop shown now.</summary>
        private IEnumerable<string> RoomWindowsHere() => _roomWindows.Where(p => !WinApi.IsCloaked(p.Value.Handle)).Select(p => p.Key.MonitorId);

        private bool IsDown(FeatureDesktop d) => _roomWindows.TryGetValue(d, out RoomWindow w) && w.WindowState == WindowState.Minimized;

        #region Opening and closing (4387A, 4389A, 4391A)

#if !RODAPE
        /// <summary>The second part of the room button's list on a desktop's row (4387A).</summary>
        private void FillRoomWindowLines(ItemsControl menu, Guid desktop)
        {
            bool canOpen = DesktopService.Instance is { } desktops && (desktops.CanManage || desktops.Current?.Id == desktop);
            menu.Items.Add(new MenuItem { Header = "In a window here:", IsEnabled = false });
            foreach (string kind in AllKinds.Where(IsBuilt))
            {
                var item = new MenuItem { Header = FeatureKinds.DisplayName(kind), IsEnabled = canOpen };
                item.Click += (s, e) => OpenInWindow(kind, desktop);
                menu.Items.Add(item);
            }
        }

        /// <summary>Opens the kind's room in a window on this desktop and goes there; the one that is open comes to the front
        /// instead (4389A).</summary>
        public void OpenInWindow(string kind, Guid desktop)
        {
            FeatureDesktop d = _set.InWindow(kind);
            if (d != null)
            {
                RoomWindow open = _roomWindows[d];
                if (OtherScreens?.DesktopOf(open.Handle) is Guid on) OtherScreens.Show(on);
                DesktopService.Instance.GoToWindow(open.Handle, () => WinApi.Forward(open.Handle));
                return;
            }
            System.Windows.Forms.Screen screen = ScreenFor(desktop);
            OtherScreens?.Show(desktop);
            Rectangle work = screen.WorkingArea;
            int width = work.Width * 7 / 10, height = work.Height * 7 / 10;
            int step = _roomWindows.Count * 32;   // the bar of the room under it stays in sight
            d = _set.MakeInWindow(kind, new RoomPlace
            {
                Monitor = MonitorIdOf(screen.DeviceName),
                Left = work.Left - screen.Bounds.Left + (work.Width - width) / 2 + step, Top = work.Top - screen.Bounds.Top + (work.Height - height) / 2 + step,
                Width = width, Height = height, Desktop = desktop,
            });
            Save();
            RoomWindow w = ShowRoomWindow(d, atStart: false);
            DesktopService.Instance.GoToWindow(w.Handle, () =>
            {
                WinApi.Forward(w.Handle);
                foreach (IntPtr x in TopWindows()) Guard(x, WindowEvent.Opened);   // the kind's programs come over, as to a screen (2151A)
                SyncWebPages();
                ArrangeAll();
            });
        }

        /// <summary>The screen the desktop is on; with one row of desktops for all screens, the one the list was opened on.</summary>
        private static System.Windows.Forms.Screen ScreenFor(Guid desktop)
        {
            if (OtherScreens == null) return System.Windows.Forms.Screen.FromPoint(System.Windows.Forms.Control.MousePosition);
            string device = OtherScreens.Groups(null).FirstOrDefault(g => g.Desktops?.Any(l => l.Desktop.Id == desktop) == true)?.Device;
            return System.Windows.Forms.Screen.AllScreens.FirstOrDefault(s => s.DeviceName == device) ?? System.Windows.Forms.Screen.PrimaryScreen;
        }
#endif

        /// <summary>The rooms that were in a window when Roda ended, back in their places.</summary>
        private void OpenRoomWindows()
        {
            foreach (FeatureDesktop d in _set.Desktops.Where(d => d.Window != null).ToList())
            {
                ShowRoomWindow(d, atStart: true);
                _notFilled.Add(d);
                if (d.Window.Desktop is Guid on && ScreenDesktops.Current?.Find(on) != null) _notPlaced.Add(d);
            }
            FillRooms();
        }

        /// <summary>A room that was on another screen's own desktop goes there, once its screen is there and Explorer knows the
        /// new window (null till then), without which it cannot be hidden.</summary>
        private void PlaceRooms()
        {
            foreach (FeatureDesktop d in _notPlaced.ToList())
            {
                IntPtr room = _roomWindows[d].Handle;
                if (IsAway(d) || DesktopService.Instance?.IsWindowOnEveryDesktop(room) == null) continue;
                _notPlaced.Remove(d);
                OtherScreens?.MoveWindow(room, d.Window.Desktop.Value);
            }
        }

        /// <summary>What stands in a room that is back was in it when Roda ended; a minimised program goes by the place it had.</summary>
        private void FillRooms()
        {
            foreach (FeatureDesktop d in _notFilled.Where(d => !GoesSoon(d) && !IsDown(d) && !WinApi.IsCloaked(_roomWindows[d].Handle)).ToList())
            {
                _notFilled.Remove(d);
                foreach (IntPtr x in TopWindows())
                {
                    if (_inRoom.ContainsKey(x) || !BelongsIn(d, x) || !_roomWindows[d].Room.Contains(Middle(x))) continue;
                    _inRoom[x] = d;
                    if (Native.IsIconic(x)) WinApi.ShowWindowAsync(x, Native.SW_SHOWNOACTIVATE);   // it went down with the room, which is up again
                }
            }
        }

        private RoomWindow ShowRoomWindow(FeatureDesktop d, bool atStart)
        {
            var w = new RoomWindow(d, RoomPage(d)) { ShowActivated = !atStart };
            WireBar(w.Bar);
            w.DragStarted += x => NoteDrag(x);
            w.PlaceChanged += OnRoomPlace;
            w.DragEnded += x => { _drag = null; _notPlaced.Remove(d); RememberPlace(x); ArrangeAll(); GiveKeyboard(x); };
            w.StateChanged += (s, e) => OnRoomState(w);
            w.CloseAsked += x => Unmake(x.Desktop);
            w.CameForward += GiveKeyboard;
            w.DepthChanged += x => StackRoom(d);
            w.Bar.MenuLeft += () => GiveKeyboard(w);
            _roomWindows[d] = w;
            new WindowInteropHelper(w).EnsureHandle();
            PutRoom(w);
            w.Show();
            PutRoom(w);
            if (HomeOf(d) == null) RoomScreenGone(w);
            else if (d.Window.Maximised) w.WindowState = WindowState.Maximized;
            DesktopService desktops = DesktopService.Instance;
            DesktopInfo to = desktops?.Desktops.FirstOrDefault(x => x.Id == d.Window.Desktop);
            if (to != null && !to.IsCurrent) desktops.MoveWindow(w.Handle, to);
            return w;
        }

        private UIElement RoomPage(FeatureDesktop d) => FeatureWallpaper.Page(d, WallpaperPrograms(d), p => StartIn(d, p.Program.Name, () => ProgramFinder.Start(p)));

        private void CloseRoomWindow(FeatureDesktop d)
        {
            foreach (IntPtr x in _inRoom.Where(p => p.Value == d).Select(p => p.Key).ToList()) LeaveRoom(x);
            _roomsAway.Remove(d);
            _notFilled.Remove(d);
            _notPlaced.Remove(d);
            if (_roomWindows.Remove(d, out RoomWindow w)) w.End();
        }

        #endregion

        #region Its programs

        /// <summary>A program's window of the room's kind; for a Web page room, one of its pages in the browser.</summary>
        private bool BelongsIn(FeatureDesktop d, IntPtr hwnd)
        {
#if !RODAPE
            if (IsWeb(d)) return _open.Any(o => o.Desktop == d && o.BrowserWindow == hwnd);
#endif
            WindowFacts f = FactsOf(hwnd);
            return f != null && !OutOfReach(hwnd) && !f.IsRodaWindow && f.OwnerProgramPath == null && !IsGame(f.ProgramPath)
                && string.Equals(WindowRule.ProgramOf(f, _programs)?.Kind, d.Kind, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>An administrator's window, which Windows does not let Roda move unless Roda runs as administrator too.</summary>
        private static bool OutOfReach(IntPtr hwnd) => Roda.Interop.WindowInterop.IsElevated(WinApi.Pid(hwnd)) == true && !OtherUsersShell.IsAdministrator();

        private static System.Drawing.Point Middle(IntPtr hwnd)
        {
            Rectangle r = WinApi.VisibleRect(hwnd);
            var place = new WINDOWPLACEMENT { length = Marshal.SizeOf<WINDOWPLACEMENT>() };
            if (Native.IsIconic(hwnd) && GetWindowPlacement(hwnd, ref place))
                r = Rectangle.FromLTRB(place.rcNormalPosition.Left, place.rcNormalPosition.Top, place.rcNormalPosition.Right, place.rcNormalPosition.Bottom);
            return new System.Drawing.Point(r.Left + r.Width / 2, r.Top + r.Height / 2);
        }

        private void EnterRoom(FeatureDesktop d, IntPtr hwnd)
        {
            _inRoom[hwnd] = d;
            if (IsDown(d)) Native.ShowWindow(_roomWindows[d].Handle, Native.SW_RESTORE);
            ArrangeSoon();
        }

        private void LeaveRoom(IntPtr hwnd)
        {
            _inRoom.Remove(hwnd);
            _downWithRoom.Remove(hwnd);
        }

        /// <summary>One of Roda's own windows (a page, the games library) is in the room: Windows keeps it above the room's window
        /// and takes it down and to another desktop along with it.</summary>
        private void PutInRoom(Window window, FeatureDesktop d)
        {
            IntPtr hwnd = new WindowInteropHelper(window).Handle;
            if (_inRoom.TryAdd(hwnd, d))
            {
                window.Owner = _roomWindows[d];
                window.Activated += (s, e) => CameToFront(hwnd);   // the window events leave Roda's own windows out
                window.Closed += (s, e) => LeaveRoom(hwnd);
            }
            WinApi.SetBounds(hwnd, _roomWindows[d].Room);
        }

        /// <summary>The person let go of a window: over the middle of a room of its kind it goes in, and out of its room it
        /// stays out.</summary>
        private void OnDropped(IntPtr hwnd)
        {
            if (_inRoom.TryGetValue(hwnd, out FeatureDesktop was))
            {
                if (!_roomWindows[was].Room.Contains(Middle(hwnd))) { LeaveRoom(hwnd); ArrangeSoon(); }
                return;
            }
            foreach (var (d, w) in _roomWindows)
                if (!IsDown(d) && !WinApi.IsCloaked(w.Handle) && w.Room.Contains(Middle(hwnd)) && BelongsIn(d, hwnd)) { EnterRoom(d, hwnd); return; }
        }

        /// <summary>Closed windows are forgotten, and a room that went to another desktop has its programs there.</summary>
        private void KeepRoomsTogether()
        {
            foreach (IntPtr x in _inRoom.Keys.Where(x => !IsWindow(x)).ToList()) LeaveRoom(x);
            DesktopService desktops = DesktopService.Instance;
            if (desktops?.CanManage != true) return;
            foreach (var (d, w) in _roomWindows.Where(p => !GoesSoon(p.Key)).ToList())
            {
                List<IntPtr> programs = _inRoom.Where(p => p.Value == d).Select(p => p.Key).ToList();
                Guid at;
                if (OtherScreens?.DesktopOf(w.Handle) is Guid own)
                {
                    at = own;
                    bool shown = OtherScreens.Find(own)?.IsCurrent == true;
                    foreach (IntPtr x in programs.Where(x => OtherScreens.DesktopOf(x) != own && (!shown || WinApi.IsCloaked(x))))
                    {
                        OtherScreens.MoveWindow(x, own);
                        if (OtherScreens.DesktopOf(x) != own) LeaveRoom(x);   // Windows would not hide it: it cannot go with the room
                    }
                }
                else
                {
                    if (desktops.DesktopInfoOf(w.Handle) is not DesktopInfo on) continue;
                    at = on.Id;
                    foreach (IntPtr x in programs)
                        if (desktops.DesktopOf(x) is Guid its && its != on.Id && !desktops.IsOnEveryDesktop(x)) desktops.MoveWindow(x, on);
                }
                if (d.Window.Desktop == at || IsAway(d)) continue;   // away from its screen it keeps its desktop there
                d.Window.Desktop = at;
                Save();
            }
        }

        #endregion

        #region Moving, minimising, z-order (4386A, 4390A)

        private static readonly TimeSpan DragStep = TimeSpan.FromMilliseconds(40);

        private void NoteDrag(RoomWindow w)
        {
            _drag = (WinApi.WindowRect(w.Handle), PileOf(w.Desktop).ToDictionary(x => x, WinApi.WindowRect));
        }

        /// <summary>The room's programs in the layout's order, the front first. Not one that hangs: moving it would hang Roda too.</summary>
        private List<IntPtr> LaidOutIn(FeatureDesktop d) =>
            OrderOf(d).All.Select(x => new IntPtr(x)).Where(x => IsWindow(x) && !Native.IsIconic(x) && WinApi.Answers(x)).ToList();

        /// <summary>All that lies over the room's window: its programs, the strip, and under them the games library.</summary>
        private List<IntPtr> PileOf(FeatureDesktop d)
        {
            List<IntPtr> windows = LaidOutIn(d);
            if (_strips.TryGetValue(d, out StripWindow strip) && strip.Visible) windows.Add(strip.Handle);
            if (_libraries.TryGetValue(d, out Games.GameLibraryWindow library)) windows.Add(new WindowInteropHelper(library).Handle);
            return windows;
        }

        /// <summary>The room is in front: what one types goes to its program in front.</summary>
        private void GiveKeyboard(RoomWindow w)
        {
            IntPtr front = PileOf(w.Desktop).FirstOrDefault();
            if (front != IntPtr.Zero && Native.GetForegroundWindow() == w.Handle) SetForeground(front);
        }

        private void OnRoomPlace(RoomWindow w)
        {
            Rectangle now = WinApi.WindowRect(w.Handle);
            int right = now.Left - w.LastAt.X, down = now.Top - w.LastAt.Y;
            w.LastAt = now.Location;
            if (_drag == null)   // Windows moved it: a snap, maximise, another screen
            {
                _hand.GetValueOrDefault(w.Desktop)?.Shift(right, down);
                ArrangeSoon();
                return;
            }
            Rectangle from = _drag.Value.Room;
            if (now.Size == from.Size)
            {
                const uint flags = Native.SWP_NOSIZE | Native.SWP_NOZORDER | Native.SWP_NOACTIVATE | WinApi.SWP_NOOWNERZORDER | WinApi.SWP_ASYNCWINDOWPOS;
                foreach (var (x, r) in _drag.Value.Windows)
                    Native.SetWindowPos(x, IntPtr.Zero, r.Left + now.Left - from.Left, r.Top + now.Top - from.Top, 0, 0, flags);
                _hand.GetValueOrDefault(w.Desktop)?.Shift(right, down);
                return;
            }
            if (DateTime.Now - _laidOutInDrag < DragStep) return;
            _laidOutInDrag = DateTime.Now;
            LayOut(w.Desktop, LaidOutIn(w.Desktop));
            NoteDrag(w);
        }

        private void OnRoomState(RoomWindow w)
        {
            FeatureDesktop d = w.Desktop;
            if (w.WindowState == WindowState.Minimized)
            {
                if (_strips.TryGetValue(d, out StripWindow strip)) strip.HideStrip();
                // the one in use last: Windows then turns to a window outside the room
                IntPtr inUse = Native.GetForegroundWindow();
                foreach (IntPtr x in _inRoom.Where(p => p.Value == d).Select(p => p.Key).OrderBy(x => x == inUse).ToList())
                {
                    if (!Native.IsWindowVisible(x) || Native.IsIconic(x) || WinApi.Pid(x) == (uint)Environment.ProcessId) continue;
                    _downWithRoom.Add(x);
                    int how = x == inUse ? Native.SW_MINIMIZE : WinApi.SW_SHOWMINNOACTIVE;
                    if (WinApi.Answers(x)) Native.ShowWindow(x, how); else WinApi.ShowWindowAsync(x, how);
                }
                return;
            }
            foreach (IntPtr x in _downWithRoom.Where(x => _inRoom.GetValueOrDefault(x) == d).ToList())
            {
                _downWithRoom.Remove(x);
                if (WinApi.Answers(x)) Native.ShowWindow(x, Native.SW_SHOWNOACTIVATE); else WinApi.ShowWindowAsync(x, Native.SW_SHOWNOACTIVATE);
            }
            if (!_roomsAway.Contains(d)) RememberPlace(w);
            ArrangeAll();
            GiveKeyboard(w);
        }

        /// <summary>A program that went down with its room was brought up by itself (Alt+Tab): the room comes along.</summary>
        private void BringRoomUp(IntPtr hwnd)
        {
            if (_downWithRoom.Contains(hwnd) && _inRoom.TryGetValue(hwnd, out FeatureDesktop d) && IsDown(d)) Native.ShowWindow(_roomWindows[d].Handle, Native.SW_RESTORE);
        }

        private bool _stacking;

        /// <summary>The room's windows right under each other, in the layout's order, with the room's own window at the bottom: as
        /// high as the highest of them is. Each goes under another: Windows does not let Roda put a window of another program on top
        /// (tried in a VM, 27 Dec 2026).</summary>
        private void StackRoom(FeatureDesktop d)
        {
            if (_stacking || !_roomWindows.TryGetValue(d, out RoomWindow w) || IsDown(d)) return;
            List<IntPtr> pile = PileOf(d);
            pile.Add(w.Handle);
            if (StandsTogether(pile, out IntPtr highest)) return;
            _stacking = true;
            try
            {
                IntPtr over = highest;
                foreach (IntPtr x in pile)
                {
                    if (x != over) Native.SetWindowPos(x, over, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | WinApi.SWP_NOOWNERZORDER);
                    over = x;
                }
            }
            finally { _stacking = false; }
        }

        /// <summary>Whether these windows follow each other from the front in this order with none between them, their own dialogs
        /// aside.</summary>
        /// <param name="highest">The one of them in front of the others.</param>
        private static bool StandsTogether(List<IntPtr> pile, out IntPtr highest)
        {
            var topDown = new List<IntPtr>();
            EnumWindows((x, p) =>
            {
                if (pile.Contains(x) || (IsTopWindow(x) && !pile.Contains(Native.GetAncestor(x, WinApi.GA_ROOTOWNER)))) topDown.Add(x);
                return true;
            }, IntPtr.Zero);
            highest = topDown.Find(pile.Contains);
            return topDown.SkipWhile(x => !pile.Contains(x)).Take(pile.Count).SequenceEqual(pile);
        }

        /// <summary>A window came to the front: in its room it takes the large place (2297A), and the room comes up with it.</summary>
        private void CameToFront(IntPtr hwnd)
        {
            bool swapped = false;
            foreach (WindowOrder order in _orders.Values)
                if (order.Bring(hwnd.ToInt64())) swapped = true;
            if (swapped && !_arranging) ArrangeAll();
            else if (AllBars.Any()) RefreshBarsSoon();
            if (_inRoom.TryGetValue(Native.GetAncestor(hwnd, WinApi.GA_ROOTOWNER), out FeatureDesktop d)) StackRoom(d);
        }

        #endregion

        #region Its place, and its screen going and coming (1969B)

        /// <summary>The room's own screen, or null while it is unplugged.</summary>
        private static System.Windows.Forms.Screen HomeOf(FeatureDesktop d)
        {
            string device = ScreenKey.Find(ScreenKey.Parse(d.Window.Monitor), ScreensNow().Select(s => s.Id).ToList());
            return System.Windows.Forms.Screen.AllScreens.FirstOrDefault(s => s.DeviceName == device);
        }

        /// <summary>The room's window to its place; to the middle of the main screen while its own is away.</summary>
        private static void PutRoom(RoomWindow w)
        {
            RoomPlace p = w.Desktop.Window;
            System.Windows.Forms.Screen home = HomeOf(w.Desktop);
            Rectangle work = (home ?? System.Windows.Forms.Screen.PrimaryScreen).WorkingArea;
            var at = new Rect(home == null ? work.Left + (work.Width - p.Width) / 2 : home.Bounds.Left + p.Left,
                home == null ? work.Top + (work.Height - p.Height) / 2 : home.Bounds.Top + p.Top, p.Width, p.Height);
            at = WorkAreaFit.Inside(at, new Rect(work.Left, work.Top, work.Width, work.Height));
            WinApi.SetBounds(w.Handle, new Rectangle((int)at.X, (int)at.Y, (int)at.Width, (int)at.Height));
        }

        /// <summary>The place the person gave the window is the one it comes back to.</summary>
        private void RememberPlace(RoomWindow w)
        {
            RoomPlace p = w.Desktop.Window;
            System.Windows.Forms.Screen on = System.Windows.Forms.Screen.FromHandle(w.Handle);
            p.Monitor = MonitorIdOf(on.DeviceName);
            p.Maximised = w.WindowState == WindowState.Maximized;
            if (!p.Maximised)
            {
                Rectangle r = WinApi.WindowRect(w.Handle);
                (p.Left, p.Top, p.Width, p.Height) = (r.Left - on.Bounds.Left, r.Top - on.Bounds.Top, r.Width, r.Height);
            }
            _roomsAway.Remove(w.Desktop);
            Save();
        }

        private void RoomScreensChanged()
        {
            foreach (var (d, w) in _roomWindows)
            {
                bool there = HomeOf(d) != null;
                if (!there && !_roomsAway.Contains(d)) RoomScreenGone(w);
                else if (there && _roomsAway.Contains(d))
                {
                    if (w.WindowState != WindowState.Normal) w.WindowState = WindowState.Normal;
                    PutRoom(w);
                    if (d.Window.Maximised) w.WindowState = WindowState.Maximized;
                    RoomsBackSoon();
                }
            }
        }

        private void RoomsBackSoon()
        {
            if (_roomsBack == null)
            {
                _roomsBack = new DispatcherTimer(DispatcherPriority.Background, _dispatcher) { Interval = TimeSpan.FromMilliseconds(1500) };
                _roomsBack.Tick += (s, e) => { _roomsBack.Stop(); RoomsBack(); };
            }
            _roomsBack.Stop();
            _roomsBack.Start();
        }

        /// <summary>Windows moves windows itself up to a second after a screen is back, and that is not the person's word: the
        /// rooms are put in their places once more, and from then on their places are read again.</summary>
        private void RoomsBack()
        {
            foreach (var (d, w) in _roomWindows)
            {
                if (HomeOf(d) == null || !_roomsAway.Contains(d)) continue;
                if (w.WindowState == WindowState.Normal) PutRoom(w);
                _roomsAway.Remove(d);
            }
            PlaceRooms();
            FillRooms();
            ArrangeSoon();
        }

        /// <summary>A place Windows gave the window at the person's word (a snap by the keyboard).</summary>
        private void NoticePlaces()
        {
            foreach (var (d, w) in _roomWindows)
                if (_drag == null && w.WindowState == WindowState.Normal && !_roomsAway.Contains(d) && HomeOf(d) is { } home
                    && WinApi.WindowRect(w.Handle) != new Rectangle(home.Bounds.Left + d.Window.Left, home.Bounds.Top + d.Window.Top, d.Window.Width, d.Window.Height))
                    RememberPlace(w);
        }

        /// <summary>As with a room that has the screen: Media is paused and goes down, another goes to the main screen.</summary>
        private void RoomScreenGone(RoomWindow w)
        {
            FeatureDesktop d = w.Desktop;
            _roomsAway.Add(d);
            if (string.Equals(d.Kind, FeatureKinds.Media, StringComparison.OrdinalIgnoreCase))
            {
                PausePlayersOf(_inRoom.Where(p => p.Value == d).Select(p => p.Key));
                w.WindowState = WindowState.Minimized;
                return;
            }
            if (w.WindowState == WindowState.Maximized) w.WindowState = WindowState.Normal;
            PutRoom(w);
        }

        #endregion
    }
}
