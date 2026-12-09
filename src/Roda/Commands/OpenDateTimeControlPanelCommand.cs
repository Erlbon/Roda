using Roda.Application.Interfaces;
using Roda.Application.Structs;
using Roda.Common.Localization;
using ManagedShell.Common.Helpers;
using System.Collections.Generic;

namespace Roda.Commands
{
    public class OpenDateTimeControlPanelCommand : IRodaCommand
    {
        public IRodaCommandInfo Info => _info;

        private readonly OpenDateTimeControlPanelCommandInfo _info = new OpenDateTimeControlPanelCommandInfo();

        public bool Execute(params (string name, object value)[] parameters)
        {
            return ShellHelper.StartProcess("timedate.cpl");
        }
    }

    public class OpenDateTimeControlPanelCommandInfo : IRodaCommandInfo
    {
        public string Identifier => "OpenDateTimeControlPanel";

        public string Description => "Opens the Date & Time control panel.";

        public string Label => DisplayString.sMenuBar_OpenDateTimeSettings;

        public bool IsAvailable => true;

        public IReadOnlyCollection<RodaCommandParameter> Parameters => null;
    }
}
