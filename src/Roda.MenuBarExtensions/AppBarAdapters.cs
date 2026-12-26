// Roda addition (new file, 6 Dec 2026, 1798A-1800A). Licensed under the Apache License 2.0.
// The app bar's link to Roda: its pin and its room in the settings file. Desktop build only.

#if !RODAPE
using Roda.Common;
using Roda.ActionCentre;

namespace Roda.MenuBarExtensions
{
    internal sealed class AppBarSettingsAdapter : IAppBarOptions
    {
        private readonly Settings _settings;

        public AppBarSettingsAdapter(Settings settings) => _settings = settings;

        public bool Pinned
        {
            get => _settings.AppBarPinned;
            set => _settings.AppBarPinned = value;
        }

        // Roda addition (10 Dec 2026, 2662A)
        public string Room
        {
            get => _settings.AppBarRoom;
            set => _settings.AppBarRoom = value;
        }
    }
}
#endif
