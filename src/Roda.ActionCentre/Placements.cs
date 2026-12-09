using System;
using System.Collections.Generic;
using System.Linq;

namespace Roda.ActionCentre
{
    /// <summary>The five objects that can sit in the menu bar or in the action centre (1761).</summary>
    public enum BarObject { WiFi, Volume, Battery, Bluetooth, Brightness, Keyboard }   // Keyboard: 7 Dec 2026

    public enum BarPlace { Panel, MenuBar }

    /// <summary>
    /// Where each of the five objects sits. An object is in the panel OR the menu bar, never both (no double icons),
    /// and on a fresh install all five are in the panel (1775). Saved as one text: "WiFi=MenuBar;Volume=Panel".
    /// </summary>
    public sealed class Placements
    {
        public static readonly BarObject[] All = { BarObject.WiFi, BarObject.Volume, BarObject.Battery, BarObject.Bluetooth, BarObject.Brightness, BarObject.Keyboard };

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
                if (Enum.TryParse(kv[0].Trim(), out BarObject o) && Array.IndexOf(All, o) >= 0 &&
                    Enum.TryParse(kv[1].Trim(), out BarPlace place) && Enum.IsDefined(typeof(BarPlace), place))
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
