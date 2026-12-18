using Roda.Application.Interfaces;
using Roda.Application.Structs;
using Roda.Common;
using Roda.Common.Localization;
using System.Collections.Generic;

namespace Roda.Commands
{
    public class RestartCommand : IRodaCommand
    {
        public IRodaCommandInfo Info => _info;

        private readonly RestartCommandInfo _info = new RestartCommandInfo();

        public bool Execute(params (string name, object value)[] parameters)
        {
            Roda.ActionCentre.PowerCountdown.Restart();

            return true;
        }
    }

    public class RestartCommandInfo : IRodaCommandInfo
    {
        public string Identifier => "Restart";

        public string Description => "Opens a dialog prompting to restart the system.";

        public string Label => DisplayString.sRodaMenu_Restart;

        public bool IsAvailable => true;

        public IReadOnlyCollection<RodaCommandParameter> Parameters => null;
    }
}
