// Roda addition (new file, 7 Dec 2026, the games desktop 2235C-2250A). Licensed under the Apache License 2.0.
// The games desktop: the library under everything on the games screen (2239A), Steam's own files read every few seconds
// while a games desktop is set up (never Steam's web service; a game's page, 3982A, asks Steam's public pages only when
// it is opened and the person has not turned that off), games started through steam:// links, games moved to the
// games screen when they open and held there while they start, but never resized or framed (2243C, 2244A), never slowed
// (2246B), the bars stepping aside while a game is in front (2245B), and the running game and Steam's downloads on the
// games bar (2247B).

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using ManagedShell.Common.Logging;
using Roda.Common;
using Roda.Common.Localization;
using Roda.FeatureDesktops.Games;

namespace Roda.FeatureDesktops
{
    /// <summary>The Games list (2241A, 2242B): Steam's own windows, any program inside a Steam library folder, and the
    /// non-Steam games added in Steam. Matched against the library as last read.</summary>
    public sealed class GamePrograms : IFeatureProgram
    {
        private readonly Func<SteamLibrary> _library;
        private readonly Func<string, bool> _consoleGame;

        public GamePrograms(Func<SteamLibrary> library, Func<string, bool> consoleGame)
        {
            _library = library;
            _consoleGame = consoleGame;
        }

        public string Kind => FeatureKinds.Games;

        public bool Matches(string programPath, string appId)
        {
            if (_consoleGame(programPath)) return true;
            SteamLibrary lib = _library();
            if (lib == null || string.IsNullOrEmpty(programPath) || !Path.IsPathRooted(programPath)) return false;
            return lib.IsSteamClient(programPath) || lib.IsInLibraryFolder(programPath) || lib.GameOf(programPath) != null;
        }
    }

    public sealed partial class FeatureDesktopHost
    {
        private SteamLibrary _steam;
        private string _steamSignature;
        private DispatcherTimer _gamesTimer;
        private int _gamesTicks;
        private readonly Dictionary<FeatureDesktop, GameLibraryWindow> _libraries = new Dictionary<FeatureDesktop, GameLibraryWindow>();
        private readonly HashSet<string> _aside = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _peeking = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private DispatcherTimer _edgeTimer;
        private readonly GameHold _held = new GameHold();

        /// <summary>An alert for the action centre: key, title, message (2243C). Raised on the UI thread.</summary>
        public event Action<string, string, string> Alert;

        /// <summary>2245B: the menu bar of a screen (device name) steps aside (true) or comes back (false). Set by the
        /// shell extension, which passes it to the menu bars.</summary>
        public static Action<string, bool> MenuBarsAside { get; set; }

        private bool HasGamesDesktop => _set.Desktops.Any(d => IsGames(d));

        private static bool IsGames(FeatureDesktop d) => d != null && string.Equals(d.Kind, FeatureKinds.Games, StringComparison.OrdinalIgnoreCase);

        /// <summary>A program that is a game (in a library folder, or a non-Steam game), not Steam's own client.</summary>
        private bool IsGame(string programPath)
        {
            if (IsConsoleGameProgram(programPath) || StoreGameOf(programPath) != null) return true;
            SteamLibrary lib = _steam;
            if (lib == null || string.IsNullOrEmpty(programPath) || lib.IsSteamClient(programPath)) return false;
            return lib.IsInLibraryFolder(programPath) || lib.GameOf(programPath) != null;
        }

        private bool IsGameWindow(IntPtr hwnd) => IsGame(Native.ProgramPath(hwnd, out _));

        #region Reading Steam

        /// <summary>Started while a games desktop is set up, stopped when there is none (called from ArrangeAll).</summary>
        private void GamesWhenNeeded()
        {
            bool want = HasGamesDesktop;
            if (want && _gamesTimer == null)
            {
                ReadSteam();
                _gamesTimer = new DispatcherTimer(DispatcherPriority.Background, _dispatcher) { Interval = TimeSpan.FromSeconds(3) };
                _gamesTimer.Tick += (s, e) => GamesTick();
                _gamesTimer.Start();
                _gameMenuKey = HotKeyManager.RegisterHotKey(GameMenuKeys, _ => OpenGameMenu(), "Game menu");
            }
            else if (!want && _gamesTimer != null)
            {
                _gamesTimer.Stop();
                _gamesTimer = null;
                HotKeyManager.UnregisterHotKey(_gameMenuKey);
                _gameMenuKey = null;
            }
            PlaceLibraries();
        }

