// Roda addition (new file, 13 Dec 2026, 2870A). Licensed under the Apache License 2.0.
// The PC's screens in an incoming remote session. While the PC's own screens are there, Roda keeps a note of which
// screen each window of the current desktop is on. When a remote session takes the screens away, the main screen's
// windows stay in front (the session shows the main screen as it looks at the PC) and each other screen becomes a
// virtual desktop with the number the screen has at the PC (else the next free one), named after where it stands ("Left
// screen"); its windows are moved there.
// Back at the PC the windows go back to their desktop and place, and those desktops are closed. What was done is kept
// in Roda's settings, so a restart of Roda (or of the PC) during the session can still undo it. Rooms' windows are on
// every desktop and are left alone here (1969B; 1972A is a later step).

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using ManagedShell.AppBar;
using ManagedShell.Common.Logging;
using Microsoft.Win32;
using Roda.Common.Localization;
using Roda.VirtualDesktops;
using Roda.Common;

namespace Roda.FeatureDesktops
{
    /// <summary>One of the PC's screens as the note saw it.</summary>
    public sealed class NotedScreen
    {
        /// <summary>From the EDID, or null.</summary>
        public string Monitor { get; set; }
        /// <summary>\\.\DISPLAY2</summary>
        public string DeviceName { get; set; }
        public Box Bounds { get; set; }
        /// <summary>The primary screen: the one a session shows.</summary>
        public bool Main { get; set; }
        /// <summary>The number its desktop button showed (2340A), or 0.</summary>
        public int Number { get; set; }
        /// <summary>It has been unplugged since the note.</summary>
        public bool WasAway { get; set; }
    }

    /// <summary>A window Roda moved to a screen's desktop, with where it was, so it can go back.</summary>
    public sealed class MovedWindow
    {
        public long Window { get; set; }
        /// <summary>Its program's process id, so a window handle reused after a restart of the PC is not moved.</summary>
        public uint Process { get; set; }
        public Guid From { get; set; }
        public int ShowCmd { get; set; }
        public int Left { get; set; }
        public int Top { get; set; }
        public int Right { get; set; }
        public int Bottom { get; set; }
    }

    /// <summary>What the fold did: the desktops it made and the windows it moved.</summary>
    public sealed class FoldedScreens
    {
        public List<Guid> Desktops { get; set; } = new List<Guid>();
        public List<MovedWindow> Windows { get; set; } = new List<MovedWindow>();

        private static readonly JsonSerializerOptions Json = new JsonSerializerOptions();

        public string ToText() => JsonSerializer.Serialize(this, Json);

        /// <summary>Null for empty or unreadable text (nothing to undo).</summary>
        public static FoldedScreens Parse(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            try { return JsonSerializer.Deserialize<FoldedScreens>(text, Json); }
            catch (JsonException) { return null; }
        }
    }

    /// <summary>A note that lasts through a change of screens. Windows moves windows to fit before it says the session
    /// is remote (13 s in the test VM), so when the screens differ from the last take, the take before it comes back
    /// (the last one may already hold moved windows) and nothing new is taken for <see cref="Hold"/>.</summary>
    public sealed class SteadyNote<T>
    {
        public static readonly TimeSpan Hold = TimeSpan.FromSeconds(30);
        private static readonly TimeSpan Step = TimeSpan.FromSeconds(2.5);   // just under the 3 s scan
        private T _previous;
        private string _screens;
        private DateTime _shiftedAt, _heldUntil;

        public T Current { get; private set; }

        /// <returns>The screens have changed since the last time.</returns>
        public bool Offer(string screens, Func<T> take, DateTime now)
        {
            if (_screens != null && screens != _screens)
            {
                _screens = screens;
                _heldUntil = now + Hold;
                Current = _previous;
                return true;
            }
            if (now < _heldUntil) return false;
            T taken = take();
            if (_screens == null || _heldUntil != default)
            {
                _previous = taken;
                _shiftedAt = now;
                _heldUntil = default;
            }
            else if (now - _shiftedAt >= Step)
            {
                _previous = Current;
                _shiftedAt = now;
            }
            Current = taken;
            _screens = screens;
            return false;
        }
    }

    public static class SessionScreens
    {
        /// <summary>The noted screen is connected now: the same monitor by its EDID id; by its name only when it had
        /// no id (a session's screen can take the name \\.\DISPLAY1 of the PC's own).</summary>
        public static bool IsPresent(NotedScreen s, IReadOnlyList<ScreenId> now) =>
            s.Monitor != null
                ? now.Any(n => string.Equals(n.Monitor, s.Monitor, StringComparison.OrdinalIgnoreCase))
                : now.Any(n => string.Equals(n.DeviceName, s.DeviceName, StringComparison.OrdinalIgnoreCase));

