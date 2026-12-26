// Roda addition (17 Dec 2026, card 3700A). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Roda.Common
{
    /// <summary>
    /// Which program icons belong to one room only (3700A, the owner 17 Dec 2026: "ONLY where they are relevant, so some
    /// might just be for a single room"; answer A: in that room's bar). The choice is one text in the settings,
    /// "key=room|key=room", the key being the icon's (TrayRailIcons.KeyOf) and the room a feature kind ("games"), or
    /// nothing for the main tray (4322A). An icon nobody chose for has no entry. Files from before 4322A have none for
    /// the main tray either: there "never chosen" and "chosen Main tray" look the same, and count as never chosen.
    /// An icon with a room shows in that room's bar and nowhere else but the tray list, which holds every icon.
    /// </summary>
    public static class TrayRoomIcons
    {
        private const char Separator = '|';

        /// <summary>The room chosen for this icon: empty for the main tray, null when nothing was chosen.</summary>
        /// <param name="alsoKey">Says of another key that it stands for the same icon.</param>
        public static string RoomOf(string list, string key, Func<string, bool> alsoKey = null)
        {
            string entry = Entries(list).LastOrDefault(e => IsFor(e, key, alsoKey));   // the last one chosen
            return entry?.Substring(entry.LastIndexOf('=') + 1);
        }

        /// <summary>The list with this icon given a room, or (room empty) the main tray.</summary>
        public static string With(string list, string key, string room, Func<string, bool> alsoKey = null) =>
            string.Join(Separator.ToString(), Entries(list).Where(e => !IsFor(e, key, alsoKey)).Append(key + "=" + room));

        private static bool IsFor(string entry, string key, Func<string, bool> alsoKey)
        {
            int at = entry.LastIndexOf('=');
            if (at <= 0) return false;
            string its = entry.Substring(0, at);
            return its == key || alsoKey?.Invoke(its) == true;
        }

        /// <summary>Whether an icon shows in a place: the tray list shows every icon; a room's bar (barRoom) only that
        /// room's icons; the menu bar's tray and the rail only icons with no room, and the rail only those ticked for it
        /// (3707A).</summary>
        public static bool Visible(bool inList, string barRoom, bool onRail, string iconRoom, bool railTicked)
        {
            if (inList) return true;
            if (barRoom != null) return string.Equals(iconRoom, barRoom, StringComparison.Ordinal);
            return string.IsNullOrEmpty(iconRoom) && (!onRail || railTicked);
        }

        private static IEnumerable<string> Entries(string list) =>
            (list ?? "").Split(new[] { Separator }, StringSplitOptions.RemoveEmptyEntries);
    }
}
