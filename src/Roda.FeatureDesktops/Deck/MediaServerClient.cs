// Roda addition (30 Dec 2026). Licensed under the Apache License 2.0. Unified self-hosted Media Server client
// (Subsonic / OpenSubsonic, Jellyfin / Emby, Plex with plex.tv/link PIN) and yt-dlp Web Channel helper for the Media
// room's receiver deck. Shares the exact deck.json schema with standalone Spoke-Fruor.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace Roda.FeatureDesktops.Deck
{
    public sealed class MediaServerAccount
    {
        public string Id { get; set; } = "";
        public string Kind { get; set; } = "subsonic";
        public string Name { get; set; } = "";
        public string Server { get; set; } = "";
        public string Username { get; set; }
        public string UserId { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string ProtectedSecret { get; set; }

        public void SetSecret(string plain)
        {
            if (string.IsNullOrEmpty(plain)) { ProtectedSecret = null; return; }
            byte[] cipher = ProtectedData.Protect(Encoding.UTF8.GetBytes(plain), null, DataProtectionScope.CurrentUser);
            ProtectedSecret = Convert.ToBase64String(cipher);
        }

        public string ReadSecret()
        {
            if (string.IsNullOrWhiteSpace(ProtectedSecret)) return "";
            try
            {
                byte[] plain = ProtectedData.Unprotect(Convert.FromBase64String(ProtectedSecret), null, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(plain);
            }
            catch (Exception ex) when (ex is CryptographicException || ex is FormatException)
            {
                return "";
            }
        }
    }

    public sealed record ServerSection(string Id, string Name, string Kind);

    public sealed record ServerEntry(
        string Id,
        string Name,
        string Subtitle,
        string Kind,
        string StreamUrl,
        string ArtUrl,
        string LyricsUrl,
        bool IsContainer,
        bool IsVideo,
        double? ResumeSeconds = null);

    public static class MediaServerClient
    {
        public const string YtDlpPartId = "yt-dlp";
        public const string WebChannelPrefix = "ytdlp:";
        private const string ClientName = "Spoke-Fruor";
        private const string ClientVersion = "0.5.0";
        private const string ClientDeviceId = "spoke-fruor-win";

        private static readonly string[] WebChannelHosts =
        {
            "youtube.com", "youtu.be", "twitch.tv", "tv.nrk.no", "radio.nrk.no",
            "svtplay.se", "dr.dk", "vimeo.com", "soundcloud.com", "bandcamp.com", "archive.org",
        };

        public static bool IsWebChannelUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return false;
            if (url.StartsWith(WebChannelPrefix, StringComparison.OrdinalIgnoreCase)) return true;
            if (!Uri.TryCreate(url, UriKind.Absolute, out Uri uri)) return false;
            string host = uri.Host.ToLowerInvariant();
            foreach (string h in WebChannelHosts)
                if (host == h || host.EndsWith("." + h, StringComparison.Ordinal)) return true;
            return false;
        }

        public static string StripWebPrefix(string url) =>
            url != null && url.StartsWith(WebChannelPrefix, StringComparison.OrdinalIgnoreCase)
                ? url.Substring(WebChannelPrefix.Length) : (url ?? "");

        public static string NormalizeBase(string raw)
        {
            string s = (raw ?? "").Trim();
            if (s.Length == 0) return "";
            if (!s.Contains("://")) s = "http://" + s;
            return s.TrimEnd('/');
        }

        public static async Task<(bool Ok, string Error)> AuthenticateAsync(HttpClient client, MediaServerAccount account, string secretInput)
        {
            account.Server = NormalizeBase(account.Server);
            if (string.IsNullOrWhiteSpace(account.Id)) account.Id = Guid.NewGuid().ToString("N").Substring(0, 8);
            string kind = (account.Kind ?? "subsonic").Trim().ToLowerInvariant();
            account.Kind = kind;

            try
            {
                if (kind == "subsonic")
                {
                    account.SetSecret(secretInput);
                    string json = await GetStringAsync(client, SubsonicUrl(account, "ping.view"), null).ConfigureAwait(false);
                    using JsonDocument doc = JsonDocument.Parse(json);
                    if (doc.RootElement.TryGetProperty("subsonic-response", out JsonElement r)
                        && string.Equals(ReadStr(r, "status"), "ok", StringComparison.OrdinalIgnoreCase))
                        return (true, null);
                    return (false, "Subsonic auth rejected");
                }
                if (kind == "jellyfin")
                {
                    if (!string.IsNullOrWhiteSpace(account.Username))
                    {
                        using var req = new HttpRequestMessage(HttpMethod.Post, $"{account.Server}/Users/AuthenticateByName");
                        AddJellyfinAuthHeader(req, null);
                        req.Content = new StringContent(JsonSerializer.Serialize(new { Username = account.Username, Pw = secretInput }), Encoding.UTF8, "application/json");
                        using HttpResponseMessage resp = await client.SendAsync(req).ConfigureAwait(false);
                        if (!resp.IsSuccessStatusCode) return (false, $"HTTP {(int)resp.StatusCode}");
                        using JsonDocument doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync().ConfigureAwait(false));
                        string token = ReadStr(doc.RootElement, "AccessToken");
                        string uid = doc.RootElement.TryGetProperty("User", out JsonElement u) ? ReadStr(u, "Id") : null;
                        if (string.IsNullOrEmpty(token)) return (false, "No token returned");
                        account.SetSecret(token);
                        account.UserId = uid;
                        return (true, null);
                    }
                    account.SetSecret(secretInput);
                    string body = await GetStringAsync(client, $"{account.Server}/Users?api_key={Uri.EscapeDataString(secretInput)}", req => AddJellyfinAuthHeader(req, secretInput)).ConfigureAwait(false);
                    using JsonDocument doc2 = JsonDocument.Parse(body);
                    if (doc2.RootElement.ValueKind == JsonValueKind.Array && doc2.RootElement.GetArrayLength() > 0)
                        account.UserId = ReadStr(doc2.RootElement[0], "Id");
                    return (true, null);
                }
                if (kind == "plex")
                {
                    account.SetSecret(secretInput);
                    string body = await GetStringAsync(client, $"{account.Server}/library/sections?X-Plex-Token={Uri.EscapeDataString(secretInput)}", AddPlexHeaders).ConfigureAwait(false);
                    using JsonDocument doc = JsonDocument.Parse(body);
                    return doc.RootElement.TryGetProperty("MediaContainer", out _) ? (true, null) : (false, "Invalid Plex response");
                }
                return (false, "Unknown server type");
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException || ex is JsonException || ex is UriFormatException)
            {
                return (false, ex.Message);
            }
        }

        public static async Task<(long PinId, string Code)?> StartPlexPinAsync(HttpClient client)
        {
            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Post, "https://plex.tv/api/v2/pins?strong=false");
                AddPlexHeaders(req);
                using HttpResponseMessage resp = await client.SendAsync(req).ConfigureAwait(false);
                if (!resp.IsSuccessStatusCode) return null;
                using JsonDocument doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync().ConfigureAwait(false));
                long id = doc.RootElement.GetProperty("id").GetInt64();
                string code = doc.RootElement.GetProperty("code").GetString() ?? "";
                return code.Length > 0 ? (id, code) : ((long, string)?)null;
            }
            catch { return null; }
        }

        public static async Task<string> PollPlexPinAsync(HttpClient client, long pinId)
        {
            try
            {
                string body = await GetStringAsync(client, $"https://plex.tv/api/v2/pins/{pinId}", AddPlexHeaders).ConfigureAwait(false);
                using JsonDocument doc = JsonDocument.Parse(body);
                string token = ReadStr(doc.RootElement, "authToken");
                return string.IsNullOrWhiteSpace(token) ? null : token;
            }
            catch { return null; }
        }

        public static async Task<List<ServerSection>> GetSectionsAsync(HttpClient client, MediaServerAccount account)
        {
            string kind = account.Kind.ToLowerInvariant();
            if (kind == "subsonic")
            {
                return new List<ServerSection>
                {
                    new ServerSection("albums", "Albums", "albums"),
                    new ServerSection("artists", "Artists", "artists"),
                    new ServerSection("playlists", "Playlists", "playlists"),
                    new ServerSection("starred", "Starred", "starred"),
                };
            }
            if (kind == "jellyfin")
            {
                var list = new List<ServerSection> { new ServerSection("continue", "Continue Watching", "continue") };
                string token = account.ReadSecret();
                string body = await GetStringAsync(client, $"{account.Server}/Users/{account.UserId}/Views?api_key={Uri.EscapeDataString(token)}", req => AddJellyfinAuthHeader(req, token)).ConfigureAwait(false);
                using JsonDocument doc = JsonDocument.Parse(body);
                if (doc.RootElement.TryGetProperty("Items", out JsonElement items) && items.ValueKind == JsonValueKind.Array)
                    foreach (JsonElement el in items.EnumerateArray())
                        if (ReadStr(el, "Id") is string id && ReadStr(el, "Name") is string name)
                            list.Add(new ServerSection(id, name, ReadStr(el, "CollectionType") ?? "folder"));
                return list;
            }
            if (kind == "plex")
            {
                var list = new List<ServerSection> { new ServerSection("ondeck", "On Deck", "ondeck") };
                string token = account.ReadSecret();
                string body = await GetStringAsync(client, $"{account.Server}/library/sections?X-Plex-Token={Uri.EscapeDataString(token)}", AddPlexHeaders).ConfigureAwait(false);
                using JsonDocument doc = JsonDocument.Parse(body);
                if (doc.RootElement.TryGetProperty("MediaContainer", out JsonElement mc) && mc.TryGetProperty("Directory", out JsonElement dirs) && dirs.ValueKind == JsonValueKind.Array)
                    foreach (JsonElement el in dirs.EnumerateArray())
                        if (ReadStr(el, "key") is string key && ReadStr(el, "title") is string title)
                            list.Add(new ServerSection(key, title, ReadStr(el, "type") ?? "folder"));
                return list;
            }
            return new List<ServerSection>();
        }

        public static Task<List<ServerEntry>> BrowseSectionAsync(HttpClient client, MediaServerAccount a, ServerSection section) =>
            a.Kind.ToLowerInvariant() switch
            {
                "subsonic" => BrowseSubsonicSectionAsync(client, a, section.Id),
                "jellyfin" => BrowseJellyfinSectionAsync(client, a, section),
                "plex" => BrowsePlexSectionAsync(client, a, section),
                _ => Task.FromResult(new List<ServerEntry>()),
            };

        public static Task<List<ServerEntry>> DrillDownAsync(HttpClient client, MediaServerAccount a, ServerEntry container) =>
            a.Kind.ToLowerInvariant() switch
            {
                "subsonic" => DrillSubsonicAsync(client, a, container),
                "jellyfin" => DrillJellyfinAsync(client, a, container),
                "plex" => DrillPlexAsync(client, a, container),
                _ => Task.FromResult(new List<ServerEntry>()),
            };

        public static Task<List<ServerEntry>> SearchAsync(HttpClient client, MediaServerAccount a, string query)
        {
            string q = (query ?? "").Trim();
            if (q.Length < 2) return Task.FromResult(new List<ServerEntry>());
            return a.Kind.ToLowerInvariant() switch
            {
                "subsonic" => SearchSubsonicAsync(client, a, q),
                "jellyfin" => SearchJellyfinAsync(client, a, q),
                "plex" => SearchPlexAsync(client, a, q),
                _ => Task.FromResult(new List<ServerEntry>()),
            };
        }

        public static async Task ReportProgressAsync(HttpClient client, MediaServerAccount a, string itemId, double posSec, double lenSec, bool finished)
        {
            try
            {
                string kind = a.Kind.ToLowerInvariant();
                if (kind == "subsonic" && finished)
                    _ = await GetStringAsync(client, SubsonicUrl(a, "scrobble.view", ("id", itemId), ("submission", "true")), null).ConfigureAwait(false);
                else if (kind == "jellyfin")
                {
                    string token = a.ReadSecret();
                    using var req = new HttpRequestMessage(HttpMethod.Post, $"{a.Server}/Sessions/Playing/Progress?api_key={Uri.EscapeDataString(token)}");
                    AddJellyfinAuthHeader(req, token);
                    req.Content = new StringContent(JsonSerializer.Serialize(new { ItemId = itemId, PositionTicks = (long)(Math.Max(0, posSec) * 10_000_000), IsPaused = true }), Encoding.UTF8, "application/json");
                    using HttpResponseMessage _ = await client.SendAsync(req).ConfigureAwait(false);
                }
                else if (kind == "plex")
                {
                    string token = a.ReadSecret();
                    long timeMs = (long)(Math.Max(0, posSec) * 1000);
                    long durMs = (long)(Math.Max(1, lenSec) * 1000);
                    string url = $"{a.Server}/:/timeline?ratingKey={Uri.EscapeDataString(itemId)}&key={Uri.EscapeDataString("/library/metadata/" + itemId)}&state={(finished ? "stopped" : "paused")}&time={timeMs}&duration={durMs}&X-Plex-Token={Uri.EscapeDataString(token)}";
                    _ = await GetStringAsync(client, url, AddPlexHeaders).ConfigureAwait(false);
                }
            }
            catch { }
        }

        public static async Task<List<DeckItem>> ExpandWebChannelAsync(string ytDlpExe, string rawUrl, int limit = 40)
        {
            var list = new List<DeckItem>();
            string url = StripWebPrefix(rawUrl).Trim();
            if (string.IsNullOrEmpty(url)) return list;
            if (string.IsNullOrWhiteSpace(ytDlpExe) || !System.IO.File.Exists(ytDlpExe))
            {
                list.Add(new DeckItem(DeckRules.SafeDisplayUrl(url), WebChannelPrefix + url));
                return list;
            }
            try
            {
                var psi = new ProcessStartInfo(ytDlpExe)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8,
                };
                psi.ArgumentList.Add("--no-warnings");
                psi.ArgumentList.Add("--flat-playlist");
                psi.ArgumentList.Add("--playlist-end");
                psi.ArgumentList.Add(limit.ToString());
                psi.ArgumentList.Add("-J");
                psi.ArgumentList.Add(url);

                using var proc = Process.Start(psi);
                if (proc == null) return list;
                string json = await proc.StandardOutput.ReadToEndAsync().ConfigureAwait(false);
                await proc.WaitForExitAsync().ConfigureAwait(false);
                if (!string.IsNullOrWhiteSpace(json))
                {
                    using JsonDocument doc = JsonDocument.Parse(json);
                    if (doc.RootElement.TryGetProperty("entries", out JsonElement entries) && entries.ValueKind == JsonValueKind.Array)
                    {
                        foreach (JsonElement el in entries.EnumerateArray())
                        {
                            string title = ReadStr(el, "title");
                            string entryUrl = ReadStr(el, "url");
                            string id = ReadStr(el, "id");
                            if (string.IsNullOrEmpty(entryUrl) && !string.IsNullOrEmpty(id))
                                entryUrl = $"https://www.youtube.com/watch?v={id}";
                            if (!string.IsNullOrEmpty(entryUrl))
                                list.Add(new DeckItem(string.IsNullOrWhiteSpace(title) ? entryUrl : title.Trim(), WebChannelPrefix + entryUrl));
                        }
                    }
                    else
                    {
                        string title = ReadStr(doc.RootElement, "title");
                        list.Add(new DeckItem(string.IsNullOrWhiteSpace(title) ? DeckRules.SafeDisplayUrl(url) : title.Trim(), WebChannelPrefix + url));
                    }
                }
            }
            catch { }
            if (list.Count == 0) list.Add(new DeckItem(DeckRules.SafeDisplayUrl(url), WebChannelPrefix + url));
            return list;
        }

        private static string SubsonicUrl(MediaServerAccount a, string endpoint, params (string K, string V)[] extra)
        {
            string salt = Guid.NewGuid().ToString("N").Substring(0, 8);
            string token = Convert.ToHexString(MD5.HashData(Encoding.UTF8.GetBytes(a.ReadSecret() + salt))).ToLowerInvariant();
            var sb = new StringBuilder($"{a.Server}/rest/{endpoint}?u={Uri.EscapeDataString(a.Username ?? "")}&t={token}&s={salt}&v=1.16.1&c={ClientName}&f=json");
            foreach (var (k, v) in extra) sb.Append('&').Append(k).Append('=').Append(Uri.EscapeDataString(v));
            return sb.ToString();
        }

        private static async Task<List<ServerEntry>> BrowseSubsonicSectionAsync(HttpClient c, MediaServerAccount a, string id)
        {
            var list = new List<ServerEntry>();
            if (id == "albums")
            {
                using JsonDocument doc = JsonDocument.Parse(await GetStringAsync(c, SubsonicUrl(a, "getAlbumList2.view", ("type", "newest"), ("size", "80")), null).ConfigureAwait(false));
                if (doc.RootElement.TryGetProperty("subsonic-response", out var r) && r.TryGetProperty("albumList2", out var al) && al.TryGetProperty("album", out var arr))
                    foreach (JsonElement el in arr.EnumerateArray()) list.Add(SubsonicAlbum(a, el));
            }
            else if (id == "artists")
            {
                using JsonDocument doc = JsonDocument.Parse(await GetStringAsync(c, SubsonicUrl(a, "getArtists.view"), null).ConfigureAwait(false));
                if (doc.RootElement.TryGetProperty("subsonic-response", out var r) && r.TryGetProperty("artists", out var ar) && ar.TryGetProperty("index", out var idxs))
                    foreach (JsonElement idx in idxs.EnumerateArray())
                        if (idx.TryGetProperty("artist", out var arr))
                            foreach (JsonElement el in arr.EnumerateArray())
                                list.Add(new ServerEntry(ReadStr(el, "id") ?? "", ReadStr(el, "name") ?? "", ReadStr(el, "albumCount") ?? "", "artist", null, SubsonicArt(a, ReadStr(el, "coverArt")), null, true, false));
            }
            else if (id == "playlists")
            {
                using JsonDocument doc = JsonDocument.Parse(await GetStringAsync(c, SubsonicUrl(a, "getPlaylists.view"), null).ConfigureAwait(false));
                if (doc.RootElement.TryGetProperty("subsonic-response", out var r) && r.TryGetProperty("playlists", out var ps) && ps.TryGetProperty("playlist", out var arr))
                    foreach (JsonElement el in arr.EnumerateArray())
                        list.Add(new ServerEntry(ReadStr(el, "id") ?? "", ReadStr(el, "name") ?? "", ReadStr(el, "songCount") ?? "", "playlist", null, SubsonicArt(a, ReadStr(el, "coverArt")), null, true, false));
            }
            else if (id == "starred")
            {
                using JsonDocument doc = JsonDocument.Parse(await GetStringAsync(c, SubsonicUrl(a, "getStarred2.view"), null).ConfigureAwait(false));
                if (doc.RootElement.TryGetProperty("subsonic-response", out var r) && r.TryGetProperty("starred2", out var st) && st.TryGetProperty("song", out var arr))
                    foreach (JsonElement el in arr.EnumerateArray()) list.Add(SubsonicSong(a, el));
            }
            return list;
        }

        private static async Task<List<ServerEntry>> DrillSubsonicAsync(HttpClient c, MediaServerAccount a, ServerEntry entry)
        {
            var list = new List<ServerEntry>();
            if (entry.Kind == "artist")
            {
                using JsonDocument doc = JsonDocument.Parse(await GetStringAsync(c, SubsonicUrl(a, "getArtist.view", ("id", entry.Id)), null).ConfigureAwait(false));
                if (doc.RootElement.TryGetProperty("subsonic-response", out var r) && r.TryGetProperty("artist", out var ar) && ar.TryGetProperty("album", out var arr))
                    foreach (JsonElement el in arr.EnumerateArray()) list.Add(SubsonicAlbum(a, el));
            }
            else if (entry.Kind == "album")
            {
                using JsonDocument doc = JsonDocument.Parse(await GetStringAsync(c, SubsonicUrl(a, "getAlbum.view", ("id", entry.Id)), null).ConfigureAwait(false));
                if (doc.RootElement.TryGetProperty("subsonic-response", out var r) && r.TryGetProperty("album", out var al) && al.TryGetProperty("song", out var arr))
                    foreach (JsonElement el in arr.EnumerateArray()) list.Add(SubsonicSong(a, el));
            }
            else if (entry.Kind == "playlist")
            {
                using JsonDocument doc = JsonDocument.Parse(await GetStringAsync(c, SubsonicUrl(a, "getPlaylist.view", ("id", entry.Id)), null).ConfigureAwait(false));
                if (doc.RootElement.TryGetProperty("subsonic-response", out var r) && r.TryGetProperty("playlist", out var pl) && pl.TryGetProperty("entry", out var arr))
                    foreach (JsonElement el in arr.EnumerateArray()) list.Add(SubsonicSong(a, el));
            }
            return list;
        }

        private static async Task<List<ServerEntry>> SearchSubsonicAsync(HttpClient c, MediaServerAccount a, string q)
        {
            var list = new List<ServerEntry>();
            using JsonDocument doc = JsonDocument.Parse(await GetStringAsync(c, SubsonicUrl(a, "search3.view", ("query", q), ("artistCount", "10"), ("albumCount", "20"), ("songCount", "40")), null).ConfigureAwait(false));
            if (!doc.RootElement.TryGetProperty("subsonic-response", out var r) || !r.TryGetProperty("searchResult3", out var sr)) return list;
            if (sr.TryGetProperty("album", out var albums)) foreach (JsonElement el in albums.EnumerateArray()) list.Add(SubsonicAlbum(a, el));
            if (sr.TryGetProperty("song", out var songs)) foreach (JsonElement el in songs.EnumerateArray()) list.Add(SubsonicSong(a, el));
            return list;
        }

        private static ServerEntry SubsonicAlbum(MediaServerAccount a, JsonElement el) =>
            new ServerEntry(ReadStr(el, "id") ?? "", ReadStr(el, "name") ?? ReadStr(el, "title") ?? "",
                $"{ReadStr(el, "artist") ?? ""} · {ReadStr(el, "year") ?? ""}".Trim(' ', '·'),
                "album", null, SubsonicArt(a, ReadStr(el, "coverArt")), null, true, false);

        private static ServerEntry SubsonicSong(MediaServerAccount a, JsonElement el)
        {
            string id = ReadStr(el, "id") ?? "";
            string title = ReadStr(el, "title") ?? "";
            string artist = ReadStr(el, "artist") ?? "";
            return new ServerEntry(id, string.IsNullOrEmpty(artist) ? title : $"{artist} — {title}", ReadStr(el, "album") ?? "", "song",
                SubsonicUrl(a, "stream.view", ("id", id)), SubsonicArt(a, ReadStr(el, "coverArt")), SubsonicUrl(a, "getLyricsBySongId.view", ("id", id)), false, false);
        }

        private static string SubsonicArt(MediaServerAccount a, string id) =>
            string.IsNullOrWhiteSpace(id) ? null : SubsonicUrl(a, "getCoverArt.view", ("id", id), ("size", "500"));

        private static void AddJellyfinAuthHeader(HttpRequestMessage req, string token)
        {
            string h = $"MediaBrowser Client=\"{ClientName}\", Device=\"Windows\", DeviceId=\"{ClientDeviceId}\", Version=\"{ClientVersion}\"";
            if (!string.IsNullOrEmpty(token)) h += $", Token=\"{token}\"";
            req.Headers.TryAddWithoutValidation("Authorization", h);
        }

        private static async Task<List<ServerEntry>> BrowseJellyfinSectionAsync(HttpClient c, MediaServerAccount a, ServerSection sec)
        {
            string token = a.ReadSecret();
            string url = sec.Id == "continue"
                ? $"{a.Server}/Users/{a.UserId}/Items/Resume?Limit=40&api_key={Uri.EscapeDataString(token)}"
                : $"{a.Server}/Users/{a.UserId}/Items?ParentId={Uri.EscapeDataString(sec.Id)}&SortBy=SortName&Limit=100&api_key={Uri.EscapeDataString(token)}";
            return ParseJellyfinItems(a, await GetStringAsync(c, url, req => AddJellyfinAuthHeader(req, token)).ConfigureAwait(false));
        }

        private static async Task<List<ServerEntry>> DrillJellyfinAsync(HttpClient c, MediaServerAccount a, ServerEntry entry)
        {
            string token = a.ReadSecret();
            string url = entry.Kind.Equals("Series", StringComparison.OrdinalIgnoreCase)
                ? $"{a.Server}/Shows/{Uri.EscapeDataString(entry.Id)}/Episodes?UserId={a.UserId}&Limit=150&api_key={Uri.EscapeDataString(token)}"
                : $"{a.Server}/Users/{a.UserId}/Items?ParentId={Uri.EscapeDataString(entry.Id)}&SortBy=IndexNumber,SortName&Limit=150&api_key={Uri.EscapeDataString(token)}";
            return ParseJellyfinItems(a, await GetStringAsync(c, url, req => AddJellyfinAuthHeader(req, token)).ConfigureAwait(false));
        }

        private static async Task<List<ServerEntry>> SearchJellyfinAsync(HttpClient c, MediaServerAccount a, string q)
        {
            string token = a.ReadSecret();
            string url = $"{a.Server}/Users/{a.UserId}/Items?Recursive=true&SearchTerm={Uri.EscapeDataString(q)}&IncludeItemTypes=Movie,Series,Episode,MusicAlbum,Audio&Limit=60&api_key={Uri.EscapeDataString(token)}";
            return ParseJellyfinItems(a, await GetStringAsync(c, url, req => AddJellyfinAuthHeader(req, token)).ConfigureAwait(false));
        }

        private static List<ServerEntry> ParseJellyfinItems(MediaServerAccount a, string json)
        {
            var list = new List<ServerEntry>();
            string token = Uri.EscapeDataString(a.ReadSecret());
            string uid = Uri.EscapeDataString(a.UserId ?? "");
            using JsonDocument doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("Items", out JsonElement arr) || arr.ValueKind != JsonValueKind.Array) return list;
            foreach (JsonElement el in arr.EnumerateArray())
            {
                string id = ReadStr(el, "Id") ?? "";
                string name = ReadStr(el, "Name") ?? "";
                string type = ReadStr(el, "Type") ?? "";
                if (id.Length == 0 || name.Length == 0) continue;
                bool isContainer = type is "Series" or "Season" or "MusicAlbum" or "MusicArtist" or "Playlist" or "Folder" or "BoxSet";
                bool isVideo = type is "Movie" or "Episode" or "MusicVideo" or "Video";
                string sub = ReadStr(el, "SeriesName") ?? ReadStr(el, "AlbumArtist") ?? ReadStr(el, "Album") ?? ReadStr(el, "ProductionYear") ?? type;
                if (type == "Episode" && ReadStr(el, "ParentIndexNumber") is string sn && ReadStr(el, "IndexNumber") is string ep)
                    name = $"S{sn.PadLeft(2, '0')}E{ep.PadLeft(2, '0')} · {name}";
                double? resumeSec = null;
                if (el.TryGetProperty("UserData", out JsonElement ud) && ud.TryGetProperty("PlaybackPositionTicks", out JsonElement ticks) && ticks.ValueKind == JsonValueKind.Number)
                {
                    double sec = ticks.GetInt64() / 10_000_000.0;
                    if (sec >= 15) resumeSec = sec;
                }
                string streamUrl = isContainer ? null
                    : isVideo ? $"{a.Server}/Videos/{id}/stream?Static=true&api_key={token}"
                    : $"{a.Server}/Audio/{id}/universal?UserId={uid}&api_key={token}&Container=flac,mp3,ogg,opus,m4a,wav";
                string artUrl = $"{a.Server}/Items/{id}/Images/Primary?maxWidth=500&api_key={token}";
                string lyricsUrl = !isContainer && !isVideo ? $"{a.Server}/Audio/{id}/Lyrics?api_key={token}" : null;
                list.Add(new ServerEntry(id, name, sub, type, streamUrl, artUrl, lyricsUrl, isContainer, isVideo, resumeSec));
            }
            return list;
        }

        private static void AddPlexHeaders(HttpRequestMessage req)
        {
            req.Headers.TryAddWithoutValidation("Accept", "application/json");
            req.Headers.TryAddWithoutValidation("X-Plex-Product", ClientName);
            req.Headers.TryAddWithoutValidation("X-Plex-Version", ClientVersion);
            req.Headers.TryAddWithoutValidation("X-Plex-Client-Identifier", ClientDeviceId);
        }

        private static async Task<List<ServerEntry>> BrowsePlexSectionAsync(HttpClient c, MediaServerAccount a, ServerSection sec)
        {
            string token = Uri.EscapeDataString(a.ReadSecret());
            string url = sec.Id == "ondeck"
                ? $"{a.Server}/library/onDeck?X-Plex-Token={token}"
                : $"{a.Server}/library/sections/{Uri.EscapeDataString(sec.Id)}/all?X-Plex-Container-Start=0&X-Plex-Container-Size=100&X-Plex-Token={token}";
            return ParsePlexContainer(a, await GetStringAsync(c, url, AddPlexHeaders).ConfigureAwait(false));
        }

        private static async Task<List<ServerEntry>> DrillPlexAsync(HttpClient c, MediaServerAccount a, ServerEntry entry)
        {
            string token = Uri.EscapeDataString(a.ReadSecret());
            return ParsePlexContainer(a, await GetStringAsync(c, $"{a.Server}/library/metadata/{Uri.EscapeDataString(entry.Id)}/children?X-Plex-Token={token}", AddPlexHeaders).ConfigureAwait(false));
        }

        private static async Task<List<ServerEntry>> SearchPlexAsync(HttpClient c, MediaServerAccount a, string q)
        {
            string token = Uri.EscapeDataString(a.ReadSecret());
            string body = await GetStringAsync(c, $"{a.Server}/hubs/search?query={Uri.EscapeDataString(q)}&limit=40&X-Plex-Token={token}", AddPlexHeaders).ConfigureAwait(false);
            var list = new List<ServerEntry>();
            using JsonDocument doc = JsonDocument.Parse(body);
            if (!doc.RootElement.TryGetProperty("MediaContainer", out JsonElement mc) || !mc.TryGetProperty("Hub", out JsonElement hubs)) return list;
            foreach (JsonElement hub in hubs.EnumerateArray())
                if (hub.TryGetProperty("Metadata", out JsonElement metas) && metas.ValueKind == JsonValueKind.Array)
                    foreach (JsonElement m in metas.EnumerateArray())
                        if (ParsePlexMeta(a, m) is ServerEntry entry) list.Add(entry);
            return list;
        }

        private static List<ServerEntry> ParsePlexContainer(MediaServerAccount a, string json)
        {
            var list = new List<ServerEntry>();
            using JsonDocument doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("MediaContainer", out JsonElement mc) || !mc.TryGetProperty("Metadata", out JsonElement metas) || metas.ValueKind != JsonValueKind.Array) return list;
            foreach (JsonElement m in metas.EnumerateArray())
                if (ParsePlexMeta(a, m) is ServerEntry entry) list.Add(entry);
            return list;
        }

        private static ServerEntry ParsePlexMeta(MediaServerAccount a, JsonElement m)
        {
            string id = ReadStr(m, "ratingKey") ?? "";
            string title = ReadStr(m, "title") ?? "";
            string type = ReadStr(m, "type") ?? "";
            if (id.Length == 0 || title.Length == 0) return null;
            string token = Uri.EscapeDataString(a.ReadSecret());
            bool isContainer = type is "show" or "season" or "artist" or "album";
            bool isVideo = type is "movie" or "episode";
            string sub = ReadStr(m, "grandparentTitle") ?? ReadStr(m, "parentTitle") ?? ReadStr(m, "year") ?? type;
            string streamUrl = null;
            if (!isContainer && m.TryGetProperty("Media", out JsonElement media) && media.ValueKind == JsonValueKind.Array && media.GetArrayLength() > 0)
            {
                if (media[0].TryGetProperty("Part", out JsonElement parts) && parts.ValueKind == JsonValueKind.Array && parts.GetArrayLength() > 0)
                {
                    string partKey = ReadStr(parts[0], "key");
                    if (!string.IsNullOrEmpty(partKey)) streamUrl = $"{a.Server}{partKey}?X-Plex-Token={token}";
                }
            }
            string thumb = ReadStr(m, "thumb") ?? ReadStr(m, "parentThumb");
            string artUrl = !string.IsNullOrEmpty(thumb) ? $"{a.Server}{thumb}?X-Plex-Token={token}" : null;
            double? resumeSec = null;
            if (m.TryGetProperty("viewOffset", out JsonElement vo) && vo.ValueKind == JsonValueKind.Number)
            {
                double sec = vo.GetInt64() / 1000.0;
                if (sec >= 15) resumeSec = sec;
            }
            return new ServerEntry(id, title, sub, type, streamUrl, artUrl, null, isContainer, isVideo, resumeSec);
        }

        private static async Task<string> GetStringAsync(HttpClient c, string url, Action<HttpRequestMessage> customize)
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.TryAddWithoutValidation("User-Agent", XtreamClient.DefaultUserAgent);
            customize?.Invoke(req);
            using HttpResponseMessage resp = await c.SendAsync(req).ConfigureAwait(false);
            resp.EnsureSuccessStatusCode();
            return await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
        }

        private static string ReadStr(JsonElement obj, string prop) =>
            obj.TryGetProperty(prop, out JsonElement v)
                ? v.ValueKind switch { JsonValueKind.String => v.GetString(), JsonValueKind.Number => v.GetRawText(), _ => null }
                : null;
    }
}
#endif
