// Roda addition (new file, 7 Dec 2026, 1937C-1939C, 1963B, 1964B, 1969B, 1972A, 1975B-1977A, 1987A, 1991B,
// 2144A-2149A). Licensed under the Apache License 2.0.
// The AI desktop: one screen given over to AI programs. Its own feature-desktop base, built apart from the media
// desktop's so the two can be compared (Erlend, 7 Dec 2026); only Roda.Ai is shared.
//   Which screen: the one picked with "Make this screen a feature desktop > AI" (2144A), kept in Settings.AiScreen by
//     the monitor's EDID id (ScreenKey). Unplugged, the AI desktop rests and the windows stay where Windows puts them;
//     plugged back in, they go back (1969B). Never on the last screen (1972A).
//   What goes there: AI apps found by their client profile, and terminals whose AI session reported (1939C, 1975B).
//     They lose their title bars and edges while there (1938D) and get them back when they leave or the AI desktop
//     stops. Other windows are kept off (1963B): one that shows there moves to the screen last worked on, one dragged
//     there goes back to where the drag began.
//   How: one of three layouts (1976D): the one in front fills the screen; a grid; one large with the others as live
//     pictures in a strip (2146B, StripWindow), on the side of a wide screen, else at the bottom (2147C). Windows that
//     wait behind run in Windows' efficiency mode when nothing else of their program is in view (1991B).
//   No app bar or action centre on that screen (1964B, FeatureScreens); its secondary bar is AiDesktopBar.
// UI thread only. Not in RodaPE.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using ManagedShell.Common.Logging;
using Microsoft.Win32;
using Roda.ActionCentre;
using Roda.Ai;
using Roda.Common;
using Roda.ScreenGrab;
using WinForms = System.Windows.Forms;
// main's Roda.Common.FeatureScreens (the desktop's link to the shared feature desktops) has the same name; the AI
// desktop keeps its own register in Roda.ActionCentre until 2295A folds it into the shared base
using FeatureScreens = Roda.ActionCentre.FeatureScreens;

namespace Roda.AiDesktop
{
    public sealed class AiDesktopHost
    {
        public static AiDesktopHost Instance { get; private set; }

        private readonly Settings _settings;
        private readonly Dispatcher _dispatcher;
        private readonly int _self = Environment.ProcessId;

        /// <summary>The AI screen's device name (\\.\DISPLAY2) while the AI desktop is on, else null.</summary>
        public string ScreenDevice { get; private set; }

        /// <summary>The AI desktop started or stopped (the secondary bar opens or closes).</summary>
        public event Action Changed;

        /// <summary>Sessions or AI windows changed: the bar draws its icons again.</summary>
        public event Action IconsChanged;

        /// <summary>Opens the AI page of Roda's settings (set by Roda).</summary>
        public Action OpenAiSettings { get; set; }

        public WindowOrder Order { get; } = new WindowOrder();

        private sealed class Managed
        {
            public int? StyleBefore;
            public string Client;
            public Rectangle Target;
            public int Tries;
            /// <summary>Windows Terminal: how much of its top (the tab row) is clipped away on the AI screen; 0 for others.</summary>
            public int Cut;
        }

        /// <summary>How much of a window's top is clipped away (Windows Terminal's tab row, Erlend's A, 7 Dec 2026).</summary>
        internal int TabRowCutOf(long hwnd) => _managed.TryGetValue(hwnd, out Managed m) ? m.Cut : 0;

        private readonly Dictionary<long, Managed> _managed = new Dictionary<long, Managed>();
        private readonly Dictionary<long, (uint Pid, string Client)> _kinds = new Dictionary<long, (uint, string)>();
        private readonly HashSet<long> _cannotMove = new HashSet<long>();
        private readonly Dictionary<long, Rectangle> _dragStart = new Dictionary<long, Rectangle>();
        private readonly Dictionary<int, uint> _throttled = new Dictionary<int, uint>();
        private readonly Dictionary<string, string> _monitorIds = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private string _lastWorkedScreen;
        private string _layoutKey;
        private string _iconsKey;
        private StripWindow _strip;
        private DispatcherTimer _timer;
        private DispatcherTimer _soon;
        private readonly List<IntPtr> _hooks = new List<IntPtr>();
        private Native.WinEventDelegate _proc;   // kept alive while the hooks are set

