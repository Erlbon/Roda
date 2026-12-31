using Roda.Application.Interfaces;
using Roda.Infrastructure.ExtensionMethods;
using ManagedShell;
using System.Collections.Generic;
using System.Linq;
using Roda.Infrastructure.Services;
using Roda.Common;
using Roda.Search.Shell;
using Roda.AppGrabber;

namespace Roda.MenuBarExtensions
{
    public sealed class MenuBarExtensionsShellExtension : IShellExtension
    {
        private readonly IRodaApplication _rodaApplication;
        private readonly ICommandService _commandService;
        private readonly Settings _settings;
        private readonly ShellManager _shellManager;
        private readonly IAppGrabber _appGrabber;

        public List<IMenuBarExtension> MenuExtras { get; private set; }

        // Roda change (3 Dec 2026, 825B): IAppGrabber added, for the Programs part of the file search box.
        public MenuBarExtensionsShellExtension(IRodaApplication rodaApplication, ShellManagerService shellManagerService, ICommandService commandService, Settings settings, IAppGrabber appGrabber)
        {
            _appGrabber = appGrabber;
            _rodaApplication = rodaApplication;
            _commandService = commandService;
            _settings = settings;
            _shellManager = shellManagerService.ShellManager;
            MenuExtras = new List<IMenuBarExtension>();
#if !RODAPE
            MasterVolume.Register();   // 1629B: "vol 40" in the search fields (the PE has no audio service)
#endif
        }

#if !RODAPE
        public static string ScreenDesktopPath => System.IO.Path.Combine(RodaPaths.DataFolder, "screen-desktops.json");
#endif

