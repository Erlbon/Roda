using Roda.Application.Interfaces;
using Roda.Application.Structs;
using Roda.Common.Localization;
using ManagedShell.Common.Helpers;
using System.Collections.Generic;

namespace Roda.Commands
{
    public class OpenProgramsControlPanelCommand : IRodaCommand
    {
        public IRodaCommandInfo Info => _info;

        private readonly OpenProgramsControlPanelCommandInfo _info = new OpenProgramsControlPanelCommandInfo();

        public bool Execute(params (string name, object value)[] parameters)
        {
            return ShellHelper.StartProcess("appwiz.cpl");
        }
    }

    public class OpenProgramsControlPanelCommandInfo : IRodaCommandInfo
    {
        public string Identifier => "OpenProgramsControlPanel";

        public string Description => "Opens the Programs control panel.";

        public string Label => DisplayString.sProgramsMenu_UninstallAProgram;

        public bool IsAvailable => true;

        public IReadOnlyCollection<RodaCommandParameter> Parameters => null;
    }
}
