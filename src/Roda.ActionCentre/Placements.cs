using System;
using System.Collections.Generic;
using System.Linq;

namespace Roda.ActionCentre
{
    /// <summary>The objects that can sit in the menu bar or in the status panel (1761). Keyboard: 7 Dec 2026.
    /// LightDark, Timers and Dnd (do not disturb): 10 Dec 2026, 2553A, the panel's buttons move like its icons.
    /// New names go at the end; the saved text uses the names, so an old file reads the same.</summary>
    // 12 Dec 2026 (the owner: the tray icons, the camera and search "should be inside the status panel"): Tray, Search and
    // Camera move like the rest; their names are the menu bar's item ids (MenuBarItemOrder). Mouse: 2891B (13 Dec 2026).
    // Clipboard: 1643A / 2920A (13 Dec 2026).
    // Presenting: 3055A (14 Dec 2026), a button of its own beside Do not disturb.
    // PowerPlan: 3830A (18 Dec 2026), the stepped dial for Windows' power plan; Keep awake is its flyout's top switch (3831).
    // NowPlaying: 1927A (25 Dec 2026), what plays on the screen the item is on.
    // Speech: 4416A (29 Dec 2026), the microphone; hidden until Spoke-Enuntio is on this PC.
    public enum BarObject { WiFi, Volume, Battery, Bluetooth, Brightness, Keyboard, LightDark, Timers, Dnd, Tray, Search, Camera, Mouse, Clipboard, Presenting, PowerPlan, NowPlaying, Speech }

    public enum BarPlace { Panel, MenuBar }

    /// <summary>3122-3129 (15 Dec 2026): the rail's groups, top to bottom. An item moves only inside its own group.</summary>
    public enum RailGroup { Hardware, Windows, Tray, State }

    /// <summary>The four levels of the rail's bell (16 Dec 2026, from 3124C's three): Full Alert, Quiet Alert, Do not disturb,
    /// Presentation Mode. Presenting is the stricter level of Do not disturb.</summary>
    public enum StateLevel { FullAlert, QuietAlert, DoNotDisturb, Presenting }

    public static class StateButton
    {
        /// <summary>Presenting, by hand or by Windows, shows above Do not disturb; Do not disturb is by hand or a fullscreen app.</summary>
        public static StateLevel LevelOf(DndState s) => s.Presenting ? StateLevel.Presenting : s.Any ? StateLevel.DoNotDisturb
            : s.Full ? StateLevel.FullAlert : StateLevel.QuietAlert;
    }

    /// <summary>
    /// Where each object sits. An object is in the panel OR the menu bar, never both (no double icons), and on a fresh
    /// install all but Now Playing and the microphone are in the panel (1775, 1927A, 4416A). Saved as one text: "WiFi=MenuBar;Volume=Panel". An
    /// object missing from the text is where it starts, so a file saved before 2553A keeps the three buttons in the panel.
    /// The order the rail shows them in (13 Dec 2026, the owner: "add reordering in the rail") is saved in the same text as
    /// "Order=Search,Camera,...", only when it differs from <see cref="All"/>; a name missing from it keeps its place in All.
    /// </summary>
    public sealed class Placements
    {
        /// <summary>Every object, in the order the panel's top group shows them: the icons, then the buttons (2553A).</summary>
        public static readonly BarObject[] All =
        {
            BarObject.WiFi, BarObject.Volume, BarObject.Battery, BarObject.PowerPlan, BarObject.Bluetooth, BarObject.Brightness, BarObject.Mouse, BarObject.Keyboard,
            BarObject.LightDark, BarObject.Search, BarObject.Clipboard, BarObject.Camera, BarObject.Timers, BarObject.NowPlaying, BarObject.Speech,
            BarObject.Tray,
            BarObject.Dnd, BarObject.Presenting
        };

        public static RailGroup GroupOf(BarObject o)
        {
            switch (o)
            {
                case BarObject.WiFi: case BarObject.Volume: case BarObject.Battery: case BarObject.Bluetooth:
                case BarObject.Brightness: case BarObject.Mouse: case BarObject.Keyboard: case BarObject.PowerPlan:
                    return RailGroup.Hardware;
                case BarObject.Tray: return RailGroup.Tray;
                case BarObject.Dnd: case BarObject.Presenting: return RailGroup.State;
                default: return RailGroup.Windows;
            }
        }