        private void GamesTick()
        {
            try
            {
                if (SteamSignature() != _steamSignature)
                {
                    ReadSteam();
                    ArrangeSoon();
                }
                else if (++_gamesTicks % 10 == 0) ArrangeSoon();   // about every 30 s: the running time on the bar
            }
            catch (Exception ex) { ShellLogger.Warning("Games: reading Steam: " + ex.Message); }
        }

        private void ReadSteam()
        {
            _steam = SteamLibrary.Read(SteamLibrary.SteamPathFromRegistry());
            _steamSignature = SteamSignature();
            foreach (GameLibraryWindow w in _libraries.Values) ShowGames(w);
        }

        /// <summary>What changes when Steam installs, updates, plays or adds a game: the write times of the manifests,
        /// libraryfolders.vdf, localconfig.vdf and shortcuts.vdf. Cheap enough to read every few seconds.</summary>
        private string SteamSignature()
        {
            string path = _steam?.SteamPath ?? SteamLibrary.SteamPathFromRegistry();
            if (path == null) return "";
            var parts = new List<string> { path };
            void Add(string file)
            {
                try { if (File.Exists(file)) parts.Add(file + "|" + File.GetLastWriteTimeUtc(file).Ticks); }
                catch (Exception) { }
            }
            Add(Path.Combine(path, "steamapps", "libraryfolders.vdf"));
            foreach (string lib in _steam?.LibraryPaths ?? new[] { path })
            {
                try
                {
                    foreach (string acf in Directory.EnumerateFiles(Path.Combine(lib, "steamapps"), "appmanifest_*.acf")) Add(acf);
                }
                catch (Exception) { }
            }
            if (_steam?.UserFolder != null)
            {
                Add(Path.Combine(_steam.UserFolder, "config", "localconfig.vdf"));
                Add(Path.Combine(_steam.UserFolder, "config", "shortcuts.vdf"));
            }
            return string.Join(";", parts);
        }

        #endregion

        #region The library (2237B, 2239A, 2240B)

        private void PlaceLibraries()
        {
            var screens = Screens();
            var wanted = Present().Where(IsGames).ToList();
            foreach (FeatureDesktop gone in _libraries.Keys.Except(wanted).ToList())
            {
                // on another desktop it only hides, with the games in its tabs: closing it would let them go
                if (_roomWindows.ContainsKey(gone)) continue;   // it goes with the room's window
                if (IsGames(gone) && _set.IsOutOfSight(gone))
                {
                    _libraries[gone].Hide();
                    continue;
                }
                try { _libraries[gone].Close(); } catch (Exception ex) { ShellLogger.Warning("Games: closing the library: " + ex.Message); }
                _libraries.Remove(gone);
                _aside.Remove(gone.MonitorId);
            }
            foreach (FeatureDesktop d in wanted)
            {
                if (!_libraries.TryGetValue(d, out GameLibraryWindow w))
                {
                    w = new GameLibraryWindow(d);
                    w.ActionAsked += (g, a) => Act(g, a);
                    w.SteamAsked += store => OpenSteamLink(store ? SteamStoreLink : SteamOpenLink);
                    w.CameForward += lib => SetAside(lib.Desktop, false);
                    w.Tabs.TabEnded += _ => { if (w.Tabs.ShownName == null) SetAside(w.Desktop, false); };   // a killed game gives no foreground event
                    _libraries[d] = w;
                    ShowGames(w);
                    SetUpConsoles(w);
#if !RODAPE   // MuteProgram is set by the desktop build only
                    w.Tabs.MuteProgram = (pid, mute) => MuteProgram?.Invoke(pid, mute);
#endif
                }
                if (d.Window != null)
                {
                    w.InRoom = true;
                    new WindowInteropHelper(w).EnsureHandle();
                    PutInRoom(w, d);
                    if (!w.IsVisible && !IsDown(d)) w.Show();
                    continue;
                }
                if (!w.IsVisible) w.Show();
                var s = screens.First(x => string.Equals(x.MonitorId, d.MonitorId, StringComparison.OrdinalIgnoreCase));
                // the menu bar and the room's bar step aside for a game; the window bar and the side panels stay, so it stops at them
                System.Drawing.Rectangle room = s.Screen.WorkingArea;
                if (d.HideBars || _aside.Contains(d.MonitorId)) room = System.Drawing.Rectangle.FromLTRB(room.Left, s.Screen.Bounds.Top, room.Right, room.Bottom);
                w.Place(room);
            }
        }

