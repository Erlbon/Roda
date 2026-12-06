using Roda.AppGrabber;
using Roda.Application.Interfaces;
using Roda.Common;
using Roda.Infrastructure.ObjectModel;
using Roda.Infrastructure.Services;
using ManagedShell.AppBar;
using Microsoft.Extensions.Hosting;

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
        }

        protected override void HandleSettingChange(string setting)
        {
            switch (setting)
            {
                case "EnableMenuBar":
                    HandleEnableServiceChanged(_settings.EnableMenuBar);
                    break;
                case "EnableMenuBarMultiMon":
                    HandleEnableMultiMonChanged(_settings.EnableMenuBarMultiMon);
                    break;
            }
        }

        protected override void OpenWindow(AppBarScreen screen)
        {
            MenuBar newMenuBar = new MenuBar(_rodaApplication, _appBarEventService, _shellManager, _windowManager, _host, _appGrabber, _updateService, _settingsUiService, _commandService, _settings, screen, _settings.MenuBarEdge, _settings.EnableMenuBarAutoHide ? AppBarMode.AutoHide : AppBarMode.Normal);
            Windows.Add(newMenuBar);
            newMenuBar.Show();
        }
    }
}
