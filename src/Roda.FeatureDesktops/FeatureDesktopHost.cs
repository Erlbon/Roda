// Roda addition (new file, 7 Dec 2026, 1937C, 1960C, 1963B, 1964B, 1969B, 1972A, 1987A, 2151A-2153B). Licensed under the
// Apache License 2.0.
// Runs the feature desktops: the bar under the menu bar on each feature screen, the right-click menu entries that make
// or stop one, the guard that keeps other windows off the screen, and the layout of the programs on it.
// Start and Stop on the UI thread. One per Roda process. Not in RodaPE (the caller is behind #if !RODAPE).

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ManagedShell;
using ManagedShell.AppBar;
using Microsoft.Win32;

namespace Roda.FeatureDesktops
{
    /// <summary>Where the feature desktops are saved (one text setting).</summary>
    public interface IFeatureDesktopOptions
    {
        string FeatureDesktops { get; set; }
    }

    public sealed partial class FeatureDesktopHost
    {
        private static FeatureDesktopHost _instance;

        /// <summary>Null until Start.</summary>
        public static FeatureDesktopHost Instance => _instance;

        private readonly IFeatureDesktopOptions _options;
        private readonly ShellManager _shell;
        private readonly Dispatcher _dispatcher;
        private readonly List<FeatureBar> _bars = new List<FeatureBar>();
        private readonly List<FeatureWallpaper> _walls = new List<FeatureWallpaper>();
        private readonly FigureReader _figures = new FigureReader();

        /// <summary>Opens Roda Settings at the Feature desktops page; set by the shell extension.</summary>
        public Action OpenSettings { get; set; }
        private readonly List<IFeatureProgram> _programs = KindPrograms.All.ToList();
        private FeatureDesktopSet _set;
        private readonly Native.WinEventProc _winEvent;   // kept alive: Windows calls it
        private readonly List<IntPtr> _hooks = new List<IntPtr>();
        private string _lastWorkedMonitor;
        private readonly Dictionary<IntPtr, string> _dragStart = new Dictionary<IntPtr, string>();
        private readonly HashSet<IntPtr> _minimisedForUnplug = new HashSet<IntPtr>();
        private readonly Dictionary<string, IntPtr> _large = new Dictionary<string, IntPtr>(StringComparer.OrdinalIgnoreCase);
        private readonly DispatcherTimer _arrangeSoon;
        private bool _arranging;

        /// <summary>Raised when a screen became or stopped being a feature desktop (the action centre and the app bar
        /// rebuild their strips: none on a feature screen, 1964B).</summary>
        public event EventHandler Changed;

        /// <summary>Raised when a layout or the hide tick changed (the settings page draws again); the screens
        /// themselves did not change.</summary>
        public event EventHandler DesktopsChanged;

        private FeatureDesktopHost(IFeatureDesktopOptions options, ShellManager shell)
        {
            _options = options;
            _shell = shell;
            _dispatcher = Dispatcher.CurrentDispatcher;
            _set = FeatureDesktopSet.FromText(options.FeatureDesktops);
            _programs.Add(new GamePrograms(() => _steam));   // the Games list (2241A, 2242B)
            _winEvent = OnWinEvent;
            _arrangeSoon = new DispatcherTimer(DispatcherPriority.Background, _dispatcher) { Interval = TimeSpan.FromMilliseconds(250) };
            _arrangeSoon.Tick += (s, e) => { _arrangeSoon.Stop(); ArrangeAll(); };
        }

        public static FeatureDesktopHost Start(IFeatureDesktopOptions options, ShellManager shell)
        {
            if (_instance != null) return _instance;
            _instance = new FeatureDesktopHost(options, shell);
            _instance.Begin();
            return _instance;
        }

        public static void Stop()
        {
            _instance?.End();
            _instance = null;
        }

        private void Begin()
        {
            BuildBars();
            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
            Hook(Native.EVENT_SYSTEM_FOREGROUND, Native.EVENT_SYSTEM_FOREGROUND);
            Hook(Native.EVENT_SYSTEM_MOVESIZESTART, Native.EVENT_SYSTEM_MOVESIZEEND);
            Hook(0x8001 /* destroy */, 0x8003 /* hide */);   // show is 0x8002
            // Roda's exit never calls the extensions' Stop (ExtensionService.Stop has no caller), so the frames and the
            // full speed are given back here when Roda quits; found in the live test of 7 Dec 2026
            if (System.Windows.Application.Current != null) System.Windows.Application.Current.Exit += OnAppExit;
#if !RODAPE
            SyncWebPages();   // a Web page desktop is for showing its pages: they open with Roda
#endif
            ArrangeSoon();
        }

