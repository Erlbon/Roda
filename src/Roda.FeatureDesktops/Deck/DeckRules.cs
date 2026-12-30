// Roda addition (26 Dec 2026, cards 4342B-4349B). Licensed under the Apache License 2.0. The Media room's deck: what a
// tape, a disc, a station list and a channel list are, and the small sums of its dial and knobs. No windows here, so it
// is tested without any.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace Roda.FeatureDesktops.Deck
{
    /// <summary>One thing to play: a file, an address, a station or a channel.</summary>
    public sealed record DeckItem(
        string Name,
        string Source,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<string> Options = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string Group = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string StreamId = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string ArtUrl = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string LyricsUrl = null);

    public sealed class CategoryFilter
    {
        /// <summary>"only" (allowlist — future-proof against newly added junk groups) or "hide" (blocklist).</summary>
        public string Mode { get; set; } = "hide";
        public List<string> Categories { get; set; } = new List<string>();

        public bool Allows(string categoryName)
        {
            string name = (categoryName ?? "").Trim();
            if (name.Length == 0) return !string.Equals(Mode, "only", StringComparison.OrdinalIgnoreCase);
            bool listed = Categories.Any(c => string.Equals(c, name, StringComparison.OrdinalIgnoreCase));
            return string.Equals(Mode, "only", StringComparison.OrdinalIgnoreCase) ? listed : !listed;
        }

        public HashSet<string> ComputeHidden(IEnumerable<string> allCategories)
        {
            var hidden = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string c in allCategories)
                if (!Allows(c)) hidden.Add(c);
            return hidden;
        }

        public static CategoryFilter FromHidden(IReadOnlyList<string> allCategories, IReadOnlySet<string> hidden)
        {
            var kept = allCategories.Where(c => !hidden.Contains(c)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var hid = allCategories.Where(c => hidden.Contains(c)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (hid.Count == 0) return null;
            return kept.Count <= hid.Count
                ? new CategoryFilter { Mode = "only", Categories = kept }
                : new CategoryFilter { Mode = "hide", Categories = hid };
        }
    }

    public sealed class ResumeEntry
    {
        public double Position { get; set; }
        public double Length { get; set; }
        public long UpdatedUtc { get; set; }
    }

    /// <summary>What the dial stands for (4345C, and TV for channel lists).</summary>
    public enum DialBand { Radio, Tape, Tv }

    public static class DeckRules
    {
        private static readonly string[] Playable =
        {
            ".mp3", ".flac", ".ogg", ".opus", ".m4a", ".aac", ".wav", ".wma", ".aif", ".aiff", ".ape", ".wv", ".mpc",
            ".mp4", ".mkv", ".avi", ".mov", ".webm", ".wmv", ".mpg", ".mpeg", ".m2ts", ".ts",
            ".mod", ".s3m", ".xm", ".it", ".mptm", ".mo3", ".med", ".mtm", ".669", ".okt", ".stm",
            ".far", ".ult", ".umx", ".dbm", ".dmf", ".j2b", ".plm", ".psm", ".ptm", ".amf", ".ams", ".mdl", ".sfx", ".stp",
            ".sid", ".spc", ".nsf", ".nsfe", ".gbs", ".vgm", ".vgz", ".hes", ".ay", ".sap", ".kss", ".gym",
            ".mid", ".midi", ".rmi", ".kar",
        };

        private static readonly string[] AmigaPrefixes = { "mod.", "s3m.", "xm.", "it.", "med.", "okt." };
        private static readonly string[] MidiExtensions = { ".mid", ".midi", ".rmi", ".kar" };

        /// <summary>True when <paramref name="file"/> has an audio, video, tracker, chiptune, or MIDI extension (or Amiga mod.* prefix) the deck plays directly.</summary>
        public static bool IsPlayable(string file)
        {
            if (string.IsNullOrEmpty(file)) return false;
            string ext = Path.GetExtension(file);
            if (!string.IsNullOrEmpty(ext) && Playable.Contains(ext, StringComparer.OrdinalIgnoreCase)) return true;
            string name = Path.GetFileName(file);
            if (!string.IsNullOrEmpty(name))
                foreach (string pfx in AmigaPrefixes)
                    if (name.StartsWith(pfx, StringComparison.OrdinalIgnoreCase) && name.Length > pfx.Length) return true;
            return false;
        }

        public static bool IsMidi(string file) =>
            !string.IsNullOrEmpty(file) && MidiExtensions.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase);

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
                .Where(IsPlayable)
                .OrderBy(Path.GetFileName, Comparer<string>.Create(CompareNames))
                .Select(f => new DeckItem(Path.GetFileNameWithoutExtension(f), f))
                .ToList();

        /// <summary>The items of an M3U list. A line that is not an address or a full path is a file beside the list.
        /// Preserves #EXTVLCOPT stream options (user-agent, referrer, RTSP credentials) and strips credentials from fallback display names.</summary>
        public static List<DeckItem> ParseList(string text, string folder)
        {
            var items = new List<DeckItem>();
            string name = null;
            string group = null;
            List<string> options = null;
            foreach (string raw in (text ?? "").Split('\n'))
            {
                string line = raw.Trim().TrimStart('\uFEFF');
                if (line.Length == 0) continue;
                if (line.StartsWith("#EXTINF", StringComparison.OrdinalIgnoreCase))
                {
                    name = ExtName(line);
                    group = ExtAttr(line, "group-title");
                    ExtractExtInfOptions(line, ref options);
                    continue;
                }
                if (line.StartsWith("#EXTVLCOPT:", StringComparison.OrdinalIgnoreCase))
                {
                    string opt = line.Substring("#EXTVLCOPT:".Length).Trim();
                    if (opt.Length > 0) (options ??= new List<string>()).Add(opt);
                    continue;
                }
                if (line[0] == '#') continue;
                string source = line.Contains("://") || Path.IsPathRooted(line) || folder == null ? line : Path.GetFullPath(Path.Combine(folder, line));
                string displayName = name ?? (source.Contains("://") ? SafeDisplayUrl(source) : Path.GetFileNameWithoutExtension(source));
                items.Add(new DeckItem(displayName, source, options, string.IsNullOrWhiteSpace(group) ? null : group));
                name = null;
                group = null;
                options = null;
            }
            return items;
        }

        public static List<DeckItem> ApplyCategoryFilter(List<DeckItem> items, CategoryFilter filter) =>
            filter == null ? items : items.Where(i => filter.Allows(i.Group)).ToList();

        public static string ResumeKey(string source)
        {
            string s = (source ?? "").Trim();
            if (Uri.TryCreate(s, UriKind.Absolute, out Uri uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
            {
                string[] segs = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
                if (segs.Length >= 4 && (string.Equals(segs[0], "movie", StringComparison.OrdinalIgnoreCase) || string.Equals(segs[0], "series", StringComparison.OrdinalIgnoreCase)))
                    return $"xtream:{segs[0].ToLowerInvariant()}:{uri.Host.ToLowerInvariant()}:{segs[^1]}";
                return $"{uri.Scheme}://{uri.Host}{uri.AbsolutePath}";
            }
            return s.ToLowerInvariant();
        }

        public static double? GetResumeSeconds(DeckMemory memory, string source)
        {
            if (memory?.ResumePositions == null || string.IsNullOrWhiteSpace(source)) return null;
            string key = ResumeKey(source);
            if (!memory.ResumePositions.TryGetValue(key, out ResumeEntry entry)) return null;
            if (entry.Position < 15 || entry.Length < 90 || entry.Position >= entry.Length - 20) return null;
            return entry.Position;
        }

        public static bool RecordResume(DeckMemory memory, string source, double position, double length, bool seekable)
        {
            if (memory == null || !seekable || string.IsNullOrWhiteSpace(source) || length < 90) return false;
            memory.ResumePositions ??= new Dictionary<string, ResumeEntry>(StringComparer.OrdinalIgnoreCase);
            string key = ResumeKey(source);
            if (position < 15 || position >= length - 20 || position / length >= 0.94)
                return memory.ResumePositions.Remove(key);

            memory.ResumePositions[key] = new ResumeEntry
            {
                Position = Math.Round(position, 1),
                Length = Math.Round(length, 1),
                UpdatedUtc = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
            };
            if (memory.ResumePositions.Count > 100)
            {
                foreach (string old in memory.ResumePositions.OrderBy(kv => kv.Value.UpdatedUtc).Take(memory.ResumePositions.Count - 100).Select(kv => kv.Key).ToList())
                    memory.ResumePositions.Remove(old);
            }
            return true;
        }

        private static void ExtractExtInfOptions(string line, ref List<string> options)
        {
            string ua = ExtAttr(line, "http-user-agent") ?? ExtAttr(line, "user-agent");
            if (!string.IsNullOrEmpty(ua)) (options ??= new List<string>()).Add("http-user-agent=" + ua);
            string referer = ExtAttr(line, "http-referrer") ?? ExtAttr(line, "http-referer");
            if (!string.IsNullOrEmpty(referer)) (options ??= new List<string>()).Add("http-referrer=" + referer);
        }

        private static string ExtAttr(string line, string attrName)
        {
            string needle = attrName + "=\"";
            int idx = line.IndexOf(needle, StringComparison.OrdinalIgnoreCase);
            if (idx < 0) return null;
            int start = idx + needle.Length;
            int end = line.IndexOf('"', start);
            return end > start ? line.Substring(start, end - start).Trim() : null;
        }

        /// <summary>Display-safe fallback when an M3U URL entry has no #EXTINF title: strips user:pass@ and query credentials.</summary>
        public static string SafeDisplayUrl(string url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out Uri uri)) return url;
            string host = uri.IsDefaultPort ? uri.Host : $"{uri.Host}:{uri.Port}";
            string path = string.IsNullOrEmpty(uri.AbsolutePath) || uri.AbsolutePath == "/" ? "" : uri.AbsolutePath;
            return $"{uri.Scheme}://{host}{path}";
        }

        /// <summary>Downloads a remote M3U playlist with a standard player User-Agent (avoiding HTTP 883/884 blocks)
        /// and translates any http(s)://user:pass@host/ URL into an HTTP Basic Authorization header.</summary>
        public static async Task<string> FetchListAsync(HttpClient client, string url, string userAgent = null)
        {
            async Task<(int StatusCode, string Body)> Send(string ua)
            {
                Uri target = new Uri(url);
                AuthenticationHeaderValue auth = null;
                if (!string.IsNullOrEmpty(target.UserInfo))
                {
                    var builder = new UriBuilder(target) { UserName = "", Password = "" };
                    target = builder.Uri;
                    string decoded = Uri.UnescapeDataString(new Uri(url).UserInfo);
                    auth = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes(decoded)));
                }
                using var req = new HttpRequestMessage(HttpMethod.Get, target);
                req.Headers.TryAddWithoutValidation("User-Agent", ua);
                if (auth != null) req.Headers.Authorization = auth;
                using HttpResponseMessage resp = await client.SendAsync(req).ConfigureAwait(false);
                int code = (int)resp.StatusCode;
                if (code < 200 || code >= 300) return (code, null);
                return (code, await resp.Content.ReadAsStringAsync().ConfigureAwait(false));
            }

            string primary = string.IsNullOrWhiteSpace(userAgent) ? XtreamClient.DefaultUserAgent : userAgent.Trim();
            (int code, string body) = await Send(primary).ConfigureAwait(false);
            if (code is 403 or 883 or 884 && string.IsNullOrWhiteSpace(userAgent))
                (code, body) = await Send(XtreamClient.FallbackUserAgent).ConfigureAwait(false);
            if (code < 200 || code >= 300)
                throw new HttpRequestException($"HTTP {code}");
            return body;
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

        /// <summary>Centered zone position (0 to 1) of <paramref name="index"/> across an entire station/channel band.</summary>
        public static double BandPosition(int index, int count) =>
            count <= 0 ? 0 : (Math.Clamp(index, 0, count - 1) + 0.5) / count;

        /// <summary>Which item of <paramref name="count"/> stands at <paramref name="along"/> (0 to 1) along the full band.</summary>
        public static int BandIndex(double along, int count) =>
            count <= 0 ? -1 : Math.Clamp((int)(Math.Clamp(along, 0, 1) * count), 0, count - 1);

        /// <summary>Combines user-added stations with a fetched directory, deduplicating by stream address.</summary>
        public static List<DeckItem> CombineStations(IReadOnlyList<DeckItem> custom, IReadOnlyList<DeckItem> directory)
        {
            var result = new List<DeckItem>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (custom != null)
                foreach (DeckItem item in custom)
                    if (seen.Add(item.Source)) result.Add(item);
            if (directory != null)
                foreach (DeckItem item in directory)
                    if (seen.Add(item.Source)) result.Add(item);
            return result;
        }

        /// <summary>"3:42", "1:02:05".</summary>
        public static string Clock(double seconds)
        {
            var t = TimeSpan.FromSeconds(Math.Max(0, Math.Floor(seconds)));
            return t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{t.Minutes}:{t.Seconds:00}";
        }

        /// <summary>Starter public internet radio stations so the RADIO dial works immediately even offline.</summary>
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

        /// <summary>Sentinel source value for Memory.Channels when the user's ordered Favourite channels list is active.</summary>
        public const string FavouritesSource = "roda:favourites";
        public const string SceneRadioSource = "roda:radio:scene";
        public const string SavedTvPrefix = "roda:saved:tv:";
        public const string SavedRadioPrefix = "roda:saved:radio:";

        /// <summary>Verified open Demoscene &amp; Chiptune internet radio streams.</summary>
        public static readonly IReadOnlyList<DeckItem> SceneRadioStations = new[]
        {
            new DeckItem("SLAY Radio (C64 Remixes)", "https://www.slayradio.org/tune_in.php/128kbps/listen.m3u"),
            new DeckItem("Kohina (Old School Demo & Game)", "https://kohina.brona.dk/icecast/stream.ogg"),
            new DeckItem("Nectarine Demoscene Radio", "https://stream.rcast.net/233627"),
            new DeckItem("SomaFM DEF CON Radio", "https://ice1.somafm.com/defcon-128-mp3"),
            new DeckItem("SomaFM Space Station", "https://ice1.somafm.com/spacestation-128-mp3"),
        };

        /// <summary>Open IPTV channel directories from iptv-org/iptv (standard M3U playlists).</summary>
        public static readonly IReadOnlyList<DeckItem> TvDirectories = new[]
        {
            new DeckItem("Open IPTV — Norway", "https://iptv-org.github.io/iptv/countries/no.m3u"),
            new DeckItem("Open IPTV — All channels", "https://iptv-org.github.io/iptv/index.m3u"),
            new DeckItem("Open IPTV — News", "https://iptv-org.github.io/iptv/categories/news.m3u"),
            new DeckItem("Open IPTV — Music", "https://iptv-org.github.io/iptv/categories/music.m3u"),
            new DeckItem("Open IPTV — Documentary", "https://iptv-org.github.io/iptv/categories/documentary.m3u"),
            new DeckItem("Open IPTV — Classic", "https://iptv-org.github.io/iptv/categories/classic.m3u"),
            new DeckItem("Open IPTV — Movies", "https://iptv-org.github.io/iptv/categories/movies.m3u"),
            new DeckItem("Open IPTV — United Kingdom", "https://iptv-org.github.io/iptv/countries/uk.m3u"),
            new DeckItem("Open IPTV — United States", "https://iptv-org.github.io/iptv/countries/us.m3u"),
            new DeckItem("Open IPTV — Sweden", "https://iptv-org.github.io/iptv/countries/se.m3u"),
            new DeckItem("Open IPTV — Denmark", "https://iptv-org.github.io/iptv/countries/dk.m3u"),
            new DeckItem("Open IPTV — Germany", "https://iptv-org.github.io/iptv/countries/de.m3u"),
        };

        /// <summary>Open public radio directories from iprd-org/IPRD (standard M3U playlists) plus curated Demoscene radio.</summary>
        public static readonly IReadOnlyList<DeckItem> RadioDirectories = new[]
        {
            new DeckItem("IPRD — Norway", "https://raw.githubusercontent.com/iprd-org/IPRD/main/streams/no/no.m3u"),
            new DeckItem("Demoscene & Chiptune Radio", SceneRadioSource),
            new DeckItem("IPRD — United Kingdom", "https://raw.githubusercontent.com/iprd-org/IPRD/main/streams/gb/gb.m3u"),
            new DeckItem("IPRD — United States", "https://raw.githubusercontent.com/iprd-org/IPRD/main/streams/us/us.m3u"),
            new DeckItem("IPRD — Sweden", "https://raw.githubusercontent.com/iprd-org/IPRD/main/streams/se/se.m3u"),
            new DeckItem("IPRD — Denmark", "https://raw.githubusercontent.com/iprd-org/IPRD/main/streams/dk/dk.m3u"),
            new DeckItem("IPRD — Germany", "https://raw.githubusercontent.com/iprd-org/IPRD/main/streams/de/de.m3u"),
            new DeckItem("IPRD — France", "https://raw.githubusercontent.com/iprd-org/IPRD/main/streams/fr/fr.m3u"),
        };

        /// <summary>Default iptv-org directory URL matching a two-letter ISO region code (falls back to all open channels).</summary>
        public static string DefaultTvDirectory(string regionCode)
        {
            string cc = (regionCode ?? "").Trim().ToLowerInvariant();
            if (cc == "gb") cc = "uk";
            string url = $"https://iptv-org.github.io/iptv/countries/{cc}.m3u";
            return TvDirectories.Any(d => string.Equals(d.Source, url, StringComparison.OrdinalIgnoreCase))
                ? url : TvDirectories[1].Source;
        }

        /// <summary>Default IPRD radio directory URL matching a two-letter ISO region code (falls back to Norway/US).</summary>
        public static string DefaultRadioDirectory(string regionCode)
        {
            string cc = (regionCode ?? "").Trim().ToLowerInvariant();
            if (cc == "uk") cc = "gb";
            string url = $"https://raw.githubusercontent.com/iprd-org/IPRD/main/streams/{cc}/{cc}.m3u";
            return RadioDirectories.Any(d => string.Equals(d.Source, url, StringComparison.OrdinalIgnoreCase))
                ? url : RadioDirectories[0].Source;
        }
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
        /// <summary>The TV channel list: an M3U file, an http(s) address of one, or DeckRules.FavouritesSource.</summary>
        public string Channels { get; set; }
        /// <summary>Last non-favourites TV directory/file so the user can flip between Favourites and All channels cleanly.</summary>
        public string LastChannelDirectory { get; set; }
        /// <summary>The user's ordered favourite TV channels.</summary>
        public List<DeckItem> FavouriteChannels { get; set; } = new List<DeckItem>();
        /// <summary>Remembered custom TV M3U files and URLs (URLs with embedded credentials are DPAPI-encrypted).</summary>
        public List<SavedSource> SavedChannelLists { get; set; } = new List<SavedSource>();
        /// <summary>Remembered custom Radio M3U files and URLs (URLs with embedded credentials are DPAPI-encrypted).</summary>
        public List<SavedSource> SavedRadioLists { get; set; } = new List<SavedSource>();
        /// <summary>Optional Xtream Codes account (password stored DPAPI-encrypted).</summary>
        public XtreamAccount Xtream { get; set; }
        /// <summary>Connected self-hosted media servers (Subsonic/Navidrome, Jellyfin/Emby, Plex — DPAPI-encrypted secrets).</summary>
        public List<MediaServerAccount> MediaServers { get; set; } = new List<MediaServerAccount>();
        /// <summary>Per-source category filters (xtream:live, xtream:movies, or saved M3U token/URL).</summary>
        public Dictionary<string, CategoryFilter> CategoryFilters { get; set; } = new Dictionary<string, CategoryFilter>(StringComparer.OrdinalIgnoreCase);
        /// <summary>Remembered watch positions for seekable movies and videos (capped to 100 recent entries).</summary>
        public Dictionary<string, ResumeEntry> ResumePositions { get; set; } = new Dictionary<string, ResumeEntry>(StringComparer.OrdinalIgnoreCase);
        /// <summary>The open radio station directory (IPRD or custom M3U address; empty string = custom stations only).</summary>
        public string RadioDirectory { get; set; }
        public List<DeckItem> Stations { get; set; } = new List<DeckItem>();
        public bool StationsSeeded { get; set; }
        public int Station { get; set; }
        public int Channel { get; set; }
        /// <summary>Auto-persisted TV hardware preferences (flyout see-through %, Fill CRT crop, glowing vs black raster dots).</summary>
        public int TvGlassPercent { get; set; } = 70;
        public bool TvFillScreen { get; set; } = true;
        public bool TvGlowRaster { get; set; } = true;
        public bool TvScanlines { get; set; }
        public bool ShowTvForMusic { get; set; }
        public bool OnlineLyrics { get; set; } = true;
        public bool LoudnessNorm { get; set; } = true;
        public string EqPreset { get; set; } = "flat";

        public static DeckMemory Load(string file)
        {
            if (!File.Exists(file)) return new DeckMemory();
            DeckMemory memory = JsonSerializer.Deserialize<DeckMemory>(File.ReadAllText(file)) ?? new DeckMemory();
            memory.Stations ??= new List<DeckItem>();
            memory.FavouriteChannels ??= new List<DeckItem>();
            memory.SavedChannelLists ??= new List<SavedSource>();
            memory.SavedRadioLists ??= new List<SavedSource>();
            memory.MediaServers ??= new List<MediaServerAccount>();
            memory.CategoryFilters = new Dictionary<string, CategoryFilter>(memory.CategoryFilters ?? new Dictionary<string, CategoryFilter>(), StringComparer.OrdinalIgnoreCase);
            memory.ResumePositions = new Dictionary<string, ResumeEntry>(memory.ResumePositions ?? new Dictionary<string, ResumeEntry>(), StringComparer.OrdinalIgnoreCase);
            return memory;
        }

        public void Save(string file) =>
            Roda.Common.Helpers.AtomicFile.WriteAllText(file, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
    }

    /// <summary>A remembered M3U file or URL. URLs carrying embedded credentials (user:pass@ or password=/token=)
    /// are encrypted for the current Windows user with DPAPI so secrets never sit in plain text in deck.json.</summary>
    public sealed class SavedSource
    {
        public string Id { get; set; }
        public string Name { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string Source { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string ProtectedSource { get; set; }

        public string ReadSource()
        {
            if (!string.IsNullOrEmpty(Source)) return Source;
            if (string.IsNullOrWhiteSpace(ProtectedSource)) return "";
            try
            {
                byte[] plain = System.Security.Cryptography.ProtectedData.Unprotect(
                    Convert.FromBase64String(ProtectedSource), null, System.Security.Cryptography.DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(plain);
            }
            catch (Exception ex) when (ex is System.Security.Cryptography.CryptographicException || ex is FormatException)
            {
                return "";
            }
        }

        public static bool HasEmbeddedSecret(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw) || !Uri.TryCreate(raw.Trim(), UriKind.Absolute, out Uri uri)) return false;
            if (!string.IsNullOrEmpty(uri.UserInfo)) return true;
            string q = uri.Query ?? "";
            return q.Contains("password=", StringComparison.OrdinalIgnoreCase)
                || q.Contains("pass=", StringComparison.OrdinalIgnoreCase)
                || q.Contains("token=", StringComparison.OrdinalIgnoreCase)
                || q.Contains("key=", StringComparison.OrdinalIgnoreCase);
        }

        public static SavedSource Create(string rawSource)
        {
            string trimmed = (rawSource ?? "").Trim();
            string display;
            if (Uri.TryCreate(trimmed, UriKind.Absolute, out Uri uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
            {
                string file = Path.GetFileNameWithoutExtension(uri.AbsolutePath.TrimEnd('/'));
                display = string.IsNullOrWhiteSpace(file) || file.Equals("get", StringComparison.OrdinalIgnoreCase)
                    ? uri.Host : $"{uri.Host} — {file}";
            }
            else
            {
                string file = Path.GetFileNameWithoutExtension(trimmed.TrimEnd('\\', '/'));
                display = string.IsNullOrWhiteSpace(file) ? trimmed : file;
            }

            var saved = new SavedSource { Id = Guid.NewGuid().ToString("N").Substring(0, 8), Name = display };
            if (HasEmbeddedSecret(trimmed))
            {
                byte[] cipher = System.Security.Cryptography.ProtectedData.Protect(
                    Encoding.UTF8.GetBytes(trimmed), null, System.Security.Cryptography.DataProtectionScope.CurrentUser);
                saved.ProtectedSource = Convert.ToBase64String(cipher);
            }
            else
            {
                saved.Source = trimmed;
            }
            return saved;
        }
    }
}
#endif
