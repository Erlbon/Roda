// Roda addition (new file, 6 Dec 2026, 2026A 2031B; reworked 8 Dec 2026, cards 2372A-2382C). Licensed under the Apache
// License 2.0.
// The Programs menu fills itself:
//  - on the first run every installed program is sorted into its freedesktop category (ProgramClassifier); what nothing
//    places goes under "Uncategorized" (2379A, shown last);
//  - at each later start, and whenever the Start Menu changes, a program installed since goes straight into its
//    category with a small blue dot until it is first opened (2378B); only one nothing places goes into "New";
//  - once, when this version arrives, the existing menu is re-sorted, except programs in a group the user named
//    himself (any group that is not one of Cairo's old seven, "New" or "Uncategorized") (2382C);
//  - from then on every move made by hand is recorded (programs-moved.txt) and never undone.
// "Since the last start" is kept in %LOCALAPPDATA%\Roda\programs-seen.txt, one program key a line, so a program the
// user removed from the menu does not come back as new.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Roda.Common;
using Roda.Common.Localization;
using ManagedShell.Common.Logging;

namespace Roda.AppGrabber
{
    public static class ProgramSorter
    {
        /// <summary>The group a newly installed program goes into when nothing places it.</summary>
        public const string NewGroupName = "New";

        /// <summary>The version of the sorting; the existing menu is re-sorted once when it changes (2382C).</summary>
        public const string SortVersion = "freedesktop 2";

        /// <summary>What identifies a program between starts: the Store app's id, or the shortcut's path.</summary>
        public static string KeyOf(ApplicationInfo app) =>
            ((app.IsStoreApp ? app.Target : app.Path) ?? app.Name ?? "").Trim().ToLowerInvariant();

        #region Files in %LOCALAPPDATA%\Roda
        /// <summary>The folder the sorter's files are kept in (tests point it elsewhere).</summary>
        public static string DataFolder { get; set; }

        private static string Folder => DataFolder ?? RodaPaths.DataFolder;
        private static string SeenFile => Path.Combine(Folder, "programs-seen.txt");
        private static string MovedFile => Path.Combine(Folder, "programs-moved.txt");
        private static string SortedFile => Path.Combine(Folder, "programs-sorted.txt");

        /// <summary>The programs seen at earlier starts; null when Roda has never noted any (the first time).</summary>
        public static HashSet<string> ReadSeen()
        {
            try
            {
                if (!File.Exists(SeenFile)) return null;
                return new HashSet<string>(File.ReadAllLines(SeenFile).Where(l => l.Length > 0));
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"ProgramSorter: could not read {SeenFile}: {ex.Message}");
                return null;
            }
        }

        public static void WriteSeen(IEnumerable<string> keys) => WriteLines(SeenFile, keys.Distinct().OrderBy(k => k));

        /// <summary>The moves made by hand: program key -> the group it was put in (2382C).</summary>
        public static Dictionary<string, string> ReadMoves()
        {
            var moves = new Dictionary<string, string>(StringComparer.Ordinal);
            try
            {
                if (!File.Exists(MovedFile)) return moves;
                foreach (string line in File.ReadAllLines(MovedFile))
                {
                    int tab = line.IndexOf('\t');
                    if (tab > 0 && tab < line.Length - 1) moves[line.Substring(0, tab)] = line.Substring(tab + 1);
                }
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"ProgramSorter: could not read {MovedFile}: {ex.Message}");
            }
            return moves;
        }

        /// <summary>Records that the user put a program into a group by hand; the sorter never moves it again.</summary>
        public static void RecordMove(ApplicationInfo app, string groupName)
        {
            if (app == null || string.IsNullOrEmpty(groupName)) return;
            string key = KeyOf(app);
            if (key.Length == 0) return;
            var moves = ReadMoves();
            moves[key] = groupName;
            WriteMoves(moves);
        }

        /// <summary>Keeps the recorded moves when a group is renamed.</summary>
        public static void RenameMoves(string oldName, string newName)
        {
            if (string.IsNullOrEmpty(oldName) || string.IsNullOrEmpty(newName) || oldName == newName) return;
            var moves = ReadMoves();
            bool changed = false;
            foreach (string key in moves.Keys.ToList())
            {
                if (moves[key] == oldName) { moves[key] = newName; changed = true; }
            }
            if (changed) WriteMoves(moves);
        }

        private static void WriteMoves(Dictionary<string, string> moves) =>
            WriteLines(MovedFile, moves.OrderBy(m => m.Key).Select(m => m.Key + "\t" + m.Value));

        /// <summary>True when the existing menu has been re-sorted for this version (2382C).</summary>
        public static bool IsResorted()
        {
            try { return File.Exists(SortedFile) && File.ReadAllText(SortedFile).Trim() == SortVersion; }
            catch { return false; }
        }

        public static void MarkResorted() => WriteLines(SortedFile, new[] { SortVersion });

        /// <summary>Roda addition (11 Dec 2026): the path of one of these files.</summary>
        internal static string FileInDataFolder(string name) => Path.Combine(Folder, name);

        internal static string[] ReadLines(string file)
        {
            try { return File.Exists(file) ? File.ReadAllLines(file).Where(l => l.Length > 0).ToArray() : Array.Empty<string>(); }
            catch (Exception ex)
            {
                ShellLogger.Warning($"ProgramSorter: could not read {file}: {ex.Message}");
                return Array.Empty<string>();
            }
        }

        internal static void WriteLines(string file, IEnumerable<string> lines)
        {
            try
            {
                Roda.Common.Helpers.AtomicFile.Write(file, tmp => File.WriteAllLines(tmp, lines));
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"ProgramSorter: could not write {file}: {ex.Message}");
            }
        }
        #endregion

        #region Sorting
        /// <summary>
        /// The first run: every installed program not yet in the menu goes into its category, or into "Uncategorized"
        /// when nothing places it. Helpers (Uninstall, Help...) are left out. Returns how many were added.
        /// </summary>
        public static int SortAll(CategoryList list, IEnumerable<ApplicationInfo> installed, Func<ApplicationInfo, CategoryPick> pickFor,
            IReadOnlyDictionary<string, string> moves)
        {
            var inMenu = new HashSet<string>(list.FlatList.Select(KeyOf));
            int added = 0;
            foreach (ApplicationInfo app in installed)
            {
                if (app == null || app.IsHelper) continue;
                string key = KeyOf(app);
                if (key.Length == 0 || !inMenu.Add(key)) continue;
                Category target = TargetFor(list, app, pickFor(app), moves) ?? list.GetSpecialCategory(AppCategoryType.Uncategorized);
                target.Add(app);
                added++;
            }
            return added;
        }

        /// <summary>
        /// At a later start: each installed program not seen before (and not in the menu) goes straight into its
        /// category with the blue "new" dot (2378B); only one nothing places goes into "New". Nothing is added when
        /// <paramref name="seen"/> is null (the first time on a PC that already had a Programs list: all are only noted).
        /// </summary>
        public static int PlaceNew(CategoryList list, IEnumerable<ApplicationInfo> installed, HashSet<string> seen,
            Func<ApplicationInfo, CategoryPick> pickFor, IReadOnlyDictionary<string, string> moves)
        {
            if (seen == null) return 0;
            var inMenu = new HashSet<string>(list.FlatList.Select(KeyOf));
            int added = 0;
            foreach (ApplicationInfo app in installed)
            {
                if (app == null || app.IsHelper) continue;
                string key = KeyOf(app);
                if (key.Length == 0 || seen.Contains(key) || !inMenu.Add(key)) continue;
                Category target = TargetFor(list, app, pickFor(app), moves) ?? GroupNamed(list, NewGroupName);
                app.IsNew = true;
                target.Add(app);
                added++;
            }
            return added;
        }

        /// <summary>
        /// Linux and Android programs, and Garrio, in the menu's own list follow the installed programs: one that was removed leaves the list, and the
        /// others get their shortcut's arguments, which are not saved. Every such shortcut points at the same program (wslg.exe, or
        /// Aesop Fenestra), so an entry whose program is gone still looked whole. Returns how many were taken out.
        /// </summary>
        public static int FollowInstalled(CategoryList list, IEnumerable<ApplicationInfo> installed)
        {
            ILookup<string, ApplicationInfo> there = installed.ToLookup(KeyOf);
            int gone = 0;
            foreach (ApplicationInfo app in list.FlatList.Where(a => a.KindTag != null || a.IsGarrio || a.IsChangeBoard))
            {
                if (there[KeyOf(app)].FirstOrDefault() is { } now) app.Arguments = now.Arguments;
                else if (app.Category.Remove(app)) gone++;
            }
            return gone;
        }

        /// <summary>
        /// 2382C: re-sorts the existing menu once. Programs in Cairo's old seven groups, in "New" and in
        /// "Uncategorized" go into their categories (or "Uncategorized" when nothing places them); groups the user named
        /// himself, and programs he moved by hand, are left as they are. The old groups are removed once empty.
        /// Returns how many programs were moved.
        /// </summary>
        public static int ResortOnce(CategoryList list, Func<ApplicationInfo, CategoryPick> pickFor, IReadOnlyDictionary<string, string> moves,
                                     Func<ApplicationInfo, bool> isHelper = null)
        {
            var oldNames = OldGroupNames();
            Category uncategorized = list.GetSpecialCategory(AppCategoryType.Uncategorized);
            var sources = list.Where(c => c.Type == AppCategoryType.Uncategorized ||
                                          (c.Type == AppCategoryType.Standard && (oldNames.Contains(c.Name ?? "") || c.Name == NewGroupName)))
                              .ToList();
            int moved = 0;
            foreach (Category source in sources)
            {
                foreach (ApplicationInfo app in source.ToList())
                {
                    if (moves != null && moves.ContainsKey(KeyOf(app))) continue;   // a hand move is never undone
                    if (isHelper != null && isHelper(app))
                    {
                        // 2380B: a shortcut that is not a program (a web link, Help, Uninstall) leaves the menu;
                        // search still finds it
                        source.Remove(app);
                        moved++;
                        continue;
                    }
                    Category target = TargetFor(list, app, pickFor(app), moves) ?? uncategorized;
                    if (ReferenceEquals(target, source)) continue;
                    source.Remove(app);
                    target.Add(app);
                    moved++;
                }
            }
            foreach (Category source in sources)
            {
                if (source.Type == AppCategoryType.Standard && source.Count == 0 && source.MissingApps.Count == 0) list.Remove(source);
            }
            return moved;
        }

        /// <summary>The group a program goes into: where the user put it by hand, else its category's group (created
        /// in the menu's order when missing; the finer category is noted on the program). Null when nothing places it.</summary>
        private static Category TargetFor(CategoryList list, ApplicationInfo app, CategoryPick pick, IReadOnlyDictionary<string, string> moves)
        {
            if (moves != null && moves.TryGetValue(KeyOf(app), out string movedTo)) return GroupNamed(list, movedTo);
            if (pick?.Main == null) return null;
            app.SubCategory = pick.Finer;
            return MainGroup(list, pick.Main);
        }

        /// <summary>The group of a main category (named by its freedesktop name), placed among the other category
        /// groups in the menu's order when it is made.</summary>
        public static Category MainGroup(CategoryList list, string column)
        {
            Category cat = list.FirstOrDefault(c => c.Type == AppCategoryType.Standard && c.Name == column);
            if (cat != null) return cat;

            cat = new Category(column, true);
            int order = FreedesktopCategories.Get(column)?.Order ?? int.MaxValue;
            int insertAt = -1, lastColumn = -1;
            for (int i = 0; i < list.Count; i++)
            {
                Category c = list[i];
                if (c.Type != AppCategoryType.Standard || !FreedesktopCategories.IsColumn(c.Name)) continue;
                lastColumn = i;
                if (insertAt < 0 && FreedesktopCategories.Get(c.Name).Order > order) insertAt = i;
            }
            if (insertAt < 0) insertAt = lastColumn >= 0 ? lastColumn + 1 : list.Count;
            list.InsertCategory(insertAt, cat);
            return cat;
        }

        private static Category GroupNamed(CategoryList list, string name)
        {
            if (FreedesktopCategories.IsColumn(name)) return MainGroup(list, name);
            Category cat = list.GetCategory(name);
            // Roda (8 Dec 2026, 2389A): a program dragged into "Uncategorized" by hand stays there
            if (cat != null && cat.Type == AppCategoryType.Uncategorized) return cat;
            if (cat == null || cat.Type != AppCategoryType.Standard)
            {
                cat = new Category(name, true);
                list.Add(cat);
            }
            return cat;
        }

        /// <summary>The names Cairo's old seven groups may have, in every language Roda has (2382C).</summary>
        public static HashSet<string> OldGroupNames()
        {
            var names = new HashSet<string>(StringComparer.Ordinal)
            {
                "Accessories", "Productivity", "Development", "Graphics", "Media", "Internet", "Games"
            };
            foreach (string key in new[]
            {
                "sAppGrabber_Category_Accessories", "sAppGrabber_Category_Productivity", "sAppGrabber_Category_Development",
                "sAppGrabber_Category_Graphics", "sAppGrabber_Category_Media", "sAppGrabber_Category_Internet", "sAppGrabber_Category_Games"
            })
            {
                try { foreach (string name in DisplayString.EveryLanguage(key)) names.Add(name); }
                catch (Exception ex) { ShellLogger.Debug($"ProgramSorter: {key}: {ex.Message}"); }
            }
            return names;
        }
        #endregion
    }
}
