using Roda.Application.Interfaces;
using Roda.Application.Structs;
using Roda.Common.Localization;
using ManagedShell.Common.Helpers;
using System.Collections.Generic;

namespace Roda.Commands
{
    public class OpenDisplayControlPanelCommand : IRodaCommand
    {
        public IRodaCommandInfo Info => _info;

        private readonly OpenDisplayControlPanelCommandInfo _info = new OpenDisplayControlPanelCommandInfo();

        public bool Execute(params (string name, object value)[] parameters)
        {
            return ShellHelper.StartProcess("Rundll32.exe", "shell32.dll,Control_RunDLL desk.cpl,,3");
        }
    }

    public class OpenDisplayControlPanelCommandInfo : IRodaCommandInfo
    {
        public string Identifier => "OpenDisplayControlPanel";

        public string Description => "Opens the Display control panel.";

        public string Label => DisplayString.sDesktop_DisplaySettings;

        public bool IsAvailable => !EnvironmentHelper.IsWindows10OrBetter || Roda.Common.WindowsAppsHost.SettingsCanOpen;

        public IReadOnlyCollection<RodaCommandParameter> Parameters => null;
    }
}
