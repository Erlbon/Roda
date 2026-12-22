// Roda addition (22 Dec 2026, card 3982A; idea from Vela's game page, MIT, no code copied). Licensed under the Apache
// License 2.0, like the rest of this tree.
// What a game's page shows, from Steam's public pages with no account and no key: the store's description, the number
// of players now and the latest news. Only the game's number leaves the PC. Kept for an hour in the Games folder; a
// failed refresh leaves the old text in place.

using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Roda.FeatureDesktops.Games
{
    public sealed class NewsItem
    {
        public string Title { get; set; }
        public string Text { get; set; }
        public DateTime Date { get; set; }
    }

    public sealed class GameInfo
    {
        public string Name { get; set; }
        public string Short { get; set; }
        public string Developers { get; set; }
        public string Genres { get; set; }
        public string Release { get; set; }
        public string Minimum { get; set; }
        public int? Metacritic { get; set; }
        public long? Recommendations { get; set; }
        public long? PlayersNow { get; set; }
        public List<string> Screenshots { get; set; } = new List<string>();
        public List<NewsItem> News { get; set; } = new List<NewsItem>();
        public DateTime Fetched { get; set; }

        private static readonly TimeSpan Fresh = TimeSpan.FromHours(1);
        private static readonly HttpClient Client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };

        /// <summary>Steam's store text has tags and entities in it ("&amp;quot;", "&lt;br&gt;"): plain text with line breaks.</summary>
        public static string PlainText(string html)
        {
            if (string.IsNullOrEmpty(html)) return "";
            string text = Regex.Replace(html, @"<\s*(br|/li|/p|/ul)\s*/?>", "\n", RegexOptions.IgnoreCase);
            text = Regex.Replace(text, "<[^>]+>", "");
            text = WebUtility.HtmlDecode(text);
            return Regex.Replace(text, @"[ \t]*\n[ \t\n]*", "\n").Trim();
        }

        /// <summary>The store's answer for one game (appdetails); null when Steam says it has no page for it.</summary>
        public static GameInfo FromAppDetails(string json, uint appId)
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty(appId.ToString(), out JsonElement entry) || !entry.GetProperty("success").GetBoolean()
                || !entry.TryGetProperty("data", out JsonElement d)) return null;
            var info = new GameInfo
            {
                Name = Str(d, "name"),
                Short = PlainText(Str(d, "short_description")),
                Developers = Join(d, "developers"),
                Genres = d.TryGetProperty("genres", out JsonElement g) ? string.Join(", ", Each(g, "description")) : "",
                Release = d.TryGetProperty("release_date", out JsonElement r) ? Str(r, "date") : "",
                Minimum = d.TryGetProperty("pc_requirements", out JsonElement pc) && pc.ValueKind == JsonValueKind.Object ? PlainText(Str(pc, "minimum")) : "",
                Fetched = DateTime.UtcNow,
            };
            if (d.TryGetProperty("metacritic", out JsonElement m) && m.TryGetProperty("score", out JsonElement score)) info.Metacritic = score.GetInt32();
            if (d.TryGetProperty("recommendations", out JsonElement rec) && rec.TryGetProperty("total", out JsonElement total)) info.Recommendations = total.GetInt64();
            if (d.TryGetProperty("screenshots", out JsonElement shots))
                foreach (string url in Each(shots, "path_thumbnail")) info.Screenshots.Add(url);
            return info;
        }

        public static long? PlayersFrom(string json)
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            return doc.RootElement.TryGetProperty("response", out JsonElement r) && r.TryGetProperty("player_count", out JsonElement c) ? c.GetInt64() : (long?)null;
        }

        public static List<NewsItem> NewsFrom(string json)
        {
            var list = new List<NewsItem>();
            using JsonDocument doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("appnews", out JsonElement n) || !n.TryGetProperty("newsitems", out JsonElement items)) return list;
            foreach (JsonElement item in items.EnumerateArray())
                list.Add(new NewsItem
                {
                    Title = Str(item, "title"),
                    Text = PlainText(Str(item, "contents")),
                    Date = DateTimeOffset.FromUnixTimeSeconds(item.TryGetProperty("date", out JsonElement t) ? t.GetInt64() : 0).UtcDateTime,
                });
            return list;
        }

        private static string Str(JsonElement e, string name) => e.TryGetProperty(name, out JsonElement v) && v.ValueKind == JsonValueKind.String ? v.GetString() : "";

        private static IEnumerable<string> Each(JsonElement array, string name)
        {
            foreach (JsonElement item in array.EnumerateArray()) yield return Str(item, name);
        }

        private static string Join(JsonElement e, string name)
        {
            if (!e.TryGetProperty(name, out JsonElement v) || v.ValueKind != JsonValueKind.Array) return "";
            var names = new List<string>();
            foreach (JsonElement item in v.EnumerateArray()) names.Add(item.GetString());
            return string.Join(", ", names);
        }

        /// <summary>The page's information, from the cache while it is under an hour old, else from Steam. With
        /// <paramref name="online"/> false only the cache is used. Null when there is nothing to show.</summary>
        public static async Task<GameInfo> GetAsync(uint appId, string cacheFolder, bool online)
        {
            string file = Path.Combine(cacheFolder, appId + ".json");
            GameInfo cached = null;
            if (File.Exists(file))
            {
                try { cached = JsonSerializer.Deserialize<GameInfo>(File.ReadAllText(file)); }
                catch (JsonException) { }   // a damaged file is fetched again
            }
            if (cached != null && (!online || DateTime.UtcNow - cached.Fetched < Fresh)) return cached;
            if (!online) return null;
            try
            {
                string details = await Client.GetStringAsync("https://store.steampowered.com/api/appdetails?appids=" + appId + "&l=english");
                GameInfo info = FromAppDetails(details, appId);
                if (info == null) return cached;
                info.PlayersNow = PlayersFrom(await Client.GetStringAsync("https://api.steampowered.com/ISteamUserStats/GetNumberOfCurrentPlayers/v1/?appid=" + appId));
                info.News = NewsFrom(await Client.GetStringAsync("https://api.steampowered.com/ISteamNews/GetNewsForApp/v2/?appid=" + appId + "&count=3&maxlength=300"));
                Directory.CreateDirectory(cacheFolder);
                File.WriteAllText(file, JsonSerializer.Serialize(info));
                return info;
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException || ex is JsonException || ex is IOException)
            {
                return cached;
            }
        }
    }
}
