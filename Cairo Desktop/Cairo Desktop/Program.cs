using CairoDesktop.AppGrabber;
using CairoDesktop.Application.Interfaces;
using CairoDesktop.Common.Logging;
using CairoDesktop.Common;
using CairoDesktop.Infrastructure.DependencyInjection;
using CairoDesktop.Infrastructure.Options;
using CairoDesktop.MenuBarExtensions;
using CairoDesktop.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System;
using System.IO;
using CairoDesktop.Commands;
using CairoDesktop.Infrastructure.ObjectModel;
using CairoDesktop.DynamicDesktop.Commands;
using CairoDesktop.DynamicDesktop.Services;
using CairoDesktop.MenuBar.Services;
using CairoDesktop.Taskbar.Services;
using CairoDesktop.AppGrabber.Commands;
using CairoDesktop.MenuBar.Commands;
using CairoDesktop.MenuBarExtensions.Commands;
using CairoDesktop.MenuBarExtensions.Services;

namespace CairoDesktop
{
    internal sealed class Program
    {
        private const string MutexName = "Roda";   // RodaPE change (2 Dec 2026, card 439A): was "CairoShell"
        private const int MutexAttempts = 10;
        private const int MutexWaitMs = 1000;

        private static IHost _host;
        private static System.Threading.Mutex _cairoMutex;

        /// <summary>
        /// The main entry point for the application
        /// </summary>
        [STAThread]
        public static int Main(string[] args)
        {
            // RodaPE change (2 Dec 2026, card 423): crash-note hooks first, so a crash while the host is built leaves a note
            CairoApplication.HookCrashNotes();
            StartupTimer.Start(); // RodaPE change (2 Dec 2026, card 407): start-time line in the log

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
            // Roda change (2 Dec 2026, card 482, question 455C): the watchdog copy never becomes a shell; a logon start
            // with Shift held starts Explorer instead; otherwise a logon start starts the watchdog first.
            if (Watchdog.TryRunAsWatchdog(args, out int watchdogExit))
            {
                return watchdogExit;
            }
            // card 490: /makeshell=true and /explorershell=true (the installer's Start-menu items) only switch the shell
            if (ShellSwitch.TryRunFromCommandLine(args))
            {
                return 1;
            }
            if (Watchdog.BeforeShellStart(args))
            {
                return 1;   // 1: an intentional end, so Windows does not start its own shell as well
            }
#endif

            if (!SingleInstanceCheck())
            {
                return 1;
            }
#if !RODAPE
            TaskbarNote.AtStart();   // 1807A: a setting a crashed Roda left behind goes back first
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

                    services.AddSingleton<IInitializationService, CairoApplicationInitializationService>();

                    services.AddSingleton<CairoApplication>();
                    services.AddSingleton<ICairoApplication>(provider => provider.GetRequiredService<CairoApplication>());

                    services.AddSingleton<IAppGrabber, AppGrabberService>();

                    services.AddSingleton<ISettingsUIService, SettingsUIService>();

                    services.AddHostedService<MenuBarHotKeyService>();
                    services.AddHostedService<MenuExtraHotKeyService>();
                    services.AddHostedService<ShellHotKeyService>();

                    services.AddSingleton<IThemeService, CairoApplicationThemeService>();

                    services.AddSingleton<IDesktopManager, DesktopManager>();
                    services.AddSingleton<IWindowService, MenuBarWindowService>();
                    services.AddSingleton<IWindowService, TaskbarWindowService>();

#if ENABLEFIRSTRUN
                    services.AddHostedService<FirstRunService>();
#endif

                    services.AddInfrastructureServices(context.Configuration);

                    // RodaPE change (2 Dec 2026, card 417): no plug-in loader. Cairo loaded every DLL in <exe>\Extensions and
                    // %LOCALAPPDATA%\Cairo Desktop\Extensions into the shell (MEF); nothing in Roda uses it, and in the PE
                    // the shell runs as SYSTEM. Only the inbox extensions below are registered.

                    // Inbox extensions below
                    services.AddSingleton<IShellExtension, MenuBarExtensionsShellExtension>();

                    // Inbox commands below
                    // RodaPE change: AboutCairoCommand and CheckForUpdatesCommand are not registered
                    // (RodaPE change, 2 Dec 2026, card 411: both files are now deleted).
                    // "About Cairo" crashed the shell under WinPE, and both are Cairo-branded / online-updater items.
                    services.AddSingleton<ICairoCommand, ExitCairoCommand>();
                    services.AddSingleton<ICairoCommand, HibernateCommand>();
                    services.AddSingleton<ICairoCommand, LockCommand>();
                    services.AddSingleton<ICairoCommand, LogOffCommand>();
#if !RODAPE
                    services.AddSingleton<ICairoCommand, OpenAppGrabberCommand>(); // RodaPE change (2 Dec 2026, card 414): desktop build only
#endif
                    services.AddSingleton<ICairoCommand, OpenCairoSettingsCommand>();
                    services.AddSingleton<ICairoCommand, OpenControlPanelCommand>();
                    services.AddSingleton<ICairoCommand, OpenWindowsSettingsCommand>();
                    services.AddSingleton<ICairoCommand, RestartCommand>();
                    services.AddSingleton<ICairoCommand, ShowFilePropertiesCommand>();
                    services.AddSingleton<ICairoCommand, ShowRunDialogCommand>();
                    services.AddSingleton<ICairoCommand, ShutDownCommand>();
                    services.AddSingleton<ICairoCommand, SleepCommand>();
                    services.AddSingleton<ICairoCommand, StartTaskManagerCommand>();
                    services.AddSingleton<ICairoCommand, ToggleDesktopOverlayCommand>();
                    services.AddSingleton<ICairoCommand, OpenLocationCommand>();
                    services.AddSingleton<ICairoCommand, OpenLocationInWindowCommand>();
                    services.AddSingleton<ICairoCommand, AddStackCommand>();
                    services.AddSingleton<ICairoCommand, RemoveStackCommand>();
                    services.AddSingleton<ICairoCommand, CopyFileCommand>();
                    services.AddSingleton<ICairoCommand, DeleteFileCommand>();
                    services.AddSingleton<ICairoCommand, OpenFileCommand>();
                    services.AddSingleton<ICairoCommand, OpenDateTimeControlPanelCommand>();
                    services.AddSingleton<ICairoCommand, OpenDisplayControlPanelCommand>();
                    services.AddSingleton<ICairoCommand, OpenPersonalizeControlPanelCommand>();
                    services.AddSingleton<ICairoCommand, OpenProgramsControlPanelCommand>();
                    services.AddSingleton<ICairoCommand, TaskViewCommand>();
                    services.AddSingleton<ICairoCommand, AddToProgramsCommand>();
                    // RodaPE change (2 Dec 2026, card 413b): AddToQuickLaunchCommand deleted (it added to a category nothing shows)
                    services.AddSingleton<ICairoCommand, ToggleCairoMenuCommand>();
                    services.AddSingleton<ICairoCommand, ToggleProgramsMenuCommand>();
                    services.AddSingleton<ICairoCommand, ToggleCalendarCommand>();
                    services.AddSingleton<ICairoCommand, ToggleSearchCommand>();
                    services.AddSingleton<ICairoCommand, CairoDesktop.Taskbar.ShowDesktopCommand>(); // Roda change (card 499)
                })
                .ConfigureLogging((context, logging) =>
                {
                    logging.SetMinimumLevel(LogLevel.Debug);

                    logging.AddManagedShellLogging(options =>
                    {
                        var severity = Settings.Instance.LogSeverity;
                        options.LogLevel = severity.ToLogLevel();
                        options.LogsFolderPath = CairoApplication.LogsFolder;
                    });
                })
                .ConfigureHostOptions(options =>
                {
                    options.ShutdownTimeout = TimeSpan.FromSeconds(10);
                })
                .Build();

            var app = _host.Services.GetRequiredService<ICairoApplication>();
            QuitSignal.Listen(() => app.Dispatch(app.ExitCairo));   // "Roda.exe /quit" from a script or a terminal
#if !RODAPE
            // 1804A, 1806B: the control channel, open while "Developer tools" is ticked
            ControlServer.Attach(_host.Services.GetRequiredService<CairoApplication>(), Settings.Instance);
#endif
            int exitCode = app.Run();
#if !RODAPE
            TaskbarNote.AtCleanEnd();   // 1807A: Roda put Explorer's taskbar setting back itself
#endif
            return exitCode;
        }

        private static bool GetMutex()
        {
            _cairoMutex = new System.Threading.Mutex(true, MutexName, out bool ok);

            return ok;
        }

        private static bool SingleInstanceCheck()
        {
            for (int i = 0; i < MutexAttempts; i++)
            {
                if (!GetMutex())
                {
                    // Dispose the mutex, otherwise it will never create new
                    _cairoMutex.Dispose();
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