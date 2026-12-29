using Roda.Application.Interfaces;
using Roda.Common;
using Roda.Infrastructure.ObjectModel;
using Roda.ActionCentre;
using System;
using System.Windows;
using System.Windows.Controls;

namespace Roda.MenuBarExtensions
{
    /// <summary>Roda addition (5 Dec 2026, 1761, 1765): what the menu bar and the action centre share about the five movable objects.</summary>
    internal static class BarObjects
    {
        /// <summary>True when the action centre runs (desktop build, "Action Center" tick on). Then each object sits in the bar OR the panel.</summary>
        public static bool PanelOn(Settings s) => Placements.PanelOn(s);

        public static bool InMenuBar(Settings s, BarObject o) => Placements.Parse(s.ActionCentrePlacements).IsInMenuBar(o);

        /// <summary>Windows' notification area, for the program icons in the rail; set when the extensions start.</summary>
        internal static ManagedShell.WindowsTray.NotificationArea NotificationArea;

        /// <summary>Opens a page of Roda settings by its tab identifier ("keys"); set when the extensions start.</summary>
        internal static Action<string> OpenSettingsTab;

        /// <summary>Makes the menu bar's search box for the rail; set when the extensions start.</summary>
        internal static Func<UIElement> CreateSearchBox;

        /// <summary>The live control for an object, for the panel and for the menu bar. Null = the object is not made in this build or on this PC.</summary>
        public static UIElement CreateControl(BarObject o)
        {
            switch (o)
            {
                case BarObject.WiFi: return new NetworkMenu();
                case BarObject.Volume: return new VolumePanelItem();
                // Roda change (7 Dec 2026): no battery item on a PC without a battery (nothing behind the icon)
                case BarObject.Battery: return BatteryItem.HasBattery() ? new BatteryItem() : null;
                // 7 Dec 2026: the keyboard layout item moves too; the owner: "Keyboard doesn't need to be on the top bar"
                case BarObject.Keyboard: return Settings.Instance.EnableMenuExtraKeyboardLayout ? new KeyboardLayoutMenu() : null;
#if !RODAPE
                // 2891B, 2892A (13 Dec 2026): Logitech mice and keyboards; hidden while no device answers
                case BarObject.Bluetooth: return new BluetoothMenu();
                case BarObject.Brightness: return new BrightnessMenu();
                case BarObject.PowerPlan: return new PowerPlanMenu();   // 3830A (18 Dec 2026)
                case BarObject.NowPlaying: return new NowPlayingMenu();   // 1927A; hidden while nothing plays on its screen
                case BarObject.Speech: return new SpeechMenu();   // 4416A; hidden until Spoke-Enuntio is here
                case BarObject.Mouse: return Settings.Instance.EnableMenuExtraMouse ? new MouseMenu() : null;
                // 1643A, 2920A (13 Dec 2026): clipboard history button (rail by default, movable to menu bar)
                case BarObject.Clipboard: return Settings.Instance.EnableClipboardHistory ? ClipboardButton() : null;
#endif
                // 2553A (10 Dec 2026): the status panel's three buttons, for the menu bar (the panel keeps its own buttons)
                case BarObject.LightDark:
                case BarObject.Timers:
                case BarObject.Dnd:
                case BarObject.Presenting:
                    return new BarButtonItem(o);
                // 12 Dec 2026: the program icons, the camera and search in the status panel's rail, each only while its
                // own switch in Settings is on
                case BarObject.Tray:
                    return Settings.Instance.EnableSysTray && NotificationArea != null
                        ? new SystemTray(RailBarHost.Instance, NotificationArea, Settings.Instance, vertical: true) : null;
                case BarObject.Camera:
                    return Settings.Instance.EnableScreenGrabber && Settings.Instance.EnableMenuExtraScreenGrab ? new ScreenGrabMenu() : null;
                case BarObject.Search:
                    return RodaShellRole.FileSearchOn(Settings.Instance) ? CreateSearchBox?.Invoke() : null;
                default: return null;
            }
        }

#if !RODAPE
        /// <summary>Clipboard history button: opens Roda's clipboard pop-up (1643A, 2990A).</summary>
        private static Button ClipboardButton()
        {
            var icon = BarObjectUi.CreateIcon(BarObject.Clipboard, 22, "RodaIconInk");
            var button = new Button { Content = icon, ToolTip = BarObjectUi.Name(BarObject.Clipboard) };
            System.Windows.Automation.AutomationProperties.SetName(button, BarObjectUi.Name(BarObject.Clipboard));
            BarObjectUi.UseStripStyle(button);
            button.Click += (s, e) => Clipboard.ClipboardService.Instance?.TogglePopup(fromHotKey: false, from: button);
            return button;
        }
#endif
        /// <summary>Wraps an object's control for the menu bar and gives it its two ways to move (1765).</summary>
        public static UserControl ForMenuBar(BarObject o, UIElement live, bool innerFirst = false)
        {
            FrameworkElement content = live as FrameworkElement ?? BarObjectUi.CreatePlaceholder(o, 22, "MenuHeaderForeground");
            // a background, so the space between the program icons takes the press (innerFirst)
            var wrap = new UserControl { Content = content, VerticalContentAlignment = VerticalAlignment.Center, Background = System.Windows.Media.Brushes.Transparent };
            // an item that hides itself (the mouse and keyboard item while no device answers, 2891) takes its place along
            wrap.SetBinding(UIElement.VisibilityProperty, new System.Windows.Data.Binding(nameof(UIElement.Visibility)) { Source = content });
            BarObjectUi.AttachMoving(wrap, o, () => BarPlace.MenuBar, (obj, place) => ActionCentreHost.Instance?.MoveObject(obj, place), innerFirst,
                                     o == BarObject.LightDark ? ThemeChoiceMenu.Build : (Func<ContextMenu>)null);   // 16 Dec 2026: the themes
            return wrap;
        }
    }

    /// <summary>Roda addition (12 Dec 2026, 1761): which of Windows' own tray icons double an item Roda shows now.</summary>
    internal static class TrayDoublesNow
    {
        private static readonly Lazy<bool> _hasBattery = new Lazy<bool>(BatteryItem.HasBattery);

        public static bool IsDouble(ManagedShell.WindowsTray.NotifyIcon icon)
        {
            Settings s = Settings.Instance;
            if (icon == null || s == null) return false;
            var roda = TrayDoubles.FromSettings(s, BarObjects.InMenuBar(s, BarObject.WiFi), _hasBattery.Value,
                                                ManagedShell.Common.Helpers.EnvironmentHelper.IsWindows10OrBetter);
            return TrayDoubles.IsDouble(icon.GUID.ToString(), roda);
        }
    }

    /// <summary>Roda addition (5 Dec 2026): a movable object that sits in the menu bar because the user moved it there or it starts there (1927A).</summary>
    internal sealed class PlacedMenuBarExtension : UserControlMenuBarExtension
    {
        private readonly Settings _settings;
        private readonly BarObject _object;

        public PlacedMenuBarExtension(Settings settings, BarObject o)
        {
            _settings = settings;
            _object = o;
        }

        // 1901C (6 Dec 2026): the id in the saved order (MenuBarItemOrder)
        public override string ItemId => _object.ToString();

        public override UserControl StartControl(IMenuBar host)
        {
            if (!BarObjects.PanelOn(_settings) || !BarObjects.InMenuBar(_settings, _object)) return null;
            UIElement live = BarObjects.CreateControl(_object);
            return live == null ? null : BarObjects.ForMenuBar(_object, live);   // 7 Dec 2026: nothing behind it, no icon
        }
    }
}
