using Roda.Application.Interfaces;
using Roda.Application.Structs;
using Roda.Common.Localization;
using System.Collections.Generic;

namespace Roda.Commands
{
    /// <summary>
    /// Roda addition (7 Dec 2026, 2315C): "Check for updates" in the Roda menu opens Settings at the Updates section,
    /// where the two buttons are. It does not look by itself (card 411). Desktop build only. (Cairo's command of the
    /// same name, which started WinSparkle, was deleted with card 411.)
    /// </summary>
    public class CheckForUpdatesCommand : IRodaCommand
    {
        public IRodaCommandInfo Info => _info;

        private readonly CheckForUpdatesCommandInfo _info = new CheckForUpdatesCommandInfo();
        private readonly ISettingsUIService _settingsUIService;

        public CheckForUpdatesCommand(ISettingsUIService settingsUIService)
        {
            _settingsUIService = settingsUIService;
        }

        public bool Execute(params (string name, object value)[] parameters)
        {
            _settingsUIService?.Show("updates");
            return _settingsUIService != null;
        }
    }

    public class CheckForUpdatesCommandInfo : IRodaCommandInfo
    {
        public string Identifier => "CheckForUpdates";

        public string Description => "Opens Roda Settings at Updates, with the buttons that look for and install a newer Roda.";

        public string Label => DisplayString.sRodaMenu_CheckForUpdates;

        public bool IsAvailable => true;

        public IReadOnlyCollection<RodaCommandParameter> Parameters => null;
    }
}
