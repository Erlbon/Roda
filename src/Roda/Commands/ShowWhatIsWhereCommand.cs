using Roda.Application.Interfaces;
using Roda.Application.Structs;
using Roda.Common;
using Roda.Common.Localization;
using System.Collections.Generic;

namespace Roda.Commands
{
    /// <summary>
    /// Roda addition (6 Dec 2026, 2012): "What is where..." in the Roda menu: the picture of Roda's screen with a number
    /// on each part, and the keys. Desktop build only (with the first run).
    /// </summary>
    public class ShowWhatIsWhereCommand : IRodaCommand
    {
        public IRodaCommandInfo Info => _info;

        private readonly ShowWhatIsWhereCommandInfo _info = new ShowWhatIsWhereCommandInfo();
        private readonly Settings _settings;

        public ShowWhatIsWhereCommand(Settings settings)
        {
            _settings = settings;
        }

        public bool Execute(params (string name, object value)[] parameters)
        {
            WhatIsWhere.ShowOne(_settings);
            return true;
        }
    }

    public class ShowWhatIsWhereCommandInfo : IRodaCommandInfo
    {
        public string Identifier => "ShowWhatIsWhere";

        public string Description => "Shows what is where in Roda, and Roda's keys.";

        public string Label => DisplayString.sRodaMenu_WhatIsWhere;

        public bool IsAvailable => true;

        public IReadOnlyCollection<RodaCommandParameter> Parameters => null;
    }
}
