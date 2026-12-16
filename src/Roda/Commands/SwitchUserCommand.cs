using Roda.Application.Interfaces;
using Roda.Application.Structs;
using Roda.Common;
using Roda.Common.Localization;
using System.Collections.Generic;

namespace Roda.Commands
{
    public class SwitchUserCommand : IRodaCommand
    {
        public IRodaCommandInfo Info => _info;

        private readonly SwitchUserCommandInfo _info = new SwitchUserCommandInfo();

        public bool Execute(params (string name, object value)[] parameters)
        {
            SystemPower.SwitchUser();

            return true;
        }
    }

    public class SwitchUserCommandInfo : IRodaCommandInfo
    {
        public string Identifier => "SwitchUser";

        public string Description => "Goes to the sign-in screen so someone else can sign in; this session stays open.";

        public string Label => DisplayString.sRodaMenu_SwitchUser;

        public bool IsAvailable => true;

        public IReadOnlyCollection<RodaCommandParameter> Parameters => null;
    }
}
