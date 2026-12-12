using System;
using ManagedShell.WindowsTray;

namespace Roda.Common
{
    /// <summary>
    /// Roda addition (12 Dec 2026, 1761): Windows' own volume, network and battery icons in the menu bar's tray are
    /// doubles when Roda shows its own item for the same thing (in the menu bar or the status panel). 1761: each sits in
    /// one place, never both, so Windows' copy is hidden while Roda's is there.
    /// </summary>
    public static class TrayDoubles
    {
        /// <summary>What Roda itself shows now. Each is true when Roda has its own item, wherever it sits.</summary>
        public readonly struct RodaItems
        {
            public RodaItems(bool volume, bool network, bool battery)
            {
                Volume = volume;
                Network = network;
                Battery = battery;
            }

            public bool Volume { get; }
            public bool Network { get; }
            public bool Battery { get; }
        }

        /// <summary>True when the tray icon with this GUID is Windows' copy of an item Roda shows itself.</summary>
        public static bool IsDouble(string guid, RodaItems roda)
        {
            if (string.IsNullOrEmpty(guid)) return false;
            if (Same(guid, NotificationArea.VOLUME_GUID)) return roda.Volume;
            if (Same(guid, NotificationArea.NETWORK_GUID)) return roda.Network;
            if (Same(guid, NotificationArea.POWER_GUID)) return roda.Battery;
            return false;
        }

        /// <summary>
        /// What Roda shows, from the settings. With the status panel on, volume is always somewhere (panel or menu bar),
        /// Wi-Fi is in the panel or, moved to the menu bar, there while its "Network" tick is on, and the battery is there
        /// on a PC that has one. With the panel off, the menu bar's own items decide; the old menu-bar volume item needs
        /// Windows 10 or later. The PE build is left as it was.
        /// </summary>
        public static RodaItems FromSettings(Settings s, bool wifiInMenuBar, bool hasBattery, bool windows10OrBetter)
        {
            if (s == null || RodaShellRole.IsPE) return new RodaItems(false, false, false);
            bool networkTick = RodaShellRole.NetworkItemOn(s);
            if (s.EnableMenuExtraActionCenter) return new RodaItems(true, !wifiInMenuBar || networkTick, hasBattery);
            return new RodaItems(s.EnableMenuExtraVolume && windows10OrBetter, networkTick, false);
        }

        /// <summary>The settings that change <see cref="FromSettings"/>.</summary>
        public static bool Affects(string propertyName) =>
            propertyName == nameof(Settings.EnableMenuExtraActionCenter) ||
            propertyName == nameof(Settings.EnableMenuExtraVolume) ||
            propertyName == nameof(Settings.EnableMenuExtraNetwork) ||
            propertyName == nameof(Settings.ActionCentrePlacements);

        private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }
}