        private AiDesktopHost(Settings settings)
        {
            _settings = settings;
            _dispatcher = System.Windows.Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher;   // Roda's window thread
        }

        /// <summary>Starts at Roda's start (desktop build). The AI desktop itself comes on only when a screen is picked.</summary>
        public static void Start(Settings settings)
        {
            if (Instance != null) return;
            Instance = new AiDesktopHost(settings);
            if (Instance._dispatcher.CheckAccess()) Instance.Init();
            else Instance._dispatcher.Invoke(Instance.Init);   // the hooks and timers belong on the window thread
        }

        private void Init()
        {
            FeatureScreens.Register(d => d != null && string.Equals(d, ScreenDevice, StringComparison.OrdinalIgnoreCase), MenuLinesFor);
            SendToAiHook.AiDesktopFront = () => ScreenDevice == null ? 0 : Order.Front;
            AiHub.Sessions.Changed += OnSessionChanged;
            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
            AppDomain.CurrentDomain.ProcessExit += (s, e) => ReleaseAll();   // title bars back, efficiency off
            _soon = new DispatcherTimer(DispatcherPriority.Background, _dispatcher) { Interval = TimeSpan.FromMilliseconds(150) };
            _soon.Tick += (s, e) => { _soon.Stop(); Scan(); };
            Resolve();
        }

        /// <summary>At Roda's end: every window gets its title bar back and leaves efficiency mode.</summary>
        public void Shutdown()
        {
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            AiHub.Sessions.Changed -= OnSessionChanged;
            Deactivate();
        }

        // ---- which screen ----

        private List<ScreenId> ScreensNow()
        {
            var list = new List<ScreenId>();
            foreach (WinForms.Screen s in WinForms.Screen.AllScreens)
            {
                if (!_monitorIds.TryGetValue(s.DeviceName, out string id))
                    _monitorIds[s.DeviceName] = id = Native.MonitorId(s.DeviceName);
                list.Add(new ScreenId { DeviceName = s.DeviceName, Monitor = id });
            }
            return list;
        }

        /// <summary>Turns the AI desktop on or off to match the setting and the screens plugged in now.</summary>
        public void Resolve()
        {
            ScreenId stored = ScreenKey.Parse(_settings.AiScreen);
            string device = null;
            if (stored != null && WinForms.Screen.AllScreens.Length >= 2) device = ScreenKey.Find(stored, ScreensNow());
            if (device == null) { Deactivate(); return; }
            if (string.Equals(device, ScreenDevice, StringComparison.OrdinalIgnoreCase)) { Scan(); return; }
            Deactivate();
            Activate(device);
        }

        private void OnDisplaySettingsChanged(object sender, EventArgs e) =>
            _dispatcher.BeginInvoke(new Action(() => { _monitorIds.Clear(); _layoutKey = null; Resolve(); }), DispatcherPriority.Background);

        /// <summary>2144A: "Make this screen a feature desktop > AI". False with the reason when it cannot be (1972A).</summary>
        public bool MakeAiScreen(string device, out string reason)
        {
            reason = null;
            if (WinForms.Screen.AllScreens.Length < 2)
            {
                reason = "The AI desktop needs a second screen: it is never put on the last one.";
                return false;
            }
            if (!WinForms.Screen.AllScreens.Any(s => string.Equals(s.DeviceName, device, StringComparison.OrdinalIgnoreCase)))
            {
                reason = "That screen is not there any more.";
                return false;
            }
            _monitorIds.Remove(device);
            _settings.AiScreen = ScreenKey.Format(new ScreenId { DeviceName = device, Monitor = Native.MonitorId(device) });
            ShellLogger.Info($"AI desktop: {device} is the AI screen ({_settings.AiScreen})");
            Resolve();
            return true;
        }

        /// <summary>"Stop using this screen for AI": the windows stay, with their title bars back.</summary>
        public void StopAiScreen()
        {
            _settings.AiScreen = null;
            ShellLogger.Info("AI desktop: stopped");
            Resolve();
        }

