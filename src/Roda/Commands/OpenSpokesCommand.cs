using Roda.Application.Interfaces;
using Roda.Application.Structs;
using Roda.Common.Localization;
using System.Collections.Generic;

namespace Roda.Commands
{
    /// <summary>
    /// Roda addition (10 Dec 2026, 2621A): "Spokes..." in the Roda menu opens Settings at the Spokes page, where Roda's
    /// parts are added, updated and removed. It does not look on GitHub by itself (card 411). Desktop build only.
    /// </summary>
    public class OpenSpokesCommand : IRodaCommand
    {
        public IRodaCommandInfo Info => _info;

        private readonly OpenSpokesCommandInfo _info = new OpenSpokesCommandInfo();
        private readonly ISettingsUIService _settingsUIService;

        public OpenSpokesCommand(ISettingsUIService settingsUIService)
        {
            _settingsUIService = settingsUIService;
        }

        public bool Execute(params (string name, object value)[] parameters)
        {
            _settingsUIService?.Show("spokes");
            return _settingsUIService != null;
        }
    }

    public class OpenSpokesCommandInfo : IRodaCommandInfo
    {
        public string Identifier => "OpenSpokes";

        public string Description => "Opens Roda settings at Spokes, where Roda's parts are added, updated and removed.";

        public string Label => DisplayString.Translate("Spokes...");

        public bool IsAvailable => true;

        public IReadOnlyCollection<RodaCommandParameter> Parameters => null;
    }
}
