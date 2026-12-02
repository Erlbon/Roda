// Roda addition (2 Dec 2026)
// Card 411: Roda has no online updater. This do-nothing update service replaces Cairo's WinSparkle one,
// which started at every boot aimed at upstream Cairo's feed. IsAvailable is false, so the settings
// window hides its auto-update checkbox.
using CairoDesktop.Application.Interfaces;

namespace CairoDesktop.Infrastructure.Services
{
    public class NoUpdateService : IApplicationUpdateService
    {
        public bool AutomaticUpdatesEnabled
        {
            get => false;
            set { }
        }

        public bool IsAvailable => false;

        public void CheckForUpdates()
        {
        }
    }
}
