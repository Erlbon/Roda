using Roda.Application.Interfaces;
using Roda.Application.Structs;
using Roda.Common;
using Roda.Common.Localization;
using Roda.Infrastructure.ObjectModel;
using Roda.MenuBar.Services;
using System.Collections.Generic;
using Roda.Common.Helpers;

namespace Roda.MenuBar.Commands
{
    public class ToggleRodaMenuCommand : IRodaCommand
    {
        public IRodaCommandInfo Info => _info;

        private readonly Settings _settings;
        private readonly MenuBarWindowService _windowService;
        private readonly ToggleRodaMenuCommandInfo _info = new ToggleRodaMenuCommandInfo();

        public ToggleRodaMenuCommand(IEnumerable<IWindowService> windowServices, Settings settings)
        {
            foreach (var windowService in windowServices)
            {
                if (windowService is MenuBarWindowService menuBarWindowService)
                {
                    _windowService = menuBarWindowService;
                }
            }

            _settings = settings;
        }

        public bool Execute(params (string name, object value)[] parameters)
        {
            if (_windowService == null)
            {
                return false;
            }

            foreach (MenuBar menuBar in _windowService.Windows)
            {
                if (!_settings.EnableMenuBarMultiMon || CursorHelper.IsCursorOnScreen(menuBar.Screen))
                {
                    menuBar.ToggleRodaMenu();
                    return true;
                }
            }

            return false;
        }
    }

    public class ToggleRodaMenuCommandInfo : IRodaCommandInfo
    {
        public string Identifier => "ToggleRodaMenu";

        public string Description => "Toggles the Roda menu.";

        public string Label => DisplayString.sCommand_ToggleRodaMenu;

        public bool IsAvailable => true;

        public IReadOnlyCollection<RodaCommandParameter> Parameters => null;
    }
}
