using Roda.Application.Interfaces;
using Roda.Application.Structs;
using Roda.Common;
using Roda.Common.Localization;
using System.Collections.Generic;

namespace Roda.Commands
{
    public class LogOffCommand : IRodaCommand
    {
        public IRodaCommandInfo Info => _info;

        private readonly LogOffCommandInfo _info = new LogOffCommandInfo();

        public bool Execute(params (string name, object value)[] parameters)
        {
            Roda.ActionCentre.PowerCountdown.SignOut();

            return true;
        }
    }

    public class LogOffCommandInfo : IRodaCommandInfo
    {
        public string Identifier => "LogOff";

        public string Description => "Opens a dialog prompting the user to log off.";

        public string Label => DisplayString.sRodaMenu_LogOff;

        public bool IsAvailable => true;

        public IReadOnlyCollection<RodaCommandParameter> Parameters => null;
    }
}