        /// <summary>Roda is quitting: other programs' windows get their frames and full speed back.</summary>
        private void OnAppExit(object sender, ExitEventArgs e)
        {
            try { GiveAllFramesBack(); } catch (Exception ex) { Debug.WriteLine("Feature desktops: frames on exit: " + ex.Message); }
            try { GiveAllDesktopsBack(); } catch (Exception ex) { Debug.WriteLine("Feature desktops: desktops on exit: " + ex.Message); }
            try { AllFullSpeedBack(); } catch (Exception ex) { Debug.WriteLine("Feature desktops: speed on exit: " + ex.Message); }
            try { StopMedia(); } catch (Exception ex) { Debug.WriteLine("Feature desktops: media on exit: " + ex.Message); }
        }

        private void End()
        {
            if (System.Windows.Application.Current != null) System.Windows.Application.Current.Exit -= OnAppExit;
            foreach (IntPtr h in _hooks) Native.UnhookWinEvent(h);
            _hooks.Clear();
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            _arrangeSoon.Stop();
            GiveAllFramesBack();
            GiveAllDesktopsBack();   // 2202A
            AllFullSpeedBack();
            StopMedia();
#if !RODAPE
            CloseAllPages();
#endif
            CloseLibraries();
            CloseBars();
        }

        private void Hook(uint min, uint max)
        {
            IntPtr h = Native.SetWinEventHook(min, max, IntPtr.Zero, _winEvent, 0, 0, Native.WINEVENT_OUTOFCONTEXT | Native.WINEVENT_SKIPOWNPROCESS);
            if (h != IntPtr.Zero) _hooks.Add(h);
        }

        #region Screens

        /// <summary>The connected screens: device name ("\\.\DISPLAY2"), the monitor's own id and name.</summary>
        private static List<(AppBarScreen Screen, string MonitorId, string MonitorName)> Screens() =>
            AppBarScreen.FromAllScreens().Select(s =>
            {
                var (id, name) = Native.MonitorOf(s.DeviceName);
                return (s, id, name);
            }).ToList();

        private static string MonitorIdOf(string deviceName) => Native.MonitorOf(deviceName).Id;

        /// <summary>True when the screen (by device name) is a feature desktop now: no action-centre or app-bar strip there (1964B).</summary>
        public bool IsFeatureScreen(string deviceName) => !string.IsNullOrEmpty(deviceName) && _set.ForMonitor(MonitorIdOf(deviceName)) != null;

        private List<FeatureDesktop> Present() => _set.Present(Screens().Select(s => s.MonitorId)).ToList();

        private void OnDisplaySettingsChanged(object sender, EventArgs e) => _dispatcher.BeginInvoke(new Action(() =>
        {
            List<string> before = _bars.Select(b => b.Desktop.MonitorId).ToList();
            List<string> now = Present().Select(d => d.MonitorId).ToList();

            // 1969B: a feature screen that went away: its players are paused through Windows' media controls and its
            // programs minimised; they come back (not playing) when that monitor returns
            foreach (string gone in before.Except(now, StringComparer.OrdinalIgnoreCase))
            {
#if !RODAPE
                if (IsWeb(_set.ForMonitor(gone))) { WebScreenGone(_set.ForMonitor(gone)); continue; }
#endif
                List<IntPtr> windows = WindowsOfDesktopAnywhere(_set.ForMonitor(gone)).ToList();
                PausePlayersOf(windows);
                foreach (IntPtr w in windows)
                    if (Native.ShowWindow(w, Native.SW_MINIMIZE)) _minimisedForUnplug.Add(w);
            }

            BuildBars();
            Changed?.Invoke(this, EventArgs.Empty);

            if (now.Except(before, StringComparer.OrdinalIgnoreCase).Any())
            {
                foreach (IntPtr w in _minimisedForUnplug) Native.ShowWindow(w, Native.SW_SHOWNOACTIVATE);
                _minimisedForUnplug.Clear();
#if !RODAPE
                foreach (string back in now.Except(before, StringComparer.OrdinalIgnoreCase))
                    if (IsWeb(_set.ForMonitor(back))) WebScreenBack(_set.ForMonitor(back));
#endif
            }
#if !RODAPE
            SyncWebPages();
#endif
            ArrangeSoon();
        }));

        #endregion

        #region Bars

        private void BuildBars()
        {
            CloseBars();
            if (_shell == null) return;
            foreach (var s in Screens())
            {
                FeatureDesktop d = _set.ForMonitor(s.MonitorId);
                if (d == null || d.HideBars) continue;
                try
                {
                    var bar = new FeatureBar(_shell.AppBarManager, _shell.ExplorerHelper, _shell.FullScreenHelper, s.Screen, d);
                    bar.LayoutPicked += (b, layout) => SetLayout(b.Desktop, layout);
                    bar.HideBarsChanged += (b, hide) => SetHideBars(b.Desktop, hide);
                    bar.ProgramPicked += (b, hwnd) => BringToLarge(b.Desktop, hwnd);
                    bar.MenuOpening += (b, menu) => FillDesktopMenu(b.Desktop, menu);
                    bar.HoverLines = hwnd => HoverLines(d, hwnd);
#if !RODAPE
                    if (IsWeb(d))
                    {
                        bar.ShowWebButtons(true);   // 2279A: Back and Reload for the page in front
                        bar.BackPicked += b => WebBack(b.Desktop);
                        bar.ReloadPicked += b => WebReload(b.Desktop);
                    }
#endif
                    bar.Show();
                    _bars.Add(bar);
                }
                catch (Exception ex) { Debug.WriteLine("Feature desktops: no bar on " + s.Screen.DeviceName + ": " + ex.Message); }
            }
            BuildWalls();
        }