        public void Start()
        {
            // 2838: safe mode starts none of the menu bar's extras, the panels, the rooms, the clipboard or the grabber.
            // 3052A, 3053B: its menu bar has a clock and one amber item at the right end that says so.
#if !RODAPE
            if (SafeMode.On)
            {
                // the rooms are off, so what a crashed Roda had hidden on the screens' desktops comes back here
                Roda.FeatureDesktops.ScreenDesktopManager.GiveBack(ScreenDesktopPath);
                Roda.FeatureDesktops.FeatureDesktopHost.GiveLeftoversBack();
                MenuExtras.AddRange(new ClockMenuBarExtension(_commandService, _settings, FullscreenWindows),
                                    new SafeModeMenuBarExtension(_rodaApplication));
                MenuExtras.AddTo(_rodaApplication.MenuBarExtensions);
                return;
            }
#else
            if (SafeMode.On) return;
#endif

            // 874: the program icons in the order the person gave them; dead icons taken off
            if (_settings.EnableSysTray) _rodaApplication.Dispatch(() => TrayOrder.Start(_shellManager.NotificationArea, _settings));

            // RodaPE change (2 Dec 2026, card 418): Volume and Search are desktop-build only (the PE has no audio
            // service and no Windows Search; its settings turned them off already).
#if RODAPE
            MenuExtras.AddRange(new SystemTrayMenuBarExtension(_shellManager.NotificationArea, _settings),
                                // Roda change (4 Dec 2026): the screen grabber's camera item in the PE too
                                new ScreenGrabMenuBarExtension(_settings),
                                // Roda change (4 Dec 2026, 3B): no Action Center item in the PE. WinPE has no Windows
                                // Action Center, so the button opened nothing.
                                // Roda change (4 Dec 2026, 1178B/1179B): the network item, left of the keyboard item
                                new NetworkMenuBarExtension(_settings),
                                // RodaPE change: the keyboard layout item (KeyboardLayoutMenuBarExtension), left of the clock.
                                new KeyboardLayoutMenuBarExtension(),
                                new ClockMenuBarExtension(_commandService, _settings, FullscreenWindows),
                                // Roda change (3 Dec 2026, 861A): the file search box in the PE too, fed by the search
                                // helper that Roda starts here (no logon task in the PE)
                                new FileSearchMenuBarExtension(_appGrabber, _settings, _shellManager));
            System.Threading.Tasks.Task.Run(() =>
            {
                try { Roda.Common.Aliquid.AliquidPrograms.StartLocal(); }
                catch (System.Exception ex) { ManagedShell.Common.Logging.ShellLogger.Warning($"Search helper: could not start: {ex.Message}"); }
            });
#else
            MenuExtras.AddRange(new SystemTrayMenuBarExtension(_shellManager.NotificationArea, _settings),
                                // Roda change (4 Dec 2026, 920A): the screen grabber's camera item (Settings tick)
                                new ScreenGrabMenuBarExtension(_settings),
                                new VolumeMenuBarExtension(_settings),
                                // Roda change (5 Dec 2026, 1761, 1765): the movable objects that sit in the bar (Wi-Fi is the
                                // network item further down). Each shows only if moved to the menu bar.
                                new PlacedMenuBarExtension(_settings, Roda.ActionCentre.BarObject.Volume),
                                new PlacedMenuBarExtension(_settings, Roda.ActionCentre.BarObject.Battery),
                                new PlacedMenuBarExtension(_settings, Roda.ActionCentre.BarObject.Bluetooth),
                                new PlacedMenuBarExtension(_settings, Roda.ActionCentre.BarObject.Brightness),
                                new PlacedMenuBarExtension(_settings, Roda.ActionCentre.BarObject.PowerPlan),   // 3830A (18 Dec 2026)
                                new PlacedMenuBarExtension(_settings, Roda.ActionCentre.BarObject.NowPlaying),   // 1927A (25 Dec 2026)
                                new PlacedMenuBarExtension(_settings, Roda.ActionCentre.BarObject.Speech),   // 4416A (29 Dec 2026)
                                // Roda change (10 Dec 2026, 2553A): the status panel's three buttons move too
                                new PlacedMenuBarExtension(_settings, Roda.ActionCentre.BarObject.LightDark),
                                new PlacedMenuBarExtension(_settings, Roda.ActionCentre.BarObject.Timers),
                                new PlacedMenuBarExtension(_settings, Roda.ActionCentre.BarObject.Dnd),
                                new PlacedMenuBarExtension(_settings, Roda.ActionCentre.BarObject.Presenting),   // 3055A (14 Dec 2026)
                                new DeveloperChannelMenuBarExtension(_settings),   // 3056A (14 Dec 2026)
                                new InUseSignMenuBarExtension(),   // 935A: mic or camera in use
                                new ActionCenterMenuBarExtension(_settings),
                                // Roda change (4 Dec 2026, 1179B): the network item, left of the keyboard item (Settings tick)
                                new NetworkMenuBarExtension(_settings),
                                // RodaPE change: the keyboard layout item (KeyboardLayoutMenuBarExtension), left of the clock.
                                new KeyboardLayoutMenuBarExtension(),
                                // Roda addition (13 Dec 2026, 2891B): Logitech mice and keyboards, right of the keyboard layout item
                                new MouseMenuBarExtension(),
                                // Roda addition (13 Dec 2026, 1643A, 2920A): clipboard history button when moved to the menu bar
                                new PlacedMenuBarExtension(_settings, Roda.ActionCentre.BarObject.Clipboard),
                                // Roda change (10 Dec 2026, 2630C): no clock on the desktop build's menu bar; the status
                                // panel's clock block took its place (Roda.ActionCentre, PanelWindow.ClockMenu.cs)
                                // Roda change (3 Dec 2026, 825B): Roda's file search box (NTFS file table, via
                                // RodaSearchHost) instead of the Windows Search box (SearchMenuBarExtension).
                                new FileSearchMenuBarExtension(_appGrabber, _settings, _shellManager));
#endif

            // Roda change (4 Dec 2026, 920A): the Print Screen keys, both builds, registered once on the UI thread (hot
            // keys arrive on the thread that registered them)
            _rodaApplication.Dispatch(() => ScreenGrabService.Start(_settings));

#if !RODAPE
            _rodaApplication.Dispatch(() => SpeechService.Start(_settings));   // 4272A (29 Dec 2026)
            // Roda addition (24 Dec 2026, 4273A): night light, the Brightness menu's switch. It puts the screens' normal
            // colours back at every end of Roda (Stop below, the process exit, the note at the next start).
            Roda.ActionCentre.NightLightService.Start(_settings);
            // Roda change (5 Dec 2026, 1760A-1778): the action centre panel (desktop build; RodaPE keeps hiding the
            // Windows Action Center item, 1530A). Started before the menu bar extensions are added, so the menu-bar
            // button finds it.
            BarObjects.NotificationArea = _shellManager.NotificationArea;   // the program icons in the rail (12 Dec 2026)
            Roda.FeatureDesktops.FeatureDesktopHost.RoomTray = room => new RoomTrayIcons(room, _shellManager.NotificationArea);   // 3700A
            BarObjects.CreateSearchBox = MenuExtras.OfType<FileSearchMenuBarExtension>().First().RailBox;
            BarObjects.OpenSettingsTab = tab => _commandService.InvokeCommand("OpenRodaSettings", ("TabIdentifier", tab));   // 3135B: the keyboard ring opens the Keys page
            _rodaApplication.Dispatch(() =>
            {
                Roda.Common.Logging.StartupMarks.Mark("queued before action centre");   // Roda addition (8 Dec 2026): fine laps
                Roda.Common.StatusColumn.SetOnLeft(_settings.SwapPanelSides);
                Roda.Common.StatusColumn.PickedScreen = _settings.StatusPanelScreen;
                ApplyUnderBar();
                _settings.PropertyChanged += ActionCentreSettingChanged;
                ApplyActionCentreSetting();
                Roda.Common.Logging.StartupMarks.Mark("action centre");
                // Roda change (6 Dec 2026, 1798A, 1821A): the app bar at the left edge, following the "App bar" tick
                _settings.PropertyChanged += AppBarSettingChanged;
                ApplyAppBarSetting();
                Roda.Common.Logging.StartupMarks.Mark("app bar");
                // Roda addition (7 Dec 2026, 1937C, 1960C, 1964B): feature desktops. Started after the strips, then
                // the strips are told which screens are feature screens (none there) and rebuilt.
                StartFeatureDesktops();
                Roda.Common.Logging.StartupMarks.Mark("feature desktops");
                // Roda addition (13 Dec 2026, 1643A, 2920A-2927A): clipboard history listener + pop-up (desktop only).
                Clipboard.ClipboardService.Start(_settings);
                Roda.Common.Logging.StartupMarks.Mark("clipboard history");
            });
#endif

            MenuExtras.AddTo(_rodaApplication.MenuBarExtensions);

            // Roda change (3 Dec 2026, 821A): "Find files..." in the Roda menu, both builds (opens RodaFind.exe).
            _findFilesMenuItem = new FindFilesMenuItem();
            _rodaApplication.RodaMenu.Add(_findFilesMenuItem);
        }

