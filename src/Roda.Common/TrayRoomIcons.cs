// Roda addition (17 Dec 2026, card 3700A). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Roda.Common
{
    /// <summary>
    /// Which program icons belong to one room only (3700A, the owner 17 Dec 2026: "ONLY where they are relevant, so some
    /// might just be for a single room"; answer A: in that room's bar). The choice is one text in the settings,
    /// "key=room|key=room", the key being the icon's (TrayRailIcons.KeyOf) and the room a feature kind ("games").
    /// An icon with a room shows in that room's bar and nowhere else but the tray list, which holds every icon.
    /// </summary>
    public static class TrayRoomIcons
    {
        private const char Separator = '|';

        public static string RoomOf(string list, string key)
        {
            foreach (string entry in Entries(list))
            {
                int at = entry.LastIndexOf('=');
                if (at > 0 && string.Equals(entry.Substring(0, at), key, StringComparison.Ordinal)) return entry.Substring(at + 1);
            }
            return null;
        }

        /// <summary>The list with this icon given a room, or (room null or empty) taken out of every room.</summary>
        public static string With(string list, string key, string room)
        {
            List<string> entries = Entries(list).Where(e => !(e.LastIndexOf('=') > 0 && e.Substring(0, e.LastIndexOf('=')) == key)).ToList();
            if (!string.IsNullOrEmpty(room)) entries.Add(key + "=" + room);
            return string.Join(Separator.ToString(), entries);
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