        private void ShowGames(GameLibraryWindow w)
        {
            SteamLibrary lib = _steam;
            string empty = lib == null || !lib.Found ? "Steam is not installed on this PC."
                : "No games are installed in Steam yet.";
            w.SetGames(lib == null ? new List<SteamGame>() : SteamLibrary.Sorted(lib.Games, w.Desktop.Sort), empty, lib?.Found == true);
        }

        private void CloseLibraries()
        {
            foreach (GameLibraryWindow w in _libraries.Values)
            {
                try { w.Close(); } catch (Exception ex) { ShellLogger.Warning("Games: closing the library: " + ex.Message); }
            }
            _libraries.Clear();
            foreach (string m in _aside.ToList()) ShowBarsOn(m);
            _aside.Clear();
            _edgeTimer?.Stop();
            _gamesTimer?.Stop();
            _gamesTimer = null;
            HotKeyManager.UnregisterHotKey(_gameMenuKey);
            _gameMenuKey = null;
#if !RODAPE
            StopFrames();
#endif
            CloseConsoles();
        }

        /// <summary>Steam does the work: Roda only opens Steam's own links (and Explorer for the folder).</summary>
        private async void Act(SteamGame g, GameAction a)
        {
            if (a == GameAction.GamePage)
            {
                OpenGamePage(g);
                return;
            }
#if !RODAPE
            if (a == GameAction.Play) _music?.Pause();
#endif
            if (g.Store != null && a == GameAction.Play)
            {
                StartStoreGame(g);
                return;
            }
            try
            {
                // 3705B: Play does not bring Steam's own window up when Steam was not running
                if (a == GameAction.Play && _steam?.SteamPath != null) await SteamLibrary.EnsureRunningQuietlyAsync(_steam.SteamPath);
                string target = a switch
                {
                    GameAction.Play => "steam://rungameid/" + g.GameId,
                    GameAction.StorePage => "steam://store/" + g.AppId,
                    GameAction.Properties => "steam://gameproperties/" + g.AppId,
                    _ => g.InstallPath,
                };
                if (a == GameAction.OpenFolder && !Directory.Exists(target)) return;
                Process.Start(new ProcessStartInfo(target) { UseShellExecute = true })?.Dispose();
            }
            catch (Exception ex) { ShellLogger.Warning("Games: " + a + " for " + g + ": " + ex.Message); }
        }

        private static string GamesFolder => Path.Combine(Roda.Places.RodaFolder.Root, "Games");

        /// <summary>3982A: the game's page, filled in when Steam's public pages have answered (or from the cache when
        /// looking up is off).</summary>
        private async void OpenGamePage(SteamGame g)
        {
            GameLibraryWindow library = _libraries.Values.FirstOrDefault(l => l.IsVisible);
            if (library == null) return;
            bool online = library.Desktop.LookUpGameInfo;
            var page = new GamePageWindow(g.Name, library);
            page.Show();
            GameInfo info = await GameInfo.GetAsync(g.AppId, Path.Combine(GamesFolder, "Info"), online);
            if (!page.IsVisible) return;   // closed while waiting
            page.Fill(g.Name, info, online ? "Steam has no page for this game, or could not be reached." : "Looking up game information is off. Turn it on in the Games menu.");
        }

