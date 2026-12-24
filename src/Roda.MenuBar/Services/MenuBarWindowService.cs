using Roda.AppGrabber;
using Roda.Application.Interfaces;
using Roda.Common;
using Roda.Common.Helpers;
using Roda.Infrastructure.ObjectModel;
using Roda.Infrastructure.Services;
using ManagedShell.AppBar;
using Microsoft.Extensions.Hosting;
using System;
using System.Linq;

namespace Roda.MenuBar.Services
{
    public class MenuBarWindowService : AppBarWindowService
    {
        private readonly IAppGrabber _appGrabber;
        private readonly ISettingsUIService _settingsUiService;
        private readonly IApplicationUpdateService _updateService;
        private readonly ICommandService _commandService;
        private readonly IHost _host;

        public MenuBarWindowService(IRodaApplication rodaApplication, IHost host, AppBarEventService appBarEventService, ShellManagerService shellManagerService, IWindowManager windowManager, IAppGrabber appGrabber, IApplicationUpdateService updateService, ISettingsUIService settingsUiService, ICommandService commandService, Settings settings) : base(rodaApplication, appBarEventService, shellManagerService, windowManager, settings)
        {
            _appGrabber = appGrabber;
            _settingsUiService = settingsUiService;
            _updateService = updateService;
            _commandService = commandService;
            _host = host;

            EnableMultiMon = _settings.EnableMenuBarMultiMon;
            EnableService = _settings.EnableMenuBar;
            Roda.ActionCentre.ScreenRoles.Changed += ScreenRoles_Changed;
        }

        public override void Dispose()
        {
            Roda.ActionCentre.ScreenRoles.Changed -= ScreenRoles_Changed;
            base.Dispose();
        }

        // Roda addition (7 Dec 2026, 2164A): a screen that becomes a feature desktop gets its short menu bar, and loses
        // it again when it stops being one (unless its own mode keeps a bar there)
        private void ScreenRoles_Changed(object sender, EventArgs e) =>
            System.Windows.Application.Current?.Dispatcher.BeginInvoke(new Action(ApplyScreenModes));

        private bool Wanted(AppBarScreen screen) =>
            MenuBarScreenModes.ModeFor(_settings.MenuBarScreenModes, screen.DeviceName, screen.Primary, _settings.EnableMenuBarMultiMon) != MenuBarScreenMode.Off
            || Roda.ActionCentre.ScreenRoles.IsFeature(screen.DeviceName);   // 2164A: a feature screen always has its short bar

        protected override void HandleSettingChange(string setting)
        {
            switch (setting)
            {
                case "EnableMenuBar":
                    HandleEnableServiceChanged(_settings.EnableMenuBar);
                    break;
                case "EnableMenuBarMultiMon":
                case nameof(Settings.MenuBarScreenModes):
                    // Roda change (6 Dec 2026, 1905C): open or close each screen's bar by its mode
                    EnableMultiMon = _settings.EnableMenuBarMultiMon;
                    ApplyScreenModes();
                    break;
            }
        }

        // Roda addition (6 Dec 2026, 1905C): the main screen always has a bar; another screen has one unless its mode
        // (MenuBarScreenModes, picked on the drawing of the screens) is Off. A short bar is drawn by MenuBar itself.
        protected override bool WantsScreen(AppBarScreen screen)
        {
            if (WindowFor(screen.DeviceName) != null) return false;
            return Wanted(screen);
        }

        protected override bool HasWindowsPerScreen => EnableMultiMon || Windows.Count > 1;

        /// <summary>The bar on which a key opens a menu: the pointer's screen's, else the main screen's, else any that has the menu.</summary>
        internal MenuBar BarForKey(Func<MenuBar, bool> hasMenu) =>
            Windows.Cast<MenuBar>().Where(hasMenu)
                .OrderByDescending(bar => CursorHelper.IsCursorOnScreen(bar.Screen)).ThenByDescending(bar => bar.Screen.Primary)
                .FirstOrDefault();

        private RodaAppBarWindow WindowFor(string deviceName)
        {
            foreach (var window in Windows)
            {
                if (window.Screen != null && window.Screen.DeviceName == deviceName) return window;
            }
            return null;
        }

        private void ApplyScreenModes()
        {
            if (!EnableService) return;
            foreach (AppBarScreen screen in _windowManager.ScreenState)
            {
                bool wanted = Wanted(screen);
                bool open = WindowFor(screen.DeviceName) != null;
                if (wanted && !open) HandleScreenAdded(screen);
                else if (!wanted && open) CloseScreenWindow(screen.DeviceName);
            }
        }

        protected override void OpenWindow(AppBarScreen screen)
        {
            Roda.Common.Logging.StartupMarks.Mark("before menu bar");   // Roda addition (8 Dec 2026): fine start-up laps
            MenuBar newMenuBar = new MenuBar(_rodaApplication, _appBarEventService, _shellManager, _windowManager, _host, _appGrabber, _updateService, _settingsUiService, _commandService, _settings, screen, _settings.MenuBarEdge, _settings.EnableMenuBarAutoHide ? AppBarMode.AutoHide : AppBarMode.Normal);
            Roda.Common.Logging.StartupMarks.Mark("menu bar made");
            Windows.Add(newMenuBar);
            newMenuBar.Show();
            Roda.Common.Logging.StartupMarks.Mark("menu bar shown");

            // 2164A: on a feature screen the feature bar must sit under the menu bar, so it docks again after this one
            if (Roda.ActionCentre.ScreenRoles.IsFeature(screen.DeviceName) && Roda.ActionCentre.ScreenRoles.RedockFeatureBars != null)
                newMenuBar.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, Roda.ActionCentre.ScreenRoles.RedockFeatureBars);
        }
    }
}
