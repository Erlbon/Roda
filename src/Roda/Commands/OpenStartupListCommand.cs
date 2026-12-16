using Roda.ActionCentre;
using Roda.Application.Interfaces;
using Roda.Application.Structs;
using Roda.Common;
using Roda.Common.Localization;
using System.Collections.Generic;

namespace Roda.Commands
{
    /// <summary>
    /// Roda addition (16 Dec 2026, 3210A): "Startup programs..." in the Roda menu: the list of what starts by itself,
    /// from Spoke-Vigil. Also opened by the "Open the list" button on the alerts. Desktop build only.
    /// </summary>
    public class OpenStartupListCommand : IRodaCommand
    {
        public IRodaCommandInfo Info => _info;

        private readonly OpenStartupListCommandInfo _info = new OpenStartupListCommandInfo();

        public OpenStartupListCommand()
        {
            StartupList.Open = StartupWindow.ShowOne;
        }

        public bool Execute(params (string name, object value)[] parameters)
        {
            StartupWindow.ShowOne();
            return true;
        }
    }

    public class OpenStartupListCommandInfo : IRodaCommandInfo
    {
        public string Identifier => "OpenStartupList";

        public string Description => "Opens the list of what starts by itself.";

        public string Label => AutoTranslate.Text("Startup programs...");

        public bool IsAvailable => true;

        public IReadOnlyCollection<RodaCommandParameter> Parameters => null;
    }
}