        /// <summary>The window's screen has been away, and Windows did not put the window back on it as it was.</summary>
        public static bool LeftBehind(NotedScreen home, NotedScreen on, bool wasMinimised, bool isMinimised) =>
            home.WasAway && (on != home || (isMinimised && !wasMinimised));

        /// <summary>The screens that become desktops: every noted screen but the main one that is gone now, in the order of
        /// their numbers at the PC, or without numbers from left to right (then top to bottom). Each is named after where it
        /// stands from the main screen; two on the same side get a number ("Left screen 2").</summary>
        public static List<(NotedScreen Screen, string Name)> ToFold(IReadOnlyList<NotedScreen> noted, IReadOnlyList<ScreenId> now)
        {
            NotedScreen main = noted.FirstOrDefault(s => s.Main);
            if (main == null) return new List<(NotedScreen, string)>();
            List<NotedScreen> gone = noted.Where(s => !s.Main && !IsPresent(s, now))
                .OrderBy(s => s.Number).ThenBy(s => s.Bounds.Left).ThenBy(s => s.Bounds.Top).ToList();
            List<string> sides = gone.Select(s => Side(main.Bounds, s.Bounds)).ToList();
            var result = new List<(NotedScreen, string)>();
            for (int i = 0; i < gone.Count; i++)
            {
                int same = sides.Count(x => x == sides[i]);
                int nth = sides.Take(i + 1).Count(x => x == sides[i]);
                result.Add((gone[i], same > 1 ? sides[i] + " " + nth : sides[i]));
            }
            return result;
        }

        private static string Side(Box main, Box s)
        {
            int dx = (s.Left + s.Width / 2) - (main.Left + main.Width / 2);
            int dy = (s.Top + s.Height / 2) - (main.Top + main.Height / 2);
            if (Math.Abs(dx) >= Math.Abs(dy)) return dx < 0 ? "Left screen" : "Right screen";
            return dy < 0 ? "Upper screen" : "Lower screen";
        }
    }

    public sealed partial class FeatureDesktopHost
    {
        /// <summary>The PC's screens and, per window on the current desktop, the screen it is on (index into Screens)
        /// and its place.</summary>
        private sealed class ScreenNote
        {
            public string Arrangement { get; init; }
            /// <summary>From left to right.</summary>
            public List<NotedScreen> Screens { get; init; }
            public Dictionary<IntPtr, (int Screen, uint Process, WINDOWPLACEMENT Place)> Windows { get; init; }
        }

        /// <summary>Kept while the PC's own screens are there; null with one screen.</summary>
        private SteadyNote<ScreenNote> _screenNote = new();

        private FoldedScreens _folded;

        /// <summary>Called on every screen change and with the safety scan (3 s).</summary>
        private void CheckSessionScreens()
        {
            try
            {
                _folded ??= FoldedScreens.Parse(_options.SessionScreens);
                bool remote = GetSystemMetrics(SM_REMOTESESSION) != 0;
                if (_folded != null)
                {
                    if (!remote) UnfoldScreens();
                }
                else if (remote)
                {
                    if (_screenNote.Current != null) FoldScreens();
                }
                else
                {
                    List<NotedScreen> screens = AppBarScreen.FromAllScreens().Select(s =>
                    {
                        ScreenId id = ScreenFacts(s.DeviceName).Id;
                        var b = s.Bounds;
                        return new NotedScreen { Monitor = id?.Monitor, DeviceName = s.DeviceName, Bounds = new Box(b.Left, b.Top, b.Width, b.Height), Main = s.Primary,
                            Number = _screenDesktops?.NumberOf(s.DeviceName) ?? 0 };
                    }).OrderBy(s => s.Bounds.Left).ThenBy(s => s.Bounds.Top).ToList();
                    string arrangement = string.Join("|", screens.Select(s => $"{s.Monitor ?? s.DeviceName} {s.Bounds} {s.Main}"));
                    if (_screenNote.Offer(arrangement, () => TakeScreenNote(arrangement, screens), DateTime.UtcNow)) ScreensWentOrCame(arrangement, screens);
                }
            }
            catch (Exception ex) { ShellLogger.Warning("Session screens: " + ex.Message); }
        }

