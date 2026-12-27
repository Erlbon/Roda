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
    /// <summary>The layouts every kind has (1976D, 1987A, 4260A).</summary>
    public enum FeatureLayout
    {
        /// <summary>The program in front fills the screen.</summary>
        Front,
        /// <summary>A grid of equal tiles.</summary>
        Grid,
        /// <summary>One large, the others in a strip down the right side (2153B).</summary>
        LargeWithStrip,
        /// <summary>Each window where the person drew its place (4260A).</summary>
        ByHand,
    }

    /// <summary>The ready-made kinds (1961C, 1975B); "Your own..." kinds use any other id.</summary>
    public static class FeatureKinds
    {
        public const string Media = "media";
        public const string Machine = "machine";
        public const string Hardware = "hardware";
        public const string Web = "web";
        public const string Ai = "ai";

        /// <summary>The Data room (17 Dec 2026, 3680B): tabs for Snowflake, Databricks and others, each with its environments.</summary>
        public const string Data = "data";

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
            Ai => "Code",   // shown as Code (the owner, 11 Dec 2026); the saved id stays "ai"
            Games => "Games",
            Data => "Data",
            _ => kind,
        };

        /// <summary>What a room in a window is called on the window bar and in Alt+Tab.</summary>
        public static string RoomName(string kind) => kind switch
        {
            Media => "Media room",
            Web => "Web page room",
            Ai => "Code room",
            Games => "Games room",
            Data => "Data room",
            Hardware => "Hardware room",
            _ => DisplayName(kind),
        };

        /// <summary>Where the kind's strip goes (2147C AI by the screen's shape; 2153B the others down the right side).</summary>
        public static StripSide DefaultStripSide(string kind) => kind == Ai ? StripSide.Auto : StripSide.Side;

        /// <summary>The strip takes 1/n of the width or height: a fifth for AI (2147C), a sixth for the others (2153B).</summary>
        public static int StripFraction(string kind) => kind == Ai ? 5 : 6;

        /// <summary>The last line of every kind's menu (2300A, 2144A's wording per kind).</summary>
        public static string StopText(string kind) => kind switch
        {
            Media => "Stop using this screen for Media",
            Machine => "Stop using this screen for Machine",
            Hardware => "Stop using this screen for Hardware",
            Web => "Stop using this screen for Web page",
            Ai => "Stop using this screen for Code",
            Games => "Stop using this screen for Games",
            Data => "Stop using this screen for Data",
            _ => "Stop using this screen as a room",
        };
    }

    /// <summary>Where a room in a window stands (2531A): on its monitor, counted from that monitor's top left corner, and on
    /// which of Windows' desktops.</summary>
    public sealed class RoomPlace
    {
        [JsonPropertyName("monitor")] public string Monitor { get; set; }
        [JsonPropertyName("left")] public int Left { get; set; }
        [JsonPropertyName("top")] public int Top { get; set; }
        [JsonPropertyName("width")] public int Width { get; set; }
        [JsonPropertyName("height")] public int Height { get; set; }
        [JsonPropertyName("maximised")] public bool Maximised { get; set; }

        [JsonPropertyName("desktop")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public Guid? Desktop { get; set; }
    }

#if !RODAPE
    /// <summary>A reading on a tile of the Hardware room, with its names, so that the tile stands also while it does not come.</summary>
    public sealed record PickedSensor(string Id, string Hardware, string Name, string Kind)
    {
        [JsonIgnore] public string Key => Id + "|" + Name;

        public static PickedSensor Of(Roda.Common.SensorReading r) => new PickedSensor(r.Id, r.Hardware, r.Name, r.Kind);
    }
#endif

    public sealed class FeatureDesktop
    {
        /// <summary>The monitor's own key, "EDID id|screen name" (ScreenKey, from the AI desktop, 2295A), not its place
        /// in the screen list, so the desktop finds its screen again after the monitor is unplugged and plugged back in
        /// (1969B), also on another port. A device path saved by an older Roda is read once and rewritten (Rekey).</summary>
        [JsonIgnore] public string MonitorId { get; set; }

        /// <summary>The key as saved: none for a room on a desktop, which goes with the main screen, and none for a room in a
        /// window. An older Roda leaves such a room out; with a key it would make the main screen a room.</summary>
        [JsonPropertyName("monitor")]
        public string SavedMonitorId
        {
            get => VirtualDesktop == null && Window == null ? MonitorId : null;
            set => MonitorId = value;
        }

        /// <summary>2353A: Windows' desktop (its id) this room is; null for a room that has its whole screen. Windows' desktops are
        /// the main screen's (2344A), so the room is on the main screen while that desktop is shown.</summary>
        [JsonPropertyName("desktop")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public Guid? VirtualDesktop { get; set; }

        /// <summary>2531A: the place of a room in a window; null for a room that has a whole screen or desktop. Its
        /// <see cref="MonitorId"/> is a key of its own (<see cref="WindowKey"/>): to the guard and the layouts the window is a
        /// screen like the others, with only the programs that went into it.</summary>
        [JsonPropertyName("window")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public RoomPlace Window { get; set; }

        /// <summary>One window of each kind (4389A), so the kind names it.</summary>
        public static string WindowKey(string kind) => "window:" + kind;

        [JsonIgnore] public string StopText => Window != null ? "Close this room" : VirtualDesktop != null ? "Stop using this desktop as a room" : FeatureKinds.StopText(Kind);

        /// <summary>The monitor's friendly name, for the settings page only.</summary>
        [JsonPropertyName("monitorName")] public string MonitorName { get; set; }

        [JsonPropertyName("kind")] public string Kind { get; set; } = FeatureKinds.Media;

        [JsonPropertyName("layout")] public FeatureLayout Layout { get; set; } = FeatureLayout.LargeWithStrip;

        /// <summary>"Hide Roda's bars here": the program is truly full screen (1938D).</summary>
        [JsonPropertyName("hideBars")] public bool HideBars { get; set; }

        /// <summary>Where the strip goes, picked in the layout list (2147C); null is the kind's own side.</summary>
        [JsonPropertyName("stripSide")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public StripSide? Strip { get; set; }

        /// <summary>The side in use: the one picked, else the kind's own.</summary>
        [JsonIgnore] public StripSide StripSideInUse => Strip ?? FeatureKinds.DefaultStripSide(Kind);

        /// <summary>The Web page kind's pages (2275B, 2283B: the list starts empty). Kept when the kind changes, so a
        /// screen switched to Media and back has its pages again.</summary>
        [JsonPropertyName("pages")] public List<WebPage> Pages { get; set; } = new List<WebPage>();

        /// <summary>The Data kind's tabs on row 1 (3686B), each with its environments. Kept when the kind changes.</summary>
        [JsonPropertyName("dataTabs")] public List<DataTab> DataTabs { get; set; } = new List<DataTab>();

#if !RODAPE
        /// <summary>The Hardware kind's tiles (1968A), in the order they were picked; null until the person picks. Kept when the
        /// kind changes.</summary>
        [JsonPropertyName("sensors")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<PickedSensor> Sensors { get; set; }
#endif

        /// <summary>The games desktop's order (2238C), kept; last played first by default.</summary>
        [JsonPropertyName("sort")] public Games.GameSort Sort { get; set; } = Games.GameSort.LastPlayed;

        /// <summary>The games library's tab (2805C, 3704A): Steam, Consoles, ScummVM, DOS or another. Null until the person turns
        /// it: then Steam's while Steam is on the PC, else the console games.</summary>
        [JsonPropertyName("area")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public Games.LibraryArea? LibraryArea { get; set; }

        /// <summary>The games already told about once that they chose another screen in exclusive full screen (2243C).</summary>
        [JsonPropertyName("toldFullScreen")] public List<uint> ToldFullScreen { get; set; } = new List<uint>();

        /// <summary>3982A: the game page may ask Steam's public pages about a game (only its number is sent). On by default.</summary>
        [JsonPropertyName("lookUpGameInfo")] public bool LookUpGameInfo { get; set; } = true;
    }

    /// <summary>The feature desktops: one per monitor at most, one per desktop of Windows' (2353A), and one window of each kind
    /// (4389A).</summary>
    public sealed class FeatureDesktopSet
    {
        private readonly List<FeatureDesktop> _desktops = new List<FeatureDesktop>();

        public IReadOnlyList<FeatureDesktop> Desktops => _desktops;

        /// <summary>Windows' desktop that is shown now; null on the first one, which is never a room (2353A).</summary>
        public Guid? ShownDesktop { get; set; }

        /// <summary>The room on this desktop of Windows', or null.</summary>
        public FeatureDesktop ForDesktop(Guid? id) => id == null ? null : _desktops.FirstOrDefault(d => d.VirtualDesktop == id);

        /// <summary>The room that has this whole screen, whatever desktop is shown, or null.</summary>
        public FeatureDesktop ForWholeScreen(string monitorId) => _desktops.FirstOrDefault(d => d.VirtualDesktop == null && Same(d.MonitorId, monitorId));

        /// <summary>The room is on a desktop that is not shown now: its programs run on, out of sight.</summary>
        public bool IsOutOfSight(FeatureDesktop d) => d.VirtualDesktop != null && d.VirtualDesktop != ShownDesktop && _desktops.Contains(d);

        /// <summary>Makes a desktop of Windows' a room of the kind; null when it is one already. The caller keeps the first
        /// desktop out of it.</summary>
        public FeatureDesktop MakeOnDesktop(Guid id, string mainMonitorId, string kind)
        {
            if (ForDesktop(id) != null) return null;
            var d = new FeatureDesktop { VirtualDesktop = id, MonitorId = mainMonitorId, Kind = kind, Layout = FeatureKinds.DefaultLayout(kind) };
            _desktops.Add(d);
            return d;
        }

        /// <summary>The kind's room in a window, or null.</summary>
        public FeatureDesktop InWindow(string kind) => _desktops.FirstOrDefault(d => d.Window != null && Same(d.Kind, kind));

        /// <summary>Opens a room of the kind in a window; null when that kind has one already (4389A).</summary>
        public FeatureDesktop MakeInWindow(string kind, RoomPlace place)
        {
            if (InWindow(kind) != null) return null;
            var d = new FeatureDesktop { Window = place, MonitorId = FeatureDesktop.WindowKey(kind), Kind = kind, Layout = FeatureKinds.DefaultLayout(kind) };
            _desktops.Add(d);
            return d;
        }

        /// <summary>The main screen is another one now: the rooms on Windows' desktops go with it.</summary>
        public void MainScreenIs(string monitorId)
        {
            foreach (FeatureDesktop d in _desktops.Where(d => d.VirtualDesktop != null)) d.MonitorId = monitorId;
        }

        private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        private static readonly JsonSerializerOptions Json = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            AllowTrailingCommas = true,
            Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
        };

        /// <summary>The room this screen shows now, or null.</summary>
        public FeatureDesktop ForMonitor(string monitorId) =>
            string.IsNullOrEmpty(monitorId) ? null : _desktops.FirstOrDefault(d => Same(d.MonitorId, monitorId) && !IsOutOfSight(d));

        /// <summary>Whether this screen may become a feature desktop: never the last free screen (1972A). A free
        /// screen is one that is connected and is not a feature desktop.</summary>
        public bool CanMake(string monitorId, IEnumerable<string> connectedMonitorIds, string mainMonitorId = null) =>
            WhyNot(monitorId, connectedMonitorIds, mainMonitorId) == null;

        /// <summary>Why this screen may not become a feature desktop, in the words the settings page and the menus show;
        /// null when it may. Never the main screen (2165A, 7 Dec 2026), never the last free screen (1972A).</summary>
        public string WhyNot(string monitorId, IEnumerable<string> connectedMonitorIds, string mainMonitorId = null)
        {
            if (string.IsNullOrEmpty(monitorId)) return "not a screen Roda knows";
            if (ForWholeScreen(monitorId) != null) return "already a room";
            if (!string.IsNullOrEmpty(mainMonitorId) && string.Equals(monitorId, mainMonitorId, StringComparison.OrdinalIgnoreCase))
                return "not the main screen";
            int free = connectedMonitorIds.Count(id => ForWholeScreen(id) == null);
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

        /// <summary>Takes in a desktop made before (the AI desktop's old setting, 2295A) without asking WhyNot: it was
        /// allowed when it was made. False when its screen already has one.</summary>
        public bool Adopt(FeatureDesktop d)
        {
            if (d == null || string.IsNullOrWhiteSpace(d.MonitorId) || ForWholeScreen(d.MonitorId) != null) return false;
            _desktops.Add(d);
            return true;
        }

        /// <summary>One connected screen for <see cref="Rekey"/>: its id now and the device path an older Roda saved.</summary>
        public sealed class ScreenNow
        {
            public ScreenId Id { get; set; }
            public string OldPath { get; set; }
            public string Key => ScreenKey.Format(Id);
        }

        /// <summary>Points each desktop at its screen's key now: a device path saved by an older Roda becomes the
        /// key (read once and rewritten), and a key whose monitor moved to another port or name follows it
        /// (ScreenKey.Find). True when anything changed, so the caller saves.</summary>
        public bool Rekey(IReadOnlyList<ScreenNow> screens)
        {
            if (screens == null || screens.Count == 0) return false;
            bool changed = false;
            List<ScreenId> ids = screens.Select(s => s.Id).ToList();
            foreach (FeatureDesktop d in _desktops.Where(d => d.VirtualDesktop == null))
            {
                if (screens.Any(s => string.Equals(s.Key, d.MonitorId, StringComparison.OrdinalIgnoreCase))) continue;
                ScreenNow now = screens.FirstOrDefault(s => !string.IsNullOrEmpty(s.OldPath) && string.Equals(s.OldPath, d.MonitorId, StringComparison.OrdinalIgnoreCase));
                if (now == null && d.MonitorId != null && d.MonitorId.Contains('|'))
                {
                    string device = ScreenKey.Find(ScreenKey.Parse(d.MonitorId), ids);
                    now = device == null ? null : screens.FirstOrDefault(s => string.Equals(s.Id.DeviceName, device, StringComparison.OrdinalIgnoreCase));
                }
                if (now == null || ForWholeScreen(now.Key) != null) continue;
                d.MonitorId = now.Key;
                changed = true;
            }
            return changed;
        }

        public bool Remove(FeatureDesktop d) => _desktops.Remove(d);

        /// <summary>The feature desktops whose monitor is connected now; the others wait for their monitor (1969B), or for
        /// their desktop to be shown (2353A).</summary>
        public IEnumerable<FeatureDesktop> Present(IEnumerable<string> connectedMonitorIds)
        {
            var ids = new HashSet<string>(connectedMonitorIds ?? Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase);
            return _desktops.Where(d => ids.Contains(d.MonitorId) && !IsOutOfSight(d));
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
                    if (d == null) continue;
                    if (string.IsNullOrWhiteSpace(d.Kind)) d.Kind = FeatureKinds.Media;
                    if (d.Window != null) d.MonitorId = FeatureDesktop.WindowKey(d.Kind);
                    if (d.VirtualDesktop != null ? set.ForDesktop(d.VirtualDesktop) != null
                        : string.IsNullOrWhiteSpace(d.MonitorId) || set.ForWholeScreen(d.MonitorId) != null) continue;
                    d.Pages = (d.Pages ?? new List<WebPage>()).Where(p => p != null && !string.IsNullOrWhiteSpace(p.Address)).ToList();
                    d.DataTabs = (d.DataTabs ?? new List<DataTab>()).Where(t => t != null).ToList();
                    foreach (DataTab t in d.DataTabs) DataRules.Tidy(t);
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
