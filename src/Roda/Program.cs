using Roda.AppGrabber;
using Roda.Application.Interfaces;
using Roda.Common.Logging;
using Roda.Common;
using Roda.Infrastructure.DependencyInjection;
using Roda.Infrastructure.Options;
using Roda.MenuBarExtensions;
using Roda.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System;
using System.IO;
using System.Linq;
using Roda.Commands;
using Roda.Infrastructure.ObjectModel;
using Roda.DynamicDesktop.Commands;
using Roda.DynamicDesktop.Services;
using Roda.MenuBar.Services;
using Roda.Taskbar.Services;
using Roda.AppGrabber.Commands;
using Roda.MenuBar.Commands;
using Roda.MenuBarExtensions.Commands;
using Roda.MenuBarExtensions.Services;

namespace Roda
{
    internal sealed class Program
    {
        internal const string MutexName = "Roda";   // RodaPE change (2 Dec 2026, card 439A): was "CairoShell"

        /// <summary>3057A (14 Dec 2026): given to the copy that Roda or the watchdog starts after an error, so it can say so.
        /// Plain restarts (/restart=true alone) do not carry it.</summary>
        internal const string AfterErrorArgument = "/after-error=true";

        internal static bool AfterError(string[] args) =>
            args.Any(a => a.TrimStart('/', '-').StartsWith("after-error=true", StringComparison.OrdinalIgnoreCase));
        private const int MutexAttempts = 10;
        private const int MutexWaitMs = 1000;

        private static IHost _host;

        // Roda addition (7 Dec 2026): Roda's services, for the control channel's "settings" command
        internal static IServiceProvider Services => _host?.Services;
        private static System.Threading.Mutex _rodaMutex;

        // 3013A (13 Dec 2026): the logging level is no longer a setting. This file is there while Roda runs and goes when
        // it ends cleanly (RodaApplication.OnExit), so a start that finds it follows a crash and logs in detail.
        private static string RunMarker => Path.Combine(RodaPaths.DataFolder, "running.txt");

