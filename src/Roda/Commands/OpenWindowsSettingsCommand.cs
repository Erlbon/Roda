using Roda.Application.Interfaces;
using Roda.Application.Structs;
using Roda.Common.Localization;
using ManagedShell.Common.Helpers;
using System.Collections.Generic;

namespace Roda.Commands
{
    public class OpenWindowsSettingsCommand : IRodaCommand
    {
        public IRodaCommandInfo Info => _info;

        private readonly OpenWindowsSettingsCommandInfo _info = new OpenWindowsSettingsCommandInfo();

        public bool Execute(params (string name, object value)[] parameters)
        {
            return ShellHelper.StartProcess("ms-settings://");
        }
    }

    public class OpenWindowsSettingsCommandInfo : IRodaCommandInfo
    {
        public string Identifier => "OpenWindowsSettings";

        public string Description => "Opens the Windows Settings app.";

        public string Label => DisplayString.sRodaMenu_WindowsSettings;

        public bool IsAvailable => EnvironmentHelper.IsWindows10OrBetter && !EnvironmentHelper.IsAppRunningAsShell;

        public IReadOnlyCollection<RodaCommandParameter> Parameters => null;
    }
}
