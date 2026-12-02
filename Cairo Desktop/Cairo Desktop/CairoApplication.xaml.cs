using CairoDesktop.Application.Interfaces;
using CairoDesktop.Common;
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
using CairoDesktop.Infrastructure.Options;
using CairoDesktop.Infrastructure.Services;
using ManagedShell.Common.SupportingClasses; // Required for StartupRunner; excluded from debug builds
using Microsoft.Extensions.Options; // Required for StartupRunner; excluded from debug builds

namespace CairoDesktop
{
    public partial class CairoApplication : System.Windows.Application, ICairoApplication
    {
        private readonly ILogger<CairoApplication> _logger;
        private readonly IOptionsMonitor<CommandLineOptions> _options;
        private readonly IInitializationService _initializationService;
        private readonly Settings _settings;

        public new static CairoApplication Current => System.Windows.Application.Current as CairoApplication;

        // Parameter-less constructor required for WPF
        public CairoApplication()
        {
        }

        public CairoApplication(IHost host, ILogger<CairoApplication> logger,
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

            CairoMenu = new List<IMenuItem>();
            Places = new List<IMenuItem>();
            MenuBarExtensions = new List<IMenuBarExtension>();

            AppVersion = ProductVersion.ToString();

            // RodaPE change (1 Dec 2026): a crash that ends the process (the keyboard list took the whole shell down in
            // the PE with nothing in the log) leaves a note written at once, next to Cairo's own logs.
            AppDomain.CurrentDomain.UnhandledException += (s, a) => WriteCrashNote("AppDomain.UnhandledException", a.ExceptionObject as Exception);

            InitializeComponent();
            _settings = settings;
        }

        /// <summary>RodaPE: appends the exception to rodape-crash.txt in Cairo's log folder, synchronously, never throws.</summary>
        internal static void WriteCrashNote(string where, Exception ex)
        {
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Cairo Desktop", "Logs");
                Directory.CreateDirectory(dir);
                string text = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + where + "\r\n" + (ex == null ? "(no exception object)" : ex.ToString()) + "\r\n\r\n";
                File.AppendAllText(Path.Combine(dir, "rodape-crash.txt"), text);
            }
            catch
            {
            }
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            // Initialize current shell information here, since it won't be accurate if we wait until after we create our own windows
            _initializationService.SetIsCairoRunningAsShell();

            Host.Start();

            _initializationService.WriteApplicationDebugInfoToConsole(productVersion: ProductVersion);

            _initializationService.LoadExtensions();
            _initializationService.LoadCommands();
            StartupTimer.HostMs = StartupTimer.Lap(); // RodaPE change (2 Dec 2026, card 407)

            _initializationService.SetTheme();
            StartupTimer.ThemeMs = StartupTimer.Lap(); // RodaPE change (2 Dec 2026, card 407)

            if (_settings.ForceSoftwareRendering)
            {
                RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
            }

            base.OnStartup(e);

            _initializationService.SetupWindowServices(); // takes the bars and desktop laps (card 407)

            ShellHelper.SetShellReadyEvent();

            // RodaPE change (2 Dec 2026, card 407): one start-time line, before Windows' login items are run
            _logger.LogInformation("Roda started in {Total} ms (host {Host}, theme {Theme}, bars {Bars}, desktop {Desktop})",
                StartupTimer.TotalMs, StartupTimer.HostMs, StartupTimer.ThemeMs, StartupTimer.BarsMs, StartupTimer.DesktopMs);

#if !DEBUG
            // login items only necessary if Explorer didn't start them
            bool isRestart = false;

            try
            {
                isRestart = _options.CurrentValue.Restart;
            }
            catch (Exception ex)
            {
                _logger.LogError($"Unable to read restart command line option: {ex.Message}");
            }

            if (EnvironmentHelper.IsAppRunningAsShell && !isRestart)
            {
                StartupRunner runner = new StartupRunner();
                runner.Run();
            }
#endif
        }

        protected override async void OnSessionEnding(SessionEndingCancelEventArgs e)
        {
            base.OnSessionEnding(e);

            await GracefullyExit();
        }

        protected override async void OnExit(ExitEventArgs e)
        {
            if (EnvironmentHelper.IsAppRunningAsShell)
            {
                // WinLogon will automatically launch the local machine shell if AutoRestartShell is enabled and the shell window process exits with code 0.
                // Setting the exit code to 1 indicates that we are shutting down intentionally and do not want the local machine shell to restart
                e.ApplicationExitCode = 1;
            }

            base.OnExit(e);

            await GracefullyExit();
        }

        private async Task GracefullyExit()
        {
            if (Host != null)
            {
                await Host.StopAsync();
                Host.Dispose();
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

            string msg = "Would you like to restart Cairo?\r\n\r\nPlease submit a bug report with a screenshot of this error. Thanks! \r\nMessage: " + e.Exception.Message + "\r\nTarget Site: " + e.Exception.TargetSite + "\r\nVersion: " + version + "\r\n\r\n" + e.Exception.StackTrace + inner;

            _logger.LogError(msg, e.Exception);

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

                    // Automatically restart for known render thread failure messages.
                    if (e.Exception.Message.StartsWith("UCEERR_RENDERTHREADFAILURE"))
                    {
                        RestartCairo();
                        Environment.FailFast("Automatically restarted Cairo due to a render thread failure.");
                    }
                    else
                    {
                        if (MessageBox.Show(dMsg, "Cairo Desktop Error", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
                        {
                            // it's like getting a morning coffee.
                            RestartCairo();
                            Environment.FailFast("User restarted Cairo due to an exception.");
                        }
                    }

                    _errorVisible = false;
                }
            }
            catch
            {
                // If this fails we're probably up the creek. Abandon ship!
                ExitCairo();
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

        public void RestartCairo()
        {
            try
            {
                // run the program again
                Process current = new Process();
                current.StartInfo.FileName = AppDomain.CurrentDomain.BaseDirectory + "CairoDesktop.exe";
                current.StartInfo.Arguments = "/restart=true";
                current.Start();

                // close this instance
                ExitCairo();
            }
            catch
            { }
        }

        public void ExitCairo()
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

        public static string CairoApplicationDataFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Cairo Desktop");

        public static string LogsFolder => Path.Combine(CairoApplicationDataFolder, "Logs");

        public string AppVersion { get; }

        public IHost Host { get; }

        public List<IShellExtension> Extensions { get; }

        public List<IMenuItem> CairoMenu { get; }

        public List<IMenuItem> Places { get; }

        public List<IMenuBarExtension> MenuBarExtensions { get; }
    }
}