// Roda addition (26 Dec 2026, cards 4342B-4349B). Licensed under the Apache License 2.0. The Media room's deck: what a
// tape, a disc, a station list and a channel list are, and the small sums of its dial and knobs. No windows here, so it
// is tested without any.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Roda.FeatureDesktops.Deck
{
    /// <summary>One thing to play: a file, an address, a station or a channel.</summary>
    public sealed record DeckItem(string Name, string Source);

    /// <summary>What the dial stands for (4345C, and TV for channel lists).</summary>
    public enum DialBand { Radio, Tape, Tv }

    public static class DeckRules
    {
        private static readonly string[] Playable =
        {
            ".mp3", ".flac", ".ogg", ".opus", ".m4a", ".aac", ".wav", ".wma", ".aif", ".aiff", ".ape", ".wv", ".mpc",
            ".mp4", ".mkv", ".avi", ".mov", ".webm", ".wmv", ".mpg", ".mpeg", ".m2ts", ".ts",
        };

        /// <summary>True when <paramref name="file"/> has an audio or video extension the deck plays directly.</summary>
        public static bool IsPlayable(string file) =>
            !string.IsNullOrEmpty(file) && Playable.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase);

        /// <summary>A folder, a single playable audio/video file, or an M3U playlist turned into items to play.</summary>
        public static List<DeckItem> FromSource(string source)
        {
            if (Directory.Exists(source)) return FromFolder(source);
            if (IsPlayable(source)) return new List<DeckItem> { new DeckItem(Path.GetFileNameWithoutExtension(source), source) };
            return ParseList(File.ReadAllText(source), Path.GetDirectoryName(source));
        }

        /// <summary>A folder's files that can be played, in the order of their names (numbers as numbers).</summary>
        public static List<DeckItem> FromFolder(string folder) =>
            Directory.EnumerateFiles(folder)
                .Where(f => Playable.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase))
                .OrderBy(Path.GetFileName, Comparer<string>.Create(CompareNames))
                .Select(f => new DeckItem(Path.GetFileNameWithoutExtension(f), f))
                .ToList();

        /// <summary>The items of an M3U list. A line that is not an address or a full path is a file beside the list.</summary>
        public static List<DeckItem> ParseList(string text, string folder)
        {
            var items = new List<DeckItem>();
            string name = null;
            foreach (string raw in (text ?? "").Split('\n'))
            {
                string line = raw.Trim().TrimStart('\uFEFF');
                if (line.Length == 0) continue;
                if (line.StartsWith("#EXTINF", StringComparison.OrdinalIgnoreCase))
                {
                    name = ExtName(line);
                    continue;
                }
                if (line[0] == '#') continue;
                string source = line.Contains("://") || Path.IsPathRooted(line) || folder == null ? line : Path.GetFullPath(Path.Combine(folder, line));
                items.Add(new DeckItem(name ?? (source.Contains("://") ? source : Path.GetFileNameWithoutExtension(source)), source));
                name = null;
            }
            return items;
        }

        /// <summary>The name after the last comma that is outside quotes: the attributes before it may hold commas.</summary>
        private static string ExtName(string line)
        {
            bool quoted = false;
            for (int i = 0; i < line.Length; i++)
            {
                if (line[i] == '"') quoted = !quoted;
                else if (line[i] == ',' && !quoted)
                {
                    string name = line.Substring(i + 1).Trim();
                    return name.Length > 0 ? name : null;
                }
            }
            return null;
        }

        /// <summary>"Track 2" before "Track 10".</summary>
        public static int CompareNames(string a, string b)
        {
            int i = 0, j = 0;
            while (i < a.Length && j < b.Length)
            {
                if (char.IsAsciiDigit(a[i]) && char.IsAsciiDigit(b[j]))
                {
                    int si = i, sj = j;
                    while (i < a.Length && char.IsAsciiDigit(a[i])) i++;
                    while (j < b.Length && char.IsAsciiDigit(b[j])) j++;
                    string x = a[si..i].TrimStart('0'), y = b[sj..j].TrimStart('0');
                    int c = x.Length != y.Length ? x.Length.CompareTo(y.Length) : string.CompareOrdinal(x, y);
                    if (c != 0) return c;
                    continue;
                }
                int d = char.ToUpperInvariant(a[i]).CompareTo(char.ToUpperInvariant(b[j]));
                if (d != 0) return d;
                i++;
                j++;
            }
            return (a.Length - i).CompareTo(b.Length - j);
        }

        /// <summary>The names on the dial: all of a short list, else the seven around the one tuned in (a channel list can
        /// hold thousands).</summary>
        public static (int First, int Shown) DialWindow(int count, int current)
        {
            const int most = 7;
            if (count <= most) return (0, Math.Max(0, count));
            return (Math.Clamp(current - most / 2, 0, count - most), most);
        }

        /// <summary>Which of <paramref name="count"/> stations the dial points at, 0 to 1 along it.</summary>
        public static int Station(double along, int count) => count <= 0 ? -1 : Math.Clamp((int)(along * count), 0, count - 1);

        /// <summary>Where station <paramref name="index"/> stands along the dial: the middle of its share.</summary>
        public static double StationAt(int index, int count) => count <= 0 ? 0 : (Math.Clamp(index, 0, count - 1) + 0.5) / count;

        /// <summary>"3:42", "1:02:05".</summary>
        public static string Clock(double seconds)
        {
            var t = TimeSpan.FromSeconds(Math.Max(0, Math.Floor(seconds)));
            return t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{t.Minutes}:{t.Seconds:00}";
        }

        /// <summary>Starter public internet radio stations so the RADIO dial is ready out of the box.</summary>
        public static readonly IReadOnlyList<DeckItem> StarterStations = new[]
        {
            new DeckItem("NRK P1", "https://lyd.nrk.no/nrk_radio_p1_ostlandssendingen_mp3_h"),
            new DeckItem("NRK P2", "https://lyd.nrk.no/nrk_radio_p2_mp3_h"),
            new DeckItem("NRK P3", "https://lyd.nrk.no/nrk_radio_p3_mp3_h"),
            new DeckItem("NRK Jazz", "https://lyd.nrk.no/nrk_radio_jazz_mp3_h"),
            new DeckItem("NRK Klassisk", "https://lyd.nrk.no/nrk_radio_klassisk_mp3_h"),
            new DeckItem("Radio Paradise", "https://stream.radioparadise.com/aac-320"),
            new DeckItem("SomaFM Groove", "https://ice1.somafm.com/groovesalad-128-mp3"),
        };
    }

    /// <summary>What the deck remembers: one small file in the Roda folder.</summary>
    public sealed class DeckMemory
    {
        public bool Folded { get; set; }
        public bool Silent { get; set; }                 // 4349B: the deck's own sounds switched off
        public DialBand Band { get; set; } = DialBand.Tape;
        public double Bass { get; set; }
        public double Treble { get; set; }
        /// <summary>The tape last put in: a folder or an M3U list.</summary>
        public string Tape { get; set; }
        /// <summary>The disc last put in: a drive ("D:") or an album folder.</summary>
        public string Disc { get; set; }
        /// <summary>The TV channel list: an M3U file or an http(s) address of one.</summary>
        public string Channels { get; set; }
        public List<DeckItem> Stations { get; set; } = new List<DeckItem>();
        public bool StationsSeeded { get; set; }
        public int Station { get; set; }
        public int Channel { get; set; }

        public static DeckMemory Load(string file)
        {
            if (!File.Exists(file)) return new DeckMemory();
            DeckMemory memory = JsonSerializer.Deserialize<DeckMemory>(File.ReadAllText(file)) ?? new DeckMemory();
            memory.Stations ??= new List<DeckItem>();
            return memory;
        }

        public void Save(string file)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllText(file, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
    }
}
#endif
