// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
using ManagedShell.Common.Helpers;

namespace CairoDesktop.Common
{
    /// <summary>
    /// Roda change (3 Dec 2026, Erlend: "the win key does not do anything in Roda"; 861A): what Roda takes on as the shell.
    /// In RodaPE, Windows PE has a shell window of its own before Roda starts, so Cairo's "running as shell" test
    /// (no shell window yet) says no (VM log 3 Dec: "Running as shell: False") and every Win shortcut stayed off.
    /// Roda is the only desktop there, so the PE build owns the Win shortcuts without switching on all of shell mode.
    /// </summary>
    public static class RodaShellRole
    {
#if RODAPE
        public const bool IsPE = true;
#else
        public const bool IsPE = false;
#endif

        /// <summary>True when Roda registers the Win key and the Win+letter shortcuts.</summary>
        public static bool OwnsWinKeys => EnvironmentHelper.IsAppRunningAsShell || IsPE;

        /// <summary>
        /// True when the menu bar shows Roda's file search box. In the PE always (861A): the old setting was turned off
        /// for the Windows Search box, and a stick's saved settings would keep that "off" for the new box.
        /// </summary>
        public static bool FileSearchOn(Settings settings) => IsPE || (settings != null && settings.EnableMenuExtraSearch);

        /// <summary>
        /// Roda change (4 Dec 2026, 1179B): true when the menu bar shows the network item. In the PE always (the rescue
        /// stick needs it, and a stick's saved settings must not turn it off); on the desktop by the Settings tick.
        /// </summary>
        public static bool NetworkItemOn(Settings settings) => IsPE || (settings != null && settings.EnableMenuExtraNetwork);
    }
}
