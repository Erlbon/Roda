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
using Roda.Common.Localization;
using Roda.VirtualDesktops;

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

        public void Offer(string screens, Func<T> take, DateTime now)
        {
            if (_screens != null && screens != _screens)
            {
                _screens = screens;
                _heldUntil = now + Hold;
                Current = _previous;
                return;
            }
            if (now < _heldUntil) return;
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
        /// and its place. Kept while the PC's own screens are there; default with one screen.</summary>
        private SteadyNote<(List<NotedScreen> Screens, Dictionary<IntPtr, (int Screen, uint Process, WINDOWPLACEMENT Place)> Windows)> _screenNote = new();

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
                    if (_screenNote.Current.Screens != null) FoldScreens();
                }
                else
                {
                    var screens = AppBarScreen.FromAllScreens().ToList();
                    _screenNote.Offer(string.Join("|", screens.Select(s => $"{s.DeviceName} {s.Bounds} {s.Primary}")),
                        () => TakeScreenNote(screens), DateTime.UtcNow);
                }
            }
            catch (Exception ex) { ShellLogger.Warning("Session screens: " + ex.Message); }
        }

        private (List<NotedScreen>, Dictionary<IntPtr, (int, uint, WINDOWPLACEMENT)>) TakeScreenNote(List<AppBarScreen> screens)
        {
            if (screens.Count < 2) return default;
            var noted = screens.Select(s =>
            {
                ScreenId id = ScreenFacts(s.DeviceName).Id;
                var b = s.Bounds;
                return new NotedScreen { Monitor = id?.Monitor, DeviceName = s.DeviceName, Bounds = new Box(b.Left, b.Top, b.Width, b.Height), Main = s.Primary,
                    Number = _screenDesktops?.NumberOf(s.DeviceName) ?? 0 };
            }).ToList();
            var windows = new Dictionary<IntPtr, (int, uint, WINDOWPLACEMENT)>();
            foreach (IntPtr w in TopWindows())
            {
                int screen = noted.FindIndex(n => string.Equals(n.DeviceName, Native.ScreenOf(w).Device, StringComparison.OrdinalIgnoreCase));
                var place = new WINDOWPLACEMENT { length = Marshal.SizeOf<WINDOWPLACEMENT>() };
                if (screen < 0 || !GetWindowPlacement(w, ref place)) continue;
                Native.GetWindowThreadProcessId(w, out uint pid);
                windows[w] = (screen, pid, place);
            }
            return (noted, windows);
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
                    RECT r = pair.Value.Place.rcNormalPosition;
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
                PutBack(w, m);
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

        /// <summary>The window's place as noted at the PC: its normal rectangle, and minimised or maximised again.</summary>
        private static void PutBack(IntPtr w, MovedWindow m)
        {
            var place = new WINDOWPLACEMENT { length = Marshal.SizeOf<WINDOWPLACEMENT>() };
            if (!GetWindowPlacement(w, ref place)) return;
            place.rcNormalPosition = new RECT { Left = m.Left, Top = m.Top, Right = m.Right, Bottom = m.Bottom };
            place.showCmd = m.ShowCmd switch
            {
                SW_SHOWMAXIMIZED => SW_SHOWMAXIMIZED,
                SW_SHOWMINIMIZED => SW_SHOWMINNOACTIVE,
                _ => Native.SW_SHOWNOACTIVATE,
            };
            SetWindowPlacement(w, ref place);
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
        private struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        private struct WINDOWPLACEMENT
        {
            public int length;
            public int flags;
            public int showCmd;
            public POINT ptMinPosition;
            public POINT ptMaxPosition;
            public RECT rcNormalPosition;
        }

        [DllImport("user32.dll")] private static extern int GetSystemMetrics(int index);
        [DllImport("user32.dll")] private static extern bool GetWindowPlacement(IntPtr hwnd, ref WINDOWPLACEMENT place);
        [DllImport("user32.dll")] private static extern bool SetWindowPlacement(IntPtr hwnd, ref WINDOWPLACEMENT place);
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hwnd);
    }
}
