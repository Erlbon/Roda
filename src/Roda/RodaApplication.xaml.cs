using Roda.ActionCentre;
using Roda.Application.Interfaces;
using Roda.Common;
using Roda.Common.Localization;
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
using Roda.Infrastructure.Services;
using ManagedShell.Common.SupportingClasses; // Required for StartupRunner; excluded from debug builds

namespace Roda
{
    public partial class RodaApplication : System.Windows.Application, IRodaApplication
    {
        private readonly ILogger<RodaApplication> _logger;
        private readonly IInitializationService _initializationService;
        private readonly Settings _settings;

        public new static RodaApplication Current => System.Windows.Application.Current as RodaApplication;

        // Parameter-less constructor required for WPF
        public RodaApplication()
        {
        }

        public RodaApplication(IHost host, ILogger<RodaApplication> logger,
            IInitializationService initializationService, Settings settings)
        {
            Host = host;
            _logger = logger;
            _initializationService = initializationService;
            _settings = settings;
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            Roda.ActionCentre.PartList.Main.Reported += PartReported;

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
        }

        // RodaPE change (2 Dec 2026, card 423): rodape-crash.txt is capped at 256 KB (it lives on the PE's RAM disk, and a
        // repeating error appended for ever). When a note would take it past the cap, the file is moved to
        // rodape-crash.old.txt (replacing an older one) and a new file is started; one note is cut at 64 KB.
        private const long CrashNoteMaxBytes = 256 * 1024;
        private const int CrashNoteMaxChars = 64 * 1024;

        private static bool _crashHooksSet;

        /// <summary>RodaPE: hooks AppDomain.UnhandledException and TaskScheduler.UnobservedTaskException to the crash
        /// note. Called first thing in Program.Main; safe to call twice.</summary>
        internal static void HookCrashNotes()
        {
            if (_crashHooksSet) return;
            _crashHooksSet = true;
            AppDomain.CurrentDomain.UnhandledException += (s, a) => WriteCrashNote("AppDomain.UnhandledException", a.ExceptionObject as Exception);
            TaskScheduler.UnobservedTaskException += (s, a) => WriteCrashNote("TaskScheduler.UnobservedTaskException", a.Exception);

            // 12 Dec 2026: an error on a background thread (a pool item, a timer, a thread of Roda's own, an async void
            // off the UI thread) never reached the UI thread's handler: it ended Roda at once, with only the note
            // above. .NET's own hook (since .NET 9) lets Roda keep running; the error is told in the panel like one on
            // the UI thread. Tried on .NET 10: all four kinds come here, and the pool goes on working.
            _mainThreadId = Environment.CurrentManagedThreadId;
            try
            {
                System.Runtime.ExceptionServices.ExceptionHandling.SetUnhandledExceptionHandler(OnBackgroundError);
            }
            catch (InvalidOperationException)
            {
                // a handler is set already: nothing to add
            }
        }

        private static int _mainThreadId;

        /// <summary>True = Roda carries on (the thread that failed ends); false = the error is unhandled, as before.</summary>
        private static bool OnBackgroundError(Exception ex)
        {
            try
            {
                // Not the main thread (an error there before or after the message loop is a failed start or end), and
                // not what threatens Roda or a run of errors: those end Roda as before, the note is written by the
                // hook above, and the watchdog starts Roda again.
                if (Environment.CurrentManagedThreadId == _mainThreadId) return false;
                if (_errorReport.NeedsBox(ex)) return false;

                WriteCrashNote("Background thread (Roda carried on)", ex);

                string running = Environment.StackTrace;
                if (Current is RodaApplication app)
                {
                    app.Dispatcher.BeginInvoke((Action)(() =>
                    {
                        app._logger?.LogError(ex, "Unhandled exception on a background thread (Roda carried on): {Message}", ex.Message);
                        app.TellInPanel(ex, running);
                    }));
                }
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static readonly object _crashNoteLock = new object();

        /// <summary>RodaPE: appends the exception to rodape-crash.txt in Roda's log folder, synchronously, never throws.</summary>
        internal static void WriteCrashNote(string where, Exception ex)
        {
            try
            {
                string dir = RodaPaths.LogsFolder;   // RodaPE change (2 Dec 2026, card 439A): Roda's data folder
                Directory.CreateDirectory(dir);
                string body = ex == null ? "(no exception object)" : Roda.ActionCentre.ErrorReport.HideAccount(ex.ToString());
                if (body.Length > CrashNoteMaxChars) body = body.Substring(0, CrashNoteMaxChars) + " ...(cut)";
                string text = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + where + Environment.NewLine + body + Environment.NewLine + Environment.NewLine;

                string path = Path.Combine(dir, "rodape-crash.txt");
                lock (_crashNoteLock)
                {
                    var existing = new FileInfo(path);
                    if (existing.Exists && existing.Length + text.Length * 2 > CrashNoteMaxBytes)
                        File.Move(path, Path.Combine(dir, "rodape-crash.old.txt"), true);

                    File.AppendAllText(path, text);
                }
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
            Roda.Common.Localization.AccessibleNames.Install();   // 10 Dec 2026 (W2): the words and the tooltips of buttons and menu lines become the names a screen reader speaks
            Roda.Common.IconFrame.InstallKeys();
            Roda.SupportingClasses.OwnerOnlyDialogs.Install();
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

            if (_settings.ForceSoftwareRendering || Roda.Common.SafeMode.On)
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
                Environment.Exit(ExitCodes.GaveUp);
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
                if (Watchdog.ExplorerDidNotCome)   // a message, not an alert: safe mode has no status panel
                    RodaMessage.Show(AutoTranslate.Text("Explorer could not take over the desktop, so Roda is here instead. Your open programs were not closed."),
                        AutoTranslate.Text("Explorer did not take over"), MessageBoxButton.OK, RodaMessageImage.Warning, null, toFront: true);
#endif
            }));

#if !DEBUG
            // login items only necessary if nobody started them in this session, an earlier Roda included
            if (EnvironmentHelper.IsAppRunningAsShell)
            {
                Task.Run(() =>
                {
                    try
                    {
                        StartupOnce.Run(
                            () =>
                            {
                                _logger.LogInformation("Startup programs: started by Roda.");
                                new StartupRunner().Run();
                            },
                            StartStartupFolders);
                    }
                    catch (Exception ex) { _logger.LogError(ex, "Startup programs: not started: {Message}", ex.Message); }   // nobody waits for this task
                });
            }
#endif
        }

#if !DEBUG
        private void StartStartupFolders()
        {
            _logger.LogInformation("Startup programs: the Startup folders by Roda, the rest by Windows.");
            foreach (StartupEntry entry in StartupSnapshot.ReadLive())
            {
                if (entry.IsRegistry || !ShellHelper.IsFileVisible(entry.FilePath)) continue;
                try { Process.Start(new ProcessStartInfo(entry.FilePath) { UseShellExecute = true })?.Dispose(); }
                catch (Exception ex) { _logger.LogWarning("Startup programs: {File} did not start: {Message}", entry.FilePath, ex.Message); }
            }
        }
#endif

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
                (int saved, List<string> notSaved) = (0, null);
                // minutes on this thread, as Windows waits for this message: the watchdog must not end Roda for it
                HangProbe.WaitOnPurpose(() => (saved, notSaved) = service.SaveRunningQemuMachines(TimeSpan.FromMinutes(5)));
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
            if (_gaveUp)
            {
                // 12 Dec 2026: the error handler gave up. Not an end on purpose: with 1 the watchdog stopped and no
                // shell was left. To the watchdog this code is a crash (ExitCodes).
                e.ApplicationExitCode = ExitCodes.GaveUp;
            }
            else
            {
                // WinLogon will automatically launch the local machine shell if AutoRestartShell is enabled and the shell window process exits with code 0.
                // Setting the exit code to 1 indicates that we are shutting down intentionally and do not want the local machine shell to restart
                // A restart is not such an end: the watchdog follows the new copy (card 2821)
                // 15 Dec 2026: also beside Explorer. There the watchdog took the plain 0 of a clean "/quit" or "Exit Roda..." for a
                // crash and started Roda again (roda-watchdog.txt: "ended unexpectedly (exit code 0x00000000)"). A crash never reaches OnExit.
                e.ApplicationExitCode = _restarting ? ExitCodes.Restarting : ExitCodes.Intentional;
            }
            if (!_gaveUp) Program.EndedCleanly();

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
        private bool _gaveUp;
        private bool _restarting;

        // 12 Dec 2026: how this copy ends once the new copy has started after an error. Before, Environment.FailFast:
        // Windows' error reporting could hold the dead copy, and with it Roda's single-instance mutex, longer than
        // the new copy waits for it (10 s); the new copy then ended with "on purpose" and no shell was left. Now the
        // mutex is let go first and the process ends plainly, with a code the watchdog counts as an end after an error
        // (2829) and then watches the new copy. FailFast stays as the last resort, should the plain end hang.
        private static void EndAfterRestart(string why)
        {
            Program.ReleaseSingleInstance();
            new System.Threading.Thread(() =>
            {
                System.Threading.Thread.Sleep(5000);
                Environment.FailFast(why);
            }) { IsBackground = true }.Start();
            Environment.Exit(ExitCodes.RestartedAfterError);
        }

        // 12 Dec 2026 (the owner: "If it is not system threatening, showing the message in the panel is enough"): an
        // error in one part (the screen grabber's picker closing twice) no longer stops Roda for the "Restart Roda?"
        // box. It is logged as before, told in the panel in one plain sentence (2812A), and Roda carries on. The box
        // stays for what threatens Roda itself, for a run of errors that does not stop, and for when the panel is
        // not there to tell it (start-up, RodaPE). The rule is ErrorReport (Roda.ActionCentre).
        private static readonly Roda.ActionCentre.ErrorReport _errorReport = new Roda.ActionCentre.ErrorReport();

        // 2812A (the owner, 12 Dec 2026): the alert is one plain sentence; the technical text is only behind its button,
        // "Show what happened". The button writes this one error to last-error.txt in Roda's log folder and opens it.
        private void ShowWhatHappened(Exception ex, string part, DateTime when)
        {
            try
            {
                Process.Start(new ProcessStartInfo(WriteLastError(ex, part, when)) { UseShellExecute = true });
            }
            catch (Exception inner)
            {
                _logger.LogError(inner, "Show what happened: the error text could not be shown.");
            }
        }

        private string WriteLastError(Exception ex, string part, DateTime when)
        {
            string dir = RodaPaths.LogsFolder;
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, "last-error.txt");
            File.WriteAllText(path, Roda.ActionCentre.ErrorReport.Details(ex, part, ProductVersion?.ToString(), when));
            return path;
        }

        // 2835: the box (no panel to tell it in, a threat to Roda, or a run of errors) holds the same plain sentence, not
        // the message and the stack; the technical text is written to last-error.txt and its place is named, with the
        // account's folder as ~.
        private string ErrorBoxText(Exception ex)
        {
            string part = Roda.ActionCentre.ErrorReport.PartTitle(ex.StackTrace, Environment.StackTrace);
            string text = Roda.Common.Localization.DisplayString.Translate(part) + ".\r\n\r\n"
                + Roda.Common.Localization.DisplayString.Translate("Restart Roda?");
            try
            {
                string path = WriteLastError(ex, part, DateTime.Now);
                text += "\r\n\r\n" + Roda.Common.Localization.DisplayString.Translate("What happened is written in:")
                    + "\r\n" + Roda.ActionCentre.ErrorReport.HideAccount(path);
            }
            catch (Exception inner)
            {
                _logger.LogError(inner, "The error box could not write the error text.");
            }
            return text;
        }

        /// <summary>A part failed (an error nobody caught, or one its guard caught): tell it in the panel, on the UI thread.
        /// A part that was switched off stays off until "Start again" in the alert.</summary>
        private void PartReported(Roda.ActionCentre.Part part, Exception ex, Roda.ActionCentre.PartOutcome outcome)
        {
            Dispatch(() =>
            {
                Roda.ActionCentre.AlertCenter center = Roda.ActionCentre.ActionCentreHost.Instance?.Center;
                if (center == null) return;
                DateTime when = DateTime.Now;
                center.Post(Roda.ActionCentre.ErrorReport.ToAlert(part, outcome,
                    () => ShowWhatHappened(ex, part.ErrorSentence, when), part.StartAgain));
            });
        }

        private bool TellInPanel(Exception ex, string runningStack)
        {
            try
            {
                Roda.ActionCentre.AlertCenter center = Roda.ActionCentre.ActionCentreHost.Instance?.Center;
                if (center == null) return false;

                // The error's own stack, then the code that was running: an error thrown inside WPF names no part.
                // A known part gets it back (2831): it is reset, or switched off when it keeps failing (2832); the
                // alert is posted by PartReported.
                Roda.ActionCentre.Part known = Roda.ActionCentre.PartList.Main.FindByStack(ex.StackTrace, runningStack);
                if (known != null)
                {
                    Roda.ActionCentre.PartList.Main.Report(known, ex);
                    return true;
                }
                string part = Roda.ActionCentre.ErrorReport.PartTitle(ex.StackTrace, runningStack);
                DateTime when = DateTime.Now;
                center.Post(Roda.ActionCentre.ErrorReport.ToAlert(part, () => ShowWhatHappened(ex, part, when)));
                return true;
            }
            catch (Exception inner)
            {
                _logger.LogError(inner, "The error could not be told in the panel; the error box is shown instead.");
                return false;
            }
        }

        private void Application_DispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            WriteCrashNote("DispatcherUnhandledException", e.Exception);   // RodaPE change: before anything that can FailFast
            Assembly assembly = Assembly.GetExecutingAssembly();
            FileVersionInfo fvi = FileVersionInfo.GetVersionInfo(assembly.Location);
            string version = fvi.FileVersion;

            // RodaPE change (2 Dec 2026, card 423): the exception overload (the line gets the stack), and the message is
            // never used as a format string (braces in it broke the line).
            _logger.LogError(e.Exception, "Unhandled exception on the UI thread (version {Version}): {Message}", version, e.Exception.Message);

            if (!_errorVisible && !_errorReport.NeedsBox(e.Exception) && TellInPanel(e.Exception, Environment.StackTrace))
            {
                e.Handled = true;
                return;
            }

            try
            {
                if (!_errorVisible)
                {
                    _errorVisible = true;

                    // RodaPE change (2 Dec 2026, card 421): this copy is only ended (FailFast) when the new copy really
                    // started. Card 2829: the watchdog counts these ends (a second within five minutes starts safe mode,
                    // then Explorer; beside Explorer it stops with one message), so a bad display driver cannot restart
                    // Roda for ever. With no watchdog to count (RodaPE, /noshell) the error box is shown instead.
                    bool autoRestart = e.Exception.Message.StartsWith("UCEERR_RENDERTHREADFAILURE");
#if RODAPE
                    autoRestart = false;
#else
                    if (autoRestart && !Watchdog.IsWatching)
                        autoRestart = false;
#endif

                    // Automatically restart for known render thread failure messages.
                    if (autoRestart)
                    {
                        // 3013A (13 Dec 2026): no software-rendering tick any more; Roda draws without the graphics
                        // card from the restart on, as the drawing failed with it
                        if (!_settings.ForceSoftwareRendering)
                        {
                            _settings.ForceSoftwareRendering = true;
                            _logger.LogWarning("Drawing failed on the graphics card; Roda draws in software from now on.");
                        }
                        if (RestartRoda(afterError: true))
                            EndAfterRestart("Automatically restarted Roda due to a render thread failure.");
                        _logger.LogError("Automatic restart after a render thread failure did not start a new copy; this copy keeps running.");
                    }
                    else
                    {
                        if (MessageBox.Show(ErrorBoxText(e.Exception), "Roda error", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
                        {
                            // it's like getting a morning coffee.
                            if (RestartRoda(afterError: true))
                                EndAfterRestart("User restarted Roda due to an exception.");
                            _logger.LogError("Restart after an error did not start a new copy; this copy keeps running.");
                        }
                    }

                    _errorVisible = false;
                }
            }
            catch
            {
                // If this fails we're probably up the creek. Abandon ship!
                // 12 Dec 2026: with the "gave up" code, so the watchdog starts Roda (or Explorer) again; and when even
                // the tidy end fails, the process ends with that code anyway.
                _gaveUp = true;
                try
                {
                    ExitRoda();
                }
                catch
                {
                    Environment.Exit(ExitCodes.GaveUp);
                }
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
        public bool RestartRoda() => RestartRoda(afterError: false);

        /// <summary>The new copy is told it follows an error (3057A), and says so in the panel.</summary>
        private bool RestartRoda(bool afterError)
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
                current.StartInfo.Arguments = afterError ? "/restart=true " + Program.AfterErrorArgument : "/restart=true";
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
            _restarting = true;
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