        /// <summary>3983A: Epic's launcher starts its games from its own link (it checks the game's licence); GOG's games
        /// are DRM-free programs, started directly, so Galaxy need not run.</summary>
        private static void StartStoreGame(SteamGame g)
        {
            try
            {
                if (g.LaunchLink != null) Process.Start(new ProcessStartInfo(g.LaunchLink) { UseShellExecute = true })?.Dispose();
                else Process.Start(new ProcessStartInfo(g.Exe, g.LaunchArgs ?? "") { WorkingDirectory = g.InstallPath, UseShellExecute = false })?.Dispose();
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception || ex is InvalidOperationException)
            {
                ShellLogger.Warning("Games: starting " + g + ": " + ex.Message);
            }
        }

        private static void OpenSteamLink(string link)
        {
            try { Process.Start(new ProcessStartInfo(link) { UseShellExecute = true })?.Dispose(); }
            catch (Exception ex) { ShellLogger.Warning("Games: " + link + ": " + ex.Message); }
        }

        /// <summary>The Games menu's own lines (2238C, 2249A), above the layout lines.</summary>
        private void FillGamesMenu(FeatureDesktop d, ItemsControl menu)
        {
            var sort = new MenuItem { Header = "Sort" };
            foreach (var (by, text) in new[] { (GameSort.LastPlayed, "Last played"), (GameSort.Name, "Name"), (GameSort.Playtime, "Play time"), (GameSort.Size, "Size") })
            {
                var item = new MenuItem { Header = text, IsCheckable = true, IsChecked = d.Sort == by };
                GameSort captured = by;
                item.OnTick(() =>
                {
                    d.Sort = captured;
                    Save();
                    if (_libraries.TryGetValue(d, out GameLibraryWindow w)) ShowGames(w);
                });
                sort.Items.Add(item);
            }
            menu.Items.Add(sort);
            var lookUp = new MenuItem { Header = "Look up game information online", IsCheckable = true, IsChecked = d.LookUpGameInfo };
            lookUp.OnTick(() =>
            {
                d.LookUpGameInfo = lookUp.IsChecked;
                Save();
            });
            menu.Items.Add(lookUp);
#if !RODAPE
            FillFramesMenu(d, menu);
#endif
            bool steam = _steam?.Found == true;
            var big = new MenuItem { Header = "Open Big Picture", IsEnabled = steam };
            big.Click += (s, e) => OpenSteamLink("steam://open/bigpicture");
            menu.Items.Add(big);
            var open = new MenuItem { Header = "Open Steam", IsEnabled = steam };
            open.Click += (s, e) => OpenSteamLink(SteamOpenLink);
            menu.Items.Add(open);
            var store = new MenuItem { Header = "Steam Store", IsEnabled = steam };
            store.Click += (s, e) => OpenSteamLink(SteamStoreLink);
            menu.Items.Add(store);
            menu.Items.Add(new Separator());
#if !RODAPE
            FillConsolesMenu(d, menu);
            menu.Items.Add(new Separator());
#endif
        }

        /// <summary>Steam's library window (Valve's documented steam://open/games).</summary>
        internal const string SteamOpenLink = "steam://open/games";

        /// <summary>Steam's store inside Steam's own window, where games are bought and installed (steam://openurl with
        /// the store's address; Valve documents openurl, not a name for the store's front page).</summary>
        internal const string SteamStoreLink = "steam://openurl/https://store.steampowered.com/";