        private void Activate(string device)
        {
            ScreenDevice = device;
            _layoutKey = null;
            _proc = OnWinEvent;
            _hooks.Add(Native.Hook(Native.EVENT_SYSTEM_FOREGROUND, Native.EVENT_SYSTEM_FOREGROUND, _proc));
            _hooks.Add(Native.Hook(Native.EVENT_SYSTEM_MOVESIZESTART, Native.EVENT_SYSTEM_MOVESIZEEND, _proc));
            _hooks.Add(Native.Hook(Native.EVENT_SYSTEM_MINIMIZEEND, Native.EVENT_SYSTEM_MINIMIZEEND, _proc));
            _hooks.Add(Native.Hook(Native.EVENT_OBJECT_SHOW, Native.EVENT_OBJECT_SHOW, _proc));
            _timer = new DispatcherTimer(DispatcherPriority.Background, _dispatcher) { Interval = TimeSpan.FromSeconds(1) };
            _timer.Tick += (s, e) => Scan();
            _timer.Start();
            ShellLogger.Info($"AI desktop: on, on {device}");
            Changed?.Invoke();
            FeatureScreens.RaiseChanged();   // 1964B: the edge strips leave that screen
            Scan();
        }

        private void Deactivate()
        {
            if (ScreenDevice == null) return;
            _timer?.Stop();
            _timer = null;
            foreach (IntPtr h in _hooks) if (h != IntPtr.Zero) Native.UnhookWinEvent(h);
            _hooks.Clear();
            ReleaseAll();
            _strip?.Close();
            _strip = null;
            ScreenDevice = null;
            _layoutKey = _iconsKey = null;
            ShellLogger.Info("AI desktop: off");
            Changed?.Invoke();
            FeatureScreens.RaiseChanged();
            IconsChanged?.Invoke();
        }

        private void ReleaseAll()
        {
            foreach (var kv in _managed.ToList()) Release(kv.Key);
            foreach (var kv in _throttled.ToList())
            {
                try { Native.SetEfficiency(kv.Key, false, kv.Value); } catch (Exception) { }
            }
            _throttled.Clear();
            while (Order.Count > 0) Order.Remove(Order.All[0]);
        }

        private void Release(long hwnd)
        {
            if (!_managed.TryGetValue(hwnd, out Managed m)) return;
            _managed.Remove(hwnd);
            var h = new IntPtr(hwnd);
            if (m.Cut > 0 && Native.IsWindow(h))
            {
                try { Native.ClipTop(h, 0); } catch (Exception) { }   // the tab row back
            }
            if (m.StyleBefore != null && Native.IsWindow(h))
            {
                try { Native.GiveTitleBarBack(h, m.StyleBefore.Value); } catch (Exception) { }
            }
        }

        // ---- events ----

