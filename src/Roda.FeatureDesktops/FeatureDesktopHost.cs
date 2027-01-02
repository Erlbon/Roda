// Roda addition (new file, 7 Dec 2026, 1937C, 1960C, 1963B, 1964B, 1969B, 1972A, 1987A, 2151A-2153B; the AI desktop
// folded in the same day, 2295A, 2297A-2302A). Licensed under the Apache License 2.0.
// Runs the feature desktops: the bar under the menu bar on each feature screen, the right-click menu entries that make
// or stop one, the guard that keeps other windows off the screen, and the layout of the programs on it. Every kind
// (Media, Games, Web page, AI) stands on this one host; a kind's own parts are in its partial file (.Media, .Games,
// .Web, .Ai). The parts taken over from the AI desktop serve every kind: the screen remembered by the monitor's EDID
// (ScreenKey), placing by the visible frame with three tries (.Placing), the strip of live pictures (StripWindow), the
// note for windows Roda may not move, Windows Terminal's tab row clipped (.Frames), the efficiency rule (Throttle), and
// a slow safety scan besides the window events.
// Start and Stop on the UI thread. One per Roda process. The AI kind is not in RodaPE (#if !RODAPE).

using System;
using System.Collections.Generic;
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
using ManagedShell.Common.Logging;
using Microsoft.Win32;
using Roda.Common;
using Roda.Common.Localization;

namespace Roda.FeatureDesktops
{
    /// <summary>Where the feature desktops are saved (one text setting).</summary>
    public interface IFeatureDesktopOptions
    {
        string FeatureDesktops { get; set; }

        /// <summary>The AI desktop's old settings (2144A-2147C), read once into <see cref="FeatureDesktops"/> and then
        /// cleared (2295A). Null where there are none (RodaPE).</summary>
        string LegacyAiScreen { get => null; set { } }
        string LegacyAiLayout { get => null; set { } }
        string LegacyAiStripSide { get => null; set { } }

        /// <summary>2870A: what the last remote session did with the PC's screens (FoldedScreens as JSON), so it can be
        /// undone after a restart; empty when nothing is folded.</summary>
        string SessionScreens { get; set; }

        /// <summary>The tick "A desktop for each screen", and the file the screens' desktops are kept in.</summary>
        bool ScreenDesktops { get => false; set { } }
        string ScreenDesktopFile => null;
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

        /// <summary>Bridges Spoke-Enuntio Whisper live captions &amp; offline SRT transcription to the Media room deck.</summary>
        public static Func<int, string, bool, bool> StartEmbeddedCaptions { get; set; }
        public static Action StopEmbeddedCaptions { get; set; }
        public static Action<Action<string>> SubscribeEmbeddedCaptions { get; set; }
        public static Func<string, string, string, bool, Action<int>, Action<string, int, string>, bool> TranscribeWavToSrt { get; set; }
        private readonly List<IFeatureProgram> _programs = new List<IFeatureProgram> { new ProfilePrograms(FeatureKinds.Media) };
        private FeatureDesktopSet _set;
        private readonly Native.WinEventProc _winEvent;   // kept alive: Windows calls it
        private readonly List<IntPtr> _hooks = new List<IntPtr>();
        private Roda.Common.ObjectEvents _objectEvents;
        private string _lastWorkedMonitor;
        private readonly Dictionary<IntPtr, string> _dragStart = new Dictionary<IntPtr, string>();
        private readonly HashSet<IntPtr> _minimisedForUnplug = new HashSet<IntPtr>();
        private readonly Dictionary<IntPtr, FeatureDesktop> _awayForUnplug = new Dictionary<IntPtr, FeatureDesktop>();

        /// <summary>Each desktop's windows, the large one (the one in front) first, the ones waiting behind it after,
        /// the one used most lately first (the AI desktop's order, for every kind, 2297A).</summary>
        private readonly Dictionary<FeatureDesktop, WindowOrder> _orders = new Dictionary<FeatureDesktop, WindowOrder>();
        private readonly DispatcherTimer _arrangeSoon;
        private readonly DispatcherTimer _safetyScan;
        private readonly DispatcherTimer _putBackSoon;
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
            _programs.Add(new GamePrograms(() => _steam, IsConsoleGameProgram));   // the Games list (2241A, 2242B), with the console game (E3)
#if !RODAPE
            _programs.Add(new ProfilePrograms(FeatureKinds.Ai));   // the AI list: the client profiles of kind "ai" (1988A)
            _programs.Add(DeckPlayer);                             // the deck's film window (4342B)
#endif
            _winEvent = OnWinEvent;
            _arrangeSoon = new DispatcherTimer(DispatcherPriority.Background, _dispatcher) { Interval = TimeSpan.FromMilliseconds(250) };
            _arrangeSoon.Tick += (s, e) => { _arrangeSoon.Stop(); ArrangeAll(); };
            // a missed window event cannot leave a stranger on a feature screen (folded from the AI desktop's scan)
            _safetyScan = new DispatcherTimer(DispatcherPriority.Background, _dispatcher) { Interval = TimeSpan.FromSeconds(3) };
            _safetyScan.Tick += (s, e) => SafetyScan();
            _putBackSoon = new DispatcherTimer(DispatcherPriority.Background, _dispatcher) { Interval = TimeSpan.FromSeconds(3) };
            _putBackSoon.Tick += (s, e) => PutLeftBehindBack();
        }

        public static FeatureDesktopHost Start(IFeatureDesktopOptions options, ShellManager shell)
        {
            if (_instance != null) return _instance;
            _instance = new FeatureDesktopHost(options, shell);
            _instance.Begin();
            return _instance;
        }

        private ScreenDesktopManager _screenDesktops;

        private void StartScreenDesktops()
        {
            if (_options.ScreenDesktopFile == null) return;
            _screenDesktops = new ScreenDesktopManager(ScreenSpots, _options.ScreenDesktopFile, () => _options.ScreenDesktops, v => _options.ScreenDesktops = v,
                room: h => _roomWindows.Values.Any(w => w.Handle == h));
            Roda.VirtualDesktops.ScreenDesktops.Current = _screenDesktops;
            Changed += (s, e) => _screenDesktops?.Refresh();   // a room was made or removed, a screen went or came (2348A)
            _screenDesktops.Refresh();
        }

        private void StopScreenDesktops()
        {
            Roda.VirtualDesktops.ScreenDesktops.Current = null;
            _screenDesktops?.Dispose();
            _screenDesktops = null;
        }

        private IReadOnlyList<ScreenSpot> ScreenSpots()
        {
            var screens = Screens();
            return screens.Select(s =>
            {
                string monitor = ScreenFacts(s.Screen.DeviceName).Id?.Monitor;
                // two monitors of the same make with no serial share an id: the device name tells them apart
                bool unique = monitor != null && screens.Count(x => ScreenFacts(x.Screen.DeviceName).Id?.Monitor == monitor) == 1;
                return new ScreenSpot
                {
                    Device = s.Screen.DeviceName,
                    Key = unique ? monitor : s.Screen.DeviceName,
                    Bounds = s.Screen.Bounds,
                    WorkArea = System.Windows.Forms.Screen.AllScreens.First(x => x.DeviceName == s.Screen.DeviceName).WorkingArea,
                    Main = System.Windows.Forms.Screen.AllScreens.Any(x => x.Primary && x.DeviceName == s.Screen.DeviceName),
                    Room = _set.ForWholeScreen(s.MonitorId) != null,
                    Number = ScreenNumber(s.Screen.DeviceName),
                };
            }).ToList();
        }

        public static void Stop()
        {
            _instance?.End();
            _instance = null;
        }

