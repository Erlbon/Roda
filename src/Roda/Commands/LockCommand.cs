using Roda.Application.Interfaces;
using Roda.Application.Structs;
using Roda.Common.Localization;
using ManagedShell.Common.Helpers;
using System.Collections.Generic;

namespace Roda.Commands
{
    public class LockCommand : IRodaCommand
    {
        public IRodaCommandInfo Info => _info;

        private readonly LockCommandInfo _info = new LockCommandInfo();

        public bool Execute(params (string name, object value)[] parameters)
        {
            ShellHelper.Lock();

            return true;
        }
    }

    public class LockCommandInfo : IRodaCommandInfo
    {
        public string Identifier => "Lock";

        public string Description => "Locks the workstation.";

        public string Label => DisplayString.sRodaMenu_Lock;

        public bool IsAvailable => true;

        public IReadOnlyCollection<RodaCommandParameter> Parameters => null;
    }
}