        /// <summary>The games bar's programs (the owner, 8 Dec 2026: "We need to open steam and install games from there. It
        /// was not present in the game desktop"). Steam comes first and is always there while Steam is on the PC: its
        /// open windows, or one faint "Steam" button that opens it; then "Store", which opens Steam's store to buy and
        /// install games; then the running games. Roda still only opens Steam's links: Steam does the installing.</summary>
        private List<BarProgram> GamesBarPrograms(IEnumerable<IntPtr> onBar, IntPtr large)
        {
            SteamLibrary lib = _steam;
            var steamWindows = new List<BarProgram>();
            var rest = new List<BarProgram>();
            foreach (IntPtr w in onBar)
            {
                BarProgram p = ProgramOnBar(w, w == large);
                if (lib != null && lib.IsSteamClient(Native.ProgramPath(w, out _))) steamWindows.Add(p);
                else rest.Add(p);
            }
            var list = new List<BarProgram>();
            if (lib?.Found == true)
            {
                if (steamWindows.Count > 0) list.AddRange(steamWindows);
                else list.Add(new BarProgram
                {
                    Name = "Steam",
                    Icon = IconOf(Path.Combine(lib.SteamPath, "steam.exe")),
                    Dim = true,
                    Click = () => OpenSteamLink(SteamOpenLink),
                    Hover = () => new[] { "Not open", "Click to open Steam" },
                });
                list.Add(new BarProgram
                {
                    Name = DisplayString.Translate("Store"),
                    Click = () => OpenSteamLink(SteamStoreLink),
                    Hover = () => new[] { "Steam's store, in Steam", "Buy and install games" },
                });
            }
            list.AddRange(rest);
            return TellApart(list);
        }

        #endregion

        #region The games bar (2247B)

        /// <summary>The game's name and how long it has run, for the bar.</summary>
        private string GameNameOnBar(string programPath, uint pid)
        {
            SteamGame g = _steam?.GameOf(programPath) ?? StoreGameOf(programPath);
            if (g == null) return ConsoleGameNameOnBar(programPath);
            string name = g.Name;
            try
            {
                using Process p = Process.GetProcessById((int)pid);
                name += " · " + GameText.Elapsed(DateTime.Now - p.StartTime);
            }
            catch (Exception) { }
            return name;
        }

        /// <summary>"↓ HOT WHEELS UNLEASHED 41%" for each game Steam is downloading or updating; null when none.</summary>
        private string GamesNote()
        {
            List<SteamGame> busy = _steam?.Games.Where(g => g.Progress != null).ToList();
            if (busy == null || busy.Count == 0) return null;
            return string.Join("   ", busy.Select(g => "↓ " + g.Name + " " + Math.Round(g.Progress.Value * 100) + "%"));
        }

        #endregion

        #region The menu over a running game (3980A)

        private static readonly string[] GameMenuKeys = { "Ctrl", "Alt", nameof(System.Windows.Input.Key.Home) };
        private HotKey _gameMenuKey;
        private GameMenuWindow _gameMenu;

        [DllImport("powrprof.dll")] private static extern bool SetSuspendState(bool hibernate, bool force, bool disableWakeEvent);

        /// <summary>Ctrl+Alt+Home with a game in front (a Steam game, a console game, a web game, or any program in a library tab):
        /// Resume, Close game, Volume, Back to the Games room, Sleep the PC. Nothing opens over other programs.</summary>
        private void OpenGameMenu()
        {
            IntPtr hwnd = Native.GetForegroundWindow();
            if (_gameMenu != null || hwnd == IntPtr.Zero) return;
            string path = Native.ProgramPath(hwnd, out uint pid);
            // a web game is no program of its own: its tab is part of the library's window
            GameLibraryWindow web = _libraries.Values.FirstOrDefault(w => w.Tabs.ShowsContent && new WindowInteropHelper(w).Handle == hwnd);
            GameLibraryWindow library = web ?? _libraries.Values.FirstOrDefault(w => w.Tabs.Has((int)pid));
            if (library == null && !IsGame(path)) return;

            string frames = null;
#if !RODAPE
            frames = FramesNow((int)pid);
#endif
            string name = web?.Tabs.ShownName ?? _steam?.GameOf(path)?.Name ?? ConsoleGameNameOnBar(path) ?? Path.GetFileNameWithoutExtension(path);
            void Focus()
            {
                Tabs.TabNative.Focus(hwnd);
                web?.Tabs.FocusShown();
            }
            void Close()
            {
                if (web != null) web.Tabs.CloseShown();
                else if (!CloseConsoleGame((int)pid)) CloseGame((int)pid);
            }
            _gameMenu = new GameMenuWindow(name, Focus, Close, () =>
            {
                if (library != null) { library.Tabs.ShowHome(); library.Activate(); }
                else ShowWin(hwnd, SW_MINIMIZE);
            }, () => SetSuspendState(false, false, false), frames);
            _gameMenu.Dismissed += Focus;
            _gameMenu.Closed += (s, e) => _gameMenu = null;
            var box = Native.ScreenOf(hwnd).Bounds;
            _gameMenu.Loaded += (s, e) =>
            {
                var dpi = System.Windows.Media.VisualTreeHelper.GetDpi(_gameMenu);
                int w = (int)(_gameMenu.ActualWidth * dpi.DpiScaleX), h = (int)(_gameMenu.ActualHeight * dpi.DpiScaleY);
                Native.SetWindowPos(new WindowInteropHelper(_gameMenu).Handle, IntPtr.Zero, box.Left + (box.Width - w) / 2, box.Top + (box.Height - h) / 2, 0, 0, SWP_NOSIZE | Native.SWP_NOZORDER);
            };
            _gameMenu.Show();
        }

        private const int SW_MINIMIZE = 6;
        private const uint SWP_NOSIZE = 0x1;

        private static bool IsRunning(int processId)
        {
            try
            {
                using Process p = Process.GetProcessById(processId);
                return !p.HasExited;
            }
            catch (ArgumentException) { return false; }
            catch (InvalidOperationException) { return false; }
        }

        /// <summary>Asks the game's windows to close as their own close button does; ends the game after a short wait.</summary>
        private static async void CloseGame(int pid)
        {
            await GameClose.CloseAsync(
                () => IsRunning(pid),
                () => { foreach (Tabs.WindowInfo w in Tabs.TabNative.WindowsOf(pid)) if (w.Visible) Native.PostMessage(w.Handle, Native.WM_CLOSE, IntPtr.Zero, IntPtr.Zero); },
                () =>
                {
                    try { using Process p = Process.GetProcessById(pid); p.Kill(entireProcessTree: true); }
                    catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException || ex is System.ComponentModel.Win32Exception) { }   // it ended meanwhile, or is not Roda's to end
                },
                Task.Delay);
        }

        #endregion

        #region Games on the move (2243C) and the bars stepping aside (2245B)

        [DllImport("shell32.dll")] private static extern int SHQueryUserNotificationState(out int state);
        private const int QUNS_RUNNING_D3D_FULL_SCREEN = 3;

        /// <summary>A game in exclusive full screen: Windows says a Direct3D program is full screen, and this is the
        /// window in front.</summary>
        private static bool ExclusiveFullScreen(IntPtr hwnd)
        {
            try { return SHQueryUserNotificationState(out int s) == 0 && s == QUNS_RUNNING_D3D_FULL_SCREEN && Native.GetForegroundWindow() == hwnd; }
            catch (Exception) { return false; }
        }

        /// <summary>A game that opened elsewhere goes to the games screen at its own size (2244A). A borderless game
        /// filling its screen fills the games screen; one in exclusive full screen is left alone, and told once.</summary>
        private void MoveGame(IntPtr hwnd, string monitorId)
        {
            if (_set.ForMonitor(monitorId)?.Window != null) return;   // it runs in a tab of the library, or has the screen (2243C)
            if (ExclusiveFullScreen(hwnd))
            {
                _held.Release(hwnd.ToInt64());   // it cannot be moved, so there is nothing to hold
                ShellLogger.Info("Games: left in exclusive full screen: " + WhereIs(hwnd));
                TellFullScreenOnce(hwnd);
                return;
            }
            ShellLogger.Info("Games: moving to the games screen: " + WhereIs(hwnd));
            var (device, bounds) = Native.ScreenOf(hwnd);
            Native.GetWindowRect(hwnd, out Native.RECT r);
            bool fillsItsScreen = r.Left <= bounds.Left && r.Top <= bounds.Top && r.Right >= bounds.Left + bounds.Width && r.Bottom >= bounds.Top + bounds.Height;
            var target = Screens().FirstOrDefault(s => string.Equals(s.MonitorId, monitorId, StringComparison.OrdinalIgnoreCase));
            if (fillsItsScreen && target.Screen != null)
            {
                System.Drawing.Rectangle b = target.Screen.Bounds;
                Native.SetWindowPos(hwnd, IntPtr.Zero, b.Left, b.Top, b.Width, b.Height, Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);
            }
            else MoveToMonitor(hwnd, monitorId);
        }

        /// <summary>3705B: a Steam game's window goes in a tab of the library, as a console game's does. Steam starts the
        /// game, so it is found by its window: a program from a game's folder. A game in exclusive full screen cannot be
        /// placed and stays as it is (2243C).</summary>
        private void PutSteamGameInTab(IntPtr hwnd, string programPath)
        {
            SteamGame g = _steam?.GameOf(programPath) ?? StoreGameOf(programPath);
            GameLibraryWindow library = _libraries.Values.FirstOrDefault(l => l.IsVisible);
            if (g == null || library == null || ExclusiveFullScreen(hwnd)) return;
            Native.ProgramPath(hwnd, out uint pid);
            _ = library.Tabs.AddAsync(g.Name, (int)pid);
        }

        private void HoldGame(IntPtr hwnd)
        {
            _held.Start(hwnd.ToInt64(), DateTime.UtcNow);
            ShellLogger.Info("Games: opened: " + WhereIs(hwnd));
        }

        /// <summary>A game that moved itself off the games screen while starting is moved back (from the safety scan).</summary>
        private void KeepGamesThere(List<FeatureDesktop> present)
        {
            FeatureDesktop home = present.FirstOrDefault(IsGames);
            if (home == null) return;
            foreach (long w in _held.Strayed(home.MonitorId, DateTime.UtcNow, ScreenToHold))
            {
                var hwnd = new IntPtr(w);
                MoveGame(hwnd, home.MonitorId);
                if (Native.GetForegroundWindow() == hwnd) GamesOnForeground(hwnd);   // 2245B: a move sends no foreground event
            }
        }

        private string ScreenToHold(long window)
        {
            var hwnd = new IntPtr(window);
            return IsTopWindow(hwnd) && !Native.IsIconic(hwnd) ? PlaceOf(hwnd) : null;
        }

        private static string WhereIs(IntPtr hwnd) =>
            $"{Path.GetFileName(Native.ProgramPath(hwnd, out _))} on {Native.ScreenOf(hwnd).Device}";

        /// <summary>2243C: the first time a game is in exclusive full screen on another screen, one alert says where to
        /// change it. Kept per game in the desktop's saved settings.</summary>
        private void TellFullScreenOnce(IntPtr hwnd)
        {
            FeatureDesktop d = Present().FirstOrDefault(IsGames);
            SteamGame g = _steam?.GameOf(Native.ProgramPath(hwnd, out _));
            if (d == null || d.Window != null || g == null || d.ToldFullScreen.Contains(g.AppId)) return;
            if (string.Equals(PlaceOf(hwnd), d.MonitorId, StringComparison.OrdinalIgnoreCase)) return;
            d.ToldFullScreen.Add(g.AppId);
            Save();
            Alert?.Invoke("games-fullscreen-" + g.AppId, string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0} chose another screen", g.Name),
                "It runs in exclusive full screen, so Roda cannot move it. Pick the games screen in the game's own display options.");
        }

        /// <summary>Called for every window that comes to the front (from the guard's hook; Roda's own windows are not
        /// reported, the library tells by itself).</summary>
        private void GamesOnForeground(IntPtr hwnd)
        {
            if (!HasGamesDesktop) return;
            string path = Native.ProgramPath(hwnd, out uint pid);
            bool game = IsGame(path);
#if !RODAPE
            CountStoreGame(path, pid);
#endif
            string monitor = PlaceOf(hwnd);
            FeatureDesktop here = Present().FirstOrDefault(d => IsGames(d) && string.Equals(d.MonitorId, monitor, StringComparison.OrdinalIgnoreCase));

            if (game && here == null && ExclusiveFullScreen(hwnd)) TellFullScreenOnce(hwnd);
            // Windows tells this late: the library may have come to the front since, and it has brought the bars back
            if (here != null && hwnd == Native.GetForegroundWindow())
            {
                SetAside(here, game);
            }
        }

        private void SetAside(FeatureDesktop d, bool aside)
        {
            if (d == null || d.HideBars || d.Window != null) return;
            // a peek lets the bars over the room's window, which still fills the screen: ending it must place that window again
            bool wasPeeking = _peeking.Remove(d.MonitorId);
            bool was = _aside.Contains(d.MonitorId);
            if (aside == was && !wasPeeking) return;
            if (aside)
            {
                _aside.Add(d.MonitorId);
                HideBarsOn(d.MonitorId);
                EdgeWatch();
            }
            else
            {
                _aside.Remove(d.MonitorId);
                ShowBarsOn(d.MonitorId);
            }
            ArrangeSoon();   // the library fills the screen or stands below the bars, so they never cover its tabs
        }

        [DllImport("user32.dll", EntryPoint = "ShowWindow")] private static extern bool ShowWin(IntPtr hwnd, int cmd);

        private void HideBarsOn(string monitorId)
        {
            foreach (FeatureBar b in _bars.Where(b => string.Equals(b.Desktop.MonitorId, monitorId, StringComparison.OrdinalIgnoreCase)))
                ShowWin(new WindowInteropHelper(b).Handle, 0);
            string dev = DeviceOf(monitorId);
            if (dev != null) MenuBarsAside?.Invoke(dev, true);
        }

        private void ShowBarsOn(string monitorId)
        {
            foreach (FeatureBar b in _bars.Where(b => string.Equals(b.Desktop.MonitorId, monitorId, StringComparison.OrdinalIgnoreCase)))
                ShowWin(new WindowInteropHelper(b).Handle, Native.SW_SHOWNOACTIVATE);
            string dev = DeviceOf(monitorId);
            if (dev != null) MenuBarsAside?.Invoke(dev, false);
        }

        private string DeviceOf(string monitorId) =>
            Screens().FirstOrDefault(s => string.Equals(s.MonitorId, monitorId, StringComparison.OrdinalIgnoreCase)).Screen?.DeviceName;

        [StructLayout(LayoutKind.Sequential)] private struct POINT { public int X, Y; }
        [DllImport("user32.dll")] private static extern bool GetCursorPos(out POINT p);

        /// <summary>While the bars are aside, a pointer resting at the top edge of that screen brings them back; they
        /// step aside again when it leaves them and the game is still in front (2245B).</summary>
        private void EdgeWatch()
        {
            if (_edgeTimer == null)
            {
                _edgeTimer = new DispatcherTimer(DispatcherPriority.Background, _dispatcher) { Interval = TimeSpan.FromMilliseconds(250) };
                _edgeTimer.Tick += (s, e) => EdgeTick();
            }
            _edgeTimer.Start();
        }

        private int _edgeRest;

        private void EdgeTick()
        {
            if (_aside.Count == 0 && _peeking.Count == 0)
            {
                _edgeTimer.Stop();
                return;
            }
            if (!GetCursorPos(out POINT p)) return;
            foreach (var s in Screens())
            {
                System.Drawing.Rectangle b = s.Screen.Bounds;
                if (p.X < b.Left || p.X >= b.Right || p.Y < b.Top || p.Y >= b.Bottom) continue;
                FeatureDesktop d = _set.ForMonitor(s.MonitorId);
                if (_aside.Contains(s.MonitorId))
                {
                    _edgeRest = p.Y <= b.Top + 1 ? _edgeRest + 1 : 0;
                    if (_edgeRest >= 2)   // about half a second at the edge
                    {
                        _edgeRest = 0;
                        _aside.Remove(s.MonitorId);
                        _peeking.Add(s.MonitorId);
                        ShowBarsOn(s.MonitorId);
                    }
                }
                else if (_peeking.Contains(s.MonitorId))
                {
                    int barsBottom = s.Screen.WorkingArea.Top;
                    if (p.Y > barsBottom + 40 && IsGameWindow(Native.GetForegroundWindow())
                        && string.Equals(PlaceOf(Native.GetForegroundWindow()), s.MonitorId, StringComparison.OrdinalIgnoreCase))
                    {
                        _peeking.Remove(s.MonitorId);
                        SetAside(d, true);
                    }
                }
            }
        }

        #endregion
    }
}