        private void Begin()
        {
            FoldLegacyAiScreen();
            if (_set.Rekey(ScreensNow())) Save();
            _set.MainScreenIs(MainMonitorId());
            ProgramFinder.LookedAgain += FillWallsSoon;
            BuildBars();
            TakeOverLeftovers();
            StartScreenDesktops();   // 2340A
            WatchWindowsDesktops();   // 2353A: after the screens' desktops, which start the desktop service
            OpenRoomWindows();
            Roda.Common.FeatureScreens.RoomWindowOf = RoomWindowOf;
            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
            Roda.Common.ScreenWait.Settled += OnScreensSettled;
            Hook(Native.EVENT_SYSTEM_FOREGROUND, Native.EVENT_SYSTEM_FOREGROUND);
            Hook(Native.EVENT_SYSTEM_MOVESIZESTART, Native.EVENT_SYSTEM_MOVESIZEEND);
            _objectEvents = new Roda.Common.ObjectEvents(0x8001 /* destroy */, 0x8003 /* hide */, 0, skipOwnProcess: true,   // show is 0x8002
                (evt, hwnd) => OnWinEvent(IntPtr.Zero, evt, hwnd, Native.OBJID_WINDOW, 0, 0, 0));
            Hook(0x0017 /* minimize end */, 0x0017);         // a restored window joins the layout again
            // Roda's exit never calls the extensions' Stop (ExtensionService.Stop has no caller), so the frames and the
            // full speed are given back here when Roda quits; found in the live test of 7 Dec 2026. Both ways out
            // (folded from the AI desktop, which also used ProcessExit).
            if (System.Windows.Application.Current != null) System.Windows.Application.Current.Exit += OnAppExit;
            AppDomain.CurrentDomain.ProcessExit += OnProcessExit;
#if !RODAPE
            SyncWebPages();   // a Web page desktop is for showing its pages: they open with Roda
            BeginAi();
            _dispatcher.BeginInvoke(new Action(SettleNote), DispatcherPriority.Background);   // 3981A: a game that ran when Roda last ended
#endif
            _safetyScan.Start();
            // strangers already on a feature screen when Roda starts are moved off (folded from the AI desktop)
            _dispatcher.BeginInvoke(new Action(SafetyScan), DispatcherPriority.Background);
        }

        /// <summary>2295A: the AI desktop's own settings (AiScreen, AiLayout, AiStripSide) become one AI desktop in the
        /// feature desktops' setting, once; the old ones are cleared.</summary>
        private void FoldLegacyAiScreen()
        {
            string screen = _options.LegacyAiScreen;
            if (string.IsNullOrWhiteSpace(screen)) return;
            ScreenId id = ScreenKey.Parse(screen);
            if (id != null && !_set.Desktops.Any(d => d.Kind == FeatureKinds.Ai))
            {
                var d = new FeatureDesktop
                {
                    MonitorId = ScreenKey.Format(id),
                    MonitorName = id.DeviceName,
                    Kind = FeatureKinds.Ai,
                    Layout = string.Equals(_options.LegacyAiLayout, "Front", StringComparison.OrdinalIgnoreCase) ? FeatureLayout.Front
                           : string.Equals(_options.LegacyAiLayout, "Grid", StringComparison.OrdinalIgnoreCase) ? FeatureLayout.Grid
                           : FeatureLayout.LargeWithStrip,
                    Strip = Enum.TryParse(_options.LegacyAiStripSide, true, out StripSide side) && side != StripSide.Auto ? side : (StripSide?)null,
                };
                _set.Adopt(d);
            }
            _options.LegacyAiScreen = null;
            _options.LegacyAiLayout = null;
            _options.LegacyAiStripSide = null;
            Save();
        }

        private void OnProcessExit(object sender, EventArgs e) => GiveEverythingBack();

        /// <summary>Roda is quitting: other programs' windows get their frames and full speed back.</summary>
        private void OnAppExit(object sender, ExitEventArgs e) => GiveEverythingBack();

        private void GiveEverythingBack()
        {
            try { StopScreenDesktops(); } catch (Exception ex) { ShellLogger.Warning("Feature desktops: screen desktops on exit: " + ex.Message); }
            try { GiveAllFramesBack(); } catch (Exception ex) { ShellLogger.Warning("Feature desktops: frames on exit: " + ex.Message); }
            try { GiveAllDesktopsBack(); } catch (Exception ex) { ShellLogger.Warning("Feature desktops: desktops on exit: " + ex.Message); }
            try { AllFullSpeedBack(); } catch (Exception ex) { ShellLogger.Warning("Feature desktops: speed on exit: " + ex.Message); }
            try { StopMedia(); } catch (Exception ex) { ShellLogger.Warning("Feature desktops: media on exit: " + ex.Message); }
#if !RODAPE
            try { StopFrames(); } catch (Exception ex) { ShellLogger.Warning("Feature desktops: frames per second on exit: " + ex.Message); }
#endif
        }

        private void End()
        {
            if (System.Windows.Application.Current != null) System.Windows.Application.Current.Exit -= OnAppExit;
            AppDomain.CurrentDomain.ProcessExit -= OnProcessExit;
            foreach (IntPtr h in _hooks) Native.UnhookWinEvent(h);
            _hooks.Clear();
            _objectEvents?.Dispose();
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            Roda.Common.ScreenWait.Settled -= OnScreensSettled;
            ProgramFinder.LookedAgain -= FillWallsSoon;
            StopWatchingWindowsDesktops();
            StopScreenDesktops();
            _arrangeSoon.Stop();
            _safetyScan.Stop();
            _putBackSoon.Stop();
            _roomsBack?.Stop();
#if !RODAPE
            EndAi();
#endif
            GiveAllFramesBack();
            GiveAllDesktopsBack();   // 2202A
            AllFullSpeedBack();
            StopMedia();
            ForgetAllCannotMove();
            CloseStrips();
#if !RODAPE
            CloseAllPages();
#endif
            CloseLibraries();
            CloseBars(_ => false);
            CloseWalls(_ => false);
#if !RODAPE
            StopDeck();
#endif
            Roda.Common.FeatureScreens.RoomWindowOf = null;
            foreach (FeatureDesktop d in _roomWindows.Keys.ToList()) CloseRoomWindow(d);
        }

        private void Hook(uint min, uint max)
        {
            IntPtr h = Native.SetWinEventHook(min, max, IntPtr.Zero, _winEvent, 0, 0, Native.WINEVENT_OUTOFCONTEXT | Native.WINEVENT_SKIPOWNPROCESS);
            if (h != IntPtr.Zero) _hooks.Add(h);
        }

        #region Screens

        /// <summary>Per screen device name: its key ("EDID id|\\.\DISPLAYn"), the device path older Roda saved, and the
        /// monitor's name. Read once per screen change (the EDID comes from the registry).</summary>
        private static readonly Dictionary<string, (string Key, string OldPath, string Name, ScreenId Id)> _screenFacts =
            new Dictionary<string, (string, string, string, ScreenId)>(StringComparer.OrdinalIgnoreCase);

        private static (string Key, string OldPath, string Name, ScreenId Id) ScreenFacts(string deviceName)
        {
            if (string.IsNullOrEmpty(deviceName)) return (null, null, null, null);
            lock (_screenFacts)
            {
                if (_screenFacts.TryGetValue(deviceName, out var f)) return f;
                var (path, name) = Native.MonitorOf(deviceName);
                var id = ScreenKey.IdOf(deviceName);
                f = (ScreenKey.Format(id), path, name, id);
                _screenFacts[deviceName] = f;
                return f;
            }
        }

        /// <summary>The connected screens: device name ("\\.\DISPLAY2"), the monitor's key and name.</summary>
        private static List<(AppBarScreen Screen, string MonitorId, string MonitorName)> Screens() =>
            AppBarScreen.FromAllScreens().Select(s =>
            {
                var f = ScreenFacts(s.DeviceName);
                return (s, f.Key, f.Name);
            }).ToList();

        private static List<FeatureDesktopSet.ScreenNow> ScreensNow() =>
            AppBarScreen.FromAllScreens().Select(s =>
            {
                var f = ScreenFacts(s.DeviceName);
                return new FeatureDesktopSet.ScreenNow { Id = f.Id, OldPath = f.OldPath };
            }).ToList();

        private static string MonitorIdOf(string deviceName) => ScreenFacts(deviceName).Key;

        /// <summary>True when the screen (by device name) is a feature desktop now: no action-centre or app-bar strip there (1964B).</summary>
        public bool IsFeatureScreen(string deviceName) => !string.IsNullOrEmpty(deviceName) && _set.ForMonitor(MonitorIdOf(deviceName)) != null;