        #region Groups (3950A-3952A, 21 Dec 2026)

        /// <summary>Roda's four groups are keyed by their enum names and cannot be deleted; an own group's key is "+" and its name.</summary>
        private static readonly string[] RodaGroups = Enum.GetNames(typeof(RailGroup));
        private const string GroupsKey = "Groups";
        private const string GroupOfKey = "Of";
        private const int MaxGroupName = 24;

        private readonly List<string> _groups = new List<string>(RodaGroups);
        private readonly Dictionary<BarObject, string> _groupOverrides = new Dictionary<BarObject, string>();

        /// <summary>The groups, left to right (top to bottom on the rail).</summary>
        public IReadOnlyList<string> Groups => _groups;

        public static bool IsOwnGroup(string key) => key.StartsWith("+", StringComparison.Ordinal);

        /// <summary>What a group is called on screen (before translation).</summary>
        public static string GroupName(string key)
        {
            if (IsOwnGroup(key)) return key.Substring(1);
            switch ((RailGroup)Enum.Parse(typeof(RailGroup), key))
            {
                case RailGroup.Hardware: return "Hardware";
                case RailGroup.Windows: return "Tools";
                case RailGroup.Tray: return "Program icons";
                default: return "Alerts";
            }
        }

        /// <summary>The group an object sits in: the one the person chose, else Roda's own for it.</summary>
        public string Group(BarObject o) => _groupOverrides.TryGetValue(o, out string key) ? key : GroupOf(o).ToString();

        public int GroupIndex(BarObject o) => _groups.IndexOf(Group(o));

        public int IndexOfGroup(string key) => _groups.IndexOf(key);

        /// <summary>For a menu bar item id: its group, or null for the items that are no object (the clock, the status panel's button).</summary>
        public string GroupOfItem(string itemId) =>
            Enum.TryParse(itemId, out BarObject o) && o.ToString() == itemId && Array.IndexOf(All, o) >= 0 ? Group(o) : null;

        /// <summary>Where an item sorts on the bar: by its group, the items that are no object last.</summary>
        public int BarGroupIndex(string itemId)
        {
            string key = GroupOfItem(itemId);
            return key == null ? int.MaxValue : _groups.IndexOf(key);
        }

        /// <summary>A name that is free: not empty, not a name another group has; characters the saved text uses are dropped.</summary>
        public string CleanName(string name, string except = null)
        {
            string clean = new string((name ?? "").Where(c => ";=,:".IndexOf(c) < 0 && !char.IsControl(c)).ToArray()).Trim();
            if (clean.Length > MaxGroupName) clean = clean.Substring(0, MaxGroupName).Trim();
            bool taken = _groups.Any(g => g != except && string.Equals(GroupName(g), clean, StringComparison.OrdinalIgnoreCase));
            return clean.Length == 0 || taken ? null : clean;
        }

        /// <summary>Adds an own group at the end (3951A). Returns its key, or null when the name is empty or taken.</summary>
        public string AddGroup(string name)
        {
            string clean = CleanName(name);
            if (clean == null) return null;
            _groups.Add("+" + clean);
            return "+" + clean;
        }

        public bool RenameGroup(string key, string name)
        {
            string clean = CleanName(name, key);
            if (!IsOwnGroup(key) || clean == null || "+" + clean == key) return false;
            string renamed = "+" + clean;
            _groups[_groups.IndexOf(key)] = renamed;
            foreach (BarObject o in _groupOverrides.Where(p => p.Value == key).Select(p => p.Key).ToList()) _groupOverrides[o] = renamed;
            return true;
        }

