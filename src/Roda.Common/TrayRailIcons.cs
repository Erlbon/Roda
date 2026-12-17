// Roda addition (17 Dec 2026, card 3707A). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Roda.Common
{
    /// <summary>
    /// Which program icons sit on the status panel's rail (3707A). Every other icon is in the tray list, one button on
    /// the rail that shows all of them. The choice is kept as one text in the settings: the keys of the icons chosen,
    /// joined by "|". A program is known by its file (an icon without one, by its title).
    /// </summary>
    public static class TrayRailIcons
    {
        private const char Separator = '|';

        public static string KeyOf(string exePath, string title) =>
            !string.IsNullOrWhiteSpace(exePath)
                ? exePath.Trim().ToLowerInvariant()
                : "title:" + (title ?? "").Trim().ToLowerInvariant();

        public static bool IsOn(string list, string key) => Keys(list).Contains(key, StringComparer.Ordinal);

        /// <summary>The list with this icon put on the rail, or taken off it.</summary>
        public static string With(string list, string key, bool on)
        {
            List<string> keys = Keys(list).Where(k => k != key).ToList();
            if (on) keys.Add(key);
            return string.Join(Separator.ToString(), keys);
        }

        private static IEnumerable<string> Keys(string list) =>
            (list ?? "").Split(new[] { Separator }, StringSplitOptions.RemoveEmptyEntries);
    }
}
