using Roda.Application.Interfaces;
using Roda.Application.Structs;
using Roda.Common.Localization;
using Roda.Common;
using System.Collections.Generic;

namespace Roda.Commands
{
    public class SleepCommand : IRodaCommand
    {
        public IRodaCommandInfo Info => _info;

        private readonly SleepCommandInfo _info = new SleepCommandInfo();

        public bool Execute(params (string name, object value)[] parameters)
        {
            // Roda change (12 Dec 2026, MSJW): when Windows cannot sleep, say why and offer hibernation
            Roda.ActionCentre.PowerCountdown.Sleep();

            return true;
        }
    }

    public class SleepCommandInfo : IRodaCommandInfo
    {
        public string Identifier => "Sleep";

        public string Description => "Puts the system to sleep.";

        public string Label => DisplayString.sRodaMenu_Sleep;

        // Roda change (12 Dec 2026): always available, so a click reaches SleepOrExplain instead of doing nothing
        public bool IsAvailable => true;

        public IReadOnlyCollection<RodaCommandParameter> Parameters => null;
    }
}