        /// <summary>2192A: the feature wallpaper on each feature screen, with or without the bars.</summary>
        private void BuildWalls()
        {
            foreach (var s in Screens())
            {
                FeatureDesktop d = _set.ForMonitor(s.MonitorId);
                if (d == null || IsGames(d)) continue;   // a games screen has its library instead (2239A)
                try
                {
                    IReadOnlyList<InstalledProgram> players = string.Equals(d.Kind, FeatureKinds.Media, StringComparison.OrdinalIgnoreCase)
                        ? ProgramFinder.Installed(KindPrograms.Media) : Array.Empty<InstalledProgram>();
                    var wall = new FeatureWallpaper(s.Screen, d, players);
                    wall.MenuWanted += (w, p) => OpenMenu(m => FillDesktopMenu(w.Desktop, m));
#if !RODAPE
                    if (IsWeb(d)) wall.KeepUnder = () => _open.Where(o => o.Desktop == d && o.Live).Select(o => o.Hwnd).ToList();
#endif
                    wall.Show();
                    _walls.Add(wall);
                }
                catch (Exception ex) { Debug.WriteLine("Feature desktops: no wallpaper on " + s.Screen.DeviceName + ": " + ex.Message); }
            }
        }

        private void PlaceWalls()
        {
            foreach (FeatureWallpaper w in _walls)
            {
                try { w.Place(); }
                catch (Exception ex) { Debug.WriteLine("Feature desktops: placing a wallpaper: " + ex.Message); }
            }
        }

        /// <summary>2164A: the bars dock again, under a menu bar that opened on their screen after them.</summary>
        public void RedockBars()
        {
            BuildBars();
            ArrangeSoon();
        }

        private void CloseBars()
        {
            foreach (FeatureBar b in _bars)
            {
                try { b.CloseBar(); }
                catch (Exception ex) { Debug.WriteLine("Feature desktops: closing a bar: " + ex.Message); }
            }
            _bars.Clear();
            foreach (FeatureWallpaper w in _walls)
            {
                try { w.CloseWallpaper(); }
                catch (Exception ex) { Debug.WriteLine("Feature desktops: closing a wallpaper: " + ex.Message); }
            }
            _walls.Clear();
        }

        /// <summary>A menu of Roda's at the pointer.</summary>
        private static void OpenMenu(Action<ContextMenu> fill)
        {
            var menu = new ContextMenu { Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint };
            fill(menu);
            if (menu.Items.Count > 0) menu.IsOpen = true;
        }

        /// <summary>The desktop's own menu: "Media ▾" on its bar, and the right-click on its wallpaper (2169A).</summary>
        private void FillDesktopMenu(FeatureDesktop d, ItemsControl menu)
        {
#if !RODAPE
            if (IsWeb(d))
            {
                FillWebMenu(d, menu);   // 2283B
                menu.Items.Add(new Separator());
            }
#endif
            if (IsGames(d)) FillGamesMenu(d, menu);   // 2238C, 2249A
            var layouts = new MenuItem { Header = "Layout" };
            foreach (var (layout, text) in new[] { (FeatureLayout.Front, "The one in front fills it"), (FeatureLayout.Grid, "Grid"), (FeatureLayout.LargeWithStrip, "One large with a strip") })
            {
                var item = new MenuItem { Header = text, IsCheckable = true, IsChecked = d.Layout == layout };
                FeatureLayout captured = layout;
                item.Click += (s, e) => SetLayout(d, captured);
                layouts.Items.Add(item);
            }
            menu.Items.Add(layouts);
            var hide = new MenuItem { Header = "Hide Roda's bars here", IsCheckable = true, IsChecked = d.HideBars };
            hide.Click += (s, e) => SetHideBars(d, hide.IsChecked);
            menu.Items.Add(hide);
            if (string.Equals(d.Kind, FeatureKinds.Media, StringComparison.OrdinalIgnoreCase))
            {
                var start = new MenuItem { Header = "Start a player" };
                foreach (InstalledProgram p in ProgramFinder.Installed(KindPrograms.Media))
                {
                    var item = new MenuItem { Header = p.Program.Name };
                    ImageSource icon = ProgramFinder.Icon(p, 16);
                    if (icon != null) item.Icon = new Image { Source = icon, Width = 16, Height = 16 };
                    InstalledProgram captured = p;
                    item.Click += (s, e) => ProgramFinder.Start(captured);
                    start.Items.Add(item);
                }
                if (start.Items.Count == 0) start.Items.Add(new MenuItem { Header = "No player from the list is installed", IsEnabled = false });
                menu.Items.Add(start);
            }
            if (!IsGames(d) && !string.Equals(d.Kind, FeatureKinds.Web, StringComparison.OrdinalIgnoreCase))
                menu.Items.Add(new MenuItem { Header = "The " + FeatureKinds.DisplayName(d.Kind).ToLowerInvariant() + " list... (later)", IsEnabled = false });
            menu.Items.Add(new Separator());
            if (OpenSettings != null)
            {
                var settings = new MenuItem { Header = "Feature desktops in Settings..." };
                settings.Click += (s, e) => OpenSettings();
                menu.Items.Add(settings);
            }
            var stop = new MenuItem { Header = "Stop using this screen as a feature desktop" };
            stop.Click += (s, e) => Unmake(d.MonitorId);
            menu.Items.Add(stop);
        }

