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
        public const string ActionCentre = "ActionCentre";
        public const string SendToAi = "SendToAi";   // Roda addition (7 Dec 2026, 2135A): Shift+Print Screen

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

        public static bool IsTaken(string name)
        {
            lock (_taken)
            {
                return _taken.TryGetValue(name, out bool taken) && taken;
            }
        }
    }
}
