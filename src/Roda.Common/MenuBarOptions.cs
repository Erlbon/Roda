using System;
using System.Collections.Generic;
using System.Linq;

namespace Roda.Common
{
    /// <summary>
    /// Roda addition (6 Dec 2026, 1901C): the order of the menu bar's items, saved as one string of item ids: the left side's
    /// menus (4212, 23 Dec 2026), then the right side.
    /// Unknown ids are dropped; ids missing from the saved string are put back where the default order has them
    /// (after the item they follow there), so a new item turns up in a sensible place.
    /// </summary>
    public static class MenuBarItemOrder
    {
        public const string Tray = "Tray";
        public const string Camera = "Camera";
        public const string Volume = "Volume";
        public const string Battery = "Battery";
        public const string Bluetooth = "Bluetooth";
        public const string Brightness = "Brightness";
        public const string ActionCentre = "ActionCentre";
        public const string InUse = "InUse";   // 935A: microphone or camera in use; the desktop build only
        public const string WiFi = "WiFi";
        public const string Keyboard = "Keyboard";
        public const string Mouse = "Mouse";   // 2891B (13 Dec 2026): Logitech mice and keyboards; the desktop build only
        public const string Clipboard = "Clipboard";   // 1643A, 2920A (13 Dec 2026): clipboard history; the desktop build only
        public const string Clock = "Clock";
        public const string Search = "Search";
        // 2553A (10 Dec 2026): the status panel's three buttons, when moved to the menu bar (the names of
        // Roda.ActionCentre.BarObject's LightDark, Timers and Dnd)
        public const string LightDark = "LightDark";
        public const string Timers = "Timers";
        public const string Dnd = "Dnd";
        public const string Presenting = "Presenting";   // 3055A (14 Dec 2026), beside Dnd
        public const string PowerPlan = "PowerPlan";   // 3830A (18 Dec 2026), after the battery
        public const string NowPlaying = "NowPlaying";   // 1927A (25 Dec 2026); the desktop build only
        public const string Speech = "Speech";   // 4416A (29 Dec 2026); the desktop build only

        // 4212 (23 Dec 2026): the left side's menus. The Roda menu is always first, so it has no id.
        public const string Programs = "Programs";
        public const string Places = "Places";
        public const string Machines = "Machines";
        public const string Tasks = "Tasks";
        public const string SettingsMenu = "Settings";

        public static readonly IReadOnlyList<string> Default = new[]
        {
            // 9 Dec 2026 (the owner: the button "might be better ... all the way to the right, where the panel starts"):
            // the status panel's button is the last item. A saved order keeps its own place for it.
            // 2553A (10 Dec 2026): the panel's three buttons start just left of the panel's own button, where they came
            // from; dragging along the bar moves them like any item (1901C).
            // 2630C (10 Dec 2026): the desktop build has no clock on the menu bar; it lives in the status panel's
            // block, and since 4341A (25 Dec 2026) at the end of the bars on the other screens, where it is no movable item.
            // A saved order's "Clock" is dropped like any unknown id. RodaPE has no status panel, so it keeps it.
#if RODAPE
            Tray, Camera, Volume, Battery, Bluetooth, Brightness, WiFi, Keyboard, Clock, Search, LightDark, Timers, Dnd, Presenting, ActionCentre
#else
            Programs, Places, Machines, SettingsMenu, Tasks,
            Tray, Camera, Volume, Battery, PowerPlan, Bluetooth, Brightness, WiFi, Keyboard, Mouse, NowPlaying, Speech, Clipboard, Search, LightDark, Timers, Dnd, Presenting, InUse, ActionCentre
#endif
        };

        public static List<string> Parse(string saved)
        {
            var result = new List<string>();
            foreach (string part in (saved ?? "").Split(';'))
            {
                string id = Default.FirstOrDefault(d => string.Equals(d, part.Trim(), StringComparison.OrdinalIgnoreCase));
                if (id != null && !result.Contains(id))
                {
                    result.Add(id);
                }
            }

            for (int i = 0; i < Default.Count; i++)
            {
                if (result.Contains(Default[i])) continue;
                // after the nearest earlier default item that is present, else at the front
                int at = 0;
                for (int j = i - 1; j >= 0; j--)
                {
                    int k = result.IndexOf(Default[j]);
                    if (k >= 0) { at = k + 1; break; }
                }
                result.Insert(at, Default[i]);
            }
            return result;
        }

        public static string Format(IEnumerable<string> order) => string.Join(";", order);