        #endregion

        #region Hover figures (1991B, 2190B, 2191A)

        /// <summary>The lines under a program's name while the pointer rests on it on the bar: memory and processor of
        /// the program and all it started, then where it is and its state.</summary>
        private string[] HoverLines(FeatureDesktop d, IntPtr hwnd)
        {
            try
            {
                uint pid = ProcessOf(hwnd);
                var (memory, cpu) = _figures.Read(pid);
                string figures = "Memory " + ProgramFigures.Memory(memory) + " · Processor " + ProgramFigures.Processor(cpu);

                bool here = string.Equals(MonitorIdOf(Native.ScreenOf(hwnd).Device), d.MonitorId, StringComparison.OrdinalIgnoreCase);
                IntPtr front = TopWindows().FirstOrDefault(w => !Native.IsIconic(w)
                    && string.Equals(MonitorIdOf(Native.ScreenOf(w).Device), d.MonitorId, StringComparison.OrdinalIgnoreCase)
                    && FactsOf(w) is WindowFacts f && f.OwnerProgramPath == null && WindowRule.ProgramOf(f, _programs) != null);
                _large.TryGetValue(d.MonitorId, out IntPtr large);
                bool? playing = null;
                string path = Native.ProgramPath(hwnd, out _);
                MediaSession s = _media?.Snapshot.FirstOrDefault(x => path != null && OnePlayer.Belongs(x.AppId, path, _programs) && (x.Playing || x.Paused));
                if (s != null) playing = s.Playing;
                string state = ProgramFigures.StateLine(new ProgramState
                {
                    Layout = d.Layout,
                    OnThisScreen = here,
                    Minimised = Native.IsIconic(hwnd),
                    Large = hwnd == large,
                    Front = hwnd == front,
                    Slowed = _slowed.ContainsKey(pid),
                    Playing = playing,
                });
                return new[] { figures, state };
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Feature desktops: figures: " + ex.Message);
                return new[] { "Memory and processor could not be read" };
            }
        }

        #endregion

        #region Making and stopping (1960C, 1972A)

        /// <summary>Adds the screen's entries to a right-click menu (the menu bar's, 1960C).</summary>
        public void FillScreenMenu(ItemsControl menu, string deviceName)
        {
            var (id, name) = Native.MonitorOf(deviceName);
            FeatureDesktop d = _set.ForMonitor(id);
            if (d != null)
            {
                var stop = new MenuItem { Header = "Stop using this screen as a feature desktop" };
                stop.Click += (s, e) => Unmake(id);
                menu.Items.Add(stop);
                return;
            }

            string why = WhyNot(id);
            var make = new MenuItem { Header = "Make this screen a feature desktop" + (why == null ? "" : " (" + why + ")"), IsEnabled = why == null };
            foreach (MenuItem item in KindItems(deviceName)) make.Items.Add(item);
            menu.Items.Add(make);
        }

        /// <summary>The kinds to pick from; the ones not built yet greyed, "(later)".</summary>
        private IEnumerable<MenuItem> KindItems(string deviceName)
        {
            foreach (string kind in AllKinds)
            {
                bool built = IsBuilt(kind);
                var item = new MenuItem { Header = FeatureKinds.DisplayName(kind) + (built ? "" : " (later)"), IsEnabled = built };
                string captured = kind;
                item.Click += (s, e) => Make(deviceName, captured);
                yield return item;
            }
        }

        public static readonly IReadOnlyList<string> AllKinds = new[] { FeatureKinds.Media, FeatureKinds.Games, FeatureKinds.Machine, FeatureKinds.Hardware, FeatureKinds.Web, FeatureKinds.Ai };

        /// <summary>Media, Games and Web page are built; the other kinds come in later builds.</summary>
#if !RODAPE
        public static bool IsBuilt(string kind) => kind == FeatureKinds.Media || kind == FeatureKinds.Games || kind == FeatureKinds.Web;
#else
        public static bool IsBuilt(string kind) => kind == FeatureKinds.Media || kind == FeatureKinds.Games;
#endif

