// Roda addition (new file, 7 Dec 2026, 1937C, 1960C, 1969B, 1972A, 1987A, 1938D). Licensed under the Apache License 2.0.
// A feature desktop: one whole screen given to one kind of task, kept by the monitor's own id so it comes back when
// the monitor does (1969B). Saved as JSON text in one setting.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Roda.FeatureDesktops
{
    /// <summary>The three layouts every kind has (1976D, 1987A).</summary>
    public enum FeatureLayout
    {
        /// <summary>The program in front fills the screen.</summary>
        Front,
        /// <summary>A grid of equal tiles.</summary>
        Grid,
        /// <summary>One large, the others in a strip down the right side (2153B).</summary>
        LargeWithStrip,
    }

    /// <summary>The ready-made kinds (1961C, 1975B); "Your own..." kinds use any other id.</summary>
    public static class FeatureKinds
    {
        public const string Media = "media";
        public const string Machine = "machine";
        public const string Hardware = "hardware";
        public const string Web = "web";
        public const string Ai = "ai";

        /// <summary>The games desktop (7 Dec 2026, 2250A: "Games"), which reads the local Steam install.</summary>
        public const string Games = "games";

        /// <summary>The layout each kind starts with (1987A).</summary>
        public static FeatureLayout DefaultLayout(string kind) => kind switch
        {
            Media => FeatureLayout.LargeWithStrip,
            Ai => FeatureLayout.LargeWithStrip,
            Hardware => FeatureLayout.Grid,
            _ => FeatureLayout.Front,
        };

        public static string DisplayName(string kind) => kind switch
        {
            Media => "Media",
            Machine => "Machine",
            Hardware => "Hardware",
            Web => "Web page",
            Ai => "AI",
            Games => "Games",
            _ => kind,
        };
    }

    public sealed class FeatureDesktop
    {
        /// <summary>The monitor's own id (its device path from Windows), not its place in the screen list, so the
        /// desktop finds its screen again after the monitor is unplugged and plugged back in (1969B).</summary>
        [JsonPropertyName("monitor")] public string MonitorId { get; set; }

        /// <summary>The monitor's friendly name, for the settings page only.</summary>
        [JsonPropertyName("monitorName")] public string MonitorName { get; set; }

        [JsonPropertyName("kind")] public string Kind { get; set; } = FeatureKinds.Media;

        [JsonPropertyName("layout")] public FeatureLayout Layout { get; set; } = FeatureLayout.LargeWithStrip;

        /// <summary>"Hide Roda's bars here": the program is truly full screen (1938D).</summary>
        [JsonPropertyName("hideBars")] public bool HideBars { get; set; }

        /// <summary>The Web page kind's pages (2275B, 2283B: the list starts empty). Kept when the kind changes, so a
        /// screen switched to Media and back has its pages again.</summary>
        [JsonPropertyName("pages")] public List<WebPage> Pages { get; set; } = new List<WebPage>();

        /// <summary>The games desktop's order (2238C), kept; last played first by default.</summary>
        [JsonPropertyName("sort")] public Games.GameSort Sort { get; set; } = Games.GameSort.LastPlayed;

        /// <summary>The games already told about once that they chose another screen in exclusive full screen (2243C).</summary>
        [JsonPropertyName("toldFullScreen")] public List<uint> ToldFullScreen { get; set; } = new List<uint>();
    }

    /// <summary>The feature desktops, one per monitor at most.</summary>
    public sealed class FeatureDesktopSet
    {
        private readonly List<FeatureDesktop> _desktops = new List<FeatureDesktop>();

        public IReadOnlyList<FeatureDesktop> Desktops => _desktops;

        private static readonly JsonSerializerOptions Json = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            AllowTrailingCommas = true,
            Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
        };

        public FeatureDesktop ForMonitor(string monitorId) =>
            string.IsNullOrEmpty(monitorId) ? null
            : _desktops.FirstOrDefault(d => string.Equals(d.MonitorId, monitorId, StringComparison.OrdinalIgnoreCase));

        /// <summary>Whether this screen may become a feature desktop: never the last free screen (1972A). A free
        /// screen is one that is connected and is not a feature desktop.</summary>
        public bool CanMake(string monitorId, IEnumerable<string> connectedMonitorIds, string mainMonitorId = null) =>
            WhyNot(monitorId, connectedMonitorIds, mainMonitorId) == null;

        /// <summary>Why this screen may not become a feature desktop, in the words the settings page and the menus show;
        /// null when it may. Never the main screen (2165A, 7 Dec 2026), never the last free screen (1972A).</summary>
        public string WhyNot(string monitorId, IEnumerable<string> connectedMonitorIds, string mainMonitorId = null)
        {
            if (string.IsNullOrEmpty(monitorId)) return "not a screen Roda knows";
            if (ForMonitor(monitorId) != null) return "already a feature desktop";
            if (!string.IsNullOrEmpty(mainMonitorId) && string.Equals(monitorId, mainMonitorId, StringComparison.OrdinalIgnoreCase))
                return "not the main screen";
            int free = connectedMonitorIds.Count(id => ForMonitor(id) == null);
            return free >= 2 ? null : "not the last free screen";
        }

        /// <summary>Makes the screen a feature desktop of the kind, with the kind's own layout. Returns null when
        /// <see cref="CanMake"/> says no.</summary>
        public FeatureDesktop Make(string monitorId, string monitorName, string kind, IEnumerable<string> connectedMonitorIds, string mainMonitorId = null)
        {
            if (!CanMake(monitorId, connectedMonitorIds, mainMonitorId)) return null;
            var d = new FeatureDesktop
            {
                MonitorId = monitorId,
                MonitorName = monitorName,
                Kind = string.IsNullOrWhiteSpace(kind) ? FeatureKinds.Media : kind,
                Layout = FeatureKinds.DefaultLayout(kind),
            };
            _desktops.Add(d);
            return d;
        }

        public bool Remove(string monitorId)
        {
            FeatureDesktop d = ForMonitor(monitorId);
            return d != null && _desktops.Remove(d);
        }

        /// <summary>The feature desktops whose monitor is connected now; the others wait for their monitor (1969B).</summary>
        public IEnumerable<FeatureDesktop> Present(IEnumerable<string> connectedMonitorIds)
        {
            var ids = new HashSet<string>(connectedMonitorIds ?? Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase);
            return _desktops.Where(d => ids.Contains(d.MonitorId));
        }

        public string ToText() => _desktops.Count == 0 ? "" : JsonSerializer.Serialize(_desktops, Json);

        /// <summary>Reads the saved text; anything unreadable gives an empty set (never a crash at start).</summary>
        public static FeatureDesktopSet FromText(string text)
        {
            var set = new FeatureDesktopSet();
            if (string.IsNullOrWhiteSpace(text)) return set;
            try
            {
                List<FeatureDesktop> list = JsonSerializer.Deserialize<List<FeatureDesktop>>(text, Json);
                foreach (FeatureDesktop d in list ?? new List<FeatureDesktop>())
                {
                    if (d == null || string.IsNullOrWhiteSpace(d.MonitorId) || set.ForMonitor(d.MonitorId) != null) continue;
                    if (string.IsNullOrWhiteSpace(d.Kind)) d.Kind = FeatureKinds.Media;
                    d.Pages = (d.Pages ?? new List<WebPage>()).Where(p => p != null && !string.IsNullOrWhiteSpace(p.Address)).ToList();
                    set._desktops.Add(d);
                }
            }
            catch (JsonException)
            {
                // a broken setting starts with no feature desktops
            }
            return set;
        }
    }
}
