using CairoDesktop.Common;
using Roda.ActionCentre;

namespace CairoDesktop.MenuBarExtensions
{
    /// <summary>Roda change (5 Dec 2026, 1760A, 1763): keeps the action centre's pin and do-not-disturb switch in Roda's settings file.</summary>
    internal sealed class ActionCentreSettingsAdapter : IActionCentreOptions
    {
        private readonly Settings _settings;

        public ActionCentreSettingsAdapter(Settings settings)
        {
            _settings = settings;
        }

        public bool Pinned
        {
            get => _settings.ActionCentrePinned;
            set => _settings.ActionCentrePinned = value;
        }

        public bool DoNotDisturb
        {
            get => _settings.ActionCentreDoNotDisturb;
            set => _settings.ActionCentreDoNotDisturb = value;
        }
    }
}
