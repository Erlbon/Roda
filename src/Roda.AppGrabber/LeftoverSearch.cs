// Roda addition (new file, 25 Dec 2026, card 4278A). Licensed under the Apache License 2.0. Desktop build only.
// Looks for the folders and registry keys an uninstalled program left behind, and says why each is thought to belong and how
// sure that is. It only reads. The names of the registry values that hold a program's folder are Bulk Crap Uninstaller's
// (THIRD-PARTY-NOTICES.md), and so is the thought of looking one step down in the maker's folder; the rules are Roda's own.
//
// Another program that may use a folder or a key counts for more than any likeness: what one is known to use is not offered at
// all, and what one may use is offered as "not sure", which the list does not tick.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using Roda.Places;

namespace Roda.AppGrabber
{
    public enum Sureness { NotSure, Sure, VerySure }

    /// <summary>A folder or a registry key that may have been left behind. Why and Blocked are English texts for the
    /// translation table; {0} in Why is <see cref="WhyName"/>. Blocked: why it can only be shown, or null.</summary>
    public sealed record Leftover(string Program, string Path, bool IsKey, Sureness Sure, string Why, string WhyName = null, string Blocked = null);

    /// <summary>A program that is still installed: its names and makers as <see cref="LeftoverSearch.Plain"/> writes them, and the
    /// files and folders it uses.</summary>
    public sealed record OtherProgram(string Name, IReadOnlyCollection<string> Names, IReadOnlyCollection<string> Makers, IReadOnlyCollection<string> Uses);

    public sealed class LeftoverSearch
    {
        public const string NeedsAdministrator = "It needs an administrator, so it is left.";
        public const string OnAnotherDrive = "It is on another drive than the quarantine, so it is left.";

        // words that name no program in particular
        private static readonly HashSet<string> Common = new HashSet<string>(new[]
        {
            "app|application|apps|bin|cache|calculator|calendar|camera|client|code|common|config|core|data|desktop|docs|editor|explorer|files|game|games|help|helper|home".Split('|'),
            "launcher|lib|logs|mail|main|manager|maps|media|music|net|news|notes|office|photos|player|plugins|profiles|program|programs|reader|runtime|server|service|settings".Split('|'),
            "setup|shared|start|studio|system|temp|terminal|tool|tools|uninstall|uninst|unins000|update|updater|user|users|video|viewer|web|win32|win64|x64|x86".Split('|'),
            // what many programs run on
            "python|pythonw|python3|java|javaw|jre|jdk|electron|node|nodejs|npm|ruby|perl|php|lua|mono|dotnet|nwjs|chromium|webview2|cef|qt|gtk|squirrel|crashpad|elevate|installer|msiexec|powershell".Split('|'),
        }.SelectMany(n => n));

        private static readonly string[] FolderValues =
            "|InstallDir|Install_Dir|Install Directory|InstDir|InstallPath|InstallLocation|ApplicationPath|Install folder|Last Stable Install Path|TARGETDIR|JavaHome|exe64|exe32|Executable|PathToExe|ExePath|Path|Path64|pth|PlayerPath|AppPath".Split('|');

        private readonly string _program;
        private readonly bool _onlyThisAccount;
        private readonly HashSet<string> _names, _makers, _files;
        private readonly string _file;
        private readonly List<string> _folders;
        private readonly IReadOnlyList<OtherProgram> _others;
        private readonly LeftoverPlaces _places;
        private readonly string _quarantine;
        private readonly List<Leftover> _found = new List<Leftover>();

        /// <param name="plan">The program as it was read before its uninstaller ran.</param>
        /// <param name="quarantine">The quarantine's folder: what is on another drive cannot go there.</param>
        internal LeftoverSearch(UninstallPlan plan, IReadOnlyList<OtherProgram> others, LeftoverPlaces places, string quarantine)
        {
            UninstallEntry entry = plan.Match?.Entry;
            string file = plan.App.IsStoreApp ? null : UninstallFinder.CleanPath(plan.App.Target);
            _program = plan.App.Name;
            _onlyThisAccount = plan.App.IsStoreApp || entry?.OfUser == true;
            _names = NamesOf(plan.App.Name).Concat(NamesOf(entry?.DisplayName)).ToHashSet();
            _makers = MakersOf(plan.Maker).Where(m => !Common.Contains(m) && !LeftoverPlaces.IsSharedName(m)).ToHashSet();
            _folders = (entry?.Folders() ?? Enumerable.Empty<string>()).Where(Path.IsPathFullyQualified).Select(FullPath).Where(f => !places.SaysNothing(f)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (_folders.Count == 0 && FolderOf(file) is string folder && !places.SaysNothing(folder)) _folders.Add(folder);
            _file = _folders.Any(f => RodaFolderMove.IsInside(file, f)) ? Plain(Path.GetFileNameWithoutExtension(file)) : null;
            _files = _folders.Select(f => Plain(LeftoverPlaces.LastName(f))).Append(_file).Where(n => n?.Length > 2 && !Common.Contains(n)).ToHashSet();
            _others = others;
            _places = places;
            _quarantine = quarantine;
        }

        /// <summary>What each program left behind on this PC, and the programs that Windows still lists or whose file is still
        /// there: their uninstallers may be at work yet, so nothing is looked for.</summary>
        public static (List<Leftover> Found, List<string> StillThere) OnThisPc(IEnumerable<UninstallPlan> plans, IReadOnlyList<ApplicationInfo> menu)
        {
            LeftoverPlaces places = LeftoverPlaces.OfThisPc();
            List<UninstallEntry> entries = ProgramUninstaller.ReadEntries(everything: true);
            List<OtherProgram> others = OthersOnThisPc(entries, menu);
            var found = new List<Leftover>();
            var still = new List<string>();
            foreach (UninstallPlan plan in plans)
            {
                UninstallEntry entry = plan.Match?.Entry;
                if (!ProgramUninstaller.IsGone(plan.App) || (entry != null && entries.Any(e => e.KeyName == entry.KeyName && e.DisplayName == entry.DisplayName))) still.Add(plan.App.Name);
                else found.AddRange(new LeftoverSearch(plan, others, places, Quarantine.DefaultFolder).Find());
            }
            return (found, still);
        }

        private static List<OtherProgram> OthersOnThisPc(IEnumerable<UninstallEntry> entries, IEnumerable<ApplicationInfo> menu)
        {
            var others = new List<OtherProgram>();
            foreach (UninstallEntry e in entries)
            {
                string uninstaller = UninstallFinder.CleanPath(UninstallFinder.SplitCommand(e.UninstallString).File);
                others.Add(OtherOf(e.DisplayName ?? e.KeyName, e.DisplayName, e.Publisher, e.Folders(), UninstallFinder.CleanPath(e.DisplayIcon), uninstaller));
            }
            foreach (ApplicationInfo app in menu)
            {
                string file = app.IsStoreApp ? null : UninstallFinder.CleanPath(app.Target);
                if (!app.IsStoreApp && !File.Exists(file)) continue;   // the menu still has the program that went
                others.Add(OtherOf(app.Name, app.Name, null, Array.Empty<string>(), file));
            }
            others.AddRange(ServiceFiles().Select(f => new OtherProgram(null, Array.Empty<string>(), Array.Empty<string>(), LeftoverPlaces.Real(new[] { f }))));
            return others;
        }

        /// <summary>A program that is still installed. The names of its files and folders count as its own names too, but not those
        /// that any program could have.</summary>
        internal static OtherProgram OtherOf(string shown, string name, string maker, IEnumerable<string> folders, params string[] files)
        {
            files = files.Where(f => !string.IsNullOrEmpty(f)).ToArray();
            List<string> all = folders.Concat(files.Select(FolderOf)).Where(f => f != null).Select(f => f.TrimEnd('\\')).ToList();
            IEnumerable<string> used = files.Select(Path.GetFileNameWithoutExtension).Concat(all.Select(LeftoverPlaces.LastName)).Select(Plain).Where(n => n.Length > 2 && !Common.Contains(n));
            return new OtherProgram(shown, NamesOf(name).Concat(used).ToHashSet(), MakersOf(maker), LeftoverPlaces.Real(all.Concat(files)));
        }

        /// <summary>The files that Windows runs services and drivers from.</summary>
        private static IEnumerable<string> ServiceFiles()
        {
            using RegistryKey services = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services");
            foreach (string name in services.GetSubKeyNames())
            {
                string command;
                try
                {
                    using RegistryKey service = services.OpenSubKey(name);
                    command = service?.GetValue("ImagePath") as string;
                }
                catch (SecurityException)
                {
                    continue;   // a service that only the system may look at
                }
                string file = UninstallFinder.CleanPath(UninstallFinder.SplitCommand(command?.Replace(@"\??\", "")).File);
                if (file != null && Path.IsPathFullyQualified(file)) yield return file;
            }
        }

        internal List<Leftover> Find()
        {
            foreach (LeftoverRoot root in _places.Folders) Look(root, isKey: false);
            foreach (LeftoverRoot root in _places.Keys) Look(root, isKey: true);
            foreach (string folder in _folders.Where(Directory.Exists))
            {
                string real = LeftoverPlaces.IsBehindLink(folder) ? null : LeftoverPlaces.RealPath(folder);
                if (real == null) continue;
                bool named = IsNamed(real);
                bool shared = _places.Folders.Any(r => r.Shared && RodaFolderMove.IsInside(real, r.Path));
                Offer(real, shared, isKey: false, named ? Sureness.VerySure : Sureness.NotSure,
                      named ? "the program was installed in it" : "the program was installed in it, but other things may be in it too");
            }

            // of two that lie in each other the surer one stays, else the outer one
            var kept = new List<Leftover>();
            foreach (Leftover x in _found.OrderByDescending(x => x.Sure).ThenBy(x => x.Path.Length))
                if (!kept.Any(k => RodaFolderMove.IsInside(x.Path, k.Path) || RodaFolderMove.IsInside(k.Path, x.Path))) kept.Add(x);
            return kept;
        }

        private bool IsNamed(string folder)
        {
            string plain = Plain(LeftoverPlaces.LastName(folder));
            return (_names.Contains(plain) || plain == _file) && !Common.Contains(plain);
        }

        private static IReadOnlyList<string> Below(string path, bool isKey) => isKey ? KeyTree.Below(path) : LeftoverPlaces.Below(path);

        private void Look(LeftoverRoot root, bool isKey)
        {
            foreach (string name in Below(root.Path, isKey))
            {
                string path = root.Path + "\\" + name;
                if (LeftoverPlaces.IsSharedName(name) || Judge(path, root.Shared, isKey) || !_makers.Contains(Plain(name))) continue;
                bool any = false;
                foreach (string inner in Below(path, isKey)) any |= Judge(path + "\\" + inner, root.Shared, isKey);
                if (!any) Offer(path, root.Shared, isKey, Sureness.NotSure, "only the maker's name fits; another program may use it");
            }
        }

        /// <summary>True when the folder or key is offered.</summary>
        private bool Judge(string path, bool shared, bool isKey)
        {
            string plain = Plain(LeftoverPlaces.LastName(path));
            if (_names.Contains(plain))
                return plain.Length < 3 || Common.Contains(plain)
                    ? Offer(path, shared, isKey, Sureness.NotSure, "same name as the program, but many things are called that")
                    : Offer(path, shared, isKey, Sureness.VerySure, isKey ? "same name as the program" : "same name as the program; it may hold your own files");
            if (_files.Contains(plain))
                return Offer(path, shared, isKey, Sureness.Sure, isKey ? "same name as the program's file or its folder" : "same name as the program's file or its folder; it may hold your own files");
            if (!isKey) return false;
            List<string> pointed = PointedTo(path);
            return pointed.Count > 0 && (pointed.Any(IsNamed)
                ? Offer(path, shared, isKey, Sureness.Sure, "one of its values points to the program's folder")
                : Offer(path, shared, isKey, Sureness.NotSure, "one of its values points to the folder the program was installed in, but other things may be in it too"));
        }

        private bool Offer(string path, bool shared, bool isKey, Sureness sure, string why)
        {
            string plain = Plain(LeftoverPlaces.LastName(path));
            if (_others.Any(o => o.Names.Contains(plain) || o.Makers.Contains(plain))) return false;
            if (Below(path, isKey).Select(Plain).Any(n => !Common.Contains(n) && _others.Any(o => o.Names.Contains(n)))) return false;   // another program's things are in it

            string whyName = null;
            if (sure != Sureness.NotSure)
            {
                OtherProgram like = _others.FirstOrDefault(o => o.Names.Any(n => n.Contains(plain, StringComparison.Ordinal)));
                if (like != null) (sure, why, whyName) = (Sureness.NotSure, "the name fits, but {0} may use it too", like.Name);
                else if (shared && _onlyThisAccount) (sure, why) = (Sureness.NotSure, "it was uninstalled for you only, and another account on this PC may use it");
            }

            string blocked = null;
            if (isKey)
            {
                try
                {
                    if (KeyTree.Read(path) == null) return false;
                }
                catch (UnauthorizedAccessException)
                {
                    blocked = NeedsAdministrator;
                }
                catch (IOException)
                {
                    return false;   // a link, or a key that cannot be read whole and so not put back
                }
            }
            else
            {
                if (_places.MayNotTake(path, _others.SelectMany(o => o.Uses))) return false;
                blocked = !RodaFolderMove.SameDrive(path, _quarantine) ? OnAnotherDrive : LeftoverPlaces.MayMove(path) ? null : NeedsAdministrator;
            }
            _found.Add(new Leftover(_program, path, isKey, sure, why, whyName, blocked));
            return true;
        }

        /// <summary>The program's folders that the key's values point to or into, but not to what another program uses.</summary>
        private List<string> PointedTo(string key)
        {
            List<string> targets = KeyTree.Texts(key, FolderValues).Select(t => UninstallFinder.CleanPath(t)?.Replace('/', '\\').TrimEnd('\\'))
                .Where(t => !_others.Any(o => o.Uses.Any(u => RodaFolderMove.IsInside(t, u) || RodaFolderMove.IsInside(u, t)))).ToList();
            return _folders.Where(f => targets.Any(t => RodaFolderMove.IsInside(t, f))).ToList();
        }

        private static string FullPath(string path) => Path.GetFullPath(path).TrimEnd('\\');

        /// <summary>The folder a program's file is in, or null when that says nothing: Windows' own, or one that holds many programs.</summary>
        private static string FolderOf(string file)
        {
            if (string.IsNullOrEmpty(file) || !Path.IsPathFullyQualified(file)) return null;
            string folder = Path.GetDirectoryName(FullPath(file));
            return folder == null || UninstallFinder.IsSystemFolder(folder) || UninstallFinder.IsTooBroad(folder) ? null : folder;
        }

        /// <summary>A name as it is compared: its letters and digits, in small letters.</summary>
        internal static string Plain(string name) => new string((name ?? "").Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

        /// <summary>A program's name, and the same without its version and what stands in brackets: "Old Player 2.1 (64-bit)" is
        /// "Old Player" too.</summary>
        internal static IReadOnlyCollection<string> NamesOf(string name)
        {
            string bare = Regex.Replace(name ?? "", @"\(.*?\)|\b(x64|x86|(32|64)[- ]?bit)\b", " ", RegexOptions.IgnoreCase);
            bare = Regex.Replace(bare, @"[\s-]+(version\s+|v)?\d+(\.\d+)+\S*\s*$", "", RegexOptions.IgnoreCase);
            return new[] { Plain(name), Plain(bare) }.Where(n => n.Length > 0).Distinct().ToList();
        }

        /// <summary>A maker's name, and the same without "Inc." and the like.</summary>
        internal static IReadOnlyCollection<string> MakersOf(string maker)
        {
            string bare = Regex.Replace(maker ?? "", @"([\s,]+(inc|llc|ltd|limited|gmbh|ag|corp|corporation|co|company|as|asa|ab|oy|sa|sas|srl|bv|plc|pty|s\.r\.o)\b\.?)+\s*$", "", RegexOptions.IgnoreCase);
            return new[] { Plain(maker), Plain(bare) }.Where(n => n.Length > 2).Distinct().ToList();
        }
    }
}
#endif
