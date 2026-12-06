// Roda addition (new file, 6 Dec 2026, 2026A 2031B). Licensed under the Apache License 2.0.
// The Programs menu fills itself, now that the App Grabber's window is gone (2031B):
//  - on the first run every installed program is sorted into a group by its name, with the App Grabber's own list of
//    known programs (moved here from AppGrabberUI.xaml.cs); the rest go under "Uncategorized" (2026A);
//  - at each later start, a program installed since the last start goes into the group "New" (2031B).
// "Since the last start" is kept in %LOCALAPPDATA%\Roda\programs-seen.txt, one program key a line, so a program the
// user removed from the menu does not come back as new.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Roda.Common;
using ManagedShell.Common.Logging;

namespace Roda.AppGrabber
{
    public static class ProgramSorter
    {
        // categories
        private static string accessories = Common.Localization.DisplayString.sAppGrabber_Category_Accessories;
        private static string productivity = Common.Localization.DisplayString.sAppGrabber_Category_Productivity;
        private static string development = Common.Localization.DisplayString.sAppGrabber_Category_Development;
        private static string graphics = Common.Localization.DisplayString.sAppGrabber_Category_Graphics;
        private static string media = Common.Localization.DisplayString.sAppGrabber_Category_Media;
        private static string internet = Common.Localization.DisplayString.sAppGrabber_Category_Internet;
        private static string games = Common.Localization.DisplayString.sAppGrabber_Category_Games;

        private static readonly string[] KnownNames = {
            // accessories
            "File Explorer|full|" + accessories,
            "Windows Explorer|full|" + accessories,
            "Command Prompt|full|" + accessories,
            "Calculator|full|" + accessories,
            "Notepad|full|" + accessories,
            "Snipping Tool|full|" + accessories,
            "Wordpad|full|" + accessories,
            "Sticky Notes|full|" + accessories,
            "Paint|full|" + accessories,
            // productivity
            "LibreOffice|contains|" + productivity,
            "OpenOffice|contains|" + productivity,
            "Access 20|contains|" + productivity,
            "Excel 20|contains|" + productivity,
            "Lync 20|contains|" + productivity,
            "PowerPoint 20|contains|" + productivity,
            "Publisher 20|contains|" + productivity,
            "OneNote 20|contains|" + productivity,
            "Outlook 20|contains|" + productivity,
            "Skype for Business 20|contains|" + productivity,
            "Word 20|contains|" + productivity,
            "Visio 20|contains|" + productivity,
            "Access|full|" + productivity,
            "Excel|full|" + productivity,
            "PowerPoint|full|" + productivity,
            "Publisher|full|" + productivity,
            "OneNote|full|" + productivity,
            "Outlook|full|" + productivity,
            "Word|full|" + productivity,
            "Visio|full|" + productivity,
            "SumatraPDF|full|" + productivity,
            "Microsoft Teams|full|" + productivity,
            // development
            "Android Studio|contains|" + development,
            "Eclipse|contains|" + development,
            "Netbeans IDE|contains|" + development,
            "Notepad++|full|" + development,
            "Sublime Text|contains|" + development,
            "Visual Studio 20|contains|" + development,
            // graphics
            "Adobe After Effects|contains|" + graphics,
            "Adobe Illustrator|contains|" + graphics,
            "Adobe InDesign|contains|" + graphics,
            "Adobe Dreamweaver|contains|" + graphics,
            "Adobe Photoshop|contains|" + graphics,
            "Adobe Premiere|contains|" + graphics,
            "GIMP |contains|" + graphics,
            "Inkscape|contains|" + graphics,
            // media
            "Windows Media Player|full|" + media,
            "Spotify|full|" + media,
            "iTunes|full|" + media,
            "Audacity|full|" + media,
            "VLC media player|full|" + media,
            // internet
            "Firefox|contains|" + internet,
            "Thunderbird|contains|" + internet,
            "Chrome|contains|" + internet,
            "Remote Desktop Connection|full|" + internet,
            "PuTTY|full|" + internet,
            "WinSCP|full|" + internet,
            "FileZilla|full|" + internet,
            "Pidgin|full|" + internet,
            "OneDrive|full|" + internet,
            "Backup and Sync from Google|full|" + internet,
            "Dropbox|full|" + internet,
            "Skype|full|" + internet,
            "Twitter|full|" + internet,
            "Microsoft Edge|full|" + internet,
            "Internet Explorer|full|" + internet,
            "Slack|full|" + internet,
            "PureCloud|full|" + internet,
            "Discord|full|" + internet,
            // games
            "Steam|full|" + games,
            "Epic Games|full|" + games,
            "Uplay|full|" + games,
            "Battle.net|full|" + games,
            "OBS Studio|contains|" + games,
            "Origin|full|" + games
        };

        /// <summary>The group for a program by its name, or null when it is not a known program.</summary>
        public static string GroupFor(ApplicationInfo app)
        {
            string name = app.IsStoreApp ? app.Name : Path.GetFileNameWithoutExtension(app.Path ?? "");
            if (string.IsNullOrEmpty(name)) return null;
            foreach (string known in KnownNames)
            {
                string[] parts = known.Split('|');
                if (parts[1] == "full" && parts[0] == name) return parts[2];
                if (parts[1] == "contains" && name.Contains(parts[0])) return parts[2];
            }
            return null;
        }

        /// <summary>What identifies a program between starts: the Store app's id, or the shortcut's path.</summary>
        public static string KeyOf(ApplicationInfo app) =>
            ((app.IsStoreApp ? app.Target : app.Path) ?? app.Name ?? "").Trim().ToLowerInvariant();

        private static string SeenFile => Path.Combine(RodaPaths.DataFolder, "programs-seen.txt");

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

        public static void WriteSeen(IEnumerable<string> keys)
        {
            try
            {
                Directory.CreateDirectory(RodaPaths.DataFolder);
                File.WriteAllLines(SeenFile, keys.Distinct().OrderBy(k => k));
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"ProgramSorter: could not write {SeenFile}: {ex.Message}");
            }
        }

        /// <summary>
        /// Puts the installed programs into the Programs menu. Runs on the UI thread (the list is bound to the menu).
        /// sortAll: the first run (no Programs-list file yet): every program not in the menu is sorted by name.
        /// Otherwise only the programs not seen before go into "New"; seen is null the first time this runs on a PC
        /// that already had a Programs list, and then nothing is added (all are only noted). Returns how many were added.
        /// </summary>
        public static int Fill(CategoryList list, IList<ApplicationInfo> installed, HashSet<string> seen, bool sortAll)
        {
            var inMenu = new HashSet<string>(list.FlatList.Select(KeyOf));
            int added = 0;
            foreach (ApplicationInfo app in installed)
            {
                string key = KeyOf(app);
                if (key.Length == 0 || inMenu.Contains(key)) continue;

                Category target;
                if (sortAll)
                {
                    string group = GroupFor(app);
                    target = group == null ? list.GetSpecialCategory(AppCategoryType.Uncategorized) : GroupNamed(list, group);
                }
                else
                {
                    if (seen == null || seen.Contains(key)) continue;
                    target = GroupNamed(list, NewGroupName);
                }

                if (target == null) continue;
                target.Add(app);
                inMenu.Add(key);
                added++;
            }
            return added;
        }

        /// <summary>The group a program installed since the last start goes into.</summary>
        public const string NewGroupName = "New";

        private static Category GroupNamed(CategoryList list, string name)
        {
            Category cat = list.GetCategory(name);
            if (cat == null)
            {
                cat = new Category(name, true);
                list.Add(cat);
            }
            return cat;
        }
    }
}
