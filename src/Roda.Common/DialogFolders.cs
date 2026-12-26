// Roda addition (new file, 25 Dec 2026, card 4254A). Licensed under the Apache License 2.0, like the rest of this tree.
// The folders you work in, for the strip beside another program's Open or Save box (FolderStrip, Roda.MenuBar): the one
// in Dossier, the last one from the Files menu, and the last one the program used. The first is read from Dossier's own
// settings file, the last from the list Windows keeps for its boxes. Only read; the strip writes nothing down.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace Roda.Common
{
    /// <summary>A folder to offer. <see cref="From"/> says where Roda has it from, in English.</summary>
    public sealed record DialogFolder(string From, string Path);

    public static class DialogFolders
    {
        // a folder on a drive that is away can take many seconds to answer; the others are not held up by it for longer
        private static readonly TimeSpan Limit = TimeSpan.FromSeconds(1);

        private const string WindowsList = @"Software\Microsoft\Windows\CurrentVersion\Explorer\ComDlg32\LastVisitedPidlMRU";

        public static string DossierSettings => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Erlbon", "Dossier", "dossier.ini");

        /// <summary>The folders for a box of <paramref name="program"/> (its file name, "notepad.exe"), each once. One that
        /// is gone, or does not answer in time, is left out.</summary>
        public static async Task<List<DialogFolder>> Read(string program, string dossierSettings, string lastFromFilesMenu)
        {
            var sources = new (string From, Func<string> Path)[]
            {
                ("In Dossier", () => InDossier(dossierSettings)),
                ("Last from the Files menu", () => lastFromFilesMenu),
                ("Last used here", () => LastUsedBy(program)),
            };
            StaAnswer<string>[] answers = await StaWork.All(sources.Select(s => (Func<string>)(() => IfThere(s.Path()))).ToList(), Limit);
            return sources.Zip(answers, (s, a) => new DialogFolder(s.From, a.Value)).Where(f => f.Path != null)
                .DistinctBy(f => f.Path, StringComparer.OrdinalIgnoreCase).ToList();
        }

        // Dossier's home page, a server or a place inside an archive is no folder an Open box can go to
        private static string IfThere(string path) =>
            Path.IsPathFullyQualified(path ?? "") && Directory.Exists(path) ? Path.TrimEndingDirectorySeparator(Path.GetFullPath(path)) : null;

        /// <summary>The folder in Dossier: the one it is in now, or, from a Dossier that only writes when it closes, its left
        /// panel then.</summary>
        internal static string InDossier(string settingsFile)
        {
            (string now, string left) = DossierPanels(settingsFile);
            return now ?? left;
        }

        /// <summary>The folder Dossier is in now; null from a Dossier that only writes when it closes.</summary>
        public static string NowInDossier(string settingsFile) => DossierPanels(settingsFile).Now;

        private static (string Now, string Left) DossierPanels(string settingsFile)
        {
            if (!File.Exists(settingsFile)) return default;
            using var reader = new StreamReader(new FileStream(settingsFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
            string now = null, left = null, section = null;
            while (reader.ReadLine() is string line)
            {
                if (line.StartsWith('[')) section = line;
                else if (section != "[panel]") continue;
                else if (line.StartsWith("current=")) now = Unescape(line.Substring("current=".Length));
                else if (line.StartsWith("left=")) left = Unescape(line.Substring("left=".Length));
            }
            return (now, left);
        }

        // Qt writes a backslash as two, a letter it cannot write as \x and its number, and a value with a comma in quotes
        private static string Unescape(string value) =>
            Regex.Replace(value.Trim('"'), @"\\(?:x([0-9a-fA-F]{1,4})|(.))",
                m => m.Groups[1].Success ? ((char)int.Parse(m.Groups[1].Value, NumberStyles.HexNumber)).ToString() : m.Groups[2].Value);

        /// <summary>The folder Windows' boxes were last closed in with Open or Save in this program: Windows keeps one for
        /// each program, by its file name.</summary>
        private static string LastUsedBy(string program)
        {
            if (string.Equals(program, "PickerHost.exe", StringComparison.OrdinalIgnoreCase)) return null;   // it shows the boxes of every Store app
            using RegistryKey list = Registry.CurrentUser.OpenSubKey(WindowsList);
            return list?.GetValue("MRUListEx") is byte[] order ? LastUsed(program, order, entry => list.GetValue(entry) as byte[]) : null;
        }

        /// <param name="order">The numbers of the entries, the newest first, and -1 at the end.</param>
        /// <param name="entry">An entry: the program's file name, a zero, and the folder as Windows' own item list.</param>
        internal static string LastUsed(string program, byte[] order, Func<string, byte[]> entry)
        {
            foreach (int number in MemoryMarshal.Cast<byte, int>(order).ToArray())
            {
                if (number < 0 || entry(number.ToString(CultureInfo.InvariantCulture)) is not byte[] data) continue;
                string text = Encoding.Unicode.GetString(data);
                int end = text.IndexOf('\0');
                if (end < 0 || !text.Substring(0, end).Equals(program, StringComparison.OrdinalIgnoreCase)) continue;
                var path = new StringBuilder(260);
                return SHGetPathFromIDList(data.Skip((end + 1) * 2).ToArray(), path) ? path.ToString() : null;
            }
            return null;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern bool SHGetPathFromIDList(byte[] items, StringBuilder path);
    }
}