        /// <summary>The position of an id in the saved order (unknown ids last).</summary>
        public static int IndexOf(IList<string> order, string id)
        {
            int i = id == null ? -1 : order.IndexOf(id);
            return i < 0 ? int.MaxValue : i;
        }

        /// <summary>Moves an item one place up (-1) or down (+1); returns the new saved string.</summary>
        public static string Move(string saved, string id, int step)
        {
            var order = Parse(saved);
            int i = order.IndexOf(id);
            int j = i + step;
            if (i < 0 || j < 0 || j >= order.Count) return Format(order);
            order.RemoveAt(i);
            order.Insert(j, id);
            return Format(order);
        }

        /// <summary>Puts an item before another (null = at the end); used when an item is dropped along the bar.</summary>
        public static string MoveBefore(string saved, string id, string beforeId)
        {
            var order = Parse(saved);
            if (!order.Remove(id)) return Format(order);
            int at = beforeId == null ? -1 : order.IndexOf(beforeId);
            if (at < 0) order.Add(id); else order.Insert(at, id);
            return Format(order);
        }
    }

    public enum MenuBarScreenMode { Full, Short, Off }

    /// <summary>
    /// Roda addition (6 Dec 2026, 1905C): which screens get a menu bar, full or short. Saved as
    /// "\\.\DISPLAY2=Short;\\.\DISPLAY3=Off". The main screen is always Full; a screen not in the list follows
    /// EnableMenuBarMultiMon (Short if on, Off if not).
    /// Roda change (7 Dec 2026, the owner: "short bar on the other screens by default"): an unpicked screen gets the
    /// short bar, was the full bar.
    /// </summary>
    public static class MenuBarScreenModes
    {
        public static Dictionary<string, MenuBarScreenMode> Parse(string saved)
        {
            var result = new Dictionary<string, MenuBarScreenMode>(StringComparer.OrdinalIgnoreCase);
            foreach (string part in (saved ?? "").Split(';'))
            {
                int eq = part.LastIndexOf('=');
                if (eq <= 0) continue;
                if (Enum.TryParse(part.Substring(eq + 1).Trim(), true, out MenuBarScreenMode mode))
                {
                    result[part.Substring(0, eq).Trim()] = mode;
                }
            }
            return result;
        }

        public static string Format(IDictionary<string, MenuBarScreenMode> modes)
            => string.Join(";", modes.Select(kv => kv.Key + "=" + kv.Value));

        public static MenuBarScreenMode ModeFor(string saved, string deviceName, bool primary, bool multiMon)
        {
            if (primary) return MenuBarScreenMode.Full;
            if (deviceName != null && Parse(saved).TryGetValue(deviceName, out MenuBarScreenMode mode)) return mode;
            return multiMon ? MenuBarScreenMode.Short : MenuBarScreenMode.Off;
        }

        /// <summary>Full, then Short, then Off, then Full (a click on a screen in the drawing).</summary>
        public static MenuBarScreenMode Next(MenuBarScreenMode mode)
            => mode == MenuBarScreenMode.Full ? MenuBarScreenMode.Short
             : mode == MenuBarScreenMode.Short ? MenuBarScreenMode.Off
             : MenuBarScreenMode.Full;

        public static string Set(string saved, string deviceName, MenuBarScreenMode mode)
        {
            var modes = Parse(saved);
            modes[deviceName] = mode;
            return Format(modes);
        }
    }

    /// <summary>
    /// Roda addition (6 Dec 2026, 1902B): one line of the Roda menu's own entries, in system-menu.txt's format:
    /// "Label|Target|Arguments", or "-" for a separator.
    /// </summary>
    public sealed class RodaMenuEntry
    {
        public string Label { get; set; } = "";
        public string Target { get; set; } = "";
        public string Arguments { get; set; } = "";
        public bool IsSeparator { get; set; }

        public static RodaMenuEntry Parse(string line)
        {
            line = (line ?? "").Trim();
            if (line == "-") return new RodaMenuEntry { IsSeparator = true };
            string[] p = line.Split('|');
            return new RodaMenuEntry
            {
                Label = p[0].Trim(),
                Target = p.Length > 1 ? p[1].Trim() : "",
                Arguments = p.Length > 2 ? string.Join("|", p.Skip(2)).Trim() : ""
            };
        }

        public override string ToString()
        {
            if (IsSeparator) return "-";
            return string.IsNullOrEmpty(Arguments) ? Label + "|" + Target : Label + "|" + Target + "|" + Arguments;
        }
    }
}
