using System;
using System.Collections.Generic;
using System.Windows.Controls;

namespace Roda.ActionCentre
{
    /// <summary>
    /// Roda addition (7 Dec 2026, 1960C, 1964B): what the feature desktops tell the bars, without the bars knowing the
    /// feature desktops. A feature desktop's screen gets no action-centre or app-bar strip (1964B); the menu bar's
    /// right-click menu gets "Make this screen a feature desktop" (1960C). Set by the shell extension that starts the
    /// feature desktops; empty in RodaPE.
    /// </summary>
    public static class ScreenRoles
    {
        /// <summary>True when the screen (device name, "\\.\DISPLAY2") is a feature desktop now.</summary>
        public static Func<string, bool> IsFeatureScreen { get; set; }

        /// <summary>Adds the screen's feature-desktop entries to a right-click menu.</summary>
        public static Action<ItemsControl, string> FillScreenMenu { get; set; }

        /// <summary>3931: adds one screen's room choices (the kinds to make it, or its room's own menu) to a menu; the
        /// device name says which screen. The room button on the screen's line in the desktop button's list opens it.</summary>
        public static Action<ItemsControl, string> FillRooms { get; set; }

        /// <summary>2353A: for one of Windows' desktops (its id), the kind of the room it is, or null; and why it cannot be a
        /// room, or null.</summary>
        public static Func<Guid, (string Room, string Blocked)> DesktopRoom { get; set; }

        /// <summary>Adds the room choices of one of Windows' desktops to a menu: the room button on the desktop's row.</summary>
        public static Action<ItemsControl, Guid> FillDesktopRooms { get; set; }

        /// <summary>Every connected screen: its device name, Windows' number for it, and whether it is the main one.</summary>
        public static Func<IReadOnlyList<(string Device, int Number, bool Main)>> Screens { get; set; }

        /// <summary>Docks the feature desktops' own bars again (2164A): a menu bar that opens on a feature screen after
        /// them would otherwise sit under the feature bar instead of above it.</summary>
        public static Action RedockFeatureBars { get; set; }

        /// <summary>Raised when a screen became or stopped being a feature desktop.</summary>
        public static event EventHandler Changed;

        public static bool IsFeature(string deviceName)
        {
            try { return IsFeatureScreen?.Invoke(deviceName) == true; }
            catch (Exception ex)
            {
                ManagedShell.Common.Logging.ShellLogger.Warning("Feature desktops: could not tell whether " + deviceName + " is a feature screen: " + ex.Message);
                return false;
            }
        }

        /// <summary>2245B (7 Dec 2026): the bars on a games screen step aside while a game is in front (true) and come
        /// back (false). The device name says which screen; the menu bar of that screen hides or shows itself.</summary>
        public static event Action<string, bool> BarsAside;

        private static readonly HashSet<string> Aside = new HashSet<string>();

        /// <summary>The bars of this screen have stepped aside for a game.</summary>
        public static bool AreBarsAside(string deviceName) => Aside.Contains(deviceName);

        public static void RaiseBarsAside(string deviceName, bool aside)
        {
            if (aside) Aside.Add(deviceName);
            else Aside.Remove(deviceName);
            try { BarsAside?.Invoke(deviceName, aside); }
            catch (Exception ex) { ManagedShell.Common.Logging.ShellLogger.Warning("Feature desktops: bars aside on " + deviceName + ": " + ex.Message); }
        }

        public static void RaiseChanged()
        {
            ManagedShell.Common.Logging.ShellLogger.Info("Feature desktops: the feature screens changed; the edge strips are made again");
            Changed?.Invoke(null, EventArgs.Empty);
        }
    }
}
