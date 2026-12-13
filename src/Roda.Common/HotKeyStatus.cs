using System;
using System.Collections.Generic;

namespace Roda.Common
{
    /// <summary>
    /// Roda addition (6 Dec 2026, 1906A): what each of Roda's keys came to when it was registered, so the Keys list on
    /// the Menu Bar page can show "taken" for a key that Windows or another program already holds.
    /// </summary>
    public static class HotKeyStatus
    {
        public const string RodaMenu = "RodaMenu";
        public const string Calendar = "Calendar";
        public const string Search = "Search";
        public const string CentreSearch = "CentreSearch";   // Roda addition (11 Dec 2026, 1629B): Alt+Space
        public const string ActionCentre = "ActionCentre";
        public const string SettingsMenu = "SettingsMenu";   // Roda addition (7 Dec 2026, 2040A)
        public const string DesktopList = "DesktopList";     // Roda addition (7 Dec 2026, 2198B)
        public const string GoToDesktop = "GoToDesktop";
        public const string MoveWindowDesktop = "MoveWindowDesktop";
        public const string SendToAi = "SendToAi";   // Roda addition (7 Dec 2026, 2135A): Shift+Print Screen
        public const string Clipboard = "Clipboard"; // Roda addition (13 Dec 2026, 1643A, 2921A): Win+V clipboard history

        private static readonly Dictionary<string, bool> _taken = new Dictionary<string, bool>();

        public static event EventHandler Changed;

        /// <summary>Records a registration: hotKey null means the key is off or empty (not taken).</summary>
        public static void Report(string name, HotKey hotKey)
        {
            bool taken = hotKey != null && !hotKey.IsRegistered;
            lock (_taken)
            {
                _taken[name] = taken;
            }
            Changed?.Invoke(null, EventArgs.Empty);
        }

        /// <summary>Records a group of keys (2198B's "go to 1-9", the move pair): taken when any of them is.</summary>
        public static void ReportTaken(string name, bool taken)
        {
            lock (_taken)
            {
                _taken[name] = taken;
            }
            Changed?.Invoke(null, EventArgs.Empty);
        }

        public static bool IsTaken(string name)
        {
            lock (_taken)
            {
                return _taken.TryGetValue(name, out bool taken) && taken;
            }
        }
    }
}
