// Roda addition (14 Dec 2026, card 3094A). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Capio.Engine.Managers.Chocolatey;
using Capio.Engine.Packages;

namespace Roda.Programs
{
    /// <summary>One line of the Program updates window: a program, and the Chocolatey helper packages that repeat it.</summary>
    public sealed class UpdateRow
    {
        public PackageUpdate Main { get; init; }

        /// <summary>"7zip.install" next to "7zip": one program, updated and held together with its main package.</summary>
        public IReadOnlyList<PackageUpdate> Twins { get; init; } = Array.Empty<PackageUpdate>();

        public IEnumerable<PackageUpdate> All => new[] { Main }.Concat(Twins);
    }

    /// <summary>What the Program updates window shows for each update: a clean name, where it comes from, one line per program.</summary>
    public static class UpdateRows
    {
        private static readonly string[] TwinSuffixes = { ".install", ".portable" };
        private static readonly Regex TrailingTag = new Regex(@"\s*\((x64|x86|arm64|64-bit|32-bit|User|Machine)\)\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex TrailingVersion = new Regex(@"\s+v?\d+(\.\d+)+\S*$", RegexOptions.Compiled);

        /// <summary>The name without a trailing "(x64)" or "(User)" and without a version ("DataGrip 2026.2.5" gives "DataGrip"): the version change has its own column.</summary>
        public static string CleanName(string name)
        {
            string clean = (name ?? "").Trim();
            string before;
            do
            {
                before = clean;
                clean = TrailingTag.Replace(clean, "");
            } while (clean != before);
            string unversioned = TrailingVersion.Replace(clean, "");
            return unversioned.Length > 0 ? unversioned : clean;
        }

        /// <summary>The name Roda's own list gives the package, else the clean name ("7-Zip" for Chocolatey's "7zip").</summary>
        public static string NiceName(InstalledPackage package, IEnumerable<Capio.Engine.Operations.ProgramEntry> known)
        {
            string id = package.Key.Id;
            bool choco = package.Key.Source.Equals(ChocolateyManager.SourceName, StringComparison.OrdinalIgnoreCase);
            var entry = known.FirstOrDefault(e => choco
                ? string.Equals(e.Choco, id, StringComparison.OrdinalIgnoreCase)
                : string.Equals(e.Id, id, StringComparison.OrdinalIgnoreCase));
            return entry?.Name ?? CleanName(package.Name);
        }

        /// <summary>"via winget" or "via Chocolatey".</summary>
        public static string Via(PackageKey key) =>
            key.Source.Equals(ChocolateyManager.SourceName, StringComparison.OrdinalIgnoreCase) ? "via Chocolatey" : "via " + key.Source;

        /// <summary>
        /// One row per program: a Chocolatey package named "x.install" or "x.portable" joins "x" when "x" is also waiting
        /// (it is the same program, so "Update all" must not update it twice). With no "x" waiting it stays a row of its own.
        /// </summary>
        public static IReadOnlyList<UpdateRow> Fold(IEnumerable<PackageUpdate> updates)
        {
            List<PackageUpdate> all = updates.ToList();
            bool IsChoco(PackageUpdate u) => u.Key.Source.Equals(ChocolateyManager.SourceName, StringComparison.OrdinalIgnoreCase);
            string BaseId(PackageUpdate u) =>
                TwinSuffixes.Where(s => u.Key.Id.EndsWith(s, StringComparison.OrdinalIgnoreCase))
                    .Select(s => u.Key.Id.Substring(0, u.Key.Id.Length - s.Length)).FirstOrDefault();

            var twinsOf = new Dictionary<PackageUpdate, List<PackageUpdate>>();
            var folded = new HashSet<PackageUpdate>();
            foreach (PackageUpdate u in all.Where(IsChoco))
            {
                string baseId = BaseId(u);
                PackageUpdate main = baseId == null ? null
                    : all.FirstOrDefault(m => IsChoco(m) && m.Key.Id.Equals(baseId, StringComparison.OrdinalIgnoreCase) && (m.HeldBy == null) == (u.HeldBy == null));
                if (main == null) continue;
                if (!twinsOf.TryGetValue(main, out List<PackageUpdate> list)) twinsOf[main] = list = new List<PackageUpdate>();
                list.Add(u);
                folded.Add(u);
            }
            return all.Where(u => !folded.Contains(u))
                .Select(u => new UpdateRow { Main = u, Twins = twinsOf.TryGetValue(u, out List<PackageUpdate> t) ? t : new List<PackageUpdate>() })
                .ToList();
        }
    }
}
