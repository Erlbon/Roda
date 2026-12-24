using Roda.Application.Interfaces;
using Roda.Application.Structs;
using Roda.Common.Localization;
using Roda.Infrastructure.ObjectModel;
using Roda.MenuBar.Services;
using System.Collections.Generic;

namespace Roda.MenuBar.Commands
{
    public class ToggleRodaMenuCommand : IRodaCommand
    {
        public IRodaCommandInfo Info => _info;

        private readonly MenuBarWindowService _windowService;
        private readonly ToggleRodaMenuCommandInfo _info = new ToggleRodaMenuCommandInfo();

        public ToggleRodaMenuCommand(IEnumerable<IWindowService> windowServices)
        {
            foreach (var windowService in windowServices)
            {
                if (windowService is MenuBarWindowService menuBarWindowService)
                {
                    _windowService = menuBarWindowService;
                }
            }
        }

        public bool Execute(params (string name, object value)[] parameters)
        {
            if (_windowService == null)
            {
                return false;
            }

            MenuBar menuBar = _windowService.BarForKey(bar => true);
            if (menuBar == null) return false;
            menuBar.ToggleRodaMenu();
            return true;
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