        private static string MainMonitorId() =>
            System.Windows.Forms.Screen.PrimaryScreen == null ? null : MonitorIdOf(System.Windows.Forms.Screen.PrimaryScreen.DeviceName);

        /// <summary>Why the screen may not become a feature desktop (not the main screen, 2165A; not the last free
        /// screen, 1972A); null when it may.</summary>
        public string WhyNot(string monitorId) => _set.WhyNot(monitorId, Screens().Select(s => s.MonitorId), MainMonitorId());

        private (AppBarScreen Screen, string MonitorId, string MonitorName) ScreenAt(int x, int y) =>
            Screens().FirstOrDefault(s => s.Screen.Bounds.Contains(x, y));

        /// <summary>True when the point (screen pixels) is on a feature screen.</summary>
        public bool IsFeatureScreenAt(int x, int y)
        {
            var s = ScreenAt(x, y);
            return s.Screen != null && _set.ForMonitor(s.MonitorId) != null;
        }

        /// <summary>2167B: after "Make this screen a feature desktop..." on the desktop's menu: the kinds at the pointer,
        /// for the screen the menu was opened on.</summary>
        public void OpenMakeMenuAt(int x, int y)
        {
            var s = ScreenAt(x, y);
            if (s.Screen == null) return;
            string why = WhyNot(s.MonitorId);
            OpenMenu(menu =>
            {
                if (why != null)
                {
                    menu.Items.Add(new MenuItem { Header = "This screen cannot be a feature desktop: " + why, IsEnabled = false });
                    return;
                }
                menu.Items.Add(new MenuItem { Header = "Make this screen a feature desktop:", IsEnabled = false });
                foreach (MenuItem item in KindItems(s.Screen.DeviceName)) menu.Items.Add(item);
            });
        }

        /// <summary>2169A: the feature desktop's own menu at the pointer.</summary>
        public void OpenDesktopMenuAt(int x, int y)
        {
            var s = ScreenAt(x, y);
            FeatureDesktop d = s.Screen == null ? null : _set.ForMonitor(s.MonitorId);
            if (d != null) OpenMenu(menu => FillDesktopMenu(d, menu));
        }

        public FeatureDesktop Make(string deviceName, string kind)
        {
            var (id, name) = Native.MonitorOf(deviceName);
            FeatureDesktop d = _set.Make(id, name, kind, Screens().Select(s => s.MonitorId), MainMonitorId());
            if (d == null) return null;
            Save();

            // 1963B: the windows already there that are not the kind's move to the screen last worked on; the
            // kind's programs elsewhere come over (2151A)
            foreach (IntPtr w in TopWindows()) Guard(w, WindowEvent.Opened);
#if !RODAPE
            SyncWebPages();
#endif
            BuildBars();
            Changed?.Invoke(this, EventArgs.Empty);
            ArrangeSoon();
            return d;
        }

        public bool Unmake(string monitorId)
        {
            if (!_set.Remove(monitorId)) return false;
            Save();
#if !RODAPE
            SyncWebPages();   // its pages close
#endif
            BuildBars();
            Changed?.Invoke(this, EventArgs.Empty);
            ArrangeSoon();   // gives the frames back (1938D)
            return true;
        }

        public void SetLayout(FeatureDesktop d, FeatureLayout layout)
        {
            d.Layout = layout;
            Save();
            foreach (FeatureBar b in _bars.Where(b => b.Desktop == d)) b.ShowLayout(d.Layout, d.HideBars);
            ArrangeSoon();
            DesktopsChanged?.Invoke(this, EventArgs.Empty);
        }

