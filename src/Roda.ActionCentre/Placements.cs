using System;
using System.Collections.Generic;
using System.Linq;

namespace Roda.ActionCentre
{
    /// <summary>The objects that can sit in the menu bar or in the status panel (1761). Keyboard: 7 Dec 2026.
    /// LightDark, Timers and Dnd (do not disturb): 10 Dec 2026, 2553A, the panel's buttons move like its icons.
    /// New names go at the end; the saved text uses the names, so an old file reads the same.</summary>
    // 12 Dec 2026 (Erlend: the tray icons, the camera and search "should be inside the status panel"): Tray, Search and
    // Camera move like the rest; their names are the menu bar's item ids (MenuBarItemOrder). Mouse: 2891B (13 Dec 2026).
    // Clipboard: 1643A / 2920A (13 Dec 2026).
    // Presenting: 3055A (14 Dec 2026), a button of its own beside Do not disturb.
    public enum BarObject { WiFi, Volume, Battery, Bluetooth, Brightness, Keyboard, LightDark, Timers, Dnd, Tray, Search, Camera, Mouse, Clipboard, Presenting }

    public enum BarPlace { Panel, MenuBar }

    /// <summary>
    /// Where each object sits. An object is in the panel OR the menu bar, never both (no double icons), and on a fresh
    /// install all are in the panel (1775). Saved as one text: "WiFi=MenuBar;Volume=Panel". An object missing from the
    /// text is in the panel, so a file saved before 2553A keeps the three buttons in the panel.
    /// The order the rail shows them in (13 Dec 2026, Erlend: "add reordering in the rail") is saved in the same text as
    /// "Order=Search,Camera,...", only when it differs from <see cref="All"/>; a name missing from it keeps its place in All.
    /// </summary>
    public sealed class Placements
    {
        /// <summary>Every object, in the order the panel's top group shows them: the icons, then the buttons (2553A).</summary>
        public static readonly BarObject[] All =
        {
            BarObject.WiFi, BarObject.Volume, BarObject.Battery, BarObject.Bluetooth, BarObject.Brightness, BarObject.Keyboard, BarObject.Mouse,
            BarObject.Clipboard, BarObject.Search, BarObject.Camera, BarObject.Tray,
            BarObject.LightDark, BarObject.Timers, BarObject.Dnd, BarObject.Presenting
        };

        /// <summary>The panel's own buttons (2553A): the panel keeps its button for them; the menu bar gets a button of its own.</summary>
        public static bool IsPanelButton(BarObject o) => o == BarObject.LightDark || o == BarObject.Timers || o == BarObject.Dnd || o == BarObject.Presenting;

        private readonly Dictionary<BarObject, BarPlace> _places = new Dictionary<BarObject, BarPlace>();
        private readonly List<BarObject> _order = new List<BarObject>(All);

        private const string OrderKey = "Order";

        public Placements()
        {
            foreach (BarObject o in All) _places[o] = BarPlace.Panel;
        }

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

        public IEnumerable<BarObject> In(BarPlace place) => _order.Where(o => _places[o] == place);

        /// <summary>Puts <paramref name="o"/> just before <paramref name="before"/>, or last when that is null. Returns
        /// true if the order changed.</summary>
        public bool MoveBefore(BarObject o, BarObject? before)
        {
            if (before == o) return false;
            var order = new List<BarObject>(_order);
            order.Remove(o);
            order.Insert(before == null ? order.Count : order.IndexOf(before.Value), o);
            if (order.SequenceEqual(_order)) return false;
            _order.Clear();
            _order.AddRange(order);
            return true;
        }

        /// <summary>Unknown names, bad places and a missing text are ignored: the default (panel) stays.</summary>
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
                // only the names themselves: Enum.TryParse also takes numbers ("7" would be Timers since 2553A)
                string name = kv[0].Trim(), where = kv[1].Trim();
                if (Enum.TryParse(name, out BarObject o) && Array.IndexOf(All, o) >= 0 && o.ToString() == name &&
                    Enum.TryParse(where, out BarPlace place) && Enum.IsDefined(typeof(BarPlace), place) && place.ToString() == where)
                    p._places[o] = place;
            }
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
            var parts = All.Where(o => _places[o] != BarPlace.Panel).Select(o => o + "=" + _places[o]).ToList();
            if (!_order.SequenceEqual(All)) parts.Add(OrderKey + "=" + string.Join(",", _order));
            return string.Join(";", parts);
        }
    }
}
