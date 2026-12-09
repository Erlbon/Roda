using Roda.Application.Interfaces;
using Roda.Application.Structs;
using Roda.Common.Localization;
using System.Collections.Generic;

namespace Roda.Commands
{
    public class OpenRodaSettingsCommand : IRodaCommand
    {
        public IRodaCommandInfo Info => _info;

        private readonly ISettingsUIService _settingsUIService;
        private readonly OpenRodaSettingsCommandInfo _info = new OpenRodaSettingsCommandInfo();

        public OpenRodaSettingsCommand(ISettingsUIService settingsUIService)
        {
            _settingsUIService = settingsUIService;
            _info.IsAvailable = _settingsUIService != null;
        }

        public bool Execute(params (string name, object value)[] parameters)
        {
            string tabIdentifier = null;

            foreach (var parameter in parameters)
            {
                switch (parameter.name)
                {
                    case "TabIdentifier":
                        if (parameter.value is string _tabIdentifier)
                        {
                            tabIdentifier = _tabIdentifier;
                        }
                        break;
                }
            }

            if (tabIdentifier != null)
            {
                _settingsUIService?.Show(tabIdentifier);
            }
            else
            {
                _settingsUIService?.Show();
            }

            return _settingsUIService != null;
        }
    }

    public class OpenRodaSettingsCommandInfo : IRodaCommandInfo
    {
        public string Identifier => "OpenRodaSettings";

        public string Description => "Opens the Roda settings window.";

        public string Label => DisplayString.sRodaMenu_RodaSettings;

        private bool _isAvailable;
        public bool IsAvailable
        {
            get => _isAvailable;
            internal set
            {
                _isAvailable = value;
            }
        }

        private List<RodaCommandParameter> _parameters = new List<RodaCommandParameter>()
        {
            new RodaCommandParameter {
                Name = "TabIdentifier",
                Description = "Settings tab to open",
                IsRequired = false
            }
        };

        public IReadOnlyCollection<RodaCommandParameter> Parameters => _parameters;
    }
}