        public void SetHideBars(FeatureDesktop d, bool hide)
        {
            d.HideBars = hide;
            Save();
            BuildBars();
            ArrangeSoon();
            DesktopsChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>One connected screen as the settings page draws it (2165A).</summary>
        public sealed class PageScreen
        {
            public string DeviceName { get; set; }
            public string MonitorId { get; set; }
            public string Name { get; set; }
            public int Number { get; set; }
            public System.Drawing.Rectangle Bounds { get; set; }
            public bool IsMain { get; set; }
            public FeatureDesktop Desktop { get; set; }
            /// <summary>Why it cannot be made a feature desktop; null when it can (or already is one).</summary>
            public string WhyNot { get; set; }
        }

        /// <summary>The connected screens for the settings page, in Windows' numbering.</summary>
        public IReadOnlyList<PageScreen> PageScreens()
        {
            string main = MainMonitorId();
            return Screens().Select(s =>
            {
                FeatureDesktop d = _set.ForMonitor(s.MonitorId);
                string digits = new string(s.Screen.DeviceName.Reverse().TakeWhile(char.IsDigit).Reverse().ToArray());
                return new PageScreen
                {
                    DeviceName = s.Screen.DeviceName,
                    MonitorId = s.MonitorId,
                    Name = string.IsNullOrWhiteSpace(s.MonitorName) ? s.Screen.DeviceName : s.MonitorName,
                    Number = int.TryParse(digits, out int n) ? n : 0,
                    Bounds = s.Screen.Bounds,
                    IsMain = string.Equals(s.MonitorId, main, StringComparison.OrdinalIgnoreCase),
                    Desktop = d,
                    WhyNot = d != null ? null : WhyNot(s.MonitorId),
                };
            }).OrderBy(p => p.Number).ToList();
        }

        private void Save() => _options.FeatureDesktops = _set.ToText();

        #endregion

        #region The guard (1963B, 2151A)

        private void OnWinEvent(IntPtr hook, uint evt, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
        {
            if (idObject != Native.OBJID_WINDOW || idChild != 0 || hwnd == IntPtr.Zero) return;
            try
            {
                switch (evt)
                {
                    case Native.EVENT_SYSTEM_FOREGROUND:
                        string dev = Native.ScreenOf(hwnd).Device;
                        if (dev != null && !IsFeatureScreen(dev)) _lastWorkedMonitor = MonitorIdOf(dev);
                        if (_bars.Count > 0) RefreshBarsSoon();
                        GamesOnForeground(hwnd);   // 2243C, 2245B
                        break;
                    case Native.EVENT_SYSTEM_MOVESIZESTART:
                        _dragStart[hwnd] = MonitorIdOf(Native.ScreenOf(hwnd).Device);
                        break;
                    case Native.EVENT_SYSTEM_MOVESIZEEND:
                        Guard(hwnd, WindowEvent.Moved);
                        _dragStart.Remove(hwnd);
                        break;
                    case 0x8002: // show
                        if (IsTopWindow(hwnd)) Guard(hwnd, WindowEvent.Opened);
                        break;
                    default:      // hide, destroy: the layout closes the gap
                        if (_bars.Count > 0) ArrangeSoon();
                        break;
                }
            }
            catch (Exception ex) { Debug.WriteLine("Feature desktops: window event: " + ex.Message); }
        }

        private void Guard(IntPtr hwnd, WindowEvent what)
        {
            List<FeatureDesktop> present = Present();
            if (present.Count == 0 || _arranging) return;
#if !RODAPE
            if (GuardWeb(hwnd, what)) return;   // a page's app window in the browser
#endif

            WindowFacts facts = FactsOf(hwnd);
            if (facts == null) return;
            _dragStart.TryGetValue(hwnd, out string dragStart);
            WindowDecision d = WindowRule.Decide(facts, what, present, _programs, _lastWorkedMonitor ?? FirstFreeMonitor(present), dragStart);
            if (d.Verdict == WindowVerdict.Stay)
            {
                if (present.Any(p => string.Equals(p.MonitorId, facts.MonitorId, StringComparison.OrdinalIgnoreCase))) ArrangeSoon();
                return;
            }
            // games keep their own size and frame (2244A); exclusive full screen is left where it is (2243C)
            if (d.Verdict == WindowVerdict.ToFeatureScreen && IsGame(facts.ProgramPath)) MoveGame(hwnd, d.TargetMonitorId);
            else MoveToMonitor(hwnd, d.TargetMonitorId);
            if (d.Verdict == WindowVerdict.ToFeatureScreen) ArrangeSoon();
        }

        private string FirstFreeMonitor(List<FeatureDesktop> present) =>
            Screens().Select(s => s.MonitorId).FirstOrDefault(id => !present.Any(p => string.Equals(p.MonitorId, id, StringComparison.OrdinalIgnoreCase)));

        private WindowFacts FactsOf(IntPtr hwnd)
        {
            if (!IsTopWindow(hwnd)) return null;
            string path = Native.ProgramPath(hwnd, out uint pid);
            IntPtr owner = Native.GetWindow(hwnd, Native.GW_OWNER);
            return new WindowFacts
            {
                ProgramPath = path,
                IsRodaWindow = pid == (uint)Environment.ProcessId,
                MonitorId = MonitorIdOf(Native.ScreenOf(hwnd).Device),
                OwnerProgramPath = owner != IntPtr.Zero ? Native.ProgramPath(owner, out _) : null,
            };
        }

        /// <summary>A visible top-level window a person works with: not a child, not a tool window, not the desktop.</summary>
        private static bool IsTopWindow(IntPtr hwnd)
        {
            if (!Native.IsWindowVisible(hwnd) || Native.GetAncestor(hwnd, Native.GA_ROOT) != hwnd) return false;
            long style = Native.Style(hwnd), ex = Native.ExStyle(hwnd);
            if ((style & Native.WS_CHILD) != 0 || (ex & Native.WS_EX_TOOLWINDOW) != 0 || (ex & Native.WS_EX_NOACTIVATE) != 0) return false;
            string cls = Native.ClassOf(hwnd);
            return cls != "Progman" && cls != "WorkerW" && cls != "Shell_TrayWnd" && cls != "Shell_SecondaryTrayWnd";
        }

        private delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr param);
        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc proc, IntPtr param);