        internal static void EndedCleanly()
        {
            try { File.Delete(RunMarker); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
        }

        /// <summary>
        /// The main entry point for the application
        /// </summary>
        [STAThread]
        public static int Main(string[] args)
        {
#if !RODAPE
            // 3226A: "/startup-admin ..." (started with the administrator prompt by the Startup list) does one job and starts
            // nothing. Before the crash notes: they go in the user's folder, where an administrator step writes nothing
            if (StartupAdminLauncher.TryRunFromCommandLine(args, out int startupAdminExit))
            {
                return startupAdminExit;
            }
            // 1982C: "--mcp" (started by a user's AI program) is an MCP server on standard input and output; starts nothing else
            if (McpHost.TryRunFromCommandLine(args, out int mcpExit))
            {
                return mcpExit;
            }
#endif
            // RodaPE change (2 Dec 2026, card 423): crash-note hooks first, so a crash while the host is built leaves a note
            RodaApplication.HookCrashNotes();
            StartupTimer.Start(); // RodaPE change (2 Dec 2026, card 407): start-time line in the log
            SafeMode.On = SafeMode.InArguments(args);   // 2838: the watchdog's "/safe=true"; Watchdog.BeforeShellStart may also set it

            // Roda change (6 Dec 2026): "/quit" ends the running Roda cleanly and starts nothing (see QuitSignal.cs);
            // first, so it can never become a watchdog or a shell
            if (QuitSignal.TryRunFromCommandLine(args, MutexName, out int quitExit))
            {
                return quitExit;
            }
            // 1804A: "/ctl <command>" sends one command over the control channel, prints the answer and starts nothing
            if (ControlClient.TryRunFromCommandLine(args, out int ctlExit))
            {
                return ctlExit;
            }

#if !RODAPE
            // 1977A: "/ai-state <session> <state>" reports an AI session's state to the running Roda and starts nothing
            if (AiStateChannel.TryRunFromCommandLine(args, out int aiStateExit))
            {
                return aiStateExit;
            }
            // 3910C: "/web-app <address> <name>" (a web app's Start menu shortcut) opens the address in a window of its own and ends with it
            if (WebAppLauncher.TryRunFromCommandLine(args, out int webAppExit))
            {
                return webAppExit;
            }
            // 2652B: "/add-apk <file>" (a double-click on an .apk) hands the file to the running Roda and starts nothing
            if (ApkSignal.TryRunFromCommandLine(args, out int apkExit))
            {
                return apkExit;
            }
            // "/garrio" (Garrio's line in the Start menu) asks the running Roda for Garrio's window and starts nothing
            if (GarrioSignal.TryRunFromCommandLine(args, out int garrioExit))
            {
                return garrioExit;
            }
            // 2025A: "/w11ppi-panel off|on" (run with administrator rights by the info stamp) switches W11PPI's panel task only
            if (W11ppiPanelSwitch.TryRunFromCommandLine(args, out int panelExit))
            {
                return panelExit;
            }
            // 1859A: "/shells-back ..." (the uninstaller) puts Explorer back for other accounts that chose Roda, and starts nothing
            if (OtherUsersShellCommand.TryRunFromCommandLine(args, out int shellsBackExit))
            {
                return shellsBackExit;
            }
            // 11 Dec 2026: "/cursors-back" (the uninstaller) puts one's own mouse cursors back and starts nothing
            if (RodaCursorService.TryRunFromCommandLine(args))
            {
                return 0;
            }
            // 4279A: "/swipes-back" (the uninstaller) gives Windows its own touchpad swipes back and starts nothing
            if (TouchpadSwipeService.TryRunFromCommandLine(args))
            {
                return 0;
            }
            // 4276A: "/screens-back <process> <note>" (the Screens window, before each change) puts the screens back when that Roda is gone or stands still
            if (Roda.ActionCentre.ScreenChange.TryRunFromCommandLine(args))
            {
                return 0;
            }
            // 2776A 2777A: "/follow-roda" (the setup) makes Windows' entries name this copy; "/move-folder <from> <to>"
            // (Settings' Change..., in the new place's copy) moves the Roda folder in a window of its own
            if (RodaFolderHandover.TryRunFromCommandLine(args, out int folderExit))
            {
                return folderExit;
            }
            // Roda change (2 Dec 2026, card 482, question 455C): the watchdog copy never becomes a shell; a logon start
            // with Shift held starts Explorer instead; otherwise a logon start starts the watchdog first.
            if (Watchdog.TryRunAsWatchdog(args, out int watchdogExit))
            {
                return watchdogExit;
            }
            // card 490: /makeshell=true and /explorershell=true (the second is the installer's Start-menu item) only switch the shell
            if (ShellSwitch.TryRunFromCommandLine(args))
            {
                return 1;
            }
            // "/fast-search=on <folder>" (the Find files window, which runs from that folder) turns fast file search on and starts nothing; why not is written out
            if (args.Length == 2 && args[0] == "/fast-search=on")
            {
                Roda.Common.Aliquid.AliquidPrograms.Folder = () => args[1];
                var (on, problem) = Roda.Common.Aliquid.AliquidPrograms.TurnOn();
                Console.Out.Write(problem);
                return on ? 0 : 1;
            }
            // 11 Dec 2026: "/signin-start=on|off" (the installer) only switches Roda's start at sign-in
            if (SignInStart.TryRunFromCommandLine(args, out int signInExit))
            {
                return signInExit;
            }
            // started by the sign-in task, maybe before Explorer: wait for it, so Roda does not take itself for the shell
            if (SignInStartTask.HasSignInArg(args))
            {
                if (!SignInStart.WaitForExplorer()) return 1;
                StartupTimer.Start();   // the start-time line counts from here, not from the wait
            }
            // 9 Dec 2026 (the owner: "Both, B and A"): a Roda started beside Explorer by anything but Explorer (an AI thread's
            // shell, a terminal) has Explorer start it again, so it does not die with its starter and leave Explorer's
            // taskbar on auto-hide. Before the single-instance check, so the new copy can take the mutex, and before the
            // watchdog: one started here ended with this copy, and the new one had seen it and started none.
            if (ShellRelaunch.TryRelaunchViaShell(args))
            {
                return 1;
            }
            if (Watchdog.BeforeShellStart(args))
            {
                return 1;   // 1: an intentional end, so Windows does not start its own shell as well
            }
#endif

            StartupMarks.Mark("checks");   // Roda addition (8 Dec 2026): fine start-up laps (StartupMarks)
            if (!SingleInstanceCheck())
            {
                // 12 Dec 2026: a second start beside a running Roda ends "on purpose" as before. A restarted copy
                // that never got the old copy's place has not: with 1 the watchdog stopped and no shell was left.
                bool restart = System.Linq.Enumerable.Any(args, a => a.TrimStart('/', '-').StartsWith("restart=true", StringComparison.OrdinalIgnoreCase));
                return restart ? ExitCodes.PlaceTaken : ExitCodes.Intentional;
            }
            StartupMarks.Mark("single-instance");
            Roda.Common.SystemEventsGuard.Install();   // 19 Dec 2026, the start-up deadlock: before anything subscribes
            string windowsAppsProblem = null;
            bool afterUncleanEnd = File.Exists(RunMarker);
            try
            {
                Directory.CreateDirectory(RodaPaths.DataFolder);
                File.WriteAllText(RunMarker, Environment.ProcessId.ToString());
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
#if !RODAPE
            bool asShell = !args.Any(a => a.TrimStart('/', '-').StartsWith("noshell=true", StringComparison.OrdinalIgnoreCase))
                && !WindowsAppsHost.ExplorerIsComing && !WindowsAppsHost.AnotherShell();   // in this order
            // 11 Dec 2026: the wheel on the screen until Roda is ready; 4323A: as the shell on the theme's colour, over every screen
            Roda.Common.Loading.StartScreen.Show(asShell && !SafeMode.On
                ? ThemeModes.AsShellStarts(Settings.Instance, WindowsMode.SystemIsLight(), DateTime.Now) : null);
            TaskbarNote.AtStart();   // 1807A: a setting a crashed Roda left behind goes back first
            Roda.ActionCentre.NightLightService.PutBackAfterCrash();   // 4273A: and the screens' normal colours, if a Roda ended warm
            Roda.ActionCentre.ScreenChange.PutBackAfterCrash();   // 4276A: and the screens themselves, if Roda or the PC went off while a change was not yet kept
            // 19 Dec 2026: as the shell, Windows' own host for Settings and other Windows apps goes up before anything of
            // Roda's takes the shell window. Safe mode runs without it (and ends one an earlier Roda left).
            if (SafeMode.On)
            {
                WindowsAppsHost.Stop();
                windowsAppsProblem = WindowsAppsHost.StopProblem;
            }
            else if (asShell)
            {
                HoldRodasKeys();
                windowsAppsProblem = WindowsAppsHost.Start();
            }
            StartupMarks.Mark("windows apps");
#endif

            _host = new HostBuilder()
                .ConfigureAppConfiguration((context, builder) =>
                {
                    builder.AddCommandLine(args);
                })
                .ConfigureServices((context, services) =>
                {
                    services.Configure<CommandLineOptions>(context.Configuration);

                    services.AddSingleton<Settings>(s => Settings.Instance);

                    services.AddSingleton<IInitializationService, RodaApplicationInitializationService>();

                    services.AddSingleton<RodaApplication>();
                    services.AddSingleton<IRodaApplication>(provider => provider.GetRequiredService<RodaApplication>());

                    services.AddSingleton<IAppGrabber, AppGrabberService>();

                    services.AddSingleton<ISettingsUIService, SettingsUIService>();

                    // 2838: safe mode keeps the hot keys of the shell itself (Win+R and the rest) and drops the menu bar's own
                    if (!SafeMode.On)
                    {
                        services.AddHostedService<MenuBarHotKeyService>();
                        services.AddHostedService<MenuExtraHotKeyService>();
                    }
                    services.AddHostedService<ShellHotKeyService>();
#if !RODAPE
                    services.AddHostedService<TouchpadSwipeService>();   // Roda addition (27 Dec 2026, 4279A)
#endif

                    services.AddSingleton<IThemeService, RodaApplicationThemeService>();

                    services.AddSingleton<IDesktopManager, DesktopManager>();
                    services.AddSingleton<IWindowService, MenuBarWindowService>();
                    services.AddSingleton<IWindowService, TaskbarWindowService>();

#if ENABLEFIRSTRUN
                    services.AddSingleton<IRodaCommand, ShowWhatIsWhereCommand>();   // Roda addition (6 Dec 2026, 2012)
                    services.AddSingleton<IRodaCommand, ShowBuiltOnCommand>();       // Roda addition (27 Dec 2026, 4401A)
                    services.AddSingleton<IRodaCommand, CheckThisPcCommand>();       // Roda addition (13 Dec 2026, 2503C)
                    services.AddSingleton<IRodaCommand, OpenStartupListCommand>();   // Roda addition (16 Dec 2026, 3220A)
                    services.AddSingleton<IRodaCommand, OpenPrintersCommand>();      // Roda addition (24 Dec 2026, 4277A)
                    services.AddSingleton<IRodaCommand, OpenFirewallCommand>();      // Roda addition (25 Dec 2026, 4275B)
                    services.AddSingleton<IRodaCommand, OpenQuarantineCommand>();    // Roda addition (25 Dec 2026, 4278A)
                    services.AddSingleton<IRodaCommand, OpenSomeRoomCommand>();      // Roda addition (16 Dec 2026, 3240A)
                    services.AddSingleton<IRodaCommand, FindDuplicatesCommand>();    // Roda addition (16 Dec 2026, 3293B)
                    services.AddSingleton<IRodaCommand, OpenQuaeroCommand>();        // Roda addition (16 Dec 2026, 3322A)
                    if (!SafeMode.On)
                    {
                        services.AddHostedService<FirstRunService>();
                        services.AddHostedService<Updates.UpdateLook>();   // Roda addition (13 Dec 2026, 3024A): the daily look
                        services.AddHostedService<ProgramsMenuFillService>();   // Roda addition (6 Dec 2026, 2026A 2031B)
                    }
#endif

                    services.AddInfrastructureServices(context.Configuration);

                    // RodaPE change (2 Dec 2026, card 417): no plug-in loader. Cairo loaded every DLL in <exe>\Extensions and
                    // %LOCALAPPDATA%\Cairo Desktop\Extensions into the shell (MEF); nothing in Roda uses it, and in the PE
                    // the shell runs as SYSTEM. Only the inbox extensions below are registered.

                    // Inbox extensions below
                    services.AddSingleton<IShellExtension, MenuBarExtensionsShellExtension>();

                    // Inbox commands below
                    // RodaPE change: AboutRodaCommand and CheckForUpdatesCommand are not registered
                    // (RodaPE change, 2 Dec 2026, card 411: both files are now deleted). The Roda menu's card says when
                    // an update is ready (3024A, desktop build).
                    // "About Cairo" crashed the shell under WinPE, and both are Cairo-branded / online-updater items.
                    services.AddSingleton<IRodaCommand, ExitRodaCommand>();
#if !RODAPE
                    services.AddSingleton<IRodaCommand, StartExplorerCommand>();   // 1859A
#endif
                    services.AddSingleton<IRodaCommand, HibernateCommand>();
                    services.AddSingleton<IRodaCommand, LockCommand>();
                    services.AddSingleton<IRodaCommand, SwitchLightDarkCommand>();   // Roda addition (6 Dec 2026, 1887C)
                    services.AddSingleton<IRodaCommand, LogOffCommand>();
                    services.AddSingleton<IRodaCommand, SwitchUserCommand>();
                    // Roda change (6 Dec 2026, 2031B): OpenAppGrabberCommand deleted with the App Grabber's window
                    services.AddSingleton<IRodaCommand, OpenRodaSettingsCommand>();
                    services.AddSingleton<IRodaCommand, OpenControlPanelCommand>();
                    services.AddSingleton<IRodaCommand, RestartCommand>();
                    services.AddSingleton<IRodaCommand, ShowFilePropertiesCommand>();
                    services.AddSingleton<IRodaCommand, ShowRunDialogCommand>();
                    services.AddSingleton<IRodaCommand, ShowPowerToolsCommand>();   // Roda addition (22 Dec 2026, 3986A)
                    services.AddSingleton<IRodaCommand, ShutDownCommand>();
                    services.AddSingleton<IRodaCommand, SleepCommand>();
                    services.AddSingleton<IRodaCommand, StartTaskManagerCommand>();
                    services.AddSingleton<IRodaCommand, ToggleDesktopOverlayCommand>();
                    services.AddSingleton<IRodaCommand, OpenLocationInWindowCommand>();
#if RODAPE
                    services.AddSingleton<IRodaCommand, AddStackCommand>();
                    services.AddSingleton<IRodaCommand, RemoveStackCommand>();
#endif
                    services.AddSingleton<IRodaCommand, CopyFileCommand>();
                    services.AddSingleton<IRodaCommand, DeleteFileCommand>();
                    services.AddSingleton<IRodaCommand, OpenFileCommand>();
                    services.AddSingleton<IRodaCommand, OpenDateTimeControlPanelCommand>();
                    services.AddSingleton<IRodaCommand, OpenDisplayControlPanelCommand>();
                    services.AddSingleton<IRodaCommand, OpenPersonalizeControlPanelCommand>();
                    services.AddSingleton<IRodaCommand, OpenProgramsControlPanelCommand>();
                    services.AddSingleton<IRodaCommand, TaskViewCommand>();
                    services.AddSingleton<IRodaCommand, AddToProgramsCommand>();
#if !RODAPE
                    services.AddSingleton<IRodaCommand, SendToAiCommand>();   // 1980C: right-click in Places and on the desktop
#endif
                    // RodaPE change (2 Dec 2026, card 413b): AddToQuickLaunchCommand deleted (it added to a category nothing shows)
                    services.AddSingleton<IRodaCommand, ToggleRodaMenuCommand>();
                    services.AddSingleton<IRodaCommand, ToggleProgramsMenuCommand>();
                    services.AddSingleton<IRodaCommand, ToggleCalendarCommand>();
                    services.AddSingleton<IRodaCommand, ToggleSearchCommand>();
                    services.AddSingleton<IRodaCommand, Roda.Taskbar.ShowDesktopCommand>(); // Roda change (card 499)
                    services.AddSingleton<IRodaCommand, Roda.Taskbar.WindowListCommand>(); // 2789C: the rail's Window list
                })
                .ConfigureLogging((context, logging) =>
                {
                    logging.SetMinimumLevel(LogLevel.Debug);

                    logging.AddManagedShellLogging(options =>
                    {
                        var severity = afterUncleanEnd ? LogSeverity.Debug : Settings.Instance.LogSeverity;
                        options.LogLevel = severity.ToLogLevel();
                        options.LogsFolderPath = RodaApplication.LogsFolder;
                    });
                })
                .ConfigureHostOptions(options =>
                {
                    options.ShutdownTimeout = TimeSpan.FromSeconds(10);
                })
                .Build();
            StartupMarks.Mark("host build");
            if (windowsAppsProblem != null) ManagedShell.Common.Logging.ShellLogger.Warning($"Windows apps: {windowsAppsProblem}; Settings cannot open in this run.");
            if (afterUncleanEnd) ManagedShell.Common.Logging.ShellLogger.Info("Roda: the last run did not end cleanly; this run logs in detail (Debug)");

            var app = _host.Services.GetRequiredService<IRodaApplication>();
            StartupMarks.Mark("app object");
            QuitSignal.Listen(() => app.Dispatch(app.ExitRoda));   // "Roda.exe /quit" from a script or a terminal
#if !RODAPE
            // 3070B 3071B (14 Dec 2026): the low-disk alert's buttons open "Free up space" (PEroxide and gdu)
            Roda.ActionCentre.AlertSources.OpenFreeSpace = Roda.MenuBar.FreeSpace.FreeSpaceWindow.ShowFor;
            Roda.MenuBar.ProgramsMenu.AddWebApp = WebAppAdder.AddAsync;   // 4223
            if (!SafeMode.On)   // 2838: the pipes, the Spokes and the rest of the extras stay off
            {
            // 2652B: an .apk double-clicked in Explorer goes to the Android room, which asks first
            ApkSignal.Listen(apk => app.Dispatch(() => Roda.MenuBar.AndroidRoomService.Instance?.AddFromExplorer(apk)));
            // Garrio among the programs: its line follows whether it is on this PC, and opens it in this Roda
            GarrioSignal.Listen(() => app.Dispatch(() => _host.Services.GetRequiredService<ICommandService>().InvokeCommand("OpenSoMe")));
            Roda.MenuBar.Spokes.SpokeManager.Instance.Changed += id => { if (id == "garrio" || id == "tabula") FollowSpokeEntries(); };
            System.Threading.Tasks.Task.Run(FollowSpokeEntries);
            // 2016B 2025D: the info stamp's alerts go to the action centre (looked up when one is posted)
            Roda.DynamicDesktop.InfoStamp.InfoStampService.PostAlert = (key, title, message, red, actionText, act) =>
                PostActionCentreAlert("Info stamp", key, title, message, red, actionText, act);
            // 2318A (7 Dec 2026): the setup an earlier "Update now" downloaded is deleted (logged)
            Roda.Updates.RodaUpdater.CleanUp();
            // 2776A 2777A: Windows' entries follow this copy of Roda, and after a move the paths in Roda's own files do
            RodaFolderHandover.AtStart(RodaFolderHandover.MovedFrom(args) ?? RodaPaths.MovedAwayFrom, app.Dispatch);
            // 1995D 2039A (7 Dec 2026): the wheel wallpaper tells what it changes in Windows' wallpaper
            Roda.DynamicDesktop.Wallpaper.WheelWallpaperService.PostAlert = (key, title, message, actionText, act) =>
                PostActionCentreAlert("Wallpaper", key, title, message, red: false, actionText, act);
            // Spoke-Capio slice 5 (10 Dec 2026): program updates are offered in the action centre (checked 2 minutes
            // after start, then every 6 hours; nothing is installed without a click)
            Roda.Programs.ProgramsText.Translate = Roda.Common.Localization.AutoTranslate.Text;
            Roda.Programs.ProgramsService.PostAlert = (key, title, message, actionText, act) =>
                PostActionCentreAlert("Programs", key, title, message, red: false, actionText, act);
            Roda.Programs.ProgramsService.InstalledPrograms = _host.Services.GetRequiredService<IAppGrabber>().GetInstalledApps;
            Roda.Programs.ProgramsService.DismissAlert = key => Roda.ActionCentre.ActionCentreHost.Instance?.Center.DismissKey(key);
            Roda.ActionCentre.ActionCentreHost.InstallRecommendedProgram = async wingetId =>
            {
                if (string.IsNullOrWhiteSpace(wingetId)) return false;
                var offer = Roda.Programs.ProgramOffer.Read()
                    .FirstOrDefault(o => string.Equals(o.Entry?.Id, wingetId, StringComparison.OrdinalIgnoreCase));
                if (offer == null) return false;
                var result = await Roda.Programs.ProgramOffer.InstallAsync(new[] { offer });
                return result.Done > 0;
            };
            Roda.FeatureDesktops.FeatureDesktopHost.InstallProgram = id => Roda.ActionCentre.ActionCentreHost.InstallRecommendedProgram(id);
            Roda.Programs.ProgramsService.Instance.Start();
            }
#endif
#if !RODAPE
            if (Settings.StartedOver) Roda.ActionCentre.ActionCentreHost.Started += PostSettingsStartedOver;
            EgoRuntime.UseStore();   // also in safe mode: its notes of held keys keep Settings from offering a new chat key over Spoke-Ego's (Ego itself starts below, not in safe mode)
            if (!SafeMode.On)
            {
            if (AfterError(args))Roda.ActionCentre.ActionCentreHost.Started += PostRestartedAfterError;
            if (LogonShell.WasNotKept(Microsoft.Win32.Registry.CurrentUser)) Roda.ActionCentre.ActionCentreHost.Started += PostHowToGetRodaBack;
            // 1804A, 1806B: the control channel, open while "Developer tools" is ticked. 2815A: it starts off unless "Keep on" is ticked
            if (!Settings.Instance.KeepDeveloperChannelOn) Settings.Instance.EnableDeveloperTools = false;
            ControlServer.Attach(_host.Services.GetRequiredService<RodaApplication>(), Settings.Instance);
            // 1977A: AI sessions' states, from their clients' hooks (a pipe of its own, not the control channel)
            AiStateChannel.Listen(app.Dispatch);
            // 1982C: Roda's read-only MCP server for the user's AI programs, open only while ticked on the AI page
            McpHost.Attach(Settings.Instance, _host.Services);
            app.Dispatch(WaitingJobs.Start);   // 4262A
            // 1979A-1981C: Send to AI (the window used last, the camera menu's submenu, Shift+Print Screen)
            app.Dispatch(() => SendToAi.Start(Settings.Instance));
            // 2145A: the AI feature desktop's menu opens the AI page of Roda's settings (the AI desktop is one kind of
            // the feature desktops since 2295A; they start with the menu bar's extensions)
            var settingsUi = _host.Services.GetRequiredService<ISettingsUIService>();
            Roda.FeatureDesktops.FeatureDesktopHost.OpenAiSettings = () => settingsUi.Show("ai");
            // 2773: the Games room asks where Roda keeps its things before the first console game's library file
            Roda.FeatureDesktops.FeatureDesktopHost.EnsureRodaFolder = owner => Roda.MenuBar.RodaFolderQuestion.EnsureChosen(owner);
            // 3709A: a game in a background tab of the Games room is muted
            Roda.FeatureDesktops.FeatureDesktopHost.MuteProgram = (pid, mute) => { Roda.MenuBarExtensions.ProgramMute.Set(pid, mute); };
#if !RODAPE
            JobStarter.Attach(_host.Services.GetRequiredService<ICommandService>());   // 4259A: "Do" in Centre Search
#endif
            // ares is a part of its own on the Spokes page, fetched on the person's yes (16 Dec 2026)
            var spokes = Roda.MenuBar.Spokes.SpokeManager.Instance;
            Roda.Common.Aliquid.AliquidPrograms.Folder = () => spokes.PlaceOf(spokes.Find("aliquid")).Folder ?? AppContext.BaseDirectory;   // a later list may name it otherwise
            Roda.ActionCentre.VigilProgram.Folder = () => spokes.PlaceOf(spokes.Find("vigil")).Folder ?? AppContext.BaseDirectory;
            Roda.Programs.CapioClient.Folder = () => spokes.PlaceOf(spokes.Find("capio")).Folder ?? AppContext.BaseDirectory;
            // 4272A (29 Dec 2026): Enuntio, its speech model and its voices
            Roda.MenuBarExtensions.SpeechService.PartFolder = id =>
            {
                var place = spokes.PlaceOf(spokes.Find(id));
                return place.There ? place.Folder : null;
            };
            Roda.MenuBarExtensions.SpeechService.GetPart = id => Roda.MenuBar.Spokes.SpokeManager.AddPart?.Invoke(id);
            Roda.FeatureDesktops.FeatureDesktopHost.StartEmbeddedCaptions = Roda.MenuBarExtensions.SpeechService.StartEmbeddedCaptions;
            Roda.FeatureDesktops.FeatureDesktopHost.StopEmbeddedCaptions = Roda.MenuBarExtensions.SpeechService.StopEmbeddedCaptions;
            Roda.FeatureDesktops.FeatureDesktopHost.SubscribeEmbeddedCaptions = cb => Roda.MenuBarExtensions.SpeechService.EmbeddedCaptionChanged += cb;
            Roda.FeatureDesktops.FeatureDesktopHost.TranscribeWavToSrt = Roda.MenuBarExtensions.SpeechService.TranscribeWavToSrt;
            // Fanum and Enuntio run as long as Roda does, so each is ended while its files change; Capio's work is waited for
            Roda.Common.Fanum.FanumProgram.Folder = () => spokes.PlaceOf(spokes.Find("fanum")).Folder ?? AppContext.BaseDirectory;
            Roda.MenuBar.Spokes.SpokeManager.LetGo = id =>
            {
                if (id == "fanum") System.Windows.Application.Current.Dispatcher.Invoke(Roda.MenuBarExtensions.ScreenGrabService.StopFanum);
                else if (id.StartsWith(Roda.MenuBarExtensions.SpeechService.PartId)) System.Windows.Application.Current.Dispatcher.Invoke(Roda.MenuBarExtensions.SpeechService.StopEnuntio);
                else if (id == "capio") Roda.Programs.ProgramsService.Instance.Pause();
                else if (id == "ego") EgoRuntime.StopDaemon();
            };
            spokes.Changed += id =>
            {
                if (id == "fanum") app.Dispatch(Roda.MenuBarExtensions.ScreenGrabService.StartAgain);
                else if (id?.StartsWith(Roda.MenuBarExtensions.SpeechService.PartId) == true) app.Dispatch(Roda.MenuBarExtensions.SpeechService.StartAgain);
                else if (id == "capio") Roda.Programs.ProgramsService.Instance.GoOn();
            };
            Roda.FeatureDesktops.Games.OtiumProgram.Folder = () => spokes.PlaceOf(spokes.Find("otium")).Folder ?? AppContext.BaseDirectory;
            Roda.FeatureDesktops.FeatureDesktopHost.PartProgram = (id, exe) =>
            {
                var place = spokes.PlaceOf(spokes.Find(id));
                return place.There && !string.IsNullOrEmpty(place.Folder) ? System.IO.Path.Combine(place.Folder, exe) : null;
            };
            Roda.Common.SincereClient.Folder = () => spokes.PlaceOf(spokes.Find(Roda.Common.SincereClient.PartId)).Folder;
            Roda.FeatureDesktops.HardwareRoomWindow.InstallSensorDriver = () => Roda.Programs.ProgramProgressWindow.RunAsync(
                Roda.Common.Localization.AutoTranslate.Text("Installing the sensor driver"),
                new[] { new Roda.Programs.ProgramOperation(Roda.Programs.OperationKind.Install, "winget", "namazso.PawnIO", "PawnIO") });
            Roda.FeatureDesktops.FeatureDesktopHost.GetPart = id => Roda.MenuBar.Spokes.SpokeManager.AddPart?.Invoke(id);
            Roda.FeatureDesktops.FeatureDesktopHost.GetParts = ids => Roda.MenuBar.Spokes.SpokeManager.AddParts?.Invoke(ids);
            // 3380A, 3381C: how ScummVM plays MIDI music, from the Games page of Roda's settings
            Roda.FeatureDesktops.FeatureDesktopHost.FluidSynthMusic = () => Settings.Instance.GamesFluidSynth;
            Roda.FeatureDesktops.FeatureDesktopHost.OwnSoundFont = () => Settings.Instance.GamesSoundFont;
            spokes.Changed += id => Roda.FeatureDesktops.FeatureDesktopHost.RaisePartsChanged();
            // 3850A-3865A: Spoke-Ego manifest, daemon start, live approval prompt routing and Garrio migration
            EgoRuntime.Start(app.Dispatch);
            // 3665A (ROADMAP 3ba): PhoneBox's agent starts with Roda when it is there, and the info screen gets Roda's alerts
            Roda.ActionCentre.ActionCentreHost.Started += (s, e) => StartInfoScreen();
            spokes.Changed += id => app.Dispatch(() => { if (id == "phonebox") StartInfoScreen(); else CountInfoScreenUpdates(); });
            Roda.Programs.ProgramsService.Instance.Changed += (s, e) => app.Dispatch(CountInfoScreenUpdates);
            }
#endif
            StartupMarks.Mark("channels");
#if !RODAPE
            HangProbe.Listen();   // 2827: the watchdog's posted question, answered only while this thread takes clicks and keys
            MemoryDiag.Start(System.Windows.Threading.Dispatcher.CurrentDispatcher, System.IO.Path.Combine(Roda.Common.RodaPaths.LogsFolder, "roda-memory.txt"));
#endif
            int exitCode = app.Run();
#if !RODAPE
            TaskbarNote.AtCleanEnd();   // 1807A: Roda put Explorer's taskbar setting back itself
            Roda.ActionCentre.NightLightService.PutBackAfterCrash();   // 4273A: the same for the screens, if the service did not get to it
#endif
            return exitCode;
        }

#if !RODAPE
        /// <summary>Windows' app host takes some of Windows' shortcuts when it starts, Win+I and Win+Alt+D among them.
        /// Roda holds its own first, with no action; each gives way when the part that uses it registers it.</summary>
        private static void HoldRodasKeys()
        {
            var settings = Settings.Instance;
            foreach (var keys in new[] { settings.MenuHotKey, settings.DesktopOverlayHotKey, settings.ClipboardHotKey,
                settings.CalendarHotKey, settings.SearchHotKey, settings.CentreSearchHotKey, settings.ActionCentreHotKey,
                settings.SettingsMenuHotKey, settings.DesktopListHotKey })
                HotKeyManager.RegisterHotKey(keys, null);
            new HotKey(System.Windows.Input.Key.I, HotKeyModifier.Win | HotKeyModifier.NoRepeat, null);
        }

        /// <summary>Garrio's and Tabula's lines among the programs are there while they are.</summary>
        private static void FollowSpokeEntries()
        {
            var spokes = Roda.MenuBar.Spokes.SpokeManager.Instance;
            try
            {
                Roda.Machines.SpokeShortcut.Follow("Garrio", spokes.IsThere(spokes.Find("garrio")), Environment.ProcessPath, Roda.Machines.SpokeShortcut.GarrioArgument);
                var tabula = spokes.Find("tabula");
                var place = spokes.PlaceOf(tabula);
                Roda.Machines.SpokeShortcut.Follow("Tabula", place.There, place.There ? Path.Combine(place.Folder, tabula.Check) : null);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is System.Runtime.InteropServices.COMException)
            {
                ManagedShell.Common.Logging.ShellLogger.Warning("A Spoke's line in the Start menu: " + e.Message);
            }
        }

        /// <summary>3057A: urgent, so it passes do not disturb and shows on the status panel button's arrow.</summary>
        private static void PostRestartedAfterError(object sender, EventArgs e)
        {
            Roda.ActionCentre.ActionCentreHost.Started -= PostRestartedAfterError;
            ((Roda.ActionCentre.ActionCentreHost)sender).Center.Post(new Roda.ActionCentre.Alert
            {
                Key = "RestartedAfterError",
                Source = "Roda",
                Title = "Roda started again after an error.",
                Colour = Roda.ActionCentre.AlertColour.Red,
                Urgency = Roda.ActionCentre.AlertUrgency.Urgent,
                ActionText = "Show what happened",
                Act = () => WhatHappened.OpenOrFolder(RodaPaths.LogsFolder),
            });
        }

        private static void PostSettingsStartedOver(object sender, EventArgs e)
        {
            Roda.ActionCentre.ActionCentreHost.Started -= PostSettingsStartedOver;
            ((Roda.ActionCentre.ActionCentreHost)sender).Center.Post(new Roda.ActionCentre.Alert
            {
                Key = "SettingsStartedOver",
                Source = "Roda",
                Title = "Roda's settings could not be read",
                Message = "The file was damaged, so Roda started with its standard settings. The damaged file is kept: its name ends in .bad.",
                Colour = Roda.ActionCentre.AlertColour.Red,
                Urgency = Roda.ActionCentre.AlertUrgency.Urgent,
                ActionText = "Open the folder",
                Act = () => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(RodaPaths.DataFolder) { UseShellExecute = true }),
            });
        }

        /// <summary>1860C: Explorer came back because Roda was not kept. The alert comes with every start until it is closed.</summary>
        private static void PostHowToGetRodaBack(object sender, EventArgs e)
        {
            Roda.ActionCentre.ActionCentreHost.Started -= PostHowToGetRodaBack;
            const string key = "GetRodaBack";
            var center = ((Roda.ActionCentre.ActionCentreHost)sender).Center;
            center.Ended += (alert, _) => { if (alert.Key == key) LogonShell.ForgetNotKept(Microsoft.Win32.Registry.CurrentUser); };
            center.Post(new Roda.ActionCentre.Alert
            {
                Key = key,
                Source = "Roda",
                Title = "Explorer is your desktop again",
                Message = "Roda is no longer your desktop. To get it back, pick Roda as your desktop under Starting Roda.",
                Colour = Roda.ActionCentre.AlertColour.Blue,
                ActionText = "Open the settings",
                Act = () => Services.GetRequiredService<ISettingsUIService>().Show("starting"),
            });
        }

        private static Roda.ActionCentre.InfoScreenFeed _infoScreen;

        /// <summary>3665A: starts PhoneBox's agent with scrcpy's adb (3664A) and feeds it; settings beside the part,
        /// outside its folder, which an update empties.</summary>
        private static async void StartInfoScreen()
        {
            var spokes = Roda.MenuBar.Spokes.SpokeManager.Instance;
            var host = Roda.ActionCentre.ActionCentreHost.Instance;
            var agentPart = spokes.Find("phonebox");
            var adbPart = spokes.Find("scrcpy");
            if (host == null || agentPart == null || adbPart == null) return;
            var agent = spokes.PlaceOf(agentPart);
            var adb = spokes.PlaceOf(adbPart);
            if (!agent.There || !adb.There) return;
            Roda.ActionCentre.AgentStart start;
            try
            {
                start = await Roda.ActionCentre.InfoScreenAgent.StartAsync(System.IO.Path.Combine(agent.Folder, agentPart.Check),
                    agent.Folder + " settings", System.IO.Path.Combine(adb.Folder, "adb.exe"));
                if (start == Roda.ActionCentre.AgentStart.NoAnswer)
                {
                    ManagedShell.Common.Logging.ShellLogger.Warning("Info screen: PhoneBox's agent did not answer within 30 seconds");
                    return;
                }
            }
            catch (Exception ex) when (ex is System.IO.IOException || ex is UnauthorizedAccessException || ex is System.ComponentModel.Win32Exception || ex is System.Text.Json.JsonException)
            {
                ManagedShell.Common.Logging.ShellLogger.Warning($"Info screen: PhoneBox's agent could not be started: {ex.Message}");
                return;
            }
            if (_infoScreen == null) _infoScreen = new Roda.ActionCentre.InfoScreenFeed(host.Center, Roda.ActionCentre.InfoScreenAgent.PostAsync);
            else if (start == Roda.ActionCentre.AgentStart.Started) await _infoScreen.ResendAsync();   // after an update ended it
            CountInfoScreenUpdates();
        }

        /// <summary>3660B: programs, parts, Android apps and Roda itself, as the status panel offers them.</summary>
        private static void CountInfoScreenUpdates()
        {
            if (_infoScreen == null) return;
            var spokes = Roda.MenuBar.Spokes.SpokeManager.Instance;
            int programs = Roda.Programs.ProgramsService.Instance.LastUpdates?.Items.Count(u => u.Hold == null) ?? 0;
            _infoScreen.SetUpdatesWaiting(programs + spokes.UpdatesReady().Count + spokes.AppsReady + (spokes.RodaReady != null ? 1 : 0));
        }

        private static bool PostActionCentreAlert(string source, string key, string title, string message, bool red, string actionText, Action act)
        {
            var host = Roda.ActionCentre.ActionCentreHost.Instance;
            if (host == null) return false;
            host.Center.Post(new Roda.ActionCentre.Alert
            {
                Key = key,
                Source = source,
                Title = title,
                Message = message,
                Colour = red ? Roda.ActionCentre.AlertColour.Red : Roda.ActionCentre.AlertColour.Blue,
                ActionText = actionText,
                Act = act,
            });
            return true;
        }
#endif

        /// <summary>12 Dec 2026: lets go of the single-instance mutex before this copy ends after an error, so the
        /// new copy does not wait for it. Call it on the main thread (the one that took it); never throws.</summary>
        internal static void ReleaseSingleInstance()
        {
            try
            {
                _rodaMutex?.ReleaseMutex();
                _rodaMutex?.Dispose();
            }
            catch
            {
            }
            _rodaMutex = null;
        }

        private static bool GetMutex()
        {
            _rodaMutex = new System.Threading.Mutex(true, MutexName, out bool ok);

            return ok;
        }

        private static bool SingleInstanceCheck()
        {
            for (int i = 0; i < MutexAttempts; i++)
            {
                if (!GetMutex())
                {
                    // Dispose the mutex, otherwise it will never create new
                    _rodaMutex.Dispose();
                    System.Threading.Thread.Sleep(MutexWaitMs);
                }
                else
                {
                    return true;
                }
            }

            return false;
        }
    }
}