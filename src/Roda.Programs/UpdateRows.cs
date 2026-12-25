// Roda addition (14 Dec 2026, card 3094A). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Media;
using ManagedShell.Common.Enums;
using ManagedShell.Common.Helpers;
using ManagedShell.Common.Logging;
using Roda.AppGrabber;
using Roda.Common;

namespace Roda.Programs
{
    /// <summary>One line of the Program updates window: a program, and the Chocolatey helper packages that repeat it.</summary>
    public sealed class UpdateRow
    {
        public Package Main { get; init; }

        /// <summary>"7zip.install" next to "7zip": one program, updated and held together with its main package.</summary>
        public IReadOnlyList<Package> Twins { get; init; } = Array.Empty<Package>();

        public IEnumerable<Package> All => new[] { Main }.Concat(Twins);
    }

    /// <summary>What the Program updates window shows for each update: a clean name, its icon, where it comes from, one line per program.</summary>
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
        public static string NiceName(Package package, IEnumerable<ProgramEntry> known)
        {
            string id = package.Id;
            var entry = known.FirstOrDefault(e => package.IsChocolatey
                ? string.Equals(e.Choco, id, StringComparison.OrdinalIgnoreCase)
                : string.Equals(e.Id, id, StringComparison.OrdinalIgnoreCase));
            return entry?.Name ?? CleanName(package.Name);
        }

        /// <summary>Where the icon of a program comes from: the file that Windows' list of installed programs names for it, and the
        /// program of the Start menu, for an entry that names none (most Windows installer packages) and for a Store app.</summary>
        internal static (string File, ApplicationInfo Program) IconOf(Package package, string name, IReadOnlyList<UninstallEntry> entries, IReadOnlyList<ApplicationInfo> programs)
        {
            // Capio's id is "ARP\Machine\X64\Mozilla Firefox" (the entry's key), "MSIX\Claude_1_x64__pzs8sxrjxfjjc" or "Chocolatey\7zip"
            string[] id = package.LocalId.Split('\\', 4);
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { name, CleanName(package.Name) };
            UninstallEntry entry = id is ["ARP", _, _, string key]
                ? entries.FirstOrDefault(e => e.KeyName.Equals(key, StringComparison.OrdinalIgnoreCase))
                : entries.FirstOrDefault(e => names.Contains(CleanName(e.DisplayName)));
            if (entry != null) names.Add(CleanName(entry.DisplayName));

            string file = UninstallFinder.CleanPath(entry?.DisplayIcon);
            if (Path.GetExtension(file)?.ToLowerInvariant() is not (".exe" or ".ico")) file = null;   // a DLL shows only the sign for a DLL
            return (file, programs.FirstOrDefault(p => !p.IsHelper && (p.IsStoreApp
                ? id is ["MSIX", string full] && ProgramUninstaller.IsPackageOf(full, p.Target)
                : names.Contains(CleanName(p.Name)))));
        }

        /// <summary>The icon from <see cref="IconOf"/>, or the plain one a program without an icon gets in the Programs menu. Read on
        /// Roda's icon worker (2833).</summary>
        internal static async Task<ImageSource> LoadIconAsync(string file, ApplicationInfo program)
        {
            static ImageSource Frozen(ImageSource icon)
            {
                if (icon?.CanFreeze == true) icon.Freeze();
                return icon;
            }
            ImageSource icon = null;
            if (file != null)
                icon = await IconWork.Shared.Run(IconWork.KindOf(file), () => Frozen(IconImageConverter.GetImageFromHIcon(IconHelper.GetIconByFilename(file, IconSize.Large), false))).ConfigureAwait(false);
            if (icon == null && program != null)
                icon = await IconWork.Shared.Run(program.IconKind, () => Frozen(program.GetIconImageSource(IconSize.Large, false))).ConfigureAwait(false);
            try { return icon ?? Frozen(IconImageConverter.GetDefaultIcon()); }
            catch (Exception ex)
            {
                ShellLogger.Debug($"Program updates: no plain icon either: {ex.Message}");
                return null;
            }
        }

        /// <summary>"via winget" or "via Chocolatey".</summary>
        public static string Via(Package package) => package.IsChocolatey ? "via Chocolatey" : "via " + package.Source;

        /// <summary>
        /// One row per program: a Chocolatey package named "x.install" or "x.portable" joins "x" when "x" is also waiting
        /// (it is the same program, so "Update all" must not update it twice). With no "x" waiting it stays a row of its own.
        /// </summary>
        public static IReadOnlyList<UpdateRow> Fold(IEnumerable<Package> updates)
        {
            List<Package> all = updates.ToList();
            string BaseId(Package u) =>
                TwinSuffixes.Where(s => u.Id.EndsWith(s, StringComparison.OrdinalIgnoreCase))
                    .Select(s => u.Id.Substring(0, u.Id.Length - s.Length)).FirstOrDefault();

            var twinsOf = new Dictionary<Package, List<Package>>();
            var folded = new HashSet<Package>();
            foreach (Package u in all.Where(u => u.IsChocolatey))
            {
                string baseId = BaseId(u);
                Package main = baseId == null ? null
                    : all.FirstOrDefault(m => m.IsChocolatey && m.Id.Equals(baseId, StringComparison.OrdinalIgnoreCase) && (m.Hold == null) == (u.Hold == null));
                if (main == null) continue;
                if (!twinsOf.TryGetValue(main, out List<Package> list)) twinsOf[main] = list = new List<Package>();
                list.Add(u);
                folded.Add(u);
            }
            return all.Where(u => !folded.Contains(u))
                .Select(u => new UpdateRow { Main = u, Twins = twinsOf.TryGetValue(u, out List<Package> t) ? t : new List<Package>() })
                .ToList();
        }
    }
}
