// Roda addition (30 Dec 2026). Licensed under the Apache License 2.0. Xtream Codes API client (Live TV + Movies VOD)
// for the Media room's deck. Pure System.Text.Json, DPAPI-encrypted password storage, and standard player User-Agent
// headers (avoiding HTTP 883/884 rejections from IPTV panels).
#if !RODAPE
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace Roda.FeatureDesktops.Deck
{
    public sealed record XtreamCategory(string Id, string Name);

    public sealed class XtreamAccount
    {
        public string Server { get; set; }
        public string Username { get; set; }
        /// <summary>Password encrypted for the current Windows user with DPAPI (never stored as plain text).</summary>
        public string ProtectedPassword { get; set; }
        public string UserAgent { get; set; }

        public bool HasCredentials =>
            !string.IsNullOrWhiteSpace(Server) && !string.IsNullOrWhiteSpace(Username) && !string.IsNullOrWhiteSpace(ProtectedPassword);

        public string EffectiveUserAgent =>
            string.IsNullOrWhiteSpace(UserAgent) ? XtreamClient.DefaultUserAgent : UserAgent.Trim();

        public void SetPassword(string plain)
        {
            if (string.IsNullOrEmpty(plain)) { ProtectedPassword = null; return; }
            byte[] cipher = ProtectedData.Protect(Encoding.UTF8.GetBytes(plain), null, DataProtectionScope.CurrentUser);
            ProtectedPassword = Convert.ToBase64String(cipher);
        }

        public string ReadPassword()
        {
            if (string.IsNullOrWhiteSpace(ProtectedPassword)) return "";
            try
            {
                byte[] plain = ProtectedData.Unprotect(Convert.FromBase64String(ProtectedPassword), null, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(plain);
            }
            catch (Exception ex) when (ex is CryptographicException || ex is FormatException)
            {
                return "";
            }
        }
    }

    public static class XtreamClient
    {
        public const string DefaultUserAgent = "VLC/3.0.24 LibVLC/3.0.24";
        public const string FallbackUserAgent = "IPTVSmartersPro";

        public const string LiveAll = "roda:xtream:live";
        public const string MoviesAll = "roda:xtream:vod";

        private const string LivePrefix = "roda:xtream:live:";
        private const string MoviesPrefix = "roda:xtream:vod:";

        public static string LiveCategory(string categoryId) => LivePrefix + categoryId;
        public static string MoviesCategory(string categoryId) => MoviesPrefix + categoryId;

        public static bool IsXtreamSource(string source) => TryParseSource(source, out _, out _);

        public static bool TryParseSource(string source, out bool movies, out string categoryId)
        {
            movies = false;
            categoryId = null;
            if (string.IsNullOrWhiteSpace(source)) return false;
            if (string.Equals(source, LiveAll, StringComparison.OrdinalIgnoreCase)) return true;
            if (string.Equals(source, MoviesAll, StringComparison.OrdinalIgnoreCase)) { movies = true; return true; }
            if (source.StartsWith(LivePrefix, StringComparison.OrdinalIgnoreCase))
            {
                categoryId = source.Substring(LivePrefix.Length);
                return categoryId.Length > 0;
            }
            if (source.StartsWith(MoviesPrefix, StringComparison.OrdinalIgnoreCase))
            {
                movies = true;
                categoryId = source.Substring(MoviesPrefix.Length);
                return categoryId.Length > 0;
            }
            return false;
        }

        public static string NormalizeServer(string raw)
        {
            string s = (raw ?? "").Trim();
            if (s.Length == 0) return "";
            if (!s.Contains("://")) s = "http://" + s;
            if (Uri.TryCreate(s, UriKind.Absolute, out Uri uri))
            {
                string port = uri.IsDefaultPort ? "" : ":" + uri.Port;
                string path = uri.AbsolutePath.TrimEnd('/');
                if (path.EndsWith("/player_api.php", StringComparison.OrdinalIgnoreCase))
                    path = path.Substring(0, path.Length - "/player_api.php".Length);
                else if (path.EndsWith("/get.php", StringComparison.OrdinalIgnoreCase))
                    path = path.Substring(0, path.Length - "/get.php".Length);
                return $"{uri.Scheme}://{uri.Host}{port}{path}".TrimEnd('/');
            }
            return s.TrimEnd('/');
        }

        /// <summary>If the user pasted a full Xtream M3U URL (get.php?username=...&amp;password=...), splits it into server, user, and password.</summary>
        public static bool TrySplitM3uUrl(string input, out string server, out string username, out string password)
        {
            server = username = password = null;
            if (string.IsNullOrWhiteSpace(input) || !Uri.TryCreate(input.Trim(), UriKind.Absolute, out Uri uri))
                return false;
            if (string.IsNullOrEmpty(uri.Query)) return false;

            string user = null, pass = null;
            foreach (string part in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                int eq = part.IndexOf('=');
                if (eq <= 0) continue;
                string key = Uri.UnescapeDataString(part.Substring(0, eq));
                string val = Uri.UnescapeDataString(part.Substring(eq + 1));
                if (string.Equals(key, "username", StringComparison.OrdinalIgnoreCase)) user = val;
                else if (string.Equals(key, "password", StringComparison.OrdinalIgnoreCase)) pass = val;
            }
            if (string.IsNullOrEmpty(user) || string.IsNullOrEmpty(pass)) return false;

            server = NormalizeServer(uri.GetLeftPart(UriPartial.Path));
            username = user;
            password = pass;
            return true;
        }

        private static string ApiUrl(XtreamAccount account, string action = null, string categoryId = null)
        {
            string server = NormalizeServer(account.Server);
            string u = Uri.EscapeDataString(account.Username ?? "");
            string p = Uri.EscapeDataString(account.ReadPassword());
            var sb = new StringBuilder();
            sb.Append(server).Append("/player_api.php?username=").Append(u).Append("&password=").Append(p);
            if (!string.IsNullOrEmpty(action)) sb.Append("&action=").Append(action);
            if (!string.IsNullOrEmpty(categoryId)) sb.Append("&category_id=").Append(Uri.EscapeDataString(categoryId));
            return sb.ToString();
        }

        public static async Task<string> FetchWithPlayerAgentAsync(HttpClient client, string url, string userAgent = null)
        {
            string primary = string.IsNullOrWhiteSpace(userAgent) ? DefaultUserAgent : userAgent.Trim();
            (int code, string body) = await SendGetAsync(client, url, primary).ConfigureAwait(false);
            if (code is 403 or 883 or 884 && string.IsNullOrWhiteSpace(userAgent))
            {
                (code, body) = await SendGetAsync(client, url, FallbackUserAgent).ConfigureAwait(false);
            }
            if (code < 200 || code >= 300)
                throw new HttpRequestException($"HTTP {code}");
            return body;
        }

        private static async Task<(int StatusCode, string Body)> SendGetAsync(HttpClient client, string url, string userAgent)
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.TryAddWithoutValidation("User-Agent", userAgent);
            using HttpResponseMessage resp = await client.SendAsync(req).ConfigureAwait(false);
            int code = (int)resp.StatusCode;
            if (code < 200 || code >= 300) return (code, null);
            string body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
            return (code, body);
        }

        public static async Task<(bool Ok, string Status)> AuthenticateAsync(HttpClient client, XtreamAccount account)
        {
            string json = await FetchWithPlayerAgentAsync(client, ApiUrl(account), account.UserAgent).ConfigureAwait(false);
            using JsonDocument doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("user_info", out JsonElement info) || info.ValueKind != JsonValueKind.Object)
                return (false, "invalid response");
            bool auth = info.TryGetProperty("auth", out JsonElement a) && ((a.ValueKind == JsonValueKind.Number && a.GetInt32() == 1)
                || (a.ValueKind == JsonValueKind.String && a.GetString() == "1"));
            string status = info.TryGetProperty("status", out JsonElement s) ? (s.GetString() ?? "") : "";
            if (!auth) return (false, string.IsNullOrEmpty(status) ? "auth failed" : status);
            if (!string.IsNullOrEmpty(status) && !string.Equals(status, "Active", StringComparison.OrdinalIgnoreCase))
                return (false, status);
            return (true, string.IsNullOrEmpty(status) ? "Active" : status);
        }

        public static async Task<List<XtreamCategory>> LoadCategoriesAsync(HttpClient client, XtreamAccount account, bool movies)
        {
            string action = movies ? "get_vod_categories" : "get_live_categories";
            string json = await FetchWithPlayerAgentAsync(client, ApiUrl(account, action), account.UserAgent).ConfigureAwait(false);
            return ParseCategoriesJson(json);
        }

        public static async Task<List<DeckItem>> LoadStreamsAsync(HttpClient client, XtreamAccount account, bool movies, string categoryId)
        {
            string action = movies ? "get_vod_streams" : "get_live_streams";
            string json = await FetchWithPlayerAgentAsync(client, ApiUrl(account, action, categoryId), account.UserAgent).ConfigureAwait(false);
            return ParseStreamsJson(json, account, movies);
        }

        public static List<XtreamCategory> ParseCategoriesJson(string json)
        {
            var result = new List<XtreamCategory>();
            if (string.IsNullOrWhiteSpace(json)) return result;
            using JsonDocument doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return result;
            foreach (JsonElement el in doc.RootElement.EnumerateArray())
            {
                if (el.ValueKind != JsonValueKind.Object) continue;
                string id = ReadString(el, "category_id");
                string name = ReadString(el, "category_name");
                if (!string.IsNullOrEmpty(id) && !string.IsNullOrWhiteSpace(name))
                    result.Add(new XtreamCategory(id, name.Trim()));
            }
            return result;
        }

        public static List<DeckItem> ParseStreamsJson(string json, XtreamAccount account, bool movies)
        {
            var result = new List<DeckItem>();
            if (string.IsNullOrWhiteSpace(json)) return result;
            string server = NormalizeServer(account.Server);
            string u = Uri.EscapeDataString(account.Username ?? "");
            string p = Uri.EscapeDataString(account.ReadPassword());
            string[] opts = new[] { "http-user-agent=" + account.EffectiveUserAgent };

            using JsonDocument doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return result;
            foreach (JsonElement el in doc.RootElement.EnumerateArray())
            {
                if (el.ValueKind != JsonValueKind.Object) continue;
                string id = ReadString(el, "stream_id");
                string name = ReadString(el, "name");
                if (string.IsNullOrEmpty(id) || string.IsNullOrWhiteSpace(name)) continue;

                string url;
                if (movies)
                {
                    string ext = SanitizeExtension(ReadString(el, "container_extension"));
                    url = $"{server}/movie/{u}/{p}/{id}.{ext}";
                }
                else
                {
                    url = $"{server}/live/{u}/{p}/{id}.ts";
                }
                result.Add(new DeckItem(name.Trim(), url, opts));
            }
            return result;
        }

        private static string ReadString(JsonElement obj, string prop)
        {
            if (!obj.TryGetProperty(prop, out JsonElement v)) return null;
            return v.ValueKind switch
            {
                JsonValueKind.String => v.GetString(),
                JsonValueKind.Number => v.GetRawText(),
                _ => null,
            };
        }

        private static string SanitizeExtension(string raw)
        {
            string s = (raw ?? "").Trim().TrimStart('.');
            if (s.Length is < 2 or > 5) return "mp4";
            foreach (char c in s)
                if (!char.IsLetterOrDigit(c)) return "mp4";
            return s.ToLowerInvariant();
        }
    }
}
#endif
