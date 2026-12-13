// Roda addition (new file, 8 Dec 2026, cards 2372A 2374A 2380B 2381C). Licensed under the Apache License 2.0.
// Sorts a program into a freedesktop category by layers; the first sure answer wins, all offline (no network ever):
//   0. the program's own word: a .desktop-style file next to its exe with a Categories= line (2381C);
//   1. what Windows says: registered as web browser, mail or media program, or by the file types it registers; then the
//      Start Menu folder, where Windows' own folders are sure (Administrative Tools, System Tools, Windows Kits...);
//   2. Roda's table of known programs (ProgramTable), by exe name, Store package or name (and the exe's description);
//   3. a classification text per category (categories.tsv) matched against the program's own words.
// What nothing places is left unplaced ("Uncategorized", or "New" for a newly installed one). Rescue and repair tools
// are System. Shortcuts that are not programs (Uninstall, Help, readme, web links) are helpers: hidden from the menu,
// still found by search (2380B).

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace Roda.AppGrabber
{
    /// <summary>What is known about one program, gathered once (ProgramFacts.Read) so the sorting itself is pure.</summary>
    public sealed class ProgramFacts
    {
        public string Name { get; init; }
        public string ShortcutPath { get; init; }
        /// <summary>The program the shortcut starts (environment variables expanded).</summary>
        public string TargetPath { get; init; }
        /// <summary>The Start Menu folders the shortcut sits in, outermost first ("Windows Kits", "Debugging Tools").</summary>
        public IReadOnlyList<string> Folders { get; init; } = Array.Empty<string>();
        public string FileDescription { get; init; }
        public string ProductName { get; init; }
        public string StorePackage { get; init; }
        /// <summary>The Categories= line of a .desktop-style file next to the exe, or null.</summary>
        public string OwnCategories { get; init; }

        public string ExeFileName => string.IsNullOrEmpty(TargetPath) ? null : SafeFileName(TargetPath);

        private static string SafeFileName(string p)
        {
            try { return Path.GetFileName(p); } catch { return null; }
        }

        /// <summary>Gathers the facts about a program from the disk (its exe's version information, a .desktop file
        /// next to it). Never throws; reads nothing from the network.</summary>
        public static ProgramFacts Read(ApplicationInfo app)
        {
            if (app == null) return null;
            if (app.IsStoreApp)
                return new ProgramFacts { Name = app.Name, StorePackage = ProgramTable.StorePackageOf(app.Target) };

            string target = Expand(string.IsNullOrEmpty(app.Target) ? app.Path : app.Target);
            string description = null, product = null, own = null;
            try
            {
                if (!string.IsNullOrEmpty(target) && target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(target))
                {
                    FileVersionInfo info = FileVersionInfo.GetVersionInfo(target);
                    description = info.FileDescription;
                    product = info.ProductName;
                    own = ReadOwnCategories(target);
                }
            }
            catch { }

            return new ProgramFacts
            {
                Name = app.Name,
                ShortcutPath = app.Path,
                TargetPath = target,
                Folders = StartMenuFolders(app.Path),
                FileDescription = description,
                ProductName = product,
                OwnCategories = own
            };
        }

        private static string Expand(string path)
        {
            if (string.IsNullOrEmpty(path)) return path;
            try { return Environment.ExpandEnvironmentVariables(path); } catch { return path; }
        }

        /// <summary>The folders between "Start Menu\Programs" and the shortcut.</summary>
        public static IReadOnlyList<string> StartMenuFolders(string shortcutPath)
        {
            if (string.IsNullOrEmpty(shortcutPath)) return Array.Empty<string>();
            string[] parts = shortcutPath.Split('\\', '/');
            int start = Array.FindLastIndex(parts, p => p.Equals("Start Menu", StringComparison.OrdinalIgnoreCase));
            if (start < 0) return Array.Empty<string>();
            var folders = parts.Skip(start + 1).Take(Math.Max(0, parts.Length - start - 2)).ToList();
            if (folders.Count > 0 && folders[0].Equals("Programs", StringComparison.OrdinalIgnoreCase)) folders.RemoveAt(0);
            return folders;
        }

        /// <summary>
        /// 2381C: any program can state its own category in a .desktop-style file next to its exe, named after the exe
        /// (foo.desktop or foo.exe.desktop beside foo.exe), with a line such as "Categories=Office;WordProcessor;".
        /// </summary>
        public static string ReadOwnCategories(string exePath)
        {
            try
            {
                string dir = Path.GetDirectoryName(exePath);
                if (string.IsNullOrEmpty(dir)) return null;
                foreach (string candidate in new[]
                {
                    Path.Combine(dir, Path.GetFileNameWithoutExtension(exePath) + ".desktop"),
                    exePath + ".desktop"
                })
                {
                    if (!File.Exists(candidate)) continue;
                    string found = CategoriesLine(File.ReadLines(candidate).Take(200));
                    if (found != null) return found;
                }
            }
            catch { }
            return null;
        }

        /// <summary>The value of the first Categories= line in a .desktop file's lines.</summary>
        public static string CategoriesLine(IEnumerable<string> lines)
        {
            foreach (string raw in lines)
            {
                string line = raw.Trim();
                if (line.StartsWith("Categories", StringComparison.OrdinalIgnoreCase))
                {
                    int eq = line.IndexOf('=');
                    if (eq > 0 && line.Substring(0, eq).Trim().Equals("Categories", StringComparison.OrdinalIgnoreCase))
                    {
                        string value = line.Substring(eq + 1).Trim();
                        return value.Length > 0 ? value : null;
                    }
                }
            }
            return null;
        }
    }

    public static class ProgramClassifier
    {
        // Windows' own Start Menu folders whose programs are surely of one kind.
        private static readonly (string Folder, bool Prefix, string Categories)[] FolderRules =
        {
            ("Administrative Tools", false, "System"),
            ("Windows Administrative Tools", false, "System"),
            ("Windows Tools", false, "System"),
            ("System Tools", false, "System"),
            ("Windows System", false, "System"),
            ("Windows PowerShell", false, "System;TerminalEmulator"),
            ("PowerShell", false, "System;TerminalEmulator"),
            ("Windows Kits", false, "Development"),
            ("Visual Studio", true, "Development"),
            ("Accessibility", false, "Utility;Accessibility"),
            ("Ease of Access", false, "Utility;Accessibility"),
            ("Windows Ease of Access", false, "Utility;Accessibility"),
            ("Games", false, "Game"),
        };

        /// <summary>Sorts one program; null when nothing places it. The layers are tried in order, the first sure
        /// answer wins.</summary>
        public static CategoryPick Classify(ProgramFacts facts, WindowsRegistrations regs, ProgramTable table)
        {
            if (facts == null) return null;

            // 0. the program's own word
            CategoryPick pick = FreedesktopCategories.FromList(facts.OwnCategories, "own file");
            if (pick != null) return pick;

            // 1. Windows' registrations, then Windows' own Start Menu folders
            // Roda change (11 Dec 2026): rundll32 and its kind may be registered for anything; that is not what this shortcut is
            if (regs != null && !string.IsNullOrEmpty(facts.TargetPath) && !ProgramFilter.IsHost(facts.TargetPath))
            {
                pick = FreedesktopCategories.FromList(regs.For(facts.TargetPath), "Windows");
                if (pick != null) return pick;
            }
            for (int i = facts.Folders.Count - 1; i >= 0; i--)
            {
                string folder = facts.Folders[i];
                foreach (var rule in FolderRules)
                {
                    bool match = rule.Prefix
                        ? folder.StartsWith(rule.Folder, StringComparison.OrdinalIgnoreCase)
                        : folder.Equals(rule.Folder, StringComparison.OrdinalIgnoreCase);
                    if (match)
                    {
                        pick = FreedesktopCategories.FromList(rule.Categories, "folder");
                        if (pick != null)
                        {
                            // a finer category from the table or the words is kept when it fits the folder's column
                            CategoryPick finer = FromTable(facts, table) ?? FromWords(facts);
                            if (pick.Finer == null && finer?.Finer != null && finer.Main == pick.Main)
                                return new CategoryPick { Main = pick.Main, Finer = finer.Finer, Layer = "folder" };
                            return pick;
                        }
                    }
                }
            }

            // 2. Roda's table
            pick = FromTable(facts, table);
            if (pick != null) return pick;

            // 3. the classification texts
            return FromWords(facts);
        }

        private static CategoryPick FromTable(ProgramFacts facts, ProgramTable table)
        {
            if (table == null) return null;
            string exeBase = string.IsNullOrEmpty(facts.ExeFileName) ? null : Path.GetFileNameWithoutExtension(facts.ExeFileName);
            string cats = table.Lookup(new[] { facts.Name, facts.FileDescription, facts.ProductName, exeBase }.Where(n => !string.IsNullOrWhiteSpace(n)),
                facts.ExeFileName, facts.StorePackage);
            return FreedesktopCategories.FromList(cats, "table");
        }

        /// <summary>Layer 3: the category whose classification text matches most words of the program's own words
        /// (its name, its exe's description, its Start Menu folders). A longer phrase counts more; on a tie the finer
        /// category wins, then the earlier one in categories.tsv.</summary>
        public static CategoryPick FromWords(ProgramFacts facts)
        {
            string[] words = ProgramTable.Normalize(string.Join(" ", new[] { facts.Name, facts.FileDescription }
                    .Concat(facts.Folders ?? Array.Empty<string>())
                    .Where(s => !string.IsNullOrWhiteSpace(s))))
                .Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0) return null;

            CategoryInfo best = null;
            double bestScore = 0;
            foreach (CategoryInfo c in FreedesktopCategories.All.Values.OrderBy(c => c.Order))
            {
                if (c.Kind == CategoryKind.Ignore) continue;
                double score = 0;
                foreach (string phrase in c.Words)
                {
                    string[] pw = ProgramTable.Normalize(phrase).Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    if (pw.Length > 0 && ContainsRun(words, pw)) score = Math.Max(score, pw.Length);
                }
                if (score <= 0) continue;
                if (c.Kind == CategoryKind.Finer) score += 0.5;
                if (score > bestScore) { best = c; bestScore = score; }
            }
            if (best == null) return null;
            return best.Kind == CategoryKind.Main
                ? FreedesktopCategories.FromList(best.Code, "words")
                : FreedesktopCategories.FromList(best.Columns.FirstOrDefault() + ";" + best.Code, "words");
        }

        private static bool ContainsRun(string[] words, string[] run)
        {
            for (int i = 0; i + run.Length <= words.Length; i++)
            {
                bool all = true;
                for (int j = 0; j < run.Length && all; j++) all = words[i + j] == run[j];
                if (all) return true;
            }
            return false;
        }

        // 2380B: words in a shortcut's name that mark it as not a program
        private static readonly string[] HelperWords =
        {
            "uninstall", "uninstaller", "remove", "help", "readme", "read me", "read first", "documentation", "manual",
            "user guide", "website", "web site", "on the web", "home page", "homepage", "what's new", "whats new",
            "release notes", "changelog", "change log", "license", "licence", "faq", "support", "more info",
            "setup", "install", "safe mode", "module docs",
            // 3021A: Roda's own way back, in the Start-menu folder Roda's setup makes; Roda.exe, but not a program
            "go back to explorer"
        };

        private static readonly string[] HelperExtensions =
        {
            ".url", ".chm", ".hlp", ".pdf", ".txt", ".htm", ".html", ".rtf", ".md", ".doc", ".docx", ".xps", ".website"
        };

        /// <summary>
        /// True for a Start Menu shortcut that is not a program (2380B): Uninstall, Help, readme, licence, a web link.
        /// Such a shortcut is hidden from the Programs menu; the search still finds it.
        /// </summary>
        public static bool IsHelper(string name, string shortcutPath, string target)
        {
            if (!string.IsNullOrEmpty(shortcutPath) && shortcutPath.StartsWith("appx:", StringComparison.OrdinalIgnoreCase)) return false;

            string n = " " + ProgramTable.Normalize(name) + " ";
            string raw = " " + (name ?? "").ToLowerInvariant() + " ";
            foreach (string w in HelperWords)
            {
                // Roda change (11 Dec 2026): "Website" marks a web link only at the end of the name; "WinHTTrack Website
                // Copier" is a program
                bool atEnd = w == "website" || w == "web site" || w == "home page" || w == "homepage";
                string word = " " + w + " ";
                if (atEnd ? n.EndsWith(word) || raw.EndsWith(word) : n.Contains(word) || raw.Contains(word)) return true;
            }

            string ext = SafeExtension(shortcutPath);
            if (ext == ".url" || ext == ".website") return true;
            string targetExt = SafeExtension(target);
            if (targetExt.Length > 0 && HelperExtensions.Contains(targetExt)) return true;
            if (!string.IsNullOrEmpty(target) && (target.StartsWith("http:", StringComparison.OrdinalIgnoreCase) || target.StartsWith("https:", StringComparison.OrdinalIgnoreCase))) return true;

            string exe = SafeFileNameLower(target);
            if (exe.StartsWith("unins") || exe.StartsWith("uninst") || exe.StartsWith("uninstall")) return true;
            return false;
        }

        /// <summary>Roda addition (11 Dec 2026): a helper's name with its program's, so that the search does not list five
        /// shortcuts all called "Uninstall": "Uninstall (AIMP)", after its Start Menu folder. Unchanged when the name
        /// already says it, or when no folder of its own tells which program it belongs to.</summary>
        public static string HelperName(string name, string shortcutPath)
        {
            if (string.IsNullOrWhiteSpace(name)) return name;
            try
            {
                for (string dir = Path.GetDirectoryName(shortcutPath ?? ""); !string.IsNullOrEmpty(dir); dir = Path.GetDirectoryName(dir))
                {
                    string folder = Path.GetFileName(dir).Trim();
                    if (folder.Length == 0 || SharedFolders.Contains(folder)) return name;
                    if (IsHelper(folder, null, null)) continue;   // a folder called "Uninstall" or "Help": the one above it says
                    return name.IndexOf(folder, StringComparison.OrdinalIgnoreCase) >= 0 ? name : name.Trim() + " (" + folder + ")";
                }
            }
            catch (ArgumentException) { }   // not a path
            return name;
        }

        // Start Menu folders that belong to no one program
        private static readonly HashSet<string> SharedFolders = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Programs", "Start Menu", "(Default)", "Accessories", "Administrative Tools", "Windows Tools", "Startup"
        };

        /// <summary>Roda addition (11 Dec 2026): a program earlier versions took for a web link, so it was noted as seen
        /// but never put in the menu.</summary>
        public static bool WasTakenForLink(ApplicationInfo app) =>
            app != null && !app.IsHelper && !app.IsStoreApp &&
            new[] { " website ", " web site ", " home page ", " homepage " }.Any(w => (" " + (app.Name ?? "").ToLowerInvariant() + " ").Contains(w));

        private static string SafeExtension(string p)
        {
            try { return string.IsNullOrEmpty(p) ? "" : Path.GetExtension(p).ToLowerInvariant(); } catch { return ""; }
        }

        private static string SafeFileNameLower(string p)
        {
            try { return string.IsNullOrEmpty(p) ? "" : Path.GetFileName(p).ToLowerInvariant(); } catch { return ""; }
        }
    }
}
