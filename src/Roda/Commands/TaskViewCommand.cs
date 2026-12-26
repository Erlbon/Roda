using Roda.Application.Interfaces;
using Roda.Application.Structs;
using Roda.Common;
using Roda.Common.Localization;
using ManagedShell.Common.Helpers;
using System.Collections.Generic;
using System.Linq;

namespace Roda.Commands
{
    public class TaskViewCommand : IRodaCommand
    {
        public IRodaCommandInfo Info => _info;

        private readonly TaskViewCommandInfo _info = new TaskViewCommandInfo();

        public bool Execute(params (string name, object value)[] parameters)
        {
#if !RODAPE
            // 25 Dec 2026, 4321A: as the shell Windows' own does not appear. "Screen" (a device name): the desktop button that was used
            if (EnvironmentHelper.IsAppRunningAsShell)
            {
                Roda.MenuBar.MenuBar.ToggleOverview(parameters.FirstOrDefault(p => p.name == "Screen").value as string);
                return true;
            }
#endif
            ShellHelper.ShowWindowSwitcher();
            return true;
        }
    }

    public class TaskViewCommandInfo : IRodaCommandInfo
    {
        public string Identifier => "TaskView";

        public string Description => "Shows your windows and desktops.";

        public string Label => DisplayString.sTaskbar_TaskView;

        public bool IsAvailable => EnvironmentHelper.IsWindows10OrBetter && !(RodaShellRole.IsPE && EnvironmentHelper.IsAppRunningAsShell);

        public IReadOnlyCollection<RodaCommandParameter> Parameters => null;
    }
}