        private static ScreenNote TakeScreenNote(string arrangement, List<NotedScreen> screens)
        {
            if (screens.Count < 2) return null;
            var windows = new Dictionary<IntPtr, (int, uint, WINDOWPLACEMENT)>();
            foreach (IntPtr w in TopWindows())
            {
                int screen = IndexOfScreen(screens, w);
                var place = new WINDOWPLACEMENT { length = Marshal.SizeOf<WINDOWPLACEMENT>() };
                if (screen < 0 || !GetWindowPlacement(w, ref place)) continue;
                if (place.showCmd is SW_SHOWMINIMIZED or SW_SHOWMAXIMIZED) place.rcNormalPosition = Moved(place.rcNormalPosition, 1);
                else Native.GetWindowRect(w, out place.rcNormalPosition);   // a snapped window stands elsewhere than in its normal place
                Native.GetWindowThreadProcessId(w, out uint pid);
                windows[w] = (screen, pid, place);
            }
            return new ScreenNote { Arrangement = arrangement, Screens = screens, Windows = windows };
        }

        private static int IndexOfScreen(List<NotedScreen> screens, IntPtr window)
        {
            string device = Native.ScreenOf(window).Device;
            return screens.FindIndex(s => string.Equals(s.DeviceName, device, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Windows counts a window's normal place from the corner of its screen's free area, and that corner is another
        /// one until Roda's bars stand again: from that to the place on the screen (1), or back (-1).</summary>
        private static Native.RECT Moved(Native.RECT r, int way)
        {
            var screen = System.Windows.Forms.Screen.FromRectangle(System.Drawing.Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom));
            int x = way * (screen.WorkingArea.Left - screen.Bounds.Left), y = way * (screen.WorkingArea.Top - screen.Bounds.Top);
            return new Native.RECT { Left = r.Left + x, Top = r.Top + y, Right = r.Right + x, Bottom = r.Bottom + y };
        }

        // ---- a screen that comes back at the PC (25 Dec 2026) ----
        // Windows puts a returning screen's windows back on it, unless "Remember window locations based on monitor connection"
        // is off in its settings. It forgets them when the free area of a second screen changes about three times meanwhile, and
        // each of Roda's bars is such a change when several screens go and come. Roda puts back what Windows left behind.

        private readonly Dictionary<string, ScreenNote> _left = new();   // by arrangement, as it was just before the screens changed
        private ScreenNote _cameBack;

        private void ScreensWentOrCame(string arrangement, List<NotedScreen> screens)
        {
            if (_screenNote.Current != null) _left[_screenNote.Current.Arrangement] = _screenNote.Current;
            // by its name too: two of the same make with no serial number share an id
            foreach (NotedScreen s in _left.Values.SelectMany(n => n.Screens)) s.WasAway |= !screens.Any(n => n.Monitor == s.Monitor && n.DeviceName == s.DeviceName);
            _putBackSoon.Stop();
            using RegistryKey desktop = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop");
            if (!_left.TryGetValue(arrangement, out _cameBack) || desktop?.GetValue("RestorePreviousStateRecalcBehavior") is 1) return;
            // the same monitor in the same place can have another name now (a docking station)
            for (int i = 0; i < screens.Count; i++) _cameBack.Screens[i].DeviceName = screens[i].DeviceName;
            _putBackSoon.Start();
        }

        private void PutLeftBehindBack()
        {
            _putBackSoon.Stop();
            IntPtr front = Native.GetForegroundWindow();
            int back = 0;
            foreach (var (w, noted) in _cameBack.Windows)
            {
                NotedScreen home = _cameBack.Screens[noted.Screen];
                if (!SameWindow(w, noted.Process) || !IsTopWindow(w) || IsFeatureScreen(home.DeviceName)) continue;
                NotedScreen on = _cameBack.Screens.ElementAtOrDefault(IndexOfScreen(_cameBack.Screens, w));
                if (!SessionScreens.LeftBehind(home, on, noted.Place.showCmd == SW_SHOWMINIMIZED, Native.IsIconic(w))) continue;
                PutBack(w, noted.Place.showCmd, noted.Place.rcNormalPosition);
                back++;
            }
            foreach (NotedScreen s in _cameBack.Screens) s.WasAway = false;
            _screenNote = new();   // as it stands now, should a screen go again soon
            if (back == 0) return;
            if (front != IntPtr.Zero) SetForegroundWindow(front);   // a maximised window put back takes the front
            _screenDesktops?.Refresh();
            ShellLogger.Info($"Screens: windows that Windows had left behind and Roda put back on their screen: {back}");
        }

        private void FoldScreens()
        {
            DesktopService desktops = DesktopService.Instance;
            if (desktops == null || !desktops.CanManage || desktops.Current == null) return;
            // a session's screen can have the name of one of the PC's (\\.\DISPLAY2): read the monitors again
            lock (_screenFacts) _screenFacts.Clear();
            List<ScreenId> now = AppBarScreen.FromAllScreens().Select(s => ScreenFacts(s.DeviceName).Id).ToList();
            var note = _screenNote.Current;
            var plan = SessionScreens.ToFold(note.Screens, now);
            if (plan.Count == 0) return;   // the PC's screens are still there: not yet, or a session that keeps them

            Guid current = desktops.Current.Id;
            var folded = new FoldedScreens();
            foreach (var (screen, name) in plan)
            {
                DesktopInfo d = desktops.Create(switchTo: false);
                if (d == null) break;
                folded.Desktops.Add(d.Id);
                if (screen.Number > 0) _screenDesktops?.StandFor(d.Id, screen.Number);   // before the rename, which reads the numbers again
                desktops.Rename(d, DisplayString.Translate(name));   // a desktop's name is shown as it is
                int index = note.Screens.IndexOf(screen);
                foreach (var pair in note.Windows.Where(p => p.Value.Screen == index))
                {
                    IntPtr w = pair.Key;
                    if (!SameWindow(w, pair.Value.Process) || desktops.DesktopOf(w) != current || desktops.IsOnEveryDesktop(w)) continue;
                    if (!desktops.MoveWindow(w, d)) continue;
                    Native.RECT r = pair.Value.Place.rcNormalPosition;
                    folded.Windows.Add(new MovedWindow
                    {
                        Window = w.ToInt64(), Process = pair.Value.Process, From = current, ShowCmd = pair.Value.Place.showCmd,
                        Left = r.Left, Top = r.Top, Right = r.Right, Bottom = r.Bottom,
                    });
                }
            }
            _folded = folded;
            _screenNote = new();
            _options.SessionScreens = folded.ToText();
        }

        private void UnfoldScreens()
        {
            DesktopService desktops = DesktopService.Instance;
            if (desktops == null || !desktops.CanManage) return;   // Explorer not running yet: try again with the next scan
            IntPtr front = Native.GetForegroundWindow();
            foreach (MovedWindow m in _folded.Windows)
            {
                IntPtr w = new IntPtr(m.Window);
                if (!SameWindow(w, m.Process)) continue;
                DesktopInfo from = desktops.Desktops.FirstOrDefault(d => d.Id == m.From);
                if (from != null) desktops.MoveWindow(w, from);
                PutBack(w, m.ShowCmd, new Native.RECT { Left = m.Left, Top = m.Top, Right = m.Right, Bottom = m.Bottom });
            }
            foreach (Guid id in _folded.Desktops)
            {
                DesktopInfo d = desktops.Desktops.FirstOrDefault(x => x.Id == id);
                if (d != null) desktops.Close(d);
            }
            if (front != IntPtr.Zero) SetForegroundWindow(front);   // a maximised window put back takes the front
            _folded = null;
            _options.SessionScreens = "";
        }

        /// <summary>The window's place as noted at the PC: its rectangle on the screen, and minimised or maximised again.</summary>
        private static void PutBack(IntPtr w, int showCmd, Native.RECT normal)
        {
            var place = new WINDOWPLACEMENT { length = Marshal.SizeOf<WINDOWPLACEMENT>() };
            if (IsHungAppWindow(w) || !GetWindowPlacement(w, ref place)) return;   // moving a hung window would hang Roda with it
            place.rcNormalPosition = Moved(normal, -1);
            place.showCmd = showCmd == SW_SHOWMINIMIZED ? SW_SHOWMINNOACTIVE : Native.SW_SHOWNOACTIVATE;
            SetWindowPlacement(w, ref place);
            SetWindowPlacement(w, ref place);   // twice: a window that Windows had minimised comes up on the screen it was minimised on
            if (showCmd == SW_SHOWMAXIMIZED) Native.ShowWindow(w, SW_SHOWMAXIMIZED);   // a maximised window is not moved to another screen in one go
        }

        private static bool SameWindow(IntPtr w, uint process)
        {
            if (!IsWindow(w)) return false;
            Native.GetWindowThreadProcessId(w, out uint pid);
            return pid == process;
        }

        private const int SM_REMOTESESSION = 0x1000;
        private const int SW_SHOWMINIMIZED = 2;
        private const int SW_SHOWMAXIMIZED = 3;
        private const int SW_SHOWMINNOACTIVE = 7;

        [StructLayout(LayoutKind.Sequential)]
        private struct WINDOWPLACEMENT
        {
            public int length;
            public int flags;
            public int showCmd;
            public POINT ptMinPosition;
            public POINT ptMaxPosition;
            public Native.RECT rcNormalPosition;
        }

        [DllImport("user32.dll")] private static extern int GetSystemMetrics(int index);
        [DllImport("user32.dll")] private static extern bool IsHungAppWindow(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern bool GetWindowPlacement(IntPtr hwnd, ref WINDOWPLACEMENT place);
        [DllImport("user32.dll")] private static extern bool SetWindowPlacement(IntPtr hwnd, ref WINDOWPLACEMENT place);
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hwnd);
    }
}