        /// <summary>Deletes an own group; its items go to the group before it (the one after, when it was first). An empty group is
        /// deleted like any other. Returns false for Roda's four.</summary>
        public bool DeleteGroup(string key)
        {
            int at = _groups.IndexOf(key);
            if (!IsOwnGroup(key) || at < 0) return false;
            string heir = _groups[at > 0 ? at - 1 : at + 1];
            foreach (BarObject o in All.Where(x => Group(x) == key).ToList()) SetGroup(o, heir);
            _groups.RemoveAt(at);
            return true;
        }

        public void SetGroup(BarObject o, string key)
        {
            if (!_groups.Contains(key)) return;
            if (key == GroupOf(o).ToString()) _groupOverrides.Remove(o); else _groupOverrides[o] = key;
        }

        /// <summary>Puts a group just before another (null = last). Returns true if the order changed.</summary>
        public bool MoveGroupBefore(string key, string before)
        {
            if (key == before || !_groups.Contains(key)) return false;
            var order = new List<string>(_groups);
            order.Remove(key);
            int at = before == null ? -1 : order.IndexOf(before);
            if (at < 0) order.Add(key); else order.Insert(at, key);
            if (order.SequenceEqual(_groups)) return false;
            _groups.Clear();
            _groups.AddRange(order);
            return true;
        }

        private void ReadGroups(string text)
        {
            var saved = new List<string>();
            foreach (string name in text.Split(','))
            {
                string key = name.Trim();
                bool known = RodaGroups.Contains(key) || IsOwnGroup(key) && key.Length > 1;
                if (known && !saved.Contains(key)) saved.Add(key);
            }
            // Roda's four always exist; one missing from the text goes last
            saved.AddRange(RodaGroups.Where(key => !saved.Contains(key)));
            _groups.Clear();
            _groups.AddRange(saved);
        }

        /// <summary>A choice that names a group that is gone, or is Roda's own anyway, is dropped: the item stays in its own group.</summary>
        private void DropStaleGroupChoices()
        {
            foreach (BarObject o in _groupOverrides.Keys.ToList())
                if (!_groups.Contains(_groupOverrides[o]) || _groupOverrides[o] == GroupOf(o).ToString()) _groupOverrides.Remove(o);
        }

        private void ReadGroupOf(string text)
        {
            foreach (string pair in text.Split(','))
            {
                string[] kv = pair.Split(':');
                if (kv.Length == 2 && Enum.TryParse(kv[0].Trim(), out BarObject o) && o.ToString() == kv[0].Trim() && Array.IndexOf(All, o) >= 0)
                    _groupOverrides[o] = kv[1].Trim();
            }
        }

        #endregion

        /// <summary>The panel's own buttons (2553A): the panel keeps its button for them; the menu bar gets a button of its own.</summary>
        public static bool IsPanelButton(BarObject o) => o == BarObject.LightDark || o == BarObject.Timers || o == BarObject.Dnd || o == BarObject.Presenting;

        private readonly Dictionary<BarObject, BarPlace> _places = new Dictionary<BarObject, BarPlace>();
        private readonly List<BarObject> _order = new List<BarObject>(All);

        private const string OrderKey = "Order";

        public Placements()
        {
            foreach (BarObject o in All) _places[o] = StartOf(o);
        }

        // 1927A: in the panel Now Playing could only show what plays on the panel's own screen
        private static BarPlace StartOf(BarObject o) => o == BarObject.NowPlaying || o == BarObject.Speech ? BarPlace.MenuBar : BarPlace.Panel;

        public BarPlace Get(BarObject o) => _places[o];

        public bool IsInPanel(BarObject o) => _places[o] == BarPlace.Panel;

        /// <summary>True when an item that is also one of the menu bar's own (the tray, the camera, search) sits in the
        /// status panel: the status panel runs (desktop build, its tick on) and the item is not moved to the menu bar.</summary>
        public static bool InPanel(Roda.Common.Settings s, BarObject o) => PanelOn(s) && !Parse(s.ActionCentrePlacements).IsInMenuBar(o);

        /// <summary>The status panel runs: the desktop build, with its tick on.</summary>
        public static bool PanelOn(Roda.Common.Settings s)
        {
#if RODAPE
            return false;
#else
            return s != null && s.EnableMenuExtraActionCenter;
#endif
        }
        public bool IsInMenuBar(BarObject o) => _places[o] == BarPlace.MenuBar;

