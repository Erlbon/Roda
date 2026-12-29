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
#if !RODAPE
            Roda.MenuBar.Spokes.SpokeManager.RunningQuestion = SomeRoomHost.RunningQuestion;
            Roda.MenuBar.Spokes.SpokeManager.StopRunning = SomeRoomHost.StopForChangeAsync;
            Roda.MenuBar.Spokes.SpokeManager.AddPart = id =>
                System.Windows.Application.Current?.Dispatcher.BeginInvoke(new System.Action(() =>
                {
                    Show("spokes:" + id);
                    // Windows leaves the window behind the others when the key was pressed in another program (4272A)
                    Roda.FeatureDesktops.Tabs.FocusGuard.Restore(new System.Windows.Interop.WindowInteropHelper(SettingsUi).Handle);
                    _ = SettingsUi.AddSpoke(id);
                }));
            Roda.MenuBar.Spokes.SpokeManager.AddParts = ids =>
                System.Windows.Application.Current?.Dispatcher.BeginInvoke(new System.Action(() => { Show("spokes:" + ids[0]); _ = SettingsUi.AddSpokes(ids); }));
            Roda.MenuBar.Spokes.SpokeManager.CheckForUpdates = () => Roda.Updates.UpdateLook.LookAsync(_settings);
            Roda.MenuBar.Spokes.SpokeManager.ShowUpdater = () =>
                System.Windows.Application.Current?.Dispatcher.BeginInvoke(new System.Action(() => Roda.Updates.UpdateWindow.ShowSingle(_settings)));
#endif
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
            // 3010A (13 Dec 2026): a part's settings open as a card beside the mouse, from the part's right-click; the five
            // pages open in Roda settings itself
            System.Func<SettingsUI, System.Windows.Controls.TabItem> part = PartPage(tabIdentifier);
            if (part != null)
            {
                ShowCard(part);
                return;
            }

            Show();

            // Roda addition (10 Dec 2026, 2621A 2671A): "spokes" or "spokes:<part>", Roda and its parts at that part
            if (tabIdentifier != null && (tabIdentifier == "spokes" || tabIdentifier.StartsWith("spokes:")))
            {
                SettingsUi.ShowSpokes(tabIdentifier.Length > 7 ? tabIdentifier.Substring(7) : null);
                return;
            }

            switch (tabIdentifier)
            {
                case "updates": // Roda addition (7 Dec 2026, 2315C): the Roda menu's "Roda x is ready" (3024A)
                    SettingsUi.ShowUpdates();
                    break;
                case "updates:check": // the "Check for updates" button beside the logo in the Roda menu
                    SettingsUi.ShowUpdates();
                    SettingsUi.CheckUpdatesNow();
                    break;
                case "ai": // Roda addition (7 Dec 2026, 2140A): the AI page (hidden in RodaPE)
                    if (SettingsUi.TabAi.Visibility == System.Windows.Visibility.Visible) SettingsUi.TabAi.IsSelected = true;
                    break;
                case "keys":
                    SettingsUi.TabKeys.IsSelected = true;
                    break;
                case "starting":
                    SettingsUi.TabStarting.IsSelected = true;
                    break;
            }
        }

        /// <summary>The part page an identifier names, or null for one of the five pages.</summary>
        private static System.Func<SettingsUI, System.Windows.Controls.TabItem> PartPage(string tabIdentifier)
        {
            switch (tabIdentifier)
            {
                case "menubar": return ui => ui.TabMenuBar;                 // 1900B: the bar's right-click
                case "statuspanel": return ui => ui.TabStatusPanel;         // the clock window's "All clock settings"
                case "desktop": return ui => ui.TabDesktop;                 // the desktop's right-click
                case "wallpaper": return ui => ui.TabWallpaper;             // 1850B: Personalize on the desktop's right-click
                case "infostamp": return ui => ui.TabInfoStamp;             // the stamp's right-click
                case "featuredesktops": return ui => ui.TabFeatureDesktops; // 2169A: a room's menu
                case "windowbar": return ui => ui.TabWindowBar;
                case "rodamenu": return ui => ui.TabRodaMenu;
                case "screengrabber": return ui => ui.TabScreenGrabber;
                case "clipboard": return ui => ui.TabClipboard;
                case "notificationarea": return ui => ui.TabNotificationArea;
                case "chathistory": return ui => ui.TabHistoryKey;          // "Chat history..." in Garrio's Settings
                default: return null;
            }
        }

        private SettingsUI _card;

        /// <summary>One part's page alone, in a window of its own beside the mouse. One card at a time; Roda settings
        /// itself stays as it is.</summary>
        private void ShowCard(System.Func<SettingsUI, System.Windows.Controls.TabItem> part)
        {
            _card?.Close();
            var card = new SettingsUI(_rodaApplication, this, _shellManager, _updateService, _appGrabber, _themeService, _commandService, _settings);
            System.Windows.Controls.TabItem tab = part(card);
            if (tab == null)   // a page this build or this PC does not make (Rooms without rooms)
            {
                card.Close();
                Show();
                return;
            }
            _card = card;
            card.Closed += (s, e) => { if (_card == s) _card = null; };
            card.ShowAsCard(tab);
        }
    }
}