        private FindFilesMenuItem _findFilesMenuItem;

        // Roda change (6 Dec 2026, 1916A): the full-screen windows' places, for the box beneath the clock
        // 18 Dec 2026: Roda's own windows are not full-screen programs (0.4.1375 held Do not disturb on with none running).
        // Every window that counts is logged, with its program and title, so a wrong one can be named from the log.
        private List<System.Drawing.Rectangle> FullscreenWindows()
        {
            var rects = new List<System.Drawing.Rectangle>();
            foreach (var app in _shellManager.FullScreenHelper.FullScreenApps.Where(a => a != null))
            {
                GetWindowThreadProcessId(app.hWnd, out uint pid);
                if (pid == (uint)System.Environment.ProcessId) continue;
                var rect = System.Drawing.Rectangle.FromLTRB(app.rect.Left, app.rect.Top, app.rect.Right, app.rect.Bottom);
                ManagedShell.Common.Logging.ShellLogger.Info($"Full-screen window counted: pid {pid}, {rect}, {app}");
                rects.Add(rect);
            }
            return rects;
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(System.IntPtr hWnd, out uint pid);

#if !RODAPE
        // Roda change (5 Dec 2026): action centre start/stop, following the "Action Center" tick in Settings.
        private System.Collections.Specialized.NotifyCollectionChangedEventHandler _fullScreenChanged;

        private void ActionCentreSettingChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(Settings.EnableMenuExtraActionCenter))
                _rodaApplication.Dispatch(ApplyActionCentreSetting);
            else if (e.PropertyName == nameof(Settings.SwapPanelSides))
                _rodaApplication.Dispatch(ApplyPanelSides);
            else if (e.PropertyName == nameof(Settings.StatusPanelScreen))
                _rodaApplication.Dispatch(() =>
                {
                    Roda.Common.StatusColumn.PickedScreen = _settings.StatusPanelScreen;
                    Roda.ActionCentre.ActionCentreHost.Instance?.MoveToPickedScreen();
                });
            else if (e.PropertyName == nameof(Settings.MenuBarEdge) || e.PropertyName == nameof(Settings.EnableMenuBarAutoHide))
                _rodaApplication.Dispatch(ApplyUnderBar);
        }

        // 3890C: the status panel starts under the menu bar while the bar lies along the top and stays there
        private void ApplyUnderBar() =>
            Roda.Common.StatusColumn.SetUnderBar(_settings.MenuBarEdge == ManagedShell.AppBar.AppBarEdge.Top && !_settings.EnableMenuBarAutoHide);

        // Swap left and right: both panels are built again on their new edges, and the bars make their ends again
        // (StatusColumn.Changed). The side is fixed in each panel when it is made, so a running panel cannot just move.
        private void ApplyPanelSides()
        {
            if (Roda.Common.StatusColumn.OnLeft == _settings.SwapPanelSides) return;
            StopActionCentre();
            StopAppBar();
            Roda.Common.StatusColumn.SetOnLeft(_settings.SwapPanelSides);
            ApplyActionCentreSetting();
            ApplyAppBarSetting();
        }

        private void ApplyActionCentreSetting()
        {
            bool running = Roda.ActionCentre.ActionCentreHost.Instance != null;
            if (_settings.EnableMenuExtraActionCenter && !running)
            {
                var host = Roda.ActionCentre.ActionCentreHost.Start(new ActionCentreSettingsAdapter(_settings, _commandService),id => _commandService.InvokeCommand(id), BarObjects.CreateControl, _shellManager);
                var apps = _shellManager.FullScreenHelper.FullScreenApps;
                // with each full-screen window's place, so the panel stays shut only on that screen (6 Dec 2026)
                _fullScreenChanged = (s, a) => _rodaApplication.Dispatch(() => host.SetFullscreen(FullscreenWindows()));
                apps.CollectionChanged += _fullScreenChanged;
                host.SetFullscreen(FullscreenWindows());
            }
            else if (!_settings.EnableMenuExtraActionCenter && running)
            {
                StopActionCentre();
            }
        }

        private void StopActionCentre()
        {
            if (_fullScreenChanged != null)
            {
                _shellManager.FullScreenHelper.FullScreenApps.CollectionChanged -= _fullScreenChanged;
                _fullScreenChanged = null;
            }
            Roda.ActionCentre.ActionCentreHost.Stop();
        }

        // Roda change (6 Dec 2026, 1798A-1800A, 1816A-1821A): app bar start/stop, following the "App bar" tick.
        private LinuxRoomService _linuxRoom;
        private System.Collections.Specialized.NotifyCollectionChangedEventHandler _appBarFullScreenChanged;
        private HotKey _appBarHotKey;

        private void AppBarSettingChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(Settings.EnableAppBar))
                _rodaApplication.Dispatch(ApplyAppBarSetting);
        }

        private void ApplyAppBarSetting()
        {
            bool running = Roda.ActionCentre.AppBarHost.Instance != null;
            if (_settings.EnableAppBar && !running)
            {
                _linuxRoom = new LinuxRoomService(_appGrabber);
                Roda.ActionCentre.LinuxRooms.Current = _linuxRoom;
                var host = Roda.ActionCentre.AppBarHost.Start(new AppBarSettingsAdapter(_settings), _shellManager);
                var apps = _shellManager.FullScreenHelper.FullScreenApps;
                _appBarFullScreenChanged = (s, a) => _rodaApplication.Dispatch(() => host.SetFullscreen(FullscreenWindows()));
                apps.CollectionChanged += _appBarFullScreenChanged;
                host.SetFullscreen(FullscreenWindows());
                _appBarHotKey = HotKeyManager.RegisterHotKey(new[] { "Ctrl", "Alt", "P" }, _ => _rodaApplication.Dispatch(() => Roda.ActionCentre.AppBarHost.Instance?.TogglePanel()), Roda.Common.Localization.DisplayString.Translate("Open the program panel"));
            }
            else if (!_settings.EnableAppBar && running)
            {
                StopAppBar();
            }
        }

        private void StopAppBar()
        {
            if (_appBarFullScreenChanged != null)
            {
                _shellManager.FullScreenHelper.FullScreenApps.CollectionChanged -= _appBarFullScreenChanged;
                _appBarFullScreenChanged = null;
            }
            if (_appBarHotKey != null)
            {
                HotKeyManager.UnregisterHotKey(_appBarHotKey);
                _appBarHotKey = null;
            }
            Roda.ActionCentre.AppBarHost.Stop();
            Roda.ActionCentre.LinuxRooms.Current = null;
            _linuxRoom?.Detach();
            _linuxRoom = null;
        }

        // Roda addition (7 Dec 2026, 1937C, 1960C, 1964B): feature desktops, a whole screen given to one task.
        private sealed class FeatureDesktopSettingsAdapter : Roda.FeatureDesktops.IFeatureDesktopOptions
        {
            private readonly Settings _settings;
            public FeatureDesktopSettingsAdapter(Settings settings) => _settings = settings;

            public string FeatureDesktops
            {
                get => _settings.FeatureDesktops;
                set => _settings.FeatureDesktops = value;
            }

            public bool ScreenDesktops
            {
                get => _settings.ScreenDesktops;
                set => _settings.ScreenDesktops = value;
            }

            public string ScreenDesktopFile => ScreenDesktopPath;

            public string SessionScreens
            {
                get => _settings.SessionScreens;
                set => _settings.SessionScreens = value;
            }

            // 2295A: the AI desktop's old settings, read once into FeatureDesktops and then cleared
            public string LegacyAiScreen
            {
                get => _settings.AiScreen;
                set => _settings.AiScreen = value;
            }

            public string LegacyAiLayout
            {
                get => _settings.AiLayout;
                set => _settings.AiLayout = value;
            }

            public string LegacyAiStripSide
            {
                get => _settings.AiStripSide;
                set => _settings.AiStripSide = value;
            }
        }

        /// <summary>The action-centre notes the feature desktops put up (a window Roda may not move), by key, so they
        /// can be taken away again.</summary>
        private readonly System.Collections.Generic.Dictionary<string, System.Guid> _featureNotes = new System.Collections.Generic.Dictionary<string, System.Guid>();

        private void StartFeatureDesktops()
        {
            try
            {
                var host = Roda.FeatureDesktops.FeatureDesktopHost.Start(new FeatureDesktopSettingsAdapter(_settings), _shellManager);
                Roda.ActionCentre.ScreenRoles.IsFeatureScreen = host.IsFeatureScreen;
                Roda.ActionCentre.ScreenRoles.FillScreenMenu = host.FillScreenMenu;
                Roda.ActionCentre.ScreenRoles.FillRooms = host.FillRooms;
                Roda.ActionCentre.ScreenRoles.DesktopRoom = host.DesktopRoom;
                Roda.ActionCentre.ScreenRoles.FillDesktopRooms = host.FillDesktopRooms;
                Roda.ActionCentre.ScreenRoles.Screens = host.ScreenList;
                Roda.ActionCentre.ScreenRoles.RedockFeatureBars = host.RedockBars;
                // Roda addition (7 Dec 2026, 2165A-2169A): the Settings page, and the desktop's right-click
                host.OpenSettings = () => _commandService.InvokeCommand("OpenRodaSettings", ("TabIdentifier", "featuredesktops"));
                Roda.Common.FeatureScreens.IsFeatureScreenAt = host.IsFeatureScreenAt;
                Roda.Common.FeatureScreens.OpenMakeMenuAt = host.OpenMakeMenuAt;
                Roda.Common.FeatureScreens.OpenDesktopMenuAt = host.OpenDesktopMenuAt;
                Roda.FeatureDesktops.FeatureWallpaper.RodaDesktopWindow = () => Roda.Common.FeatureScreens.DesktopWindow;
                host.Changed += (s, e) => Roda.ActionCentre.ScreenRoles.RaiseChanged();
                // the games desktop (7 Dec 2026): its bars step aside while a game is in front (2245B), and its one-time
                // note about a game in exclusive full screen on another screen goes to the action centre (2243C)
                Roda.FeatureDesktops.FeatureDesktopHost.MenuBarsAside = Roda.ActionCentre.ScreenRoles.RaiseBarsAside;
                host.Alert += (key, title, message) => Roda.ActionCentre.ActionCentreHost.Instance?.Center.Post(new Roda.ActionCentre.Alert
                {
                    Key = key,
                    Source = "Games",
                    Title = title,
                    Message = message,
                    Colour = Roda.ActionCentre.AlertColour.Yellow,
                });
                // 2295A: the windows Roda may not move off a feature screen (an administrator's windows) get one note,
                // taken away once they have gone or been moved off by hand (folded from the AI desktop)
                host.Note += (key, source, title, message) =>
                {
                    var alert = Roda.ActionCentre.ActionCentreHost.Instance?.Center.Post(new Roda.ActionCentre.Alert
                    {
                        Key = key,
                        Source = source,
                        Title = title,
                        Message = message,
                        Colour = Roda.ActionCentre.AlertColour.Neutral,
                    });
                    if (alert != null) _featureNotes[key] = alert.Id;
                };
                host.NoteReworded += (key, title, message) => Roda.ActionCentre.ActionCentreHost.Instance?.Center.Reword(key, title, message);
                host.NoteGone += key =>
                {
                    if (_featureNotes.Remove(key, out System.Guid id)) Roda.ActionCentre.ActionCentreHost.Instance?.Center.Dismiss(id);
                };
                // Roda change (8 Dec 2026, start time): the strips and bars were made before this, as if no screen were a
                // feature desktop. Only when one is are they told (and made again); otherwise nothing has changed, and
                // making every action-centre and app-bar strip again cost about 3 s of the UI thread at each start.
                bool anyFeatureScreen = ManagedShell.AppBar.AppBarScreen.FromAllScreens()
                    .Any(s => Roda.ActionCentre.ScreenRoles.IsFeature(s.DeviceName));
                if (anyFeatureScreen)
                    Roda.ActionCentre.ScreenRoles.RaiseChanged();
                else
                    ManagedShell.Common.Logging.ShellLogger.Info("Feature desktops: no screen is a feature desktop; the edge strips stay as they are");
            }
            catch (System.Exception ex)
            {
                ManagedShell.Common.Logging.ShellLogger.Error("Feature desktops did not start: " + ex.Message);
            }
        }

        private static void StopFeatureDesktops()
        {
            Roda.ActionCentre.ScreenRoles.IsFeatureScreen = null;
            Roda.ActionCentre.ScreenRoles.FillScreenMenu = null;
            Roda.ActionCentre.ScreenRoles.FillRooms = null;
            Roda.ActionCentre.ScreenRoles.DesktopRoom = null;
            Roda.ActionCentre.ScreenRoles.FillDesktopRooms = null;
            Roda.ActionCentre.ScreenRoles.Screens = null;
            Roda.ActionCentre.ScreenRoles.RedockFeatureBars = null;
            Roda.FeatureDesktops.FeatureDesktopHost.MenuBarsAside = null;
            Roda.Common.FeatureScreens.IsFeatureScreenAt = null;
            Roda.Common.FeatureScreens.OpenMakeMenuAt = null;
            Roda.Common.FeatureScreens.OpenDesktopMenuAt = null;
            Roda.FeatureDesktops.FeatureDesktopHost.Stop();
        }
#endif

        public void Stop()
        {
#if !RODAPE
            Roda.ActionCentre.NightLightService.Stop();
            Clipboard.ClipboardService.Stop();
            _settings.PropertyChanged -= ActionCentreSettingChanged;
            StopActionCentre();
            _settings.PropertyChanged -= AppBarSettingChanged;
            StopAppBar();
            StopFeatureDesktops();
#endif

            if (_findFilesMenuItem != null)
            {
                _rodaApplication.RodaMenu.Remove(_findFilesMenuItem);
                _findFilesMenuItem = null;
            }

            ScreenGrabService.Stop();
#if !RODAPE
            SpeechService.Stop();
#endif
            MenuExtras.RemoveFrom(_rodaApplication.MenuBarExtensions);
            MenuExtras.Clear();
            MenuExtras = null;
        }
    }
}