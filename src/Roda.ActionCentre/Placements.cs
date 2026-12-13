using System;
using System.Collections.Generic;
using System.Linq;

namespace Roda.ActionCentre
{
    /// <summary>The objects that can sit in the menu bar or in the status panel (1761). Keyboard: 7 Dec 2026.
    /// LightDark, Timers and Dnd (do not disturb): 10 Dec 2026, 2553A, the panel's buttons move like its icons.
    /// New names go at the end; the saved text uses the names, so an old file reads the same.</summary>
    public enum BarObject { WiFi, Volume, Battery, Bluetooth, Brightness, Keyboard, Mouse, LightDark, Timers, Dnd }   // Mouse: 2881B (13 Dec 2026)

    public enum BarPlace { Panel, MenuBar }

    /// <summary>
    /// Where each object sits. An object is in the panel OR the menu bar, never both (no double icons), and on a fresh
    /// install all are in the panel (1775). Saved as one text: "WiFi=MenuBar;Volume=Panel". An object missing from the
    /// text is in the panel, so a file saved before 2553A keeps the three buttons in the panel.
    /// </summary>
    public sealed class Placements
    {
        /// <summary>Every object, in the order the panel's top group shows them: the icons, then the buttons (2553A).</summary>
        public static readonly BarObject[] All =
        {
            BarObject.WiFi, BarObject.Volume, BarObject.Battery, BarObject.Bluetooth, BarObject.Brightness, BarObject.Keyboard, BarObject.Mouse,
            BarObject.LightDark, BarObject.Timers, BarObject.Dnd
        };

        /// <summary>The panel's own buttons (2553A): the panel keeps its button for them; the menu bar gets a button of its own.</summary>
        public static bool IsPanelButton(BarObject o) => o == BarObject.LightDark || o == BarObject.Timers || o == BarObject.Dnd;

        private readonly Dictionary<BarObject, BarPlace> _places = new Dictionary<BarObject, BarPlace>();

        public Placements()
        {
            foreach (BarObject o in All) _places[o] = BarPlace.Panel;
        }

        public BarPlace Get(BarObject o) => _places[o];

        public bool IsInPanel(BarObject o) => _places[o] == BarPlace.Panel;
        public bool IsInMenuBar(BarObject o) => _places[o] == BarPlace.MenuBar;

        /// <summary>Returns true if the place changed.</summary>
        public bool Move(BarObject o, BarPlace place)
        {
            if (_places[o] == place) return false;
            _places[o] = place;
            return true;
        }

        public IEnumerable<BarObject> In(BarPlace place) => All.Where(o => _places[o] == place);

        /// <summary>Unknown names, bad places and a missing text are ignored: the default (panel) stays.</summary>
        public static Placements Parse(string text)
        {
            var p = new Placements();
            if (string.IsNullOrWhiteSpace(text)) return p;
            foreach (string part in text.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] kv = part.Split('=');
                if (kv.Length != 2) continue;
                // only the names themselves: Enum.TryParse also takes numbers ("7" would be Timers since 2553A)
                string name = kv[0].Trim(), where = kv[1].Trim();
                if (Enum.TryParse(name, out BarObject o) && Array.IndexOf(All, o) >= 0 && o.ToString() == name &&
                    Enum.TryParse(where, out BarPlace place) && Enum.IsDefined(typeof(BarPlace), place) && place.ToString() == where)
                    p._places[o] = place;
            }
            return p;
        }

        /// <summary>Only what differs from the default is written, so a fresh install saves an empty text.</summary>
        public override string ToString()
        {
            return string.Join(";", All.Where(o => _places[o] != BarPlace.Panel).Select(o => o + "=" + _places[o]));
        }
    }
}