        private void OnWinEvent(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
        {
            if (hwnd == IntPtr.Zero || idObject != Native.OBJID_WINDOW || idChild != 0 || ScreenDevice == null) return;
            IntPtr root = Native.GetAncestor(hwnd, Native.GA_ROOT);
            if (root == IntPtr.Zero) root = hwnd;
            long r = root.ToInt64();
            switch (ev)
            {
                case Native.EVENT_SYSTEM_FOREGROUND:
                    if (Order.Contains(r))
                    {
                        // alt-tab or a click on a window behind: it takes the large place
                        if (Order.Bring(r)) ApplyLayout(zOrder: false);
                    }
                    else
                    {
                        string on = ScreenOf(root);
                        if (on != null && !string.Equals(on, ScreenDevice, StringComparison.OrdinalIgnoreCase)) _lastWorkedScreen = on;
                        ScanSoon();
                    }
                    break;
                case Native.EVENT_SYSTEM_MOVESIZESTART:
                    _dragStart[r] = Native.WindowRect(root);
                    break;
                case Native.EVENT_SYSTEM_MOVESIZEEND:
                    if (_dragStart.TryGetValue(r, out Rectangle start))
                    {
                        _dragStart.Remove(r);
                        // 1963B: a window dragged onto the AI screen goes back to where the drag began
                        if (!Order.Contains(r) && OnAiScreen(root) && !IsAi(root, out _)) Native.SetBounds(root, start);
                    }
                    ScanSoon();
                    break;
                default:
                    ScanSoon();
                    break;
            }
        }

        private void OnSessionChanged(AiStateChange c)
        {
            if (ScreenDevice == null) return;
            ScanSoon();
            RaiseIcons(force: true);
        }

        private void ScanSoon()
        {
            if (ScreenDevice == null) return;
            _soon.Stop();
            _soon.Start();
        }

        // ---- the windows ----

        private WinForms.Screen AiScreen() =>
            ScreenDevice == null ? null : WinForms.Screen.AllScreens.FirstOrDefault(s => string.Equals(s.DeviceName, ScreenDevice, StringComparison.OrdinalIgnoreCase));

        private static string ScreenOf(IntPtr h)
        {
            try { return WinForms.Screen.FromRectangle(Native.VisibleRect(h)).DeviceName; }
            catch (Exception) { return null; }
        }

        private bool OnAiScreen(IntPtr h) => string.Equals(ScreenOf(h), ScreenDevice, StringComparison.OrdinalIgnoreCase);

        /// <summary>An AI window: an app its profile recognises (not a terminal tool), or a window an AI session reported from.</summary>
        private bool IsAi(IntPtr h, out string client)
        {
            long k = h.ToInt64();
            AiSession s = AiHub.Sessions.All.FirstOrDefault(x => x.Hwnd == k);
            if (s != null) { client = s.Client; return true; }
            if (!_kinds.TryGetValue(k, out var kind))
            {
                uint pid = Native.Pid(h);
                string found = null;
                try
                {
                    string program = Native.ProgramPath(pid);
                    string appId = Native.WindowAppId(h) ?? Native.ProcessAppId(pid);
                    ClientProfile p = AiHub.Profiles.ForWindow(program, appId);
                    if (p != null && !p.Windows.Terminal && string.Equals(p.Kind ?? "ai", "ai", StringComparison.OrdinalIgnoreCase)) found = p.Id;
                }
                catch (Exception ex) { ShellLogger.Debug($"AI desktop: could not read a window's program: {ex.Message}"); }
                _kinds[k] = kind = (pid, found ?? "");
            }
            client = kind.Client.Length > 0 ? kind.Client : null;
            return client != null;
        }

        private static readonly HashSet<string> ShellClasses = new HashSet<string>(StringComparer.Ordinal)
        {
            "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd",
        };

        /// <summary>Looks at every window: AI ones join the AI screen, others leave it; then the layout and the bar.</summary>
        public void Scan()
        {
            WinForms.Screen screen = AiScreen();
            if (screen == null) { if (ScreenDevice != null) Resolve(); return; }
            var alive = new HashSet<long>();
            var visible = new List<(int, long)>();
            List<IntPtr> top = Native.TopWindows();
            foreach (IntPtr h in top)
            {
                if (!Native.IsAppWindow(h)) continue;
                uint pid = Native.Pid(h);
                if (pid == _self) continue;
                long k = h.ToInt64();
                bool minimised = Native.IsIconic(h);
                if (!minimised) visible.Add(((int)pid, k));
                if (IsAi(h, out string client))
                {
                    if (minimised) continue;   // comes back into the layout when it is restored
                    alive.Add(k);
                    if (!Order.Contains(k)) Adopt(h, client);
                }
                else if (!minimised && OnAiScreen(h) && !ShellClasses.Contains(Native.ClassName(h)))
                {
                    KeepOff(h);
                }
            }
            foreach (long gone in Order.All.Where(k => !alive.Contains(k)).ToList()) Release(gone);
            Order.Keep(alive);
            foreach (long dead in _kinds.Keys.Where(k => !Native.IsWindow(new IntPtr(k))).ToList()) _kinds.Remove(dead);
            foreach (long k in _cannotMove.ToList())
            {
                var h = new IntPtr(k);
                if (!Native.IsWindow(h) || !OnAiScreen(h)) ForgetCannotMove(k);   // gone, or moved off by hand
            }
            ApplyLayout(zOrder: false);
            KeepAboveUnmovable(top);
            Efficiency(visible);
            RaiseIcons(force: false);
        }

        private void Adopt(IntPtr h, string client)
        {
            long k = h.ToInt64();
            var m = new Managed { Client = client };
            try { m.StyleBefore = Native.TakeTitleBar(h); }   // 1938D
            catch (Exception ex) { ShellLogger.Debug($"AI desktop: title bar stays on {Native.Title(h)}: {ex.Message}"); }
            // Windows Terminal draws its own tab row, with its own buttons, so taking the title bar leaves it: it is
            // clipped away instead (Erlend's A, 7 Dec 2026). Tabs still change with Ctrl+Tab; the AI bar names the sessions.
            if (Native.ClassName(h) == Native.TerminalClass)
            {
                m.Cut = Native.TabRowCut(h);
                ShellLogger.Info(m.Cut > 0 ? $"AI desktop: the tab row of \"{Native.Title(h)}\" is clipped ({m.Cut} px)"
                                           : $"AI desktop: could not find the tab row of \"{Native.Title(h)}\"");
            }
            _managed[k] = m;
            Order.Add(k);
            if (Native.GetForegroundWindow() == h) Order.Bring(k);
            _layoutKey = null;
            ShellLogger.Info($"AI desktop: took \"{Native.Title(h)}\" ({client})");
        }

        /// <summary>1963B: a window that is not an AI one moves to the screen last worked on.</summary>
        private void KeepOff(IntPtr h)
        {
            long k = h.ToInt64();
            if (_cannotMove.Contains(k)) return;
            WinForms.Screen target = WinForms.Screen.AllScreens.FirstOrDefault(s => string.Equals(s.DeviceName, _lastWorkedScreen, StringComparison.OrdinalIgnoreCase)
                                                                                    && !string.Equals(s.DeviceName, ScreenDevice, StringComparison.OrdinalIgnoreCase))
                                     ?? WinForms.Screen.AllScreens.FirstOrDefault(s => s.Primary && !string.Equals(s.DeviceName, ScreenDevice, StringComparison.OrdinalIgnoreCase))
                                     ?? WinForms.Screen.AllScreens.FirstOrDefault(s => !string.Equals(s.DeviceName, ScreenDevice, StringComparison.OrdinalIgnoreCase));
            if (target == null) return;
            Rectangle now = Native.WindowRect(h), area = target.WorkingArea;
            int w = Math.Min(now.Width, area.Width), hgt = Math.Min(now.Height, area.Height);
            var dest = new Rectangle(area.Left + (area.Width - w) / 2, area.Top + (area.Height - hgt) / 2, w, hgt);
            Native.SetBounds(h, dest);
            if (OnAiScreen(h))
            {
                _cannotMove.Add(k);   // an administrator's window, or one that refuses: Windows' own cannot be stopped
                ShellLogger.Info($"AI desktop: could not move \"{Native.Title(h)}\" off the AI screen");
                TellCannotMove(h);
            }
            else ShellLogger.Info($"AI desktop: moved \"{Native.Title(h)}\" to {target.DeviceName}");
        }

        // ---- windows Roda may not move (7 Dec 2026) ----
        // A window that runs as administrator cannot be moved, sent back or minimised by a Roda that does not: Windows
        // refuses with "access denied" (tried live with an elevated console). Roda says so once in the action centre,
        // keeps the AI windows and the strip above it while it is not the window in use, and tries again once it has
        // left the AI screen and comes back.

        private readonly Dictionary<long, Guid> _cannotMoveAlerts = new Dictionary<long, Guid>();

        private void TellCannotMove(IntPtr h)
        {
            var center = ActionCentreHost.Instance?.Center;
            if (center == null) return;
            long k = h.ToInt64();
            string title = Native.Title(h);
            if (string.IsNullOrWhiteSpace(title)) title = "A window";
            var alert = center.Post(new Alert
            {
                Key = "ai-desktop-cannot-move:" + k,
                Source = "AI desktop",
                Title = "\"" + title + "\" stays on the AI screen",
                Message = Native.IsElevated(Native.Pid(h)) == true
                    ? "It runs as administrator, so Windows does not let Roda move it. Drag it to another screen or minimise it; the AI windows stay in front of it meanwhile."
                    : "Windows did not let Roda move it. Drag it to another screen or minimise it; the AI windows stay in front of it meanwhile.",
                Colour = AlertColour.Neutral,
            });
            if (alert != null) _cannotMoveAlerts[k] = alert.Id;
        }

        /// <summary>Forgets a window Roda could not move once it is gone or off the AI screen, and takes its alert away.</summary>
        private void ForgetCannotMove(long k)
        {
            _cannotMove.Remove(k);
            if (_cannotMoveAlerts.Remove(k, out Guid id)) ActionCentreHost.Instance?.Center.Dismiss(id);
        }

        /// <summary>Puts the AI windows (front first) and the strip back above a window Roda could not move, when that
        /// window has come above them and is not the one in use. windowsTopDown is every window, topmost first.</summary>
        private void KeepAboveUnmovable(List<IntPtr> windowsTopDown)
        {
            if (_cannotMove.Count == 0 || Order.Count == 0) return;
            IntPtr fg = Native.GetForegroundWindow();
            if (_cannotMove.Contains(fg.ToInt64())) return;   // in use: it may be in front
            int front = windowsTopDown.IndexOf(new IntPtr(Order.Front));
            bool covered = windowsTopDown.Take(front < 0 ? 0 : front)
                .Any(w => _cannotMove.Contains(w.ToInt64()) && !Native.IsIconic(w) && OnAiScreen(w));
            if (!covered) return;
            List<long> all = Order.All.ToList();
            for (int i = all.Count - 1; i >= 0; i--) Native.RaiseFromBehind(new IntPtr(all[i]));   // the front one last, so it ends on top
            _strip?.RaiseStrip();
        }

        // ---- the layout ----

        public AiLayout Layout => Layouts.Parse(_settings.AiLayout);
        public StripSide Side => Layouts.ParseSide(_settings.AiStripSide);

        public void SetLayout(AiLayout layout)
        {
            _settings.AiLayout = layout == AiLayout.LargeStrip ? null : layout.ToString();
            _layoutKey = null;
            ApplyLayout(zOrder: true);
            RaiseIcons(force: true);
        }

        public void SetSide(StripSide side)
        {
            _settings.AiStripSide = side == StripSide.Auto ? null : side.ToString();
            _layoutKey = null;
            ApplyLayout(zOrder: false);
            RaiseIcons(force: true);
        }

        /// <summary>A click on a picture in the strip, an icon on the bar or a line in the menu: that window takes the
        /// large place and comes to the front.</summary>
        public void BringForward(long hwnd)
        {
            var h = new IntPtr(hwnd);
            if (!Native.IsWindow(h)) return;
            if (Order.Contains(hwnd))
            {
                Order.Bring(hwnd);
                ApplyLayout(zOrder: true);
            }
            Native.Forward(h);
        }

        private void ApplyLayout(bool zOrder)
        {
            WinForms.Screen screen = AiScreen();
            if (screen == null) return;
            Rectangle area = screen.WorkingArea;
            List<long> windows = Order.All.ToList();
            LayoutResult r = Layouts.Compute(area, windows.Count, Layout, Side, screen.Bounds.Size);
            string key = string.Join(",", windows) + "|" + Layout + "|" + Side + "|" + area;
            bool changed = key != _layoutKey;
            _layoutKey = key;

            for (int i = 0; i < windows.Count; i++)
            {
                var h = new IntPtr(windows[i]);
                if (!_managed.TryGetValue(windows[i], out Managed m)) continue;
                Rectangle target = Layouts.WithCutAbove(Layout == AiLayout.Grid ? r.Tiles[i] : r.Large, m.Cut);
                if (target != m.Target) { m.Target = target; m.Tries = 0; }
                bool off = Distance(Native.VisibleRect(h), target) > 4;
                if (!changed && !off) continue;
                if (!changed && off && ++m.Tries > 3) continue;   // a window that will not take the size: no fight
                // the large one on top, the ones behind it right under it, in their order
                bool stack = (changed || zOrder) && Layout != AiLayout.Grid;
                IntPtr after = i == 0 ? IntPtr.Zero : new IntPtr(windows[i - 1]);
                try
                {
                    Native.Place(h, target, after, stack);
                    if (m.Cut > 0) Native.ClipTop(h, m.Cut);   // the region follows the new size
                }
                catch (Exception ex) { ShellLogger.Debug($"AI desktop: could not place a window: {ex.Message}"); }
            }

            if (Layout == AiLayout.LargeStrip && windows.Count > 1)
            {
                _strip ??= new StripWindow(this);
                _strip.Show(r.Strip, r.Slots, windows.Skip(1).ToList());
            }
            else _strip?.HideStrip();
        }

        private static int Distance(Rectangle a, Rectangle b) =>
            Math.Max(Math.Max(Math.Abs(a.Left - b.Left), Math.Abs(a.Top - b.Top)), Math.Max(Math.Abs(a.Right - b.Right), Math.Abs(a.Bottom - b.Bottom)));

        // ---- efficiency mode (1991B) ----

        private void Efficiency(List<(int Pid, long Hwnd)> visible)
        {
            var behind = Layout == AiLayout.Grid ? new HashSet<long>() : new HashSet<long>(Order.Behind);
            HashSet<int> plan = Throttle.Plan(visible, behind, _self);
            foreach (int pid in plan.Where(p => !_throttled.ContainsKey(p)).ToList())
            {
                try { _throttled[pid] = Native.SetEfficiency(pid, true, 0); }
                catch (Exception ex) { ShellLogger.Debug($"AI desktop: efficiency mode for {pid}: {ex.Message}"); }
            }
            foreach (int pid in _throttled.Keys.Where(p => !plan.Contains(p)).ToList())
            {
                try { Native.SetEfficiency(pid, false, _throttled[pid]); } catch (Exception) { }
                _throttled.Remove(pid);
            }
        }

        public static string TitleOf(long hwnd) => Native.Title(new IntPtr(hwnd));

        /// <summary>The processes in efficiency mode now (for the control channel).</summary>
        public IReadOnlyCollection<int> Throttled => _throttled.Keys.ToList();

        // ---- the bar's icons ----

        public List<BarIcon> Icons()
        {
            var windows = Order.All.Select(k =>
            {
                _managed.TryGetValue(k, out Managed m);
                string client = m?.Client;
                return new AiWindowInfo { Hwnd = k, Client = client, ClientName = AiHub.Profiles.Find(client)?.Name, Title = Native.Title(new IntPtr(k)) };
            }).ToList();
            return BarIcons.All(AiHub.Sessions.All, windows, DateTime.Now, id => AiHub.Profiles.Find(id)?.Name);
        }

        private void RaiseIcons(bool force)
        {
            List<BarIcon> icons = Icons();
            string key = string.Join(";", icons.Select(i => i.Hwnd + ":" + i.Session?.Id + ":" + i.State + ":" + i.Dim)) + "|" + Layout;
            if (!force && key == _iconsKey) return;
            _iconsKey = key;
            IconsChanged?.Invoke();
        }

        // ---- menus ----

        /// <summary>2144A: the lines for a screen's right-click menu (the menu bar's, and the desktop's command).</summary>
        private IEnumerable<object> MenuLinesFor(string device)
        {
            if (device == null) yield break;
            if (string.Equals(device, ScreenDevice, StringComparison.OrdinalIgnoreCase))
            {
                var stop = new MenuItem { Header = "Stop using this screen for AI" };
                stop.Click += (s, e) => StopAiScreen();
                yield return stop;
                yield break;
            }
            var make = new MenuItem { Header = "Make this screen a feature desktop" };
            var ai = new MenuItem { Header = ScreenDevice == null ? "AI" : "AI (moves the AI desktop here)" };
            if (WinForms.Screen.AllScreens.Length < 2)
            {
                ai.IsEnabled = false;
                ai.Header = "AI (needs a second screen)";
            }
            ai.Click += (s, e) => Make(device);
            make.Items.Add(ai);
            yield return make;
        }

        /// <summary>The desktop's right-click line (a flat line: the desktop's menu is Windows' own).</summary>
        public string DesktopLineFor(string device) =>
            string.Equals(device, ScreenDevice, StringComparison.OrdinalIgnoreCase) ? "Stop using this screen for AI"
            : WinForms.Screen.AllScreens.Length < 2 ? null
            : "Make this screen a feature desktop: AI";

        public void DesktopLineClicked(string device)
        {
            if (string.Equals(device, ScreenDevice, StringComparison.OrdinalIgnoreCase)) StopAiScreen();
            else Make(device);
        }

        private void Make(string device)
        {
            if (!MakeAiScreen(device, out string reason))
                MessageBox.Show(reason, "Roda", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        /// <summary>2145A: Send to AI from the AI menu: the same three grabs as the camera menu.</summary>
        public static bool CanSend => SendToAiHook.GrabAndSend != null && SendToAiHook.Picture != null;

        public static void Send(GrabKind kind) => SendToAiHook.GrabAndSend?.Invoke(kind);
    }
}
