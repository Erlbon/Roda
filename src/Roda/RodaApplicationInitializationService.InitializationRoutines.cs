using Roda.Application.Interfaces;
using Roda.Infrastructure.ObjectModel;
using Roda.Infrastructure.Options;
using ManagedShell.Common.Helpers;
using ManagedShell.Interop;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System;

namespace Roda
{
    public class RodaApplicationInitializationService : IInitializationService
    {
        private readonly IHost _host;
        private readonly ILogger<RodaApplicationInitializationService> _logger;
        private readonly IOptionsMonitor<CommandLineOptions> _options;
        private readonly IThemeService _themeService;

        public RodaApplicationInitializationService(
            IHost host,
            ILogger<RodaApplicationInitializationService> logger,
            IOptionsMonitor<CommandLineOptions> options,
            IThemeService themeService)
        {
            _host = host;
            _logger = logger;
            _options = options;
            _themeService = themeService;
        }

        void IInitializationService.SetIsRodaRunningAsShell()
        {
            bool forceNoShell = false;
            bool forceShell = false;

            try
            {
                forceNoShell = _options.CurrentValue.NoShell;
                forceShell = _options.CurrentValue.Shell;
            }
            catch (Exception e)
            {
                _logger.LogError($"Unable to read shell command line options: {e.Message}");
            }

            // check if there is an existing shell window. If not, we will assume the role of shell.
            EnvironmentHelper.IsAppRunningAsShell = (NativeMethods.GetShellWindow() == IntPtr.Zero && !forceNoShell) || forceShell;
        }

        void IInitializationService.LoadCommands()
        {
            try
            {
                var commandService = _host.Services.GetService<ICommandService>();
                commandService?.Start();
            }
            catch (Exception ex)
            {
                _logger.LogError($"Unable to start command service due to exception in {ex.TargetSite?.Module}: {ex.Message}");
            }
        }

        void IInitializationService.LoadExtensions()
        {
            try
            {
                var pluginService = _host.Services.GetService<IExtensionService>();
                pluginService?.Start();
            }
            catch (Exception ex)
            {
                _logger.LogError($"Unable to start extension service due to exception in {ex.TargetSite?.Module}: {ex.Message}");
            }
        }

        void IInitializationService.WriteApplicationDebugInfoToConsole(Version productVersion)
        {
            _logger.LogInformation($"Version: {productVersion}");
            _logger.LogInformation($"Operating System: {EnvironmentHelper.WindowsProductName} {Environment.OSVersion.Version}");
            _logger.LogInformation($"Processor Type: {(IntPtr.Size == 8 || EnvironmentHelper.IsWow64 ? 64 : 32)}-bit");
            _logger.LogInformation($"Running As: {IntPtr.Size * 8}-bit Process");
            _logger.LogInformation($"Configured as shell: {EnvironmentHelper.IsAppConfiguredAsShell}");
            _logger.LogInformation($"Running as shell: {EnvironmentHelper.IsAppRunningAsShell}");
        }

        void IInitializationService.SetTheme()
        {
            _themeService.SetThemeFromSettings();
        }

        void IInitializationService.SetupWindowServices()
        {
            // 12 Dec 2026, card 2824: each step in its own guard (Roda.Common.StartSteps). The bars are core: a failure
            // stops the start with a CorePartFailedException, which RodaApplication.OnStartup turns into the "gave
            // up" end when Roda is the shell. The desktop is optional: a failure is logged, the desktop is left off
            // (DesktopManager.Initialize tidies up after itself) and the bars still come up. A bar on a screen other
            // than the main one is guarded where it opens (AppBarWindowService.HandleScreenAdded).
            var steps = new Roda.Common.StartSteps((part, ex) =>
                _logger.LogError(ex, "Start: {Part} failed: {Message}", part, ex.Message));

            steps.Core("the bars' services", () =>
            {
                foreach (var service in _host.Services.GetServices<IWindowService>())
                {
                    service.Register();
                }
            });
            StartupTimer.ServicesMs = StartupTimer.Lap(); // RodaPE change (2 Dec 2026, cards 407, 449)
            Roda.Common.Logging.StartupMarks.Mark("services");   // Roda addition (8 Dec 2026): fine laps

            if (Roda.Common.SafeMode.On)
            {
                _logger.LogInformation("Start: safe mode, the desktop is left off.");
            }
            else if (!steps.Optional("the desktop", () => _host.Services.GetService<IDesktopManager>()?.Initialize()))
            {
                _logger.LogWarning("Start: the desktop is left off for this run.");
            }
            StartupTimer.DesktopMs = StartupTimer.Lap(); // RodaPE change (2 Dec 2026, cards 407, 449)
            Roda.Common.Logging.StartupMarks.Mark("desktop");

            steps.Core("the bars", () => _host.Services.GetService<IWindowManager>()?.InitialSetup()); // opens the bars on each screen
            StartupTimer.BarsMs = StartupTimer.Lap(); // RodaPE change (2 Dec 2026, card 449)
            Roda.Common.Logging.StartupMarks.Mark("bars (rest)");
        }
    }
}