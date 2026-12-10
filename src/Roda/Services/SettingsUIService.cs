using Roda.AppGrabber;
using Roda.Application.Interfaces;
using Roda.Common;
using Roda.Infrastructure.Services;

namespace Roda.Services
{
    public class SettingsUIService : ISettingsUIService
    {
        private readonly IAppGrabber _appGrabber;
        private readonly IRodaApplication _rodaApplication;
        private readonly ICommandService _commandService;
        private readonly ShellManagerService _shellManager;
        private readonly IThemeService _themeService;
        private readonly IApplicationUpdateService _updateService;
        private readonly Settings _settings;

        internal SettingsUI SettingsUi;
        
        public SettingsUIService(IRodaApplication rodaApplication, IAppGrabber appGrabber, IApplicationUpdateService updateService,
            ShellManagerService shellManager, IThemeService themeService, ICommandService commandService, Settings settings)
        {
            _appGrabber = appGrabber;
            _rodaApplication = rodaApplication;
            _commandService = commandService;
            _shellManager = shellManager;
            _themeService = themeService;
            _updateService = updateService;
            _settings = settings;

            // Roda addition (10 Dec 2026, 2671A): "Get Roda's QEMU..." (and later "Get it...", 2628A) opens the Spokes page
            Roda.MenuBar.Spokes.SpokeManager.ShowPage = id =>
                System.Windows.Application.Current?.Dispatcher.BeginInvoke(new System.Action(() => Show("spokes:" + id)));
        }
        
        public void Show()
        {
            // Roda change (4 Dec 2026, VM round boot 1: Settings opened but never drew): every step is logged, so a
            // window that freezes again names the step it stopped in (Roda's log, copied off the stick by rlog.cmd).
            ManagedShell.Common.Logging.ShellLogger.Info("Settings: opening");
            if (SettingsUi == null)
            {
                SettingsUi = new SettingsUI(_rodaApplication, this, _shellManager, _updateService, _appGrabber, _themeService, _commandService, _settings);
            }

            SettingsUi.Show();
            ManagedShell.Common.Logging.ShellLogger.Info("Settings: shown");
            SettingsUi.Activate();
        }

        public void Show(string tabIdentifier)
        {
            // Eventually extensions should be able to add their own tab to the settings window. To show their tab, they pass their extension GUID here.

            Show();

            // Roda addition (10 Dec 2026, 2621A 2671A): "spokes" or "spokes:<part>", the Spokes page at that part
            if (tabIdentifier != null && (tabIdentifier == "spokes" || tabIdentifier.StartsWith("spokes:")))
            {
                SettingsUi.ShowSpokes(tabIdentifier.Length > 7 ? tabIdentifier.Substring(7) : null);
                return;
            }

            switch (tabIdentifier)
            {
                case "desktop":
                    SettingsUi.TabDesktop.IsSelected = true;
                    break;
                case "menubar": // Roda addition (6 Dec 2026, 1900B): "Menu bar settings..." on the bar's right-click
                    SettingsUi.TabMenuBar.IsSelected = true;
                    break;
                case "statuspanel": // Roda addition (9 Dec 2026): the Status panel page
                    if (SettingsUi.TabStatusPanel != null) SettingsUi.TabStatusPanel.IsSelected = true;
                    break;
                case "featuredesktops": // Roda addition (7 Dec 2026, 2169A): "Feature desktops in Settings..." on a feature desktop's menu
                    if (SettingsUi.TabFeatureDesktops != null) SettingsUi.TabFeatureDesktops.IsSelected = true;
                    break;
                case "updates": // Roda addition (7 Dec 2026, 2315C): the Roda menu's "Check for updates"
                    SettingsUi.ShowUpdates();
                    break;
                case "ai": // Roda addition (7 Dec 2026, 2140A): the AI page (hidden in RodaPE)
                    if (SettingsUi.TabAi.Visibility == System.Windows.Visibility.Visible) SettingsUi.TabAi.IsSelected = true;
                    break;
            }
        }
    }
}