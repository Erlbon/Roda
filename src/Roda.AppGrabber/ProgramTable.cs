// Roda addition (new file, 8 Dec 2026, 2373B). Licensed under the Apache License 2.0.
// Layer 2 of the sorting: Roda's own table of known programs, shipped in Roda (no network ever, 2374A). Two files in
// Categories\: programs.tsv (lines written by hand, they win) and programs-generated.tsv (made once from open data, see
// programs-sources.md there). A key is a normalised program name, exe:<file name> or store:<package name>.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Roda.AppGrabber
{
    public sealed class ProgramTable
    {
        private readonly Dictionary<string, string> _lines = new Dictionary<string, string>(StringComparer.Ordinal);

        private static readonly Lazy<ProgramTable> _shipped = new Lazy<ProgramTable>(() =>
        {
            var t = new ProgramTable();
            t.AddLines(FreedesktopCategories.ReadResource("programs-generated.tsv"));
            t.AddLines(FreedesktopCategories.ReadResource("programs.tsv"));   // hand lines win
            return t;
        });

        /// <summary>The table built into Roda.</summary>
        public static ProgramTable Shipped => _shipped.Value;

        public int Count => _lines.Count;

        /// <summary>Adds the lines of a table file (key TAB categories TAB source); a later line replaces an earlier one.</summary>
        public void AddLines(string text)
        {
            foreach (string raw in (text ?? "").Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                if (line.Length == 0 || line.StartsWith("#")) continue;
                string[] f = line.Split('\t');
                if (f.Length < 2 || f[1].Trim().Length == 0) continue;
                string key = f[0].Trim().ToLowerInvariant();
                if (key.StartsWith("exe:") || key.StartsWith("store:")) { if (key.IndexOf(':') == key.Length - 1) continue; }
                else key = Normalize(key);
                if (key.Length == 0) continue;
                _lines[key] = f[1].Trim();
            }
        }

        public IEnumerable<KeyValuePair<string, string>> Lines => _lines;

        /// <summary>
        /// The categories for a program: first its exe's file name, then its Store package name, then each of its
        /// names (the longest key that equals the normalised name, or begins it followed by a space). Null when the
        /// table does not know it.
        /// </summary>
        public string Lookup(IEnumerable<string> names, string exeFileName, string storePackage)
        {
            if (!string.IsNullOrEmpty(exeFileName) && _lines.TryGetValue("exe:" + exeFileName.Trim().ToLowerInvariant(), out string byExe))
                return byExe;
            if (!string.IsNullOrEmpty(storePackage) && _lines.TryGetValue("store:" + storePackage.Trim().ToLowerInvariant(), out string byStore))
                return byStore;

            foreach (string name in names ?? Enumerable.Empty<string>())
            {
                string n = Normalize(name);
                if (n.Length == 0) continue;
                if (_lines.TryGetValue(n, out string exact)) return exact;
                // the longest key that begins the name: drop the last word until one matches
                string shorter = n;
                for (int cut = shorter.LastIndexOf(' '); cut > 0; cut = shorter.LastIndexOf(' '))
                {
                    shorter = shorter.Substring(0, cut);
                    if (_lines.TryGetValue(shorter, out string prefix)) return prefix;
                }
            }
            return null;
        }

        private static readonly HashSet<string> DroppedWords = new HashSet<string>(StringComparer.Ordinal)
        {
            "x64", "x86", "64-bit", "32-bit", "64bit", "32bit", "arm64", "beta", "preview", "portable"
        };

        private static readonly Regex VersionWord = new Regex(@"^v?\d+(\.\d+)*$", RegexOptions.CultureInvariant);
        private static readonly Regex Parenthesised = new Regex(@"\([^)]*\)", RegexOptions.CultureInvariant);

        /// <summary>
        /// A program name made comparable: lowercase; no ®, ™ or ©; no parts in brackets; every run of characters other
        /// than letters, digits and + # . &amp; - becomes one space; version numbers and words like x64 or portable are
        /// dropped. "Mozilla Firefox (x64 en-US)" becomes "mozilla firefox", "GIMP 2.10.36" becomes "gimp".
        /// </summary>
        public static string Normalize(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "";
            string s = name.ToLowerInvariant().Replace("®", "").Replace("™", "").Replace("©", "");
            s = Parenthesised.Replace(s, " ");
            var sb = new StringBuilder(s.Length);
            foreach (char ch in s)
            {
                bool keep = char.IsLetterOrDigit(ch) || ch == '+' || ch == '#' || ch == '.' || ch == '&' || ch == '-';
                sb.Append(keep ? ch : ' ');
            }
            var words = sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Where(w => !DroppedWords.Contains(w) && !VersionWord.IsMatch(w));
            return string.Join(" ", words).Trim().TrimEnd('.').Trim();
        }

        /// <summary>The package name of a Store app's id ("Microsoft.WindowsCalculator_8wekyb3d8bbwe!App" gives
        /// "Microsoft.WindowsCalculator").</summary>
        public static string StorePackageOf(string appUserModelId)
        {
            if (string.IsNullOrEmpty(appUserModelId)) return null;
            int cut = appUserModelId.IndexOfAny(new[] { '_', '!' });
            return cut > 0 ? appUserModelId.Substring(0, cut) : appUserModelId;
        }
    }
}