        private List<FeatureDesktop> Present() => _set.Present(Screens().Select(s => s.MonitorId).Concat(RoomWindowsHere())).ToList();

        // rooms whose screen went away, until the bars have been made for the screen's return
        private readonly HashSet<FeatureDesktop> _screensGone = new HashSet<FeatureDesktop>();

        private List<FeatureDesktop> RoomsWithBars() => _bars.Select(b => b.Desktop).Concat(_walls.Select(w => w.Desktop)).Distinct().ToList();

        private List<FeatureDesktop> RoomsOnScreens() => Present().Where(d => d.Window == null).ToList();

        // the windows of a screen that goes are noted at once, also when it is soon back; only the bars and wallpapers wait
        private void OnDisplaySettingsChanged(object sender, EventArgs e) => _dispatcher.BeginInvoke(new Action(ReadScreensAgain));

        private void ReadScreensAgain()
        {
            lock (_screenFacts) _screenFacts.Clear();
            CheckSessionScreens();   // 2870A: before the rooms, which fall to the main screen as they did (1969B)
            if (_set.Rekey(ScreensNow())) Save();
            _set.MainScreenIs(MainMonitorId());
            RoomScreensChanged();

            // 1969B: a feature screen that went away. Media: its players are paused through Windows' media controls
            // and its programs minimised. The other kinds: Windows puts the windows on another screen, as normal
            // windows (frames back); they all come back when that monitor returns.
            foreach (FeatureDesktop gone in RoomsWithBars().Except(RoomsOnScreens()).Where(_screensGone.Add).ToList())
            {
#if !RODAPE
                if (IsWeb(gone)) { WebScreenGone(gone); continue; }
                if (HasOwnPage(gone)) { OwnPageScreenGone(gone); continue; }
#endif
                List<IntPtr> windows = WindowsOfDesktopAnywhere(gone).ToList();
                if (string.Equals(gone.Kind, FeatureKinds.Media, StringComparison.OrdinalIgnoreCase))
                {
                    PausePlayersOf(windows);
                    foreach (IntPtr w in windows)
                        if (Native.ShowWindow(w, Native.SW_MINIMIZE)) _minimisedForUnplug.Add(w);
                }
                foreach (IntPtr w in windows) _awayForUnplug[w] = gone;
            }
        }

        private void OnScreensSettled(object sender, EventArgs e)
        {
            ReadScreensAgain();
            List<FeatureDesktop> now = RoomsOnScreens();
            List<FeatureDesktop> back = now.Except(RoomsWithBars().Except(_screensGone)).ToList();
            _screensGone.ExceptWith(now);

            BuildBars(all: false);
            Changed?.Invoke(this, EventArgs.Empty);

            if (back.Count > 0)
            {
                foreach (IntPtr w in _minimisedForUnplug) Native.ShowWindow(w, Native.SW_SHOWNOACTIVATE);
                _minimisedForUnplug.Clear();
                foreach (var pair in _awayForUnplug.Where(p => back.Contains(p.Value)).ToList())
                {
                    if (IsWindow(pair.Key)) MoveToMonitor(pair.Key, pair.Value.MonitorId);
                    _awayForUnplug.Remove(pair.Key);
                }
#if !RODAPE
                foreach (FeatureDesktop d in back)
                {
                    if (IsWeb(d)) WebScreenBack(d);
                    if (HasOwnPage(d)) OwnPageScreenBack(d);
                }
#endif
            }
#if !RODAPE
            SyncWebPages();
#endif
            ArrangeSoon();
        }

        #endregion

        #region Bars

        /// <param name="all">False: a bar or wallpaper that stands right stays (<see cref="Roda.Common.AppBars.StandsOn"/>).</param>
        private void BuildBars(bool all = true)
        {
            var screens = Screens();
            CloseBars(b => !all && screens.Any(s => _set.ForMonitor(s.MonitorId) == b.Desktop && b.StandsOn(s.Screen)));
            if (_shell == null) return;
            foreach (var s in screens)
            {
                FeatureDesktop d = _set.ForMonitor(s.MonitorId);
                if (d == null || d.HideBars || _bars.Any(b => b.Desktop == d)) continue;
                try
                {
                    var bar = new FeatureBar(_shell.AppBarManager, _shell.ExplorerHelper, _shell.FullScreenHelper, s.Screen, d);
                    WireBar(bar.Bar);
                    bar.Show();
                    _bars.Add(bar);
                }
                catch (Exception ex) { ShellLogger.Warning("Feature desktops: no bar on " + s.Screen.DeviceName + ": " + ex.Message); }
            }
#if !RODAPE
            BuildDecks(all);
#endif
            BuildWalls(all);
        }

        private void WireBar(RoomBar bar)
        {
            FeatureDesktop d = bar.Desktop;
            bar.ProgramPicked += (b, hwnd) => BringToLarge(b.Desktop, hwnd);
            bar.LauncherPicked += b => ShowLauncher(b.Desktop);
            bar.ClosePicked += (b, hwnd) => AskToClose(hwnd);
            bar.CanDrawAgain = hwnd => d.Layout == FeatureLayout.ByHand && !IsGameWindow(hwnd);   // the layouts never place a game
            bar.DrawAgainPicked += (b, hwnd, name) => DrawAgain(b.Desktop, hwnd, name);
            bar.MenuOpening += (b, menu) => FillDesktopMenu(b.Desktop, menu);
            bar.LayoutMenuOpening += (b, menu) => FillLayoutLines(b.Desktop, menu);   // 2299A
            bar.HoverLines = hwnd => HoverLines(d, hwnd);
            bar.PlayerPressed += (appId, what) => _media?.Send(appId, what);   // 1927A
#if !RODAPE   // RoomTray is declared in the console code, which RodaPE leaves out
            bar.RoomTray = RoomTray?.Invoke(d.Kind);   // 3700A
#endif
#if !RODAPE
            if (IsMedia(d))
            {
                bar.ShowDeckButton();   // 4343B: folds the deck away and back
                bar.DeckPressed += _ => ToggleDeck();
            }
            bar.JobsOpening += b => AiJobs(true);                            // 2754B: the list is read again when it opens
            bar.JobPicked += (b, id, allow) => AiJobAction(b, id, allow);   // 2754B: Allow and Cancel
            bar.JobCreate = AiJobCreate;                                     // the New job form
            bar.CanContinueJob = () => PartExe(CompitumPart, "Compitum.exe") != null;
            bar.JobContinue = AiJobContinue;                                 // a finished job's session, in Spoke-Compitum
            bar.CompitumPicked += AiOpenCompitum;                            // 4432B
            bar.JobRerun = AiJobRerun;                                       // 2984C: Run again
            bar.DispatcherChange = AiDispatcherChange;                       // 2986C: Start it / Remove
            bar.InstallPowerShell = () => InstallProgram("Microsoft.PowerShell");
            if (IsWeb(d))
            {
                bar.ShowWebButtons(true);   // 2279A: Back and Reload for the page in front
                bar.BackPicked += b => WebBack(b.Desktop);
                bar.ReloadPicked += b => WebReload(b.Desktop);
            }
#endif
        }

        /// <summary>The bar of every room: docked on its screen, or its window's.</summary>
        private IEnumerable<RoomBar> AllBars => _bars.Select(b => b.Bar).Concat(_roomWindows.Values.Select(w => w.Bar));

        /// <summary>2192A: the feature wallpaper on each feature screen, with or without the bars. It also lies behind
        /// the 6 px gaps between the places (2301A).</summary>
        private void BuildWalls(bool all)
        {
            var screens = Screens();
            CloseWalls(w => !all && screens.Any(s => _set.ForMonitor(s.MonitorId) == w.Desktop && s.Screen.DeviceName == w.DeviceName));
            PlaceWalls();
            foreach (var s in screens)
            {
                FeatureDesktop d = _set.ForMonitor(s.MonitorId);
                if (d == null || IsGames(d) || _walls.Any(w => w.Desktop == d)) continue;   // a games screen has its library instead (2239A)
                try
                {
                    var wall = new FeatureWallpaper(s.Screen, d, WallpaperPrograms(d));
                    wall.ProgramWanted += (w, p) => StartIn(w.Desktop, p.Program.Name, () => ProgramFinder.Start(p));
                    wall.MenuWanted += (w, p) => OpenMenu(m => FillDesktopMenu(w.Desktop, m));
                    wall.Show();
                    _walls.Add(wall);
                }
                catch (Exception ex) { ShellLogger.Warning("Feature desktops: no wallpaper on " + s.Screen.DeviceName + ": " + ex.Message); }
            }
            foreach (var (d, w) in _roomWindows) w.Fill(RoomPage(d));
        }

