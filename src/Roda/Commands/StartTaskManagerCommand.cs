using Roda.Application.Interfaces;
using Roda.Application.Structs;
using Roda.Common.Localization;
using ManagedShell.Common.Helpers;
using System.Collections.Generic;

namespace Roda.Commands
{
    public class StartTaskManagerCommand : IRodaCommand
    {
        public IRodaCommandInfo Info => _info;

        private readonly StartTaskManagerCommandInfo _info = new StartTaskManagerCommandInfo();

        public bool Execute(params (string name, object value)[] parameters)
        {
            ShellHelper.StartTaskManager();
            return true;
        }
    }

    public class StartTaskManagerCommandInfo : IRodaCommandInfo
    {
        public string Identifier => "StartTaskManager";

        public string Description => "Starts Task Manager.";

        public string Label => DisplayString.sRodaMenu_TaskManager;

        public bool IsAvailable => true;

        public IReadOnlyCollection<RodaCommandParameter> Parameters => null;
    }
}
