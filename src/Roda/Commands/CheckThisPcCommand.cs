using Roda.ActionCentre;
using Roda.Application.Interfaces;
using Roda.Application.Structs;
using Roda.Common.Localization;
using System.Collections.Generic;

namespace Roda.Commands
{
    /// <summary>
    /// Roda addition (13 Dec 2026, 2503C): "Check this PC" runs Spoke-Vigil's live checks and posts the results
    /// in the status panel. Desktop build only.
    /// </summary>
    public class CheckThisPcCommand : IRodaCommand
    {
        public IRodaCommandInfo Info => _info;

        private readonly CheckThisPcCommandInfo _info = new CheckThisPcCommandInfo();
        private readonly ISettingsUIService _settingsUIService;

        public CheckThisPcCommand(ISettingsUIService settingsUIService)
        {
            _settingsUIService = settingsUIService;
        }

        public bool Execute(params (string name, object value)[] parameters)
        {
            var host = ActionCentreHost.Instance;
            if (host == null) return false;
            host.OpenPanel();
            VigilRunnerBridge.RunCheckThisPc(host.Center, () => _settingsUIService?.Show("spokes"));
            return true;
        }
    }

    public class CheckThisPcCommandInfo : IRodaCommandInfo
    {
        public string Identifier => "CheckThisPc";

        public string Description => "Runs Spoke-Vigil checks on this PC and shows the results in the status panel.";

        public string Label => DisplayString.Translate("Check this PC");

        public bool IsAvailable => true;

        public IReadOnlyCollection<RodaCommandParameter> Parameters => null;
    }
}