        private void FillWalls()
        {
            foreach (FeatureWallpaper wall in _walls) wall.Fill(WallpaperPrograms(wall.Desktop));
            foreach (var (d, w) in _roomWindows) w.Fill(RoomPage(d));
        }

        private void FillWallsSoon() => _dispatcher.BeginInvoke(new Action(FillWalls), DispatcherPriority.Background);

        /// <summary>The installed programs of the kind's list, on the wallpaper (2192A Media, 2302A AI); null when they are not known yet.</summary>
        private static IReadOnlyList<InstalledProgram> WallpaperPrograms(FeatureDesktop d)
        {
            if (string.Equals(d.Kind, FeatureKinds.Media, StringComparison.OrdinalIgnoreCase)) return ProgramFinder.Known(new ProfilePrograms(FeatureKinds.Media).List());
#if !RODAPE
            if (IsAi(d)) return ProgramFinder.Known(new ProfilePrograms(FeatureKinds.Ai).List());
#endif
            return Array.Empty<InstalledProgram>();
        }

        private void PlaceWalls()
        {
            foreach (FeatureWallpaper w in _walls)
            {
                try { w.Place(); }
                catch (Exception ex) { ShellLogger.Warning("Feature desktops: placing a wallpaper: " + ex.Message); }
            }
        }

        /// <summary>2164A: the bars dock again, under a menu bar that opened on their screen after them.</summary>
        public void RedockBars()
        {
            CloseBars(_ => false);
#if !RODAPE
            CloseDecks(_ => false);
#endif
            BuildBars(all: false);
            ArrangeSoon();
        }

        private void CloseBars(Func<FeatureBar, bool> stays)
        {
            foreach (FeatureBar b in _bars.Where(b => !stays(b)).ToList())
            {
                try { b.CloseBar(); }
                catch (Exception ex) { ShellLogger.Warning("Feature desktops: closing a bar: " + ex.Message); }
                _bars.Remove(b);
            }
        }

        private void CloseWalls(Func<FeatureWallpaper, bool> stays)
        {
            foreach (FeatureWallpaper w in _walls.Where(w => !stays(w)).ToList())
            {
                try { w.CloseWallpaper(); }
                catch (Exception ex) { ShellLogger.Warning("Feature desktops: closing a wallpaper: " + ex.Message); }
                _walls.Remove(w);
            }
        }

        /// <summary>A menu of Roda's at the pointer.</summary>
        private static void OpenMenu(Action<ContextMenu> fill)
        {
            var menu = new ContextMenu { Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint };
            fill(menu);
            if (menu.Items.Count > 0) menu.IsOpen = true;
        }

        /// <summary>The desktop's own menu: "Media ▾" on its bar, and the right-click on its wallpaper (2169A). One
        /// order for every kind (2300A): the kind's own lines, then Layout, Hide Roda's bars here, Feature desktops in
        /// Settings..., and "Stop using this screen for (kind)".</summary>
        private void FillDesktopMenu(FeatureDesktop d, ItemsControl menu)
        {
            int before = menu.Items.Count;
#if !RODAPE
            if (IsWeb(d)) FillWebMenu(d, menu);   // 2283B
            if (IsAi(d)) FillAiMenu(d, menu);     // 2145A
#endif
            if (IsGames(d)) FillGamesMenu(d, menu);   // 2238C, 2249A
            if (string.Equals(d.Kind, FeatureKinds.Media, StringComparison.OrdinalIgnoreCase))
            {
                var start = new MenuItem { Header = "Start a player" };
                foreach (InstalledProgram p in ProgramFinder.Installed(new ProfilePrograms(FeatureKinds.Media).List()))
                {
                    var item = new MenuItem { Header = p.Program.Name };
                    ImageSource icon = ProgramFinder.Icon(p, 16);
                    if (icon != null) item.Icon = new Image { Source = icon, Width = 16, Height = 16 };
                    InstalledProgram captured = p;
                    item.Click += (s, e) => StartIn(d, captured.Program.Name, () => ProgramFinder.Start(captured));
                    start.Items.Add(item);
                }
                if (start.Items.Count == 0) start.Items.Add(new MenuItem { Header = "No player from the list is installed", IsEnabled = false });
                menu.Items.Add(start);
                menu.Items.Add(new MenuItem { Header = "The media list... (later)", IsEnabled = false });
            }
            else if (string.Equals(d.Kind, FeatureKinds.Machine, StringComparison.OrdinalIgnoreCase))
                menu.Items.Add(new MenuItem { Header = "The machine list... (later)", IsEnabled = false });
#if !RODAPE
            else if (d.Kind == FeatureKinds.Hardware && SincereClient.HelperOn)
            {
                var off = new MenuItem { Header = "Turn off the sensor helper" };
                off.Click += async (s, e) => { if (_ownPages.TryGetValue(d, out Window room)) await ((HardwareRoomWindow)room).TurnOffHelper(); };
                menu.Items.Add(off);
            }
#endif
            if (menu.Items.Count > before && !(menu.Items[menu.Items.Count - 1] is Separator)) menu.Items.Add(new Separator());

            var layouts = new MenuItem { Header = "Layout" };
            FillLayoutLines(d, layouts);
            menu.Items.Add(layouts);
            if (d.Window == null)
            {
                var hide = new MenuItem { Header = "Hide Roda's bars here", IsCheckable = true, IsChecked = d.HideBars };
                hide.OnTick(() => SetHideBars(d, hide.IsChecked));
                menu.Items.Add(hide);
            }
            menu.Items.Add(new Separator());
            if (OpenSettings != null)
            {
                var settings = new MenuItem { Header = "Room settings..." };   // 3010A: the rooms' card
                settings.Click += (s, e) => OpenSettings();
                menu.Items.Add(settings);
            }
            menu.Items.Add(StopItem(d));
        }

        private MenuItem StopItem(FeatureDesktop d)
        {
            var stop = new MenuItem { Header = d.StopText };
            stop.Click += (s, e) => Unmake(d);
            return stop;
        }

