// Roda addition (new file, 26 Dec 2026, 2352A, 2353A). Licensed under the Apache License 2.0.
// A room that is one of Windows' desktops, so a PC with one screen can have rooms too. It is on the main screen while its
// desktop is shown: the bar, the wallpaper and the games library come and go with it, its programs run on out of sight.
// The first desktop is never a room, so there is always an ordinary one to send other windows to.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Controls;
using System.Windows.Threading;
using ManagedShell.Common.Logging;
using Roda.VirtualDesktops;

namespace Roda.FeatureDesktops
{
    public sealed partial class FeatureDesktopHost
    {
        private List<Guid> _windowsDesktops = new List<Guid>();

        /// <summary>New windows on a room's desktop that are about to be sent away.</summary>
        private readonly HashSet<IntPtr> _leaving = new HashSet<IntPtr>();

        private void WatchWindowsDesktops()
        {
            if (DesktopService.Instance == null) return;   // RodaPE
            DesktopService.Instance.Changed += OnWindowsDesktopsChanged;
            ScreenDesktops.Changed += OnWindowsDesktopsChanged;
            DesktopService.Instance.Taken.Add(IsRoom);
            FollowWindowsDesktop();
        }

        private void StopWatchingWindowsDesktops()
        {
            if (DesktopService.Instance == null) return;
            DesktopService.Instance.Changed -= OnWindowsDesktopsChanged;
            ScreenDesktops.Changed -= OnWindowsDesktopsChanged;
            DesktopService.Instance.Taken.Remove(IsRoom);
        }

        // later: a change is also told from inside a layout or a move of the guard's own
        private void OnWindowsDesktopsChanged(object sender, EventArgs e) => _dispatcher.BeginInvoke(new Action(() =>
        {
            FollowWindowsDesktop();
            if (_roomWindows.Count == 0) return;
            PlaceRooms();
            FillRooms();
            KeepRoomsTogether();
#if !RODAPE
            SyncWebPages();   // a room at whose desktop one arrives for the first time
#endif
            ArrangeSoon();
        }));

        private void FollowWindowsDesktop()
        {
            IReadOnlyList<DesktopInfo> all = DesktopService.Instance.Desktops;
            if (all.Count == 0) return;   // Explorer is away: the desktops come back with it

            // only a desktop seen earlier in this run counts as closed: a list that is not complete yet must not lose a room
            foreach (FeatureDesktop closed in _set.Desktops.Where(d => d.VirtualDesktop is Guid id && _windowsDesktops.Contains(id) && !all.Any(x => x.Id == id)).ToList())
            {
                if (!_set.IsOutOfSight(closed)) SetAside(closed, false);
                Unmake(closed);
            }
            _windowsDesktops = all.Select(d => d.Id).ToList();

            DesktopInfo current = DesktopService.Instance.Current;
            Guid? shown = current == null || current.Id == all[0].Id ? null : current.Id;
            if (shown == _set.ShownDesktop) return;
            FeatureDesktop left = _set.ForDesktop(_set.ShownDesktop), entered = _set.ForDesktop(shown);
            if (left != null) SetAside(left, false);
            _set.ShownDesktop = shown;
            if (left == null && entered == null) return;

            if (left != null) CloseStrip(left);
            BuildBars(all: false);
            GamesWhenNeeded();
            Changed?.Invoke(this, EventArgs.Empty);
#if !RODAPE
            SyncWebPages();
#endif
            ArrangeSoon();
            if (entered != null) GamesOnForeground(Native.GetForegroundWindow());   // the game came to the front before the desktop was known
        }

        private bool IsRoom(Guid desktop) => desktop != DesktopService.Instance.Desktops[0].Id && _set.ForDesktop(desktop) != null;

        /// <summary>False for a window that is on another desktop than the room's: during Windows' switch the windows of both
        /// are seen for a moment.</summary>
        private static bool IsOnDesktopOf(FeatureDesktop d, IntPtr hwnd) =>
            d.VirtualDesktop == null || !(DesktopService.Instance?.DesktopOf(hwnd) is Guid on) || on == d.VirtualDesktop;

        /// <summary>The windows without their frame that wait in a room on another desktop: they stay as they are.</summary>
        private IEnumerable<IntPtr> FramelessOutOfSight()
        {
            if (!_set.Desktops.Any(d => d.VirtualDesktop != null)) return Enumerable.Empty<IntPtr>();
            Guid? current = DesktopService.Instance?.Current?.Id;
            return _framesTaken.Keys.Concat(_cuts.Keys)
                .Where(w => DesktopService.Instance?.DesktopOf(w) is Guid on && on != current && _set.ForDesktop(on) != null);
        }

        #region Other programs' windows

        /// <summary>Whether a window in the room is there because of its desktop: not the Start menu, which is on none, and not a
        /// window the user keeps on every desktop.</summary>
        private bool CanLeaveDesktop(IntPtr hwnd) =>
            DesktopService.Instance is { CanManage: true } desktops && _set.ForDesktop(_set.ShownDesktop) != null && desktops.DesktopOf(hwnd) == _set.ShownDesktop;