        /// <summary>The top windows in z-order, the front first.</summary>
        private static List<IntPtr> TopWindows()
        {
            var list = new List<IntPtr>();
            EnumWindows((h, p) => { if (IsTopWindow(h)) list.Add(h); return true; }, IntPtr.Zero);
            return list;
        }

        /// <summary>Moves a window to the monitor's work area, keeping its size where it fits (centred).</summary>
        private void MoveToMonitor(IntPtr hwnd, string monitorId)
        {
            var target = Screens().FirstOrDefault(s => string.Equals(s.MonitorId, monitorId, StringComparison.OrdinalIgnoreCase));
            if (target.Screen == null) return;
            System.Drawing.Rectangle wa = target.Screen.WorkingArea;
            if (Native.IsZoomed(hwnd) || Native.IsIconic(hwnd)) Native.ShowWindow(hwnd, Native.SW_RESTORE);
            Native.GetWindowRect(hwnd, out Native.RECT r);
            int w = Math.Min(r.Right - r.Left, wa.Width), h = Math.Min(r.Bottom - r.Top, wa.Height);
            Native.SetWindowPos(hwnd, IntPtr.Zero, wa.Left + (wa.Width - w) / 2, wa.Top + (wa.Height - h) / 2, w, h,
                Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);
        }

        #endregion

        #region Layout (1987A, 2153B, 1938D)

        private void ArrangeSoon()
        {
            _arrangeSoon.Stop();
            _arrangeSoon.Start();
        }

        private void RefreshBarsSoon() => ArrangeSoon();

        private IEnumerable<IntPtr> WindowsOfDesktopAnywhere(FeatureDesktop d) =>
            d == null ? Enumerable.Empty<IntPtr>()
            : TopWindows().Where(w =>
            {
                WindowFacts f = FactsOf(w);
                IFeatureProgram p = f == null ? null : WindowRule.ProgramOf(f, _programs);
                return p != null && string.Equals(p.Kind, d.Kind, StringComparison.OrdinalIgnoreCase);
            });

        private void ArrangeAll()
        {
            List<(AppBarScreen Screen, string MonitorId, string MonitorName)> screens = Screens();
            List<IntPtr> top = TopWindows();
            var keepFrameless = new HashSet<IntPtr>();
            var slow = new HashSet<uint>();
            var fastAnywhere = new HashSet<uint>();
            _arranging = true;
            try
            {
                foreach (FeatureDesktop d in _set.Present(screens.Select(s => s.MonitorId)))
                {
                    var s = screens.First(x => string.Equals(x.MonitorId, d.MonitorId, StringComparison.OrdinalIgnoreCase));
                    bool web = false;
#if !RODAPE
                    web = IsWeb(d);
#endif
                    List<IntPtr> mine = web
#if !RODAPE
                        ? WebLaidOut(d, top)   // 2275B: each page its own window
#else
                        ? new List<IntPtr>()
#endif
                        : top.Where(w =>
                    {
                        WindowFacts f = FactsOf(w);
                        return f != null && string.Equals(f.MonitorId, d.MonitorId, StringComparison.OrdinalIgnoreCase)
                               && f.OwnerProgramPath == null && WindowRule.ProgramOf(f, _programs) != null && !Native.IsIconic(w)
                               && !IsGame(f.ProgramPath);   // 2244A: the layouts never place a game
                    }).ToList();

                    if (!_large.TryGetValue(d.MonitorId, out IntPtr large) || !mine.Contains(large))
                        large = mine.FirstOrDefault();
                    _large[d.MonitorId] = large;

                    // the area under the bars: the screen's work area already ends under the menu bar and this bar
                    System.Drawing.Rectangle wa = d.HideBars ? s.Screen.Bounds : s.Screen.WorkingArea;
                    var area = new Box(wa.Left, wa.Top, wa.Width, wa.Height);
                    IReadOnlyList<Box> boxes = Layouts.Arrange(d.Layout, area, mine.Count, mine.IndexOf(large));
                    // 1938D: no title bars or edges here; before the sizes are set. On a Web page desktop Roda's windows
                    // have none, and the browser's app window keeps the title bar it draws itself (taking the style
                    // bits off left it drawn anyway, live test 7 Dec 2026)
                    if (!web) TakeFrames(mine);
                    for (int i = 0; i < mine.Count; i++)
                    {
                        if (Native.IsZoomed(mine[i])) Native.ShowWindow(mine[i], Native.SW_RESTORE);
                        Box b = boxes[i];
                        Native.SetWindowPos(mine[i], IntPtr.Zero, b.Left, b.Top, b.Width, b.Height, Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);
                    }

                    // the bar lists every running program of the kind (2152B), minimised ones included (a click brings
                    // one back); the one in front (or the large one) is lit
                    IntPtr front = top.FirstOrDefault(mine.Contains);
                    IntPtr lit = d.Layout == FeatureLayout.LargeWithStrip ? large : front;
#if !RODAPE
                    if (web)
                    {
                        // the bar lists every page, open or not (2279A); Roda's pages not seen use less memory (1991B)
                        foreach (FeatureBar bar in _bars.Where(x => x.Desktop == d))
                            bar.SetPrograms(WebBarPrograms(d, lit));
                        keepFrameless.UnionWith(mine);
                        WebSetSeen(d, new HashSet<IntPtr>(FullSpeed(d.Layout, mine, front, large)));
                        continue;
                    }
#endif
                    List<IntPtr> onBar = top.Where(w =>
                    {
                        WindowFacts f = FactsOf(w);
                        IFeatureProgram p = f == null || f.OwnerProgramPath != null ? null : WindowRule.ProgramOf(f, _programs);
                        return p != null && string.Equals(p.Kind, d.Kind, StringComparison.OrdinalIgnoreCase);
                    }).ToList();
                    foreach (FeatureBar bar in _bars.Where(x => x.Desktop == d))
                    {
                        bar.SetPrograms(onBar.Select(w => ProgramOnBar(w, w == lit)).ToList());
                        if (IsGames(d)) bar.SetNote(GamesNote());   // 2247B
                    }

                    // windows of the kind still on this screen keep their frame off, minimised ones too
                    List<IntPtr> here = onBar.Where(w => string.Equals(MonitorIdOf(Native.ScreenOf(w).Device), d.MonitorId, StringComparison.OrdinalIgnoreCase)).ToList();
                    keepFrameless.UnionWith(here);

                    // 1991B: the ones not seen run in efficiency mode; a process with a window at full speed is not slowed
                    var fast = new HashSet<uint>(FullSpeed(d.Layout, mine, front, large).Select(ProcessOf));
                    // 2246B: a game is never slowed; Steam's windows and the rest are
                    slow.UnionWith(here.Where(w => !IsGameWindow(w)).Select(ProcessOf).Where(p => p != 0 && !fast.Contains(p)));
                    fastAnywhere.UnionWith(fast);
                }
                GiveFramesBackExcept(keepFrameless);   // left the screen, screen stopped or unplugged
                KeepOnEveryDesktop(keepFrameless);     // 2202A: the feature screen stays put when the desktop changes
                slow.ExceptWith(fastAnywhere);
                SetEfficiency(slow);

                // read while a media desktop is set up, plugged in or not (an unplug pause must still go out)
                MediaWhenNeeded(_set.Desktops.Any(d => string.Equals(d.Kind, FeatureKinds.Media, StringComparison.OrdinalIgnoreCase)));
                RefreshPlaying();
                GamesWhenNeeded();
                PlaceWalls();   // 2192A: back just above the desktop, over the area under the bars
            }
            finally { _arranging = false; }
        }

        private void BringToLarge(FeatureDesktop d, IntPtr hwnd)
        {
            _large[d.MonitorId] = hwnd;
            if (Native.IsIconic(hwnd)) Native.ShowWindow(hwnd, Native.SW_RESTORE);
            if (!string.Equals(MonitorIdOf(Native.ScreenOf(hwnd).Device), d.MonitorId, StringComparison.OrdinalIgnoreCase))
                MoveToMonitor(hwnd, d.MonitorId);
            ArrangeAll();
            SetForeground(hwnd);
        }

        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hwnd);
        private static void SetForeground(IntPtr hwnd) => SetForegroundWindow(hwnd);

        private BarProgram ProgramOnBar(IntPtr hwnd, bool front)
        {
            string path = Native.ProgramPath(hwnd, out uint pid);
            string name = path == null ? "?" : System.IO.Path.GetFileNameWithoutExtension(path);
            IFeatureProgram known = path == null ? null : _programs.FirstOrDefault(p => p.Matches(path, null));
            if (known is KindProgram kp) name = kp.Name;
            else if (known is GamePrograms) name = GameNameOnBar(path, pid) ?? (_steam != null && _steam.IsSteamClient(path) ? "Steam" : name);   // 2247B
            return new BarProgram { Window = hwnd, Name = name, Icon = IconOf(path), Front = front };
        }

        private readonly Dictionary<string, ImageSource> _icons = new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);

        private ImageSource IconOf(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            if (_icons.TryGetValue(path, out ImageSource cached)) return cached;
            ImageSource src = null;
            try
            {
                using System.Drawing.Icon icon = System.Drawing.Icon.ExtractAssociatedIcon(path);
                if (icon != null)
                {
                    src = Imaging.CreateBitmapSourceFromHIcon(icon.Handle, Int32Rect.Empty, BitmapSizeOptions.FromWidthAndHeight(16, 16));
                    src.Freeze();
                }
            }
            catch (Exception ex) { Debug.WriteLine("Feature desktops: icon of " + path + ": " + ex.Message); }
            _icons[path] = src;
            return src;
        }

        #endregion
    }
}