        /// <summary>Returns true if the place changed.</summary>
        public bool Move(BarObject o, BarPlace place)
        {
            if (_places[o] == place) return false;
            _places[o] = place;
            return true;
        }

        /// <summary>The objects in <paramref name="place"/>, group by group (3128A), each group in its saved order.</summary>
        public IEnumerable<BarObject> In(BarPlace place) => _order.Where(o => _places[o] == place).OrderBy(GroupIndex);

        /// <summary>What the rail shows: the panel's objects, and those the menu bar has no room for now.</summary>
        public IEnumerable<BarObject> OnRail(IReadOnlyCollection<BarObject> noRoomOnBar) =>
            _order.Where(o => IsInPanel(o) || noRoomOnBar.Contains(o)).OrderBy(GroupIndex);

        /// <summary>Puts <paramref name="o"/> just before <paramref name="before"/>, or last when that is null or lies in
        /// another group: an item moves only inside its own group (3128A). Returns true if the order changed.</summary>
        public bool MoveBefore(BarObject o, BarObject? before)
        {
            if (before == o) return false;
            var order = new List<BarObject>(_order);
            order.Remove(o);
            if (before != null && Group(before.Value) == Group(o)) order.Insert(order.IndexOf(before.Value), o);
            else
            {
                int last = order.FindLastIndex(x => Group(x) == Group(o));
                order.Insert(last + 1, o);
            }
            if (order.SequenceEqual(_order)) return false;
            _order.Clear();
            _order.AddRange(order);
            return true;
        }

        /// <summary>Unknown names, bad places and a missing text are ignored: the item stays where it starts.</summary>
        public static Placements Parse(string text)
        {
            var p = new Placements();
            if (string.IsNullOrWhiteSpace(text)) return p;
            foreach (string part in text.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] kv = part.Split('=');
                if (kv.Length != 2) continue;
                if (kv[0].Trim() == OrderKey)
                {
                    p.ReadOrder(kv[1]);
                    continue;
                }
                if (kv[0].Trim() == GroupsKey) { p.ReadGroups(kv[1]); continue; }
                if (kv[0].Trim() == GroupOfKey) { p.ReadGroupOf(kv[1]); continue; }
                // only the names themselves: Enum.TryParse also takes numbers ("7" would be Timers since 2553A)
                string name = kv[0].Trim(), where = kv[1].Trim();
                if (Enum.TryParse(name, out BarObject o) && Array.IndexOf(All, o) >= 0 && o.ToString() == name &&
                    Enum.TryParse(where, out BarPlace place) && Enum.IsDefined(typeof(BarPlace), place) && place.ToString() == where)
                    p._places[o] = place;
            }
            p.DropStaleGroupChoices();
            return p;
        }

        /// <summary>The saved names first, in their order (unknown and repeated names left out); the rest keep their
        /// order from All.</summary>
        private void ReadOrder(string names)
        {
            var saved = new List<BarObject>();
            foreach (string name in names.Split(','))
                if (Enum.TryParse(name.Trim(), out BarObject o) && Array.IndexOf(All, o) >= 0 && o.ToString() == name.Trim() && !saved.Contains(o))
                    saved.Add(o);
            _order.Clear();
            _order.AddRange(saved);
            _order.AddRange(All.Where(o => !saved.Contains(o)));
        }

        /// <summary>Only what differs from the default is written, so a fresh install saves an empty text.</summary>
        public override string ToString()
        {
            var parts = All.Where(o => _places[o] != StartOf(o)).Select(o => o + "=" + _places[o]).ToList();
            if (!_order.SequenceEqual(All)) parts.Add(OrderKey + "=" + string.Join(",", _order));
            if (!_groups.SequenceEqual(RodaGroups)) parts.Add(GroupsKey + "=" + string.Join(",", _groups));
            if (_groupOverrides.Count > 0)
                parts.Add(GroupOfKey + "=" + string.Join(",", All.Where(_groupOverrides.ContainsKey).Select(o => o + ":" + _groupOverrides[o])));
            return string.Join(";", parts);
        }
    }
}
