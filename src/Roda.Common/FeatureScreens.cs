using System;

namespace Roda.Common
{
    /// <summary>
    /// Roda addition (7 Dec 2026, 1960C, 2167B, 2169A, 2192A): what Roda's desktop needs from the feature desktops,
    /// without knowing them (the same idea as Roda.ActionCentre.ScreenRoles for the bars). Set by the shell extension
    /// that starts the feature desktops; empty in RodaPE, where none of this is used.
    /// </summary>
    public static class FeatureScreens
    {
        /// <summary>Roda's desktop window, once it exists: the feature wallpaper sits just above it (2192A).</summary>
        public static IntPtr DesktopWindow { get; set; }

        /// <summary>True when the point (screen pixels) lies on a feature desktop's screen.</summary>
        public static Func<int, int, bool> IsFeatureScreenAt { get; set; }

        /// <summary>Opens the menu "Make this screen a feature desktop" with its kinds at the point (2167B).</summary>
        public static Action<int, int> OpenMakeMenuAt { get; set; }

        /// <summary>Opens the feature desktop's own menu (as "Media ▾" on its bar) at the point (2169A).</summary>
        public static Action<int, int> OpenDesktopMenuAt { get; set; }

        /// <summary>4390A: the window of the room this window is in, for a room that is a window; zero for none. The window bar shows
        /// one button for the room and none for its programs.</summary>
        public static Func<IntPtr, IntPtr> RoomWindowOf { get; set; }

        /// <summary>1927A: the device name of the screen that has the media room's bar, null while there is none. A player
        /// without a window counts for it.</summary>
        public static string MediaScreen { get; set; }

        /// <summary>True when the feature desktops run (not in RodaPE, and started).</summary>
        public static bool Available => OpenMakeMenuAt != null;
    }
}
