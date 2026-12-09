using Roda.Application.Interfaces;
using Roda.Application.Structs;
using Roda.Common.Localization;
using ManagedShell.Common.Helpers;
using System.Collections.Generic;

namespace Roda.Commands
{
    public class SleepCommand : IRodaCommand
    {
        public IRodaCommandInfo Info => _info;

        private readonly SleepCommandInfo _info = new SleepCommandInfo();

        public bool Execute(params (string name, object value)[] parameters)
        {
            PowerHelper.Sleep();

            return true;
        }
    }

    public class SleepCommandInfo : IRodaCommandInfo
    {
        public string Identifier => "Sleep";

        public string Description => "Puts the system to sleep.";

        public string Label => DisplayString.sRodaMenu_Sleep;

        public bool IsAvailable => PowerHelper.CanSleep();

        public IReadOnlyCollection<RodaCommandParameter> Parameters => null;
    }
}
