// Roda addition (10 Dec 2026, Spoke-Capio slice 5). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.Linq;
using Capio.Engine.Packages;
using static Roda.Programs.ProgramsText;

namespace Roda.Programs
{
    /// <summary>The action centre's "programs have updates" alert: its text, and when it is posted again.</summary>
    public static class UpdatesAlert
    {
        public const string Key = "program-updates";

        /// <summary>The title and message for these updates; null when there are none (the alert goes).</summary>
        public static (string Title, string Message)? Text(IReadOnlyList<PackageUpdate> updates)
        {
            if (updates == null || updates.Count == 0) return null;
            string title = updates.Count == 1 ? L("1 program has an update") : F("{0} programs have updates", updates.Count);

            List<string> names = updates.Select(u => u.Installed.Name).Distinct(StringComparer.CurrentCultureIgnoreCase).ToList();
            string list = names.Count <= 3
                ? Join(names)
                : F("{0}, {1}, {2} and {3} more", names[0], names[1], names[2], names.Count - 3);

            int toCheck = updates.Count(u => u.Installed.Match == MatchConfidence.NameOnly);
            string message = toCheck == 0
                ? list + "."
                : list + ". " + (toCheck == 1
                    ? L("1 of them is linked by its name only: check it before updating.")
                    : F("{0} of them are linked by their name only: check them before updating.", toCheck));
            return (title, message);
        }

        /// <summary>
        /// What makes two checks the same for the alert: the packages and the versions on offer. The alert is posted again
        /// only when this changes, so a dismissed alert stays away until something new comes.
        /// </summary>
        public static string Signature(IReadOnlyList<PackageUpdate> updates) =>
            string.Join("|", (updates ?? Array.Empty<PackageUpdate>())
                .Select(u => (u.Key.ToString() + "@" + u.AvailableVersion).ToLowerInvariant())
                .OrderBy(s => s, StringComparer.Ordinal));

        private static string Join(List<string> names) =>
            names.Count == 1 ? names[0]
            : F("{0} and {1}", string.Join(", ", names.Take(names.Count - 1)), names[names.Count - 1]);
    }
}
