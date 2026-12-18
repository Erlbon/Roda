using Roda.Application.Interfaces;
using Roda.Application.Structs;
using Roda.Common;
using Roda.Common.Localization;
using System.Collections.Generic;

namespace Roda.Commands
{
    public class ShutDownCommand : IRodaCommand
    {
        public IRodaCommandInfo Info => _info;

        private readonly ShutDownCommandInfo _info = new ShutDownCommandInfo();

        public bool Execute(params (string name, object value)[] parameters)
        {
            Roda.ActionCentre.PowerCountdown.ShutDown();

            return true;
        }
    }

    public class ShutDownCommandInfo : IRodaCommandInfo
    {
        public string Identifier => "ShutDown";

        public string Description => "Opens a dialog prompting to shut down the system.";

        public string Label => DisplayString.sRodaMenu_ShutDown;

        public bool IsAvailable => true;

        public IReadOnlyCollection<RodaCommandParameter> Parameters => null;
    }
}