        private void ToOrdinaryDesktop(IntPtr hwnd, WindowEvent what)
        {
            if (what != WindowEvent.Opened)
            {
                if (!_leaving.Contains(hwnd)) LeaveDesktop(hwnd, follow: false);
                return;
            }
            // a program the user just started gets the keyboard a moment after its window shows: then Roda goes along with it
            if (!_leaving.Add(hwnd)) return;
            var soon = new DispatcherTimer(DispatcherPriority.Background, _dispatcher) { Interval = TimeSpan.FromMilliseconds(250) };
            int waits = 0;
            soon.Tick += (s, e) =>
            {
                // Windows says only some time after a window shows which desktop it is on
                if (IsTopWindow(hwnd) && DesktopService.Instance.DesktopOf(hwnd) == null && ++waits < 8) return;
                soon.Stop();
                _leaving.Remove(hwnd);
                if (IsTopWindow(hwnd) && CanLeaveDesktop(hwnd)) LeaveDesktop(hwnd, follow: Native.GetForegroundWindow() == hwnd);
            };
            soon.Start();
        }

        private void LeaveDesktop(IntPtr hwnd, bool follow)
        {
            DesktopService desktops = DesktopService.Instance;
            DesktopInfo to = desktops.Ordinary ?? desktops.Desktops[0];
            // a dialog has no place of its own on a desktop: it goes with the window it belongs to
            if (!desktops.MoveWindow(hwnd, to) && !desktops.MoveWindow(Native.GetAncestor(hwnd, WinApi.GA_ROOTOWNER), to))
            {
                CannotMove(hwnd, _set.ForDesktop(_set.ShownDesktop));
                return;
            }
            ShellLogger.Info("Rooms: " + WhereIs(hwnd) + " went to " + to + (follow ? ", and Roda with it" : ""));
            if (follow) desktops.GoToWindow(hwnd, () => SetForeground(hwnd));
        }

        #endregion

        #region Making one (the room button on a desktop's row)

        /// <summary>The kind of the room this desktop is, in words, or null.</summary>
        public string DesktopRoom(Guid desktop) => _set.ForDesktop(desktop) is FeatureDesktop d ? FeatureKinds.DisplayName(d.Kind) : null;

#if !RODAPE
        /// <summary>The kinds for one of Windows' desktops, the room it is now ticked, with its stop line; then the rooms in a
        /// window (4387A), which the first desktop can have too. Another screen's own desktop has only those.</summary>
        public void FillDesktopRooms(ItemsControl menu, Guid desktop)
        {
            if (ScreenDesktops.Current?.Find(desktop) != null) { FillRoomWindowLines(menu, desktop); return; }
            DesktopService desktops = DesktopService.Instance;
            string blocked = desktops?.CanManage != true ? $"Not available on this Windows (build {Environment.OSVersion.Version.Build}) yet"
                : desktops.Desktops.Count == 0 || desktops.Desktops[0].Id == desktop ? "The first desktop is no room itself" : null;
            if (blocked != null) menu.Items.Add(new MenuItem { Header = blocked, IsEnabled = false });
            else FillWholeDesktopLines(menu, desktop);
            menu.Items.Add(new Separator());
            FillRoomWindowLines(menu, desktop);
        }

        private void FillWholeDesktopLines(ItemsControl menu, Guid desktop)
        {
            FeatureDesktop d = _set.ForDesktop(desktop);
            if (d == null) menu.Items.Add(new MenuItem { Header = "Make this desktop a room:", IsEnabled = false });
            foreach (MenuItem item in KindItems(kind =>
            {
                if (d == null) MakeOnDesktop(desktop, kind);
                else SetKind(d, kind);
            }))
            {
                item.IsChecked = d != null && (string)item.Tag == d.Kind;
                menu.Items.Add(item);
            }
            if (d == null) return;
            menu.Items.Add(new Separator());
            menu.Items.Add(StopItem(d));
        }

        private void MakeOnDesktop(Guid desktop, string kind)
        {
            FeatureDesktop d = _set.MakeOnDesktop(desktop, MainMonitorId(), kind);
            if (d == null) return;
            Save();
            ArrangeSoon();
            if (_set.IsOutOfSight(d)) return;   // it is set up when its desktop is shown
            SyncWebPages();
            BuildBars();
            Changed?.Invoke(this, EventArgs.Empty);
            SafetyScan();   // 1963B: the other programs' windows go to an ordinary desktop
        }

        /// <summary>A page that opened after the user had gone to another desktop comes to its room.</summary>
        private void BringPagesHere(FeatureDesktop d)
        {
            DesktopService desktops = DesktopService.Instance;
            foreach (IntPtr w in _open.Where(o => o.Desktop == d && o.Live).Select(o => o.Hwnd).Concat(OwnPageHandles(d)).ToList())
                if (!IsOnDesktopOf(d, w) && !desktops.IsOnEveryDesktop(w)) desktops.MoveWindow(w, desktops.Desktops.FirstOrDefault(x => x.Id == d.VirtualDesktop));
        }
#endif

        #endregion
    }
}
