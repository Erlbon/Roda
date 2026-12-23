using Roda.Application.Interfaces;
using Roda.Application.Structs;
using Roda.Common.Localization;
using System.Collections.Generic;

namespace Roda.Commands
{
    /// <summary>
    /// Roda addition (22 Dec 2026, 3986A 3988A): Roda's power-user menu (Windows' Win+X list). Opened by Win+X, a right-click
    /// on the Roda menu button, and "Power tools" in the Roda menu's Tools box.
    /// </summary>
    public class ShowPowerToolsCommand : IRodaCommand
    {
        public IRodaCommandInfo Info => _info;

        private readonly ShowPowerToolsCommandInfo _info = new ShowPowerToolsCommandInfo();

        public bool Execute(params (string name, object value)[] parameters)
        {
            if (Roda.MenuBar.MenuBar.OpenPowerToolsOnPrimary == null) return false;
            Roda.MenuBar.MenuBar.OpenPowerToolsOnPrimary();
            return true;
        }
    }

    public class ShowPowerToolsCommandInfo : IRodaCommandInfo
    {
        public string Identifier => "ShowPowerTools";

        public string Description => "Opens the power tools menu: command lines, system settings, management consoles.";

        public string Label => AutoTranslate.Text("Power tools");

        public bool IsAvailable => true;

        public IReadOnlyCollection<RodaCommandParameter> Parameters => null;
    }
}
