using Roda.ActionCentre;
using Roda.Common;
using Roda.Common.Localization;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Documents;

namespace Roda.MenuBar
{
    public enum MenuBarItemSwitchKind
    {
        /// <summary>On or off on the bar.</summary>
        Tick,
        /// <summary>In the menu bar or in the action centre (the movable five while the action centre is on).</summary>
        Place
    }

    /// <summary>One line of the "Menu bar items" list (1900B).</summary>
    public sealed class MenuBarItemSwitch
    {
        public string Id { get; set; }
        public string Label { get; set; }
        public MenuBarItemSwitchKind Kind { get; set; }
        /// <summary>Tick: shown. Place: in the menu bar.</summary>
        public bool On { get; set; }
        /// <summary>False when the item does not exist in this build or setup.</summary>
        public bool Available { get; set; } = true;
        public string Note { get; set; }
        public Action<bool> Set { get; set; }
    }

    /// <summary>
    /// Roda addition (6 Dec 2026, 1900B): the right side's items with one switch each, in the bar's saved order
    /// (1901C). Used by the Menu Bar page's list and by the right-click menu of an empty part of the bar, so both say
    /// the same. Every switch is a setting; the bar rebuilds on the change, no restart.
    /// </summary>
    public static class MenuBarItemSwitches
    {
        public static bool PanelOn(Settings s)
        {
#if RODAPE
            return false;
#else
            return s.EnableMenuExtraActionCenter;
#endif
        }

        public static string LabelOf(string id)
        {
            switch (id)
            {
                case MenuBarItemOrder.Tray: return "Notification area";
                case MenuBarItemOrder.Camera: return "Screen grabber (camera)";
                case MenuBarItemOrder.Volume: return "Volume";
                case MenuBarItemOrder.Battery: return "Battery";
                case MenuBarItemOrder.PowerPlan: return "Power plan";
                case MenuBarItemOrder.NowPlaying: return "Now playing";
                case MenuBarItemOrder.Speech: return "Speech";
                case MenuBarItemOrder.Bluetooth: return "Bluetooth";
                case MenuBarItemOrder.Brightness: return "Brightness";
                case MenuBarItemOrder.ActionCentre: return "Status panel button";
                case MenuBarItemOrder.WiFi: return "Wi-Fi";
                case MenuBarItemOrder.Keyboard: return "Keyboard layout";
                case MenuBarItemOrder.Mouse: return "Mouse and keyboard";
                case MenuBarItemOrder.Clipboard: return "Clipboard history";
                case MenuBarItemOrder.Clock: return "Clock";
                case MenuBarItemOrder.InUse: return "In use: mic, camera, location, screen";
                case MenuBarItemOrder.Search: return "Search box";
                case MenuBarItemOrder.LightDark: return "Light/dark";       // 2553A
                case MenuBarItemOrder.Timers: return "Timers";
                case MenuBarItemOrder.Dnd: return "Do not disturb";
                case MenuBarItemOrder.Presenting: return "Presenting";
                default: return id;
            }
        }

#if !RODAPE
        /// <summary>The left side's menus that are on, in the bar's saved order (4212); the Roda menu stands before them.</summary>
        public static List<(string Id, string Name)> Menus(Settings s)
        {
            var shown = new Dictionary<string, (bool On, string Name)>
            {
                [MenuBarItemOrder.Programs] = (s.EnableProgramsMenu, DisplayString.sProgramsMenu),
                [MenuBarItemOrder.Places] = (s.EnablePlacesMenu, DisplayString.sPlacesMenu),
                [MenuBarItemOrder.Machines] = (s.EnableMachinesMenu, "Machines"),
                [MenuBarItemOrder.Tasks] = (s.EnableTaskMenu, "Tasks"),
                [MenuBarItemOrder.SettingsMenu] = (s.EnableSettingsMenu, "Settings")
            };
            return MenuBarItemOrder.Parse(s.MenuBarItemOrder).Where(id => shown.TryGetValue(id, out var menu) && menu.On)
                .Select(id => (id, shown[id].Name)).ToList();
        }

        /// <summary>The icon of a menu on the left side, as on the bar.</summary>
        public static FrameworkElement MenuIcon(string id)
        {
            FrameworkElement icon = id == MenuBarItemOrder.Tasks ? new LoadBars() : IconSets.Icon(id);
            icon.SetResourceReference(TextElement.ForegroundProperty, "RodaBarText");
            return icon;
        }
#endif

        /// <summary>With the status panel on, the tick says "in the menu bar" (the panel otherwise).</summary>
        private static void PlaceSwitch(MenuBarItemSwitch sw, Settings s, BarObject o)
        {
            sw.Kind = MenuBarItemSwitchKind.Place;
            sw.On = Placements.Parse(s.ActionCentrePlacements).IsInMenuBar(o);
            sw.Set = v => Move(s, o, v ? BarPlace.MenuBar : BarPlace.Panel);
        }

        public static List<MenuBarItemSwitch> For(Settings s)
        {
            var list = new List<MenuBarItemSwitch>();
            bool panel = PanelOn(s);
            foreach (string id in MenuBarItemOrder.Parse(s.MenuBarItemOrder))
            {
                var sw = new MenuBarItemSwitch { Id = id, Label = LabelOf(id), Kind = MenuBarItemSwitchKind.Tick };
                switch (id)
                {
                    case MenuBarItemOrder.Tray:
                        sw.On = s.EnableSysTray; sw.Set = v => s.EnableSysTray = v;
                        if (panel && s.EnableSysTray) PlaceSwitch(sw, s, BarObject.Tray);   // 12 Dec 2026: in the rail otherwise
                        break;
                    case MenuBarItemOrder.Camera:
                        sw.On = s.EnableMenuExtraScreenGrab; sw.Set = v => s.EnableMenuExtraScreenGrab = v;
                        if (!s.EnableScreenGrabber) { sw.Available = false; sw.Note = "the screen grabber is off"; }
                        else if (panel && s.EnableMenuExtraScreenGrab) PlaceSwitch(sw, s, BarObject.Camera);
                        break;
                    case MenuBarItemOrder.ActionCentre:
                        sw.On = s.ShowActionCentreButton; sw.Set = v => s.ShowActionCentreButton = v; break;
                    case MenuBarItemOrder.Keyboard:
                        sw.On = s.EnableMenuExtraKeyboardLayout; sw.Set = v => s.EnableMenuExtraKeyboardLayout = v;
                        // 7 Dec 2026: with the action centre on, the tick says "in the menu bar" (the panel otherwise),
                        // like Wi-Fi and volume; the item is on in the panel unless its own setting is off
                        if (panel && s.EnableMenuExtraKeyboardLayout) PlaceSwitch(sw, s, BarObject.Keyboard);
                        break;
                    case MenuBarItemOrder.Mouse:   // 2891B (13 Dec 2026): as the keyboard layout item
                        sw.On = s.EnableMenuExtraMouse; sw.Set = v => s.EnableMenuExtraMouse = v;
                        if (panel && s.EnableMenuExtraMouse)
                        {
                            sw.Kind = MenuBarItemSwitchKind.Place;
                            sw.On = Placements.Parse(s.ActionCentrePlacements).IsInMenuBar(BarObject.Mouse);
                            sw.Set = v => Move(s, BarObject.Mouse, v ? BarPlace.MenuBar : BarPlace.Panel);
                        }
                        break;
                    case MenuBarItemOrder.Clipboard:   // 1643A, 2920A (13 Dec 2026): clipboard history (desktop build only)
                        sw.On = s.EnableClipboardHistory; sw.Set = v => s.EnableClipboardHistory = v;
                        if (panel && s.EnableClipboardHistory) PlaceSwitch(sw, s, BarObject.Clipboard);
                        break;
                    case MenuBarItemOrder.InUse:   // 935A
                        sw.On = s.EnableMenuExtraInUse; sw.Set = v => s.EnableMenuExtraInUse = v;
                        // 1926B: say what the sign cannot show
                        sw.Note = PrivacyUse.Records(PrivacyUse.ScreenCapture) || PrivacyUse.Records(PrivacyUse.BorderlessScreenCapture)
                            ? "Some programs capture the screen without telling Windows; those do not show."
                            : "This Windows does not record screen capture, so it is not shown.";
                        break;
                    case MenuBarItemOrder.Clock:
                        sw.On = s.EnableMenuExtraClock; sw.Set = v => s.EnableMenuExtraClock = v; break;
                    case MenuBarItemOrder.Search:
                        sw.On = s.EnableMenuExtraSearch; sw.Set = v => s.EnableMenuExtraSearch = v;
                        if (panel && s.EnableMenuExtraSearch) PlaceSwitch(sw, s, BarObject.Search);
                        break;
                    case MenuBarItemOrder.Speech when !Spokes.SpokeManager.Instance.PlaceOf(Spokes.SpokeManager.Instance.Find("enuntio")).There:
                        continue;   // 4416A: nothing of it is shown until it is here
                    default:
                        if (!Enum.TryParse(id, out BarObject o)) continue;
                        if (panel) PlaceSwitch(sw, s, o);
                        else if (o == BarObject.WiFi)
                        {
                            sw.On = s.EnableMenuExtraNetwork; sw.Set = v => s.EnableMenuExtraNetwork = v;
                        }
                        else if (o == BarObject.Volume)
                        {
                            sw.On = s.EnableMenuExtraVolume; sw.Set = v => s.EnableMenuExtraVolume = v;
                        }
                        else
                        {
                            sw.Available = false; sw.Note = "needs the status panel";
                        }
                        break;
                }
#if RODAPE
                // the PE has no action centre and no audio, battery, Bluetooth or brightness items; Wi-Fi is always there
                if (id == MenuBarItemOrder.ActionCentre || id == nameof(BarObject.Volume) || id == nameof(BarObject.Battery)
                    || id == nameof(BarObject.Bluetooth) || id == nameof(BarObject.Brightness)
                    || Enum.TryParse(id, out BarObject pe) && Placements.IsPanelButton(pe))   // 2553A: the panel's buttons
                {
                    sw.Available = false;
                    sw.Note = "not in RodaPE";
                }
                else if (id == nameof(BarObject.WiFi))
                {
                    sw.On = true;
                    sw.Available = false;
                    sw.Note = "always on in RodaPE";
                }
#endif
                list.Add(sw);
            }
            return list;
        }

        private static void Move(Settings s, BarObject o, BarPlace place)
        {
            if (ActionCentreHost.Instance != null)
            {
                ActionCentreHost.Instance.MoveObject(o, place);
                return;
            }
            var p = Placements.Parse(s.ActionCentrePlacements);
            if (p.Move(o, place)) s.ActionCentrePlacements = p.ToString();
        }

        /// <summary>Settings whose change rebuilds the bar's right side.</summary>
        public static readonly string[] RebuildOn =
        {
            nameof(Settings.EnableMenuExtraActionCenter), nameof(Settings.ActionCentrePlacements),
            nameof(Settings.EnableMenuExtraClock), nameof(Settings.EnableMenuExtraSearch),
            nameof(Settings.EnableMenuExtraVolume), nameof(Settings.EnableMenuExtraNetwork),
            nameof(Settings.EnableSysTray), nameof(Settings.EnableMenuExtraScreenGrab), nameof(Settings.EnableScreenGrabber),
            nameof(Settings.ShowActionCentreButton), nameof(Settings.EnableMenuExtraKeyboardLayout), nameof(Settings.EnableMenuExtraMouse),
            nameof(Settings.EnableClipboardHistory),
            nameof(Settings.EnableMenuExtraInUse), nameof(Settings.NowPlayingTitleOnHover),
            nameof(Settings.MenuBarItemOrder), nameof(Settings.MenuBarScreenModes), nameof(Settings.EnableMenuBarMultiMon),
            nameof(Settings.ClockFaces), nameof(Settings.ClockCounts), nameof(Settings.WorldClocks)
        };

        public static bool Rebuilds(string propertyName) => RebuildOn.Contains(propertyName);
    }
}
