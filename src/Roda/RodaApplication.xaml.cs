using Roda.Application.Interfaces;
using Roda.Common;
using ManagedShell.Common.Helpers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Roda.Infrastructure.Options;
using Roda.Infrastructure.Services;
using ManagedShell.Common.SupportingClasses; // Required for StartupRunner; excluded from debug builds
using Microsoft.Extensions.Options; // Required for StartupRunner; excluded from debug builds

namespace Roda
{
    public partial class RodaApplication : System.Windows.Application, IRodaApplication
    {
        private readonly ILogger<RodaApplication> _logger;
        private readonly IOptionsMonitor<CommandLineOptions> _options;
        private readonly IInitializationService _initializationService;
        private readonly Settings _settings;

        public new static RodaApplication Current => System.Windows.Application.Current as RodaApplication;

        // Parameter-less constructor required for WPF
        public RodaApplication()
        {
        }

        public RodaApplication(IHost host, ILogger<RodaApplication> logger,
            IOptionsMonitor<CommandLineOptions> options,
            IInitializationService initializationService, Settings settings)
        {
            Host = host;
            _logger = logger;
            _options = options;
            _initializationService = initializationService;
            _settings = settings;
            ShutdownMode = ShutdownMode.OnExplicitShutdown;

            Extensions = new List<IShellExtension>();

            RodaMenu = new List<IMenuItem>();
            Places = new List<IMenuItem>();
            MenuBarExtensions = new List<IMenuBarExtension>();

            AppVersion = ProductVersion.ToString();

            // RodaPE change (1 Dec 2026): a crash that ends the process (the keyboard list took the whole shell down in
            // the PE with nothing in the log) leaves a note written at once, next to Roda's own logs.
            // RodaPE change (2 Dec 2026, card 423): the hooks are now set first thing in Program.Main (HookCrashNotes),
            // so crashes while the host is built leave a note too.

            InitializeComponent();
            _settings = settings;
        }

        // RodaPE change (2 Dec 2026, card 423): rodape-crash.txt is capped at 256 KB (it lives on the PE's RAM disk, and a
        // repeating error appended for ever). When a note would take it past the cap, the file is moved to
        // rodape-crash.old.txt (replacing an older one) and a new file is started; one note is cut at 64 KB.
        private const long CrashNoteMaxBytes = 256 * 1024;
        private const int CrashNoteMaxChars = 64 * 1024;

        // Card 2824: "Roda could not go on": to the watchdog anything but 1 is an unexpected end. The same number as
        // ExitCodes.GaveUp on the branch fix/errors-in-panel; use that name here once both are merged.
        private const int GaveUpExitCode = 3;
        private static bool _crashHooksSet;

        /// <summary>RodaPE: hooks AppDomain.UnhandledException and TaskScheduler.UnobservedTaskException to the crash
        /// note. Called first thing in Program.Main; safe to call twice.</summary>
        internal static void HookCrashNotes()
        {
            if (_crashHooksSet) return;
            _crashHooksSet = true;
            AppDomain.CurrentDomain.UnhandledException += (s, a) => WriteCrashNote("AppDomain.UnhandledException", a.ExceptionObject as Exception);
            TaskScheduler.UnobservedTaskException += (s, a) => WriteCrashNote("TaskScheduler.UnobservedTaskException", a.Exception);
        }

        /// <summary>RodaPE: appends the exception to rodape-crash.txt in Roda's log folder, synchronously, never throws.</summary>
        internal static void WriteCrashNote(string where, Exception ex)
        {
            try
            {
                string dir = RodaPaths.LogsFolder;   // RodaPE change (2 Dec 2026, card 439A): Roda's data folder
                Directory.CreateDirectory(dir);
                string body = ex == null ? "(no exception object)" : ex.ToString();
                if (body.Length > CrashNoteMaxChars) body = body.Substring(0, CrashNoteMaxChars) + " ...(cut)";
                string text = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + where + Environment.NewLine + body + Environment.NewLine + Environment.NewLine;

                string path = Path.Combine(dir, "rodape-crash.txt");
                var existing = new FileInfo(path);
                if (existing.Exists && existing.Length + text.Length * 2 > CrashNoteMaxBytes)
                    File.Move(path, Path.Combine(dir, "rodape-crash.old.txt"), true);

                File.AppendAllText(path, text);
            }
            catch
            {
            }
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            Roda.Common.Logging.StartupMarks.Mark("wpf run");   // Roda addition (8 Dec 2026): fine laps (StartupMarks)
            // Roda addition (7 Dec 2026): Roda's own English texts shown in the chosen language (texts.json)
            Roda.Common.Localization.AutoTranslate.Install();
            Roda.Common.Localization.AccessibleNames.Install();   // 10 Dec 2026 (W2): tooltips become the names a screen reader speaks
            // 10 Dec 2026 (W1): the status panel's alert list is bound, which AutoTranslate leaves alone, so its items translate themselves
            Roda.ActionCentre.AlertItem.Translate = Roda.Common.Localization.DisplayString.Translate;
            Roda.VirtualDesktops.DesktopLogic.Translate = Roda.Common.Localization.DisplayString.Translate;
            Roda.Common.Logging.StartupMarks.Mark("texts");

            // Initialize current shell information here, since it won't be accurate if we wait until after we create our own windows
            _initializationService.SetIsRodaRunningAsShell();

            Host.Start();
            Roda.Common.Logging.StartupMarks.Mark("host start");

            _initializationService.WriteApplicationDebugInfoToConsole(productVersion: ProductVersion);

            _initializationService.LoadExtensions();
            Roda.Common.Logging.StartupMarks.Mark("extensions");
            _initializationService.LoadCommands();
            Roda.Common.Logging.StartupMarks.Mark("commands");
            StartupTimer.HostMs = StartupTimer.Lap(); // RodaPE change (2 Dec 2026, card 407)

            _initializationService.SetTheme();
            StartupTimer.ThemeMs = StartupTimer.Lap(); // RodaPE change (2 Dec 2026, card 407)
            Roda.Common.Logging.StartupMarks.Mark("theme");

            if (_settings.ForceSoftwareRendering)
            {
                RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
            }

            base.OnStartup(e);

            try
            {
                _initializationService.SetupWindowServices(); // takes the services, desktop and bars laps (cards 407, 449)
            }
            catch (Roda.Common.CorePartFailedException ex) when (EnvironmentHelper.IsAppRunningAsShell)
            {
                // 12 Dec 2026, card 2824: a bar that cannot start. As the shell, Roda ends as "gave up" (not 1, "on
                // purpose"), so the watchdog's rule applies: one more try, then Explorer. Before, this was the error
                // box, whose "Yes" restarted Roda into the same error. Beside Explorer there is no watchdog yet
                // (card 2828), so there the error still goes to the box.
                WriteCrashNote("Start: " + ex.Part, ex.InnerException ?? ex);
                _logger.LogCritical(ex, "Start: {Part} failed; Roda ends so the watchdog can act.", ex.Part);
                Environment.Exit(GaveUpExitCode);
            }

            ShellHelper.SetShellReadyEvent();

            WakeTrace.Start(Dispatcher);   // W10 diagnostic: off unless RODA_WAKE_TRACE=1

            // RodaPE change (2 Dec 2026, card 407): one start-time line, before Windows' login items are run
            // RodaPE change (2 Dec 2026, card 449): laps in the order they run, the bars after the desktop
            _logger.LogInformation("Roda started in {Total} ms (host {Host}, theme {Theme}, services {Services}, desktop {Desktop}, bars {Bars})",
                StartupTimer.TotalMs, StartupTimer.HostMs, StartupTimer.ThemeMs, StartupTimer.ServicesMs, StartupTimer.DesktopMs, StartupTimer.BarsMs);

            // Roda addition (8 Dec 2026, open item 1 fix 2): the start-up work queued on the UI thread (action centre,
            // feature desktops, the first layout and paint) runs after the line above. When the thread first goes idle,
            // one more line gives the time to "ready" and the fine laps behind both lines.
            Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, (Action)(() =>
            {
                Roda.Common.Logging.StartupMarks.Mark("queued work");
                _logger.LogInformation("Roda ready in {Ready} ms; start-up detail: {Detail}",
                    Roda.Common.Logging.StartupMarks.ElapsedMs, Roda.Common.Logging.StartupMarks.TakeDetail());
#if !RODAPE
                SignInStart.MoveRunValue();   // 11 Dec 2026: an earlier Roda's Run value becomes the sign-in task
#endif
            }));

#if !DEBUG
            // login items only necessary if Explorer didn't start them
            bool isRestart = false;

            try
            {
                isRestart = _options.CurrentValue.Restart;
            }
            catch (Exception ex)
            {
                _logger.LogError("Unable to read restart command line option: {Message}", ex.Message); // RodaPE change (card 423): no format-string use of the message
            }

            if (EnvironmentHelper.IsAppRunningAsShell && !isRestart)
            {
                StartupRunner runner = new StartupRunner();
                runner.Run();
            }
#endif
        }

        // RodaPE change (2 Dec 2026, card 430): OnSessionEnding and OnExit both ran the exit routine as async void, so it
        // ran twice, the process could end before it finished, and an error there was reported as a crash. Now it runs
        // once (guarded), synchronously, with a time limit, and an error is logged.
        private int _exitStarted;
        private static readonly TimeSpan ExitTimeout = TimeSpan.FromSeconds(10);

        protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
        {
            base.OnSessionEnding(e);
#if !RODAPE
            SaveQemuMachinesBeforeSessionEnds();
#endif

            GracefullyExit();
        }

#if !RODAPE
        // Roda addition (10 Dec 2026, 2641A): before a sign-out or shutdown, each running QEMU machine is saved to its
        // saved.state, as Save does (2635A), so nothing in it is lost. This runs while Windows asks the programs whether
        // the session may end (WM_QUERYENDSESSION), before any program is ended, so the QEMUs are still there. Windows
        // shows the reason on its "these apps are preventing sign-out" screen, and the sign-out can still be forced.
        private void SaveQemuMachinesBeforeSessionEnds()
        {
            var service = Roda.Machines.MachinesHost.Service;
            if (service == null) return;
            IntPtr hwnd = IntPtr.Zero;
            bool blocked = false;
            try
            {
                var window = System.Linq.Enumerable.FirstOrDefault(System.Linq.Enumerable.OfType<Window>(Windows), w => new WindowInteropHelper(w).Handle != IntPtr.Zero);
                if (window != null) hwnd = new WindowInteropHelper(window).Handle;
                if (hwnd != IntPtr.Zero) blocked = ShutdownBlockReasonCreate(hwnd, Roda.Machines.MachinesText.L("Saving virtual machines before Windows signs out..."));
                var (saved, notSaved) = service.SaveRunningQemuMachines(TimeSpan.FromMinutes(5));
                if (saved > 0 || notSaved.Count > 0)
                {
                    _logger.LogInformation("Session ending: saved {Saved} QEMU machine(s); not saved: {NotSaved}", saved, string.Join(", ", notSaved));
                }
            }
            catch (Exception ex)
            {
                _logger.LogError("Session ending: could not save the QEMU machines: {Message}", ex.Message);
            }
            finally
            {
                if (blocked) ShutdownBlockReasonDestroy(hwnd);
            }
        }

        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private static extern bool ShutdownBlockReasonCreate(IntPtr hWnd, string reason);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool ShutdownBlockReasonDestroy(IntPtr hWnd);
#endif

        protected override void OnExit(ExitEventArgs e)
        {
            if (EnvironmentHelper.IsAppRunningAsShell)
            {
                // WinLogon will automatically launch the local machine shell if AutoRestartShell is enabled and the shell window process exits with code 0.
                // Setting the exit code to 1 indicates that we are shutting down intentionally and do not want the local machine shell to restart
                e.ApplicationExitCode = 1;
            }

            base.OnExit(e);

            GracefullyExit();
        }

        private void GracefullyExit()
        {
            if (Host == null || System.Threading.Interlocked.Exchange(ref _exitStarted, 1) != 0)
                return;

            try
            {
                // StopAsync runs on the thread pool, so nothing in it can wait for this (UI) thread.
                using (var cts = new System.Threading.CancellationTokenSource(ExitTimeout))
                {
                    if (!Task.Run(() => Host.StopAsync(cts.Token)).Wait(ExitTimeout + TimeSpan.FromSeconds(2)))
                        _logger?.LogWarning("Exit: the host did not stop within {Seconds} s; going on.", (int)ExitTimeout.TotalSeconds);
                }
                Host.Dispose();
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "Exit: error while stopping the host.");
            }
        }

        private bool _errorVisible;

        private void Application_DispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            WriteCrashNote("DispatcherUnhandledException", e.Exception);   // RodaPE change: before anything that can FailFast
            Assembly assembly = Assembly.GetExecutingAssembly();
            FileVersionInfo fvi = FileVersionInfo.GetVersionInfo(assembly.Location);
            string version = fvi.FileVersion;

            string inner = "";
            if (e.Exception.InnerException != null)
                inner = "\r\n\r\nInner exception:\r\nMessage: " + e.Exception.InnerException.Message + "\r\nTarget Site: " + e.Exception.InnerException.TargetSite + "\r\n\r\n" + e.Exception.InnerException.StackTrace;

            // RodaPE change (2 Dec 2026, card 440): Roda's name; no "submit a bug report" (there is no Cairo tracker for Roda)
            string msg = "Restart Roda?\r\n\r\nMessage: " + e.Exception.Message + "\r\nTarget Site: " + e.Exception.TargetSite + "\r\nVersion: " + version + "\r\n\r\n" + e.Exception.StackTrace + inner;

            // RodaPE change (2 Dec 2026, card 423): the exception overload (the line gets the stack), and the message is
            // never used as a format string (braces in it broke the line).
            _logger.LogError(e.Exception, "Unhandled exception on the UI thread (version {Version}): {Message}", version, e.Exception.Message);

            string dMsg;

            if (msg.Length > 1000)
                dMsg = msg.Substring(0, 999) + "...";
            else
                dMsg = msg;

            try
            {
                if (!_errorVisible)
                {
                    _errorVisible = true;

                    // RodaPE change (2 Dec 2026, card 421): this copy is only ended (FailFast) when the new copy really
                    // started, and automatic restarts stop after 3 in 60 seconds (a bad display driver restarted every
                    // ~10 s for ever); then the error box is shown instead.
                    bool autoRestart = e.Exception.Message.StartsWith("UCEERR_RENDERTHREADFAILURE");
                    if (autoRestart && !RestartGuard.Allow(_logger))
                        autoRestart = false;

                    // Automatically restart for known render thread failure messages.
                    if (autoRestart)
                    {
                        if (RestartRoda())
                            Environment.FailFast("Automatically restarted Roda due to a render thread failure.");
                        _logger.LogError("Automatic restart after a render thread failure did not start a new copy; this copy keeps running.");
                    }
                    else
                    {
                        if (MessageBox.Show(dMsg, "Roda error",MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
                        {
                            // it's like getting a morning coffee.
                            if (RestartRoda())
                                Environment.FailFast("User restarted Roda due to an exception.");
                            _logger.LogError("Restart after an error did not start a new copy; this copy keeps running.");
                        }
                    }

                    _errorVisible = false;
                }
            }
            catch
            {
                // If this fails we're probably up the creek. Abandon ship!
                ExitRoda();
            }

            e.Handled = true;
        }


        /// <summary>
        /// Compatibility System.Windows.Forms.Application.DoEvents
        /// </summary>
        public static void DoEvents()
        {
            DispatcherFrame frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background,
                new DispatcherOperationCallback(ExitFrame), frame);
            Dispatcher.PushFrame(frame);
        }

        private static object ExitFrame(object f)
        {
            ((DispatcherFrame)f).Continue = false;
            return null;
        }

        /// <summary>Starts a new copy and closes this one. Returns false (and this copy keeps running) when the new copy
        /// could not be started.</summary>
        public bool RestartRoda()
        {
            // RodaPE change (2 Dec 2026, card 421): the real exe path (Environment.ProcessPath) instead of the hard-coded
            // "CairoDesktop.exe"; this copy is closed only when the new one started; a failure is logged, not swallowed.
            string exe = Environment.ProcessPath;
            if (string.IsNullOrEmpty(exe) || !File.Exists(exe))
                exe = Path.Combine(AppContext.BaseDirectory, Path.GetFileName(exe ?? "Roda.exe"));   // card 439A: Roda.exe

            try
            {
                // run the program again
                Process current = new Process();
                current.StartInfo.FileName = exe;
                current.StartInfo.Arguments = "/restart=true";
                current.StartInfo.UseShellExecute = false;
                if (!current.Start())
                {
                    _logger?.LogError("Restart: {Exe} did not start; not closing this copy.", exe);
                    return false;
                }
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "Restart: could not start {Exe}; not closing this copy.", exe);
                return false;
            }

            _logger?.LogInformation("Restart: started {Exe} /restart=true; closing this copy.", exe);

            // close this instance
            ExitRoda();
            return true;
        }

        public void ExitRoda()
        {
            IsShuttingDown = true;
            Host.Services.GetService<ShellManagerService>()?.ShellManager.AppBarManager.SignalGracefulShutdown();

            Dispatcher.Invoke(Shutdown, DispatcherPriority.Normal);
        }

        public void Dispatch(Action action)
        {
            Dispatcher.BeginInvoke(action);
        }
        
        public bool IsShuttingDown { get; private set; }

        public static string StartupPath => Path.GetDirectoryName((Assembly.GetEntryAssembly() ?? Assembly.GetExecutingAssembly()).Location);

        public static Version ProductVersion => (Assembly.GetEntryAssembly() ?? Assembly.GetExecutingAssembly()).GetName().Version;

        // RodaPE change (2 Dec 2026, card 439A): %LOCALAPPDATA%\Roda instead of %LOCALAPPDATA%\Cairo Desktop
        public static string RodaApplicationDataFolder => RodaPaths.DataFolder;

        public static string LogsFolder => RodaPaths.LogsFolder;

        public string AppVersion { get; }

        public IHost Host { get; }

        public List<IShellExtension> Extensions { get; }

        public List<IMenuItem> RodaMenu { get; }

        public List<IMenuItem> Places { get; }

        public List<IMenuBarExtension> MenuBarExtensions { get; }
    }
}