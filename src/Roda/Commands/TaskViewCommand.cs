using Roda.Application.Interfaces;
using Roda.Application.Structs;
using Roda.Common.Localization;
using ManagedShell.Common.Helpers;
using System.Collections.Generic;

namespace Roda.Commands
{
    public class TaskViewCommand : IRodaCommand
    {
        public IRodaCommandInfo Info => _info;

        private readonly TaskViewCommandInfo _info = new TaskViewCommandInfo();

        public bool Execute(params (string name, object value)[] parameters)
        {
            ShellHelper.ShowWindowSwitcher();
            return true;
        }
    }

    public class TaskViewCommandInfo : IRodaCommandInfo
    {
        public string Identifier => "TaskView";

        public string Description => "Shows the Windows Task View.";

        public string Label => DisplayString.sTaskbar_TaskView;

        public bool IsAvailable => EnvironmentHelper.IsWindows10OrBetter && !EnvironmentHelper.IsAppRunningAsShell;

        public IReadOnlyCollection<RodaCommandParameter> Parameters => null;
    }
}