        /// <summary>2148B, 2299A: the layouts with their pictures, the one in use ticked; then the strip's side
        /// (2147C). The same list under the layout button and under Layout in the menu.</summary>
        private void FillLayoutLines(FeatureDesktop d, ItemsControl menu)
        {
            foreach (FeatureLayout l in Enum.GetValues<FeatureLayout>())
            {
                var item = new MenuItem { Header = Layouts.Name(l), IsCheckable = true, IsChecked = d.Layout == l, Icon = RoomBar.LayoutPicture(l, 12) };
                FeatureLayout chosen = l;
                item.OnTick(() => SetLayout(d, chosen));
                menu.Items.Add(item);
            }
            menu.Items.Add(new Separator());
            foreach (var (side, words) in new[] { (StripSide.Auto, "Strip by the screen's shape"), (StripSide.Side, "Strip at the side"), (StripSide.Bottom, "Strip at the bottom") })
            {
                var item = new MenuItem { Header = words, IsCheckable = true, IsChecked = d.StripSideInUse == side, IsEnabled = d.Layout == FeatureLayout.LargeWithStrip };
                StripSide chosen = side;
                item.OnTick(() => SetStripSide(d, chosen));
                menu.Items.Add(item);
            }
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

                bool here = string.Equals(PlaceOf(hwnd), d.MonitorId, StringComparison.OrdinalIgnoreCase);
                IntPtr large = LargeOf(d);
                bool? playing = null;
                string path = Native.ProgramPath(hwnd, out _);
                Roda.Common.MediaSession s = _media?.Snapshot.FirstOrDefault(x => path != null && OnePlayer.Belongs(x.AppId, path, _programs) && (x.Playing || x.Paused));
                if (s != null) playing = s.Playing;
                string state = ProgramFigures.StateLine(new ProgramState
                {
                    Layout = d.Layout,
                    OnThisScreen = here,
                    Minimised = Native.IsIconic(hwnd),
                    Large = hwnd == large,
                    Front = hwnd == large,
                    Slowed = _slowed.ContainsKey(pid),
                    Playing = playing,
                });
                return new[] { figures, state };
            }
            catch (Exception ex)
            {
                ShellLogger.Warning("Feature desktops: figures: " + ex.Message);
                return new[] { "Memory and processor could not be read" };
            }
        }

        #endregion

        #region Making and stopping (1960C, 1972A)

        /// <summary>Adds the screen's entries to a right-click menu (the menu bar's, 1960C).</summary>
        public void FillScreenMenu(ItemsControl menu, string deviceName)
        {
            string id = MonitorIdOf(deviceName);
            FeatureDesktop d = _set.ForMonitor(id);
            if (d != null)
            {
                menu.Items.Add(StopItem(d));
                return;
            }

            string why = WhyNot(id);
            var make = new MenuItem { Header = "Make this screen a room" + (why == null ? "" : " (" + why + ")"), IsEnabled = why == null };
            foreach (MenuItem item in KindItems(kind => Make(deviceName, kind))) make.Items.Add(item);
            menu.Items.Add(make);
        }

        /// <summary>The kinds to pick from; the ones not built yet greyed, "(later)".</summary>
        private static IEnumerable<MenuItem> KindItems(Action<string> pick)
        {
            foreach (string kind in AllKinds)
            {
                bool built = IsBuilt(kind);
                var item = new MenuItem { Header = FeatureKinds.DisplayName(kind) + (built ? "" : " (later)"), IsEnabled = built, Tag = kind };
                string captured = kind;
                item.Click += (s, e) => pick(captured);
                yield return item;
            }
        }

        public static readonly IReadOnlyList<string> AllKinds = new[] { FeatureKinds.Media, FeatureKinds.Games, FeatureKinds.Machine, FeatureKinds.Hardware, FeatureKinds.Web, FeatureKinds.Data, FeatureKinds.Ai };

        /// <summary>All but Machine are built (AI folded in from its own base, 2295A). RodaPE has only Media and Games.</summary>
#if !RODAPE
        public static bool IsBuilt(string kind) => kind != FeatureKinds.Machine;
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
            OpenMenu(menu => FillMakeLines(menu, s.Screen.DeviceName, WhyNot(s.MonitorId)));
        }

        private void FillMakeLines(ItemsControl menu, string deviceName, string why)
        {
            if (why != null)
            {
                menu.Items.Add(new MenuItem { Header = "This screen cannot be a room: " + why, IsEnabled = false });
                return;
            }
            menu.Items.Add(new MenuItem { Header = "Make this screen a room:", IsEnabled = false });
            foreach (MenuItem item in KindItems(kind => Make(deviceName, kind))) menu.Items.Add(item);
        }

        /// <summary>3931 (21 Dec 2026, the owner): one screen's room choices, or the room's own menu where it already is one;
        /// opened from the room button on the screen's line in the desktop button's list.</summary>
        public void FillRooms(ItemsControl menu, string deviceName)
        {
            PageScreen s = PageScreens().FirstOrDefault(p => string.Equals(p.DeviceName, deviceName, StringComparison.OrdinalIgnoreCase));
            if (s == null) return;
            if (s.Desktop != null) FillDesktopMenu(s.Desktop, menu);
            else FillMakeLines(menu, s.DeviceName, s.WhyNot);
        }

        public IReadOnlyList<(string Device, int Number, bool Main)> ScreenList() =>
            PageScreens().Select(s => (s.DeviceName, s.Number, s.IsMain)).ToList();

        /// <summary>2169A: the feature desktop's own menu at the pointer.</summary>
        public void OpenDesktopMenuAt(int x, int y)
        {
            var s = ScreenAt(x, y);
            FeatureDesktop d = s.Screen == null ? null : _set.ForMonitor(s.MonitorId);
            if (d != null) OpenMenu(menu => FillDesktopMenu(d, menu));
        }

        public FeatureDesktop Make(string deviceName, string kind)
        {
            var f = ScreenFacts(deviceName);
            FeatureDesktop d = _set.Make(f.Key, f.Name, kind, Screens().Select(s => s.MonitorId), MainMonitorId());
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

        public void Unmake(FeatureDesktop d)
        {
            if (!_set.Remove(d)) return;
            Save();
            _orders.Remove(d);
            CloseStrip(d);
#if !RODAPE
            SyncWebPages();   // its pages close
#endif
            if (d.Window != null) CloseRoomWindow(d);
            BuildBars();
            Changed?.Invoke(this, EventArgs.Empty);
            ArrangeSoon();   // gives the frames back (1938D)
        }

        public void SetLayout(FeatureDesktop d, FeatureLayout layout)
        {
            d.Layout = layout;
            Save();
            foreach (RoomBar b in AllBars.Where(b => b.Desktop == d)) b.ShowLayout(d.Layout, d.HideBars);
            ArrangeSoon();
            DesktopsChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>2147C: where the strip goes; Auto is the screen's shape. The kind's own side is not saved.</summary>
        public void SetStripSide(FeatureDesktop d, StripSide side)
        {
            d.Strip = side == FeatureKinds.DefaultStripSide(d.Kind) ? (StripSide?)null : side;
            Save();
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
        /// <summary>Windows' number for the screen, from "\\.\DISPLAY2".</summary>
        private static int ScreenNumber(string deviceName) =>
            int.TryParse(new string(deviceName.Reverse().TakeWhile(char.IsDigit).Reverse().ToArray()), out int n) ? n : 0;

        public IReadOnlyList<PageScreen> PageScreens()
        {
            string main = MainMonitorId();
            return Screens().Select(s =>
            {
                FeatureDesktop d = _set.ForMonitor(s.MonitorId);
                return new PageScreen
                {
                    DeviceName = s.Screen.DeviceName,
                    MonitorId = s.MonitorId,
                    Name = string.IsNullOrWhiteSpace(s.MonitorName) ? s.Screen.DeviceName : s.MonitorName,
                    Number = ScreenNumber(s.Screen.DeviceName),
                    Bounds = s.Screen.Bounds,
                    IsMain = string.Equals(s.MonitorId, main, StringComparison.OrdinalIgnoreCase),
                    Desktop = d,
                    WhyNot = d != null ? null : WhyNot(s.MonitorId),
                };
            }).OrderBy(p => p.Number).ToList();
        }

        /// <summary>The feature desktops whose screen is plugged in now, with that screen's device name (for the
        /// control channel's tests); a room in a window goes by its own key.</summary>
        public IReadOnlyList<(FeatureDesktop Desktop, string DeviceName)> PresentDesktops() =>
            Screens().Select(s => (_set.ForMonitor(s.MonitorId), s.Screen.DeviceName)).Where(x => x.Item1 != null)
                .Concat(_roomWindows.Keys.Select(d => (d, d.MonitorId))).ToList();

        /// <summary>The desktop's bar, or null (hidden bars, or its screen unplugged).</summary>
        public RoomBar BarFor(FeatureDesktop d) => AllBars.FirstOrDefault(b => b.Desktop == d);

        /// <summary>The desktop's windows in the layouts' order, the large one first.</summary>
        public IReadOnlyList<long> OrderOfDesktop(FeatureDesktop d) => OrderOf(d).All.ToList();

        /// <summary>The processes in efficiency mode now (for the control channel).</summary>
        public IReadOnlyCollection<uint> Slowed => _slowed.Keys.ToList();

        private void Save() => _options.FeatureDesktops = _set.ToText();

        #endregion

        #region The guard (1963B, 2151A)

        private void OnWinEvent(IntPtr hook, uint evt, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
        {
            (AppDomain.CurrentDomain.GetData("RodaWakeCount") as Action<string>)?.Invoke("winevent FeatureDesktopHost 0x" + evt.ToString("X4"));   // W10 diagnostic
            if (idObject != Native.OBJID_WINDOW || idChild != 0 || hwnd == IntPtr.Zero) return;
            try
            {
                switch (evt)
                {
                    case Native.EVENT_SYSTEM_FOREGROUND:
                        string dev = Native.ScreenOf(hwnd).Device;
                        if (dev != null && !IsFeatureScreen(dev)) _lastWorkedMonitor = MonitorIdOf(dev);
                        // 2297A: alt-tab or a click on a window behind takes it to the large place
                        IntPtr root = Native.GetAncestor(hwnd, Native.GA_ROOT);
                        if (root == IntPtr.Zero) root = hwnd;
                        CameToFront(root);
                        GamesOnForeground(hwnd);   // 2243C, 2245B
                        break;
                    case Native.EVENT_SYSTEM_MOVESIZESTART:
                        _dragStart[hwnd] = PlaceOf(hwnd);
                        _held.Release(hwnd.ToInt64());   // where the person puts a game is where it stays
                        break;
                    case Native.EVENT_SYSTEM_MOVESIZEEND:
                        OnDropped(hwnd);
                        Guard(hwnd, WindowEvent.Moved);
                        _dragStart.Remove(hwnd);
                        break;
                    case 0x8002: // show
                        if (IsTopWindow(hwnd)) Guard(hwnd, WindowEvent.Opened);
                        break;
                    default:      // hide, destroy, restore: the layout closes or opens the gap
                        if (evt == 0x0017) BringRoomUp(hwnd);
                        if (AllBars.Any() || _orders.Count > 0) ArrangeSoon();
                        break;
                }
            }
            catch (Exception ex) { ShellLogger.Warning("Feature desktops: window event: " + ex.Message); }
        }

        /// <param name="arrange">False for the safety scan, which arranges, and tells of windows it could not move, once at its end.</param>
        private void Guard(IntPtr hwnd, WindowEvent what, bool arrange = true)
        {
            List<FeatureDesktop> present = Present();
            if (present.Count == 0) return;
            if (_arranging || _cannotMove.Contains(hwnd))   // _cannotMove: already told; tried again once it has left and comes back
            {
                if (what == WindowEvent.Opened) ShellLogger.Info("Rooms: " + what + " " + WhereIs(hwnd) + ": left alone, " + (_arranging ? "the rooms were being arranged" : "it cannot be moved"));
                return;
            }
#if !RODAPE
            if (GuardWeb(hwnd, what)) return;   // a page's app window in the browser
#endif

            WindowFacts facts = FactsOf(hwnd);
            if (facts == null)
            {
                if (what == WindowEvent.Opened) ShellLogger.Info("Rooms: " + what + " " + WhereIs(hwnd) + ": left alone, not a window the rooms handle");
                return;
            }
            if (what == WindowEvent.Opened && IsGame(facts.ProgramPath)) { HoldGame(hwnd); PutSteamGameInTab(hwnd, facts.ProgramPath); }
            _dragStart.TryGetValue(hwnd, out string dragStart);
            string free = WindowRule.FreeMonitor(Screens().Select(s => s.MonitorId), present, _lastWorkedMonitor);
            WindowDecision d = WindowRule.Decide(facts, what, present, _programs, free, dragStart);
            if (d.Verdict == WindowVerdict.ToLastScreen && Native.IsIconic(hwnd)) return;   // moving it would bring it up: the safety scan moves it once it is
            if (d.Verdict == WindowVerdict.ToOrdinaryDesktop && what != WindowEvent.Opened && !CanLeaveDesktop(hwnd)) return;   // a new window is asked a moment later
            if (what == WindowEvent.Opened || d.Verdict != WindowVerdict.Stay)
                ShellLogger.Info("Rooms: " + what + " " + WhereIs(hwnd) + " (app id " + (facts.AppId ?? "none") + "): " +
                    "kind=" + (WindowRule.ProgramOf(facts, _programs)?.Kind ?? "none") + ", " + d.Verdict +
                    (d.TargetMonitorId != null ? " to " + d.TargetMonitorId : ""));
            if (d.Verdict == WindowVerdict.Stay)
            {
                if (arrange && present.Any(p => string.Equals(p.MonitorId, facts.MonitorId, StringComparison.OrdinalIgnoreCase))) ArrangeSoon();
                return;
            }
            if (d.Verdict == WindowVerdict.ToOrdinaryDesktop)
            {
                ToOrdinaryDesktop(hwnd, what);
                return;
            }
            // games keep their own size and frame (2244A); exclusive full screen is left where it is (2243C)
            if (d.Verdict == WindowVerdict.ToFeatureScreen && IsGame(facts.ProgramPath)) MoveGame(hwnd, d.TargetMonitorId);
            else MoveToMonitor(hwnd, d.TargetMonitorId);
            if (d.Verdict != WindowVerdict.ToFeatureScreen)
            {
                CheckMovedOff(hwnd, facts.MonitorId);
                if (arrange) TellCannotMove();
            }
            if (d.Verdict == WindowVerdict.ToFeatureScreen && arrange) ArrangeSoon();
        }

        /// <summary>The safety scan (every few seconds, and once at Roda's start): a stranger on a feature screen that
        /// no window event moved is moved now; then the layout.</summary>
        private void SafetyScan()
        {
            CheckSessionScreens();   // 2870A
            try
            {
                PlaceRooms();
                FillRooms();
                KeepRoomsTogether();
                NoticePlaces();
                List<FeatureDesktop> present = Present();
                if (present.Count == 0 && _cannotMove.Count == 0 && _everyDesktop.Count == 0) return;
                KeepGamesThere(present);   // first, so a held game is not taken for a stranger on another room's screen
                foreach (IntPtr w in TopWindows())
                {
                    string on = PlaceOf(w);
                    FeatureDesktop room = present.Find(p => string.Equals(p.MonitorId, on, StringComparison.OrdinalIgnoreCase));
                    if (room != null && (room.VirtualDesktop != null || !Native.IsIconic(w)))   // to another desktop a minimised one goes too
                        Guard(w, WindowEvent.Moved, arrange: false);   // no drag start: a stranger goes to the screen last worked on
                }
                ForgetLeftCannotMove();
                TellCannotMove();
                if (!_arranging) ArrangeAll();
            }
            catch (Exception ex) { ShellLogger.Warning("Feature desktops: safety scan: " + ex.Message); }
        }

        private WindowFacts FactsOf(IntPtr hwnd)
        {
            if (!IsTopWindow(hwnd)) return null;
            string path = Native.ProgramPath(hwnd, out uint pid);
            IntPtr owner = Native.GetWindow(hwnd, Native.GW_OWNER);
            uint ownerPid = 0;
            string ownerPath = owner != IntPtr.Zero ? Native.ProgramPath(owner, out ownerPid) : null;
            return new WindowFacts
            {
                ProgramPath = path,
                AppId = pid == (uint)Environment.ProcessId ? null : WinApi.WindowAppId(hwnd) ?? WinApi.ProcessAppId(pid),
                IsRodaWindow = pid == (uint)Environment.ProcessId || ownerPid == (uint)Environment.ProcessId,   // a game in the library's tabs is the library's
                MonitorId = PlaceOf(hwnd),
                OwnerProgramPath = ownerPath,
#if !RODAPE
                SessionKind = owner == IntPtr.Zero ? SessionKindOf(hwnd) : null,
#endif
            };
        }

        /// <summary>A visible top-level window a person works with: not a child, not a tool window, not the desktop.</summary>
        private static bool IsTopWindow(IntPtr hwnd)
        {
            if (!Native.IsWindowVisible(hwnd) || Native.GetAncestor(hwnd, Native.GA_ROOT) != hwnd) return false;
            long style = Native.Style(hwnd), ex = Native.ExStyle(hwnd);
            if ((style & Native.WS_CHILD) != 0 || (ex & Native.WS_EX_TOOLWINDOW) != 0 || (ex & Native.WS_EX_NOACTIVATE) != 0) return false;
            if (WinApi.IsCloaked(hwnd)) return false;   // a window Windows keeps out of sight (another virtual desktop, a Store app not open)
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
            if (_set.ForMonitor(monitorId) is { Window: not null } room)
            {
                if (!OutOfReach(hwnd)) EnterRoom(room, hwnd);
                return;
            }
            LeaveRoom(hwnd);
            var target = Screens().FirstOrDefault(s => string.Equals(s.MonitorId, monitorId, StringComparison.OrdinalIgnoreCase));
            if (target.Screen == null || !WinApi.Answers(hwnd)) return;
            System.Drawing.Rectangle wa = target.Screen.WorkingArea;
            if (Native.IsZoomed(hwnd) || Native.IsIconic(hwnd)) Native.ShowWindow(hwnd, Native.SW_RESTORE);
            Native.GetWindowRect(hwnd, out Native.RECT r);
            int w = Math.Min(r.Right - r.Left, wa.Width), h = Math.Min(r.Bottom - r.Top, wa.Height);
            Native.SetWindowPos(hwnd, IntPtr.Zero, wa.Left + (wa.Width - w) / 2, wa.Top + (wa.Height - h) / 2, w, h,
                Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);
        }

        #endregion

        #region Layout (1987A, 2153B, 1938D, 2297A)

        private readonly Dictionary<FeatureDesktop, HandPlaces> _hand = new Dictionary<FeatureDesktop, HandPlaces>();   // 4260A
        private DrawPlaceWindow _drawing;

        private HandPlaces HandOf(FeatureDesktop d)
        {
            if (!_hand.TryGetValue(d, out HandPlaces h)) _hand[d] = h = new HandPlaces();
            return h;
        }

        /// <summary>Starts something in a room. By hand (4260A) its place is drawn first; it starts with or without one.</summary>
        private void StartIn(FeatureDesktop d, string name, Action start)
        {
            if (d.Layout != FeatureLayout.ByHand)
            {
                start();
                return;
            }
            DrawIn(d, string.Format(DisplayString.Translate("Draw where {0} opens"), name), "Let Roda choose", place =>
            {
                HandOf(d).Draw(place, DateTime.Now);
                start();
            });
        }

        /// <summary>4311A: a new place for a program that is open already; without one it stays where it is.</summary>
        private void DrawAgain(FeatureDesktop d, IntPtr hwnd, string name) =>
            DrawIn(d, string.Format(DisplayString.Translate("Draw where {0} goes"), name), "Let it stay", place =>
            {
                if (place == null) return;
                HandOf(d).Move(hwnd.ToInt64(), place.Value);
                BringToLarge(d, hwnd);
            });

        private void DrawIn(FeatureDesktop d, string line, string skip, Action<Box?> done)
        {
            if (_drawing != null) return;   // one program at a time
            _drawing = new DrawPlaceWindow(AreaOf(d), line, DisplayString.Translate(skip), place =>
            {
                _drawing = null;
                done(place);
            });
            _drawing.Show();
            _drawing.Activate();
        }

        /// <summary>The area under the bars: the screen's work area already ends under the menu bar and the room's bar.</summary>
        private Box AreaOf(FeatureDesktop d)
        {
            if (d.Window != null) return BoxOf(_roomWindows[d].Room);
            AppBarScreen screen = ScreenOf(d);
            return BoxOf(d.HideBars ? screen.Bounds : screen.WorkingArea);
        }

        private static AppBarScreen ScreenOf(FeatureDesktop d) => Screens().First(s => string.Equals(s.MonitorId, d.MonitorId, StringComparison.OrdinalIgnoreCase)).Screen;

        /// <summary>Puts the room's windows in their places in its layout.</summary>
        private void LayOut(FeatureDesktop d, List<IntPtr> windows)
        {
            Box area = AreaOf(d), shape = d.Window != null ? area : BoxOf(ScreenOf(d).Bounds);
            LayoutPlan plan = Layouts.Compute(d.Layout, area, windows.Count, d.StripSideInUse, FeatureKinds.StripFraction(d.Kind), shape.Width, shape.Height);
            if (d.Layout == FeatureLayout.ByHand)
                plan.Tiles.AddRange(HandOf(d).For(windows.Select(w => w.ToInt64()).ToList(), area, w => BoxOf(WinApi.VisibleRect(new IntPtr(w))), w => IsWindow(new IntPtr(w)), DateTime.Now));
            else _hand.Remove(d);
            PlaceAll(d, windows, plan);
            ShowStrip(d, windows, plan);
        }

        private void ArrangeSoon()
        {
            _arrangeSoon.Stop();
            _arrangeSoon.Start();
        }

        private void RefreshBarsSoon() => ArrangeSoon();

        private WindowOrder OrderOf(FeatureDesktop d)
        {
            if (!_orders.TryGetValue(d, out WindowOrder o)) _orders[d] = o = new WindowOrder();
            return o;
        }

        /// <summary>The large one (the one in front) of a desktop, or zero.</summary>
        private IntPtr LargeOf(FeatureDesktop d) => new IntPtr(OrderOf(d).Front);

        /// <summary>A window takes the large place (2163A for media's player that just started).</summary>
        private void ToLarge(FeatureDesktop d, IntPtr hwnd)
        {
            WindowOrder o = OrderOf(d);
            o.Add(hwnd.ToInt64());
            o.Bring(hwnd.ToInt64());
        }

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
            List<IntPtr> seen = TopWindows();
            var keepFrameless = new HashSet<IntPtr>();
            var onRoomDesktops = new HashSet<IntPtr>(FramelessOutOfSight().Concat(_inRoom.Keys));
            var behind = new HashSet<long>();
            var laidOutAll = new HashSet<IntPtr>();
            _arranging = true;
            try
            {
                List<FeatureDesktop> here = Present(), present = here.Where(d => !IsDown(d)).ToList();
                foreach (FeatureDesktop gone in _orders.Keys.Where(k => !here.Contains(k)).ToList())
                {
                    _orders.Remove(gone);
                    CloseStrip(gone);
                }
                foreach (FeatureDesktop gone in _hand.Keys.Except(_set.Desktops).ToList()) _hand.Remove(gone);   // kept while a room's screen is away
                foreach (FeatureDesktop d in present)
                {
                    List<IntPtr> top = seen.Where(w => IsOnDesktopOf(d, w)).ToList();
                    HashSet<IntPtr> keep = d.VirtualDesktop == null && d.Window == null ? keepFrameless : onRoomDesktops;
                    bool web = false;
#if !RODAPE
                    web = IsWeb(d) || HasOwnPage(d);
                    if (web && d.VirtualDesktop != null) BringPagesHere(d);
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
                        IFeatureProgram p = f == null || f.OwnerProgramPath != null ? null : WindowRule.ProgramOf(f, _programs);
                        return p != null && string.Equals(p.Kind, d.Kind, StringComparison.OrdinalIgnoreCase)
                               && string.Equals(f.MonitorId, d.MonitorId, StringComparison.OrdinalIgnoreCase)
                               && !Native.IsIconic(w) && !_cannotMove.Contains(w)
                               && !IsGame(f.ProgramPath);   // 2244A: the layouts never place a game
                    }).ToList();

                    // the order: the ones gone leave it; a new one goes behind unless it is in front (the first ones
                    // found, in z-order, the front first); alt-tab, a click or the bar swaps one into the large
                    // place (2297A)
                    WindowOrder order = OrderOf(d);
                    order.Keep(mine.Select(w => w.ToInt64()).ToList());
                    IntPtr foreground = Native.GetForegroundWindow();
                    foreach (IntPtr w in mine) order.Add(w.ToInt64(), w == foreground);
                    List<IntPtr> windows = order.All.Select(k => new IntPtr(k)).ToList();
                    laidOutAll.UnionWith(windows);

                    // 1938D: no title bars or edges here; before the sizes are set. On a Web page desktop Roda's windows
                    // have none, and the browser's app window keeps the title bar it draws itself (taking the style
                    // bits off left it drawn anyway, live test 7 Dec 2026)
                    if (!web) TakeFrames(windows);
                    LayOut(d, windows);
                    KeepAboveUnmovable(d, top);
                    KeepRodaWindowsInFront(d, top, windows);
                    StackRoom(d);

                    IntPtr large = windows.Count > 0 ? windows[0] : IntPtr.Zero;
                    if (!Layouts.Spread(d.Layout) && !web) behind.UnionWith(order.Behind);
#if !RODAPE
                    if (web)
                    {
                        // the bar lists every page, open or not (2279A); Roda's pages not seen use less memory (1991B)
                        foreach (RoomBar bar in AllBars.Where(x => x.Desktop == d))
                            bar.SetPrograms(WebBarPrograms(d, large));
                        keep.UnionWith(mine);
                        WebSetSeen(d, new HashSet<IntPtr>(FullSpeed(d.Layout, windows, large, large)));
                        continue;
                    }
#endif
                    // the bar lists every running program of the kind (2152B), minimised ones included (a click brings
                    // one back); the large one is lit. AI: one icon per session and per AI window (2149A)
                    List<IntPtr> onBar = top.Where(w =>
                    {
                        WindowFacts f = FactsOf(w);
                        IFeatureProgram p = f == null || f.OwnerProgramPath != null ? null : WindowRule.ProgramOf(f, _programs);
                        return p != null && string.Equals(p.Kind, d.Kind, StringComparison.OrdinalIgnoreCase);
                    }).ToList();
                    foreach (RoomBar bar in AllBars.Where(x => x.Desktop == d))
                    {
#if !RODAPE
                        if (IsAi(d)) { bar.SetPrograms(AiBarPrograms(d, windows.Concat(MinimisedOf(d)).ToList(), bar)); bar.SetQuota(AiQuota()); bar.SetJobs(AiJobs()); continue; }
#endif
                        if (IsGames(d))
                        {
                            bar.SetPrograms(GamesBarPrograms(onBar, large));   // Steam and its store always first
                            bar.SetNote(GamesNote());   // 2247B
                            continue;
                        }
                        bar.SetPrograms(TellApart(onBar.Select(w => ProgramOnBar(w, w == large)).ToList()));
                    }

                    // windows of the kind still on this screen keep their frame off, minimised ones too
                    keep.UnionWith(onBar.Where(w => string.Equals(PlaceOf(w), d.MonitorId, StringComparison.OrdinalIgnoreCase)));
                }
                onRoomDesktops.UnionWith(keepFrameless);
                GiveFramesBackExcept(onRoomDesktops);   // left the screen, screen stopped or unplugged
                KeepOnEveryDesktop(keepFrameless);     // 2202A: the feature screen stays put when the desktop changes
                ForgetPlacesExcept(laidOutAll);
                // 1991B, the AI desktop's rule for every kind: a process is slowed only when every window it shows, on
                // any screen, waits behind the large one (games and the web page's browser never wait behind)
                Efficiency(seen, behind);

                // read while a media desktop is set up, plugged in or not (an unplug pause must still go out)
                MediaWhenNeeded(_set.Desktops.Any(d => string.Equals(d.Kind, FeatureKinds.Media, StringComparison.OrdinalIgnoreCase)));
#if !RODAPE
                if (!_set.Desktops.Any(IsMedia)) StopDeck();
#endif
                RefreshPlaying();
                GamesWhenNeeded();
                PlaceWalls();   // 2192A: back just above the desktop, over the area under the bars
            }
            finally { _arranging = false; }
        }

        /// <summary>The room's name on its bar: the room's windows on this screen go down to the bar, so the launcher
        /// page shows and a second program can be started. The bar's icons bring them back.</summary>
        private void ShowLauncher(FeatureDesktop d)
        {
            foreach (IntPtr w in WindowsOfDesktopAnywhere(d).ToList())
                if (string.Equals(PlaceOf(w), d.MonitorId, StringComparison.OrdinalIgnoreCase) && !Native.IsIconic(w))
                    Native.ShowWindow(w, Native.SW_MINIMIZE);
            ArrangeAll();
        }

        /// <summary>The room's windows on its screen that are minimised (the launcher puts them there): out of the layout,
        /// still on the bar and in the menu.</summary>
        private List<IntPtr> MinimisedOf(FeatureDesktop d) =>
            WindowsOfDesktopAnywhere(d)
                .Where(w => Native.IsIconic(w) && string.Equals(PlaceOf(w), d.MonitorId, StringComparison.OrdinalIgnoreCase))
                .ToList();

        private void BringToLarge(FeatureDesktop d, IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero || !IsWindow(hwnd)) return;
            if (Native.IsIconic(hwnd)) Native.ShowWindow(hwnd, Native.SW_RESTORE);
            if (!string.Equals(PlaceOf(hwnd), d.MonitorId, StringComparison.OrdinalIgnoreCase))
                MoveToMonitor(hwnd, d.MonitorId);
            ToLarge(d, hwnd);
            ArrangeAll();
            SetForeground(hwnd);
        }

        /// <summary>A click on a picture in the strip: that window takes the large place and comes to the front.</summary>
        public void BringForward(long hwnd)
        {
            FeatureDesktop d = _orders.FirstOrDefault(p => p.Value.Contains(hwnd)).Key;
            if (d != null) BringToLarge(d, new IntPtr(hwnd));
        }

        /// <summary>Asks the window to close, as its own X does, so a program may still ask to save first.</summary>
        private static void AskToClose(IntPtr hwnd)
        {
            if (hwnd != IntPtr.Zero && IsWindow(hwnd)) Native.PostMessage(hwnd, Native.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
        }

        /// <summary>Several windows of one program (Steam has three) go by their own titles on the bar.</summary>
        private static List<BarProgram> TellApart(List<BarProgram> list)
        {
            foreach (var same in list.Where(p => p.Window != IntPtr.Zero).GroupBy(p => p.Name).Where(g => g.Count() > 1).ToList())
                foreach (BarProgram p in same)
                {
                    string title = WinApi.Title(p.Window);
                    if (!string.IsNullOrWhiteSpace(title)) p.Name = title;
                }
            return list;
        }

        private static void SetForeground(IntPtr hwnd) => WinApi.Forward(hwnd);

        private BarProgram ProgramOnBar(IntPtr hwnd, bool front)
        {
            string path = Native.ProgramPath(hwnd, out uint pid);
            string name = path == null ? "?" : System.IO.Path.GetFileNameWithoutExtension(path);
            IFeatureProgram known = path == null ? null : _programs.FirstOrDefault(p => p.Matches(path, null));
            if (known is KindProgram kp) name = DisplayString.Translate(kp.Name);   // out of Roda's own list ("Media Player")
            else if (known is GamePrograms) name = GameNameOnBar(path, pid) ?? (_steam != null && _steam.IsSteamClient(path) ? "Steam" : name);   // 2247B
            return new BarProgram { Window = hwnd, Name = name, Icon = IconOf(path), Front = front };
        }

        private readonly Dictionary<string, ImageSource> _icons = new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);

        /// <summary>The program file's icon. The file can lie on any drive, so it is read on Roda's icon worker
        /// (2 Jan 2027): null until it has come, and the bars are then drawn again with it.</summary>
        private ImageSource IconOf(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            if (_icons.TryGetValue(path, out ImageSource cached)) return cached;
            _icons[path] = null;
            IconWork.Shared.Run(IconWork.KindOf(path), () =>
            {
                try
                {
                    using System.Drawing.Icon icon = System.Drawing.Icon.ExtractAssociatedIcon(path);
                    if (icon == null) return null;
                    ImageSource src = Imaging.CreateBitmapSourceFromHIcon(icon.Handle, Int32Rect.Empty, BitmapSizeOptions.FromWidthAndHeight(16, 16));
                    src.Freeze();
                    return src;
                }
                catch (Exception ex)
                {
                    ShellLogger.Warning("Feature desktops: icon of " + path + ": " + ex.Message);
                    return null;
                }
            }).ContinueWith(read => _dispatcher.BeginInvoke(new Action(() =>
            {
                if (read.Result == null) return;
                _icons[path] = read.Result;
                ArrangeSoon();
            })), System.Threading.Tasks.TaskScheduler.Default);
            return null;
        }

        #endregion
    }
}
