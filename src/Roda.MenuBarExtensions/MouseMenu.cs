// Roda addition (15 Dec 2026, 3135B). Licensed under the Apache License 2.0.
// The mouse and keyboard item: one ring on the bar for each mouse or keyboard that answers (Logitech's, and other Bluetooth
// ones, battery only). A mouse ring opens the pop-up (MouseFlyout); a keyboard ring opens Roda's keyboard settings, kept apart
// from the mouse (the owner: "It makes sense to keep them separated"). Hidden while no device answers. The desktop build only.

using OpenLogi.Core.DeviceInfo;
using Roda.ActionCentre;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Roda.MenuBarExtensions
{
    public sealed class MouseMenu : UserControl
    {
        private const double RingSize = 26;
        // as the battery on the rail (BatteryItem.OnRail), so the two read as one set
        private const double RailScale = 1.45;

        private bool OnRail => _panel.Orientation == Orientation.Vertical;
        private static readonly Geometry MouseGlyph = Geometry.Parse("M12,3.5 C15.6,3.5 18,6 18,9.6 V14.4 C18,18 15.6,20.5 12,20.5 C8.4,20.5 6,18 6,14.4 V9.6 C6,6 8.4,3.5 12,3.5 Z M12,3.5 V11");
        // the mouse as the 13 Dec build drew it (a solid wheel), and the keyboard of the layout item (KeyboardLayoutMenu.xaml)
        private static readonly Geometry MouseBody = Geometry.Parse("M12,3.5 C15.6,3.5 18,6 18,9.6 V14.4 C18,18 15.6,20.5 12,20.5 C8.4,20.5 6,18 6,14.4 V9.6 C6,6 8.4,3.5 12,3.5 Z");
        private static readonly Geometry MouseWheel = Geometry.Parse("M12,5.3 C12.6,5.3 13.1,5.8 13.1,6.4 V7.8 C13.1,8.4 12.6,8.9 12,8.9 C11.4,8.9 10.9,8.4 10.9,7.8 V6.4 C10.9,5.8 11.4,5.3 12,5.3 Z");
        private static readonly Geometry KeyboardBody = Geometry.Parse("M3.5,6.5 H20.5 Q21.5,6.5 21.5,7.5 V17.5 Q21.5,18.5 20.5,18.5 H3.5 Q2.5,18.5 2.5,17.5 V7.5 Q2.5,6.5 3.5,6.5 Z");
        private static readonly Geometry KeyboardGlyph = Geometry.Parse("M3.5,6.5 H20.5 Q21.5,6.5 21.5,7.5 V17.5 Q21.5,18.5 20.5,18.5 H3.5 Q2.5,18.5 2.5,17.5 V7.5 Q2.5,6.5 3.5,6.5 Z M6,10 h.5 M9,10 h.5 M12,10 h.5 M15,10 h.5 M18,10 h.5 M7.5,12.5 h.5 M10.5,12.5 h.5 M13.5,12.5 h.5 M16.5,12.5 h.5 M8,15.5 H16");

        private readonly LogitechDevices _devices = LogitechDevices.Instance;
        private readonly StackPanel _panel = new StackPanel();
        private readonly List<(LogitechDevice Device, BatteryRing Ring, FrameworkElement Item)> _rings = new();
        private string _signature = "";

        public MouseMenu()
        {
            Visibility = Visibility.Collapsed;
            Content = _panel;
            Loaded += (s, e) =>
            {
                _panel.Orientation = ReferenceEquals(Window.GetWindow(this), Roda.Common.PanelColumn.Rail) ? Orientation.Vertical : Orientation.Horizontal;
                _devices.Changed += Devices_Changed;
                _devices.Start();
                Show();
            };
            Unloaded += (s, e) => _devices.Changed -= Devices_Changed;
        }

        private void Devices_Changed() => Dispatcher.BeginInvoke(new Action(Show));

        public static bool IsKeyboard(DeviceKind kind) => kind is DeviceKind.Keyboard or DeviceKind.Numpad;

        /// <summary>What the rings stand for: the same devices, in the same order, keep their rings (an open pop-up stays open).</summary>
        public static string Signature(IEnumerable<LogitechDevice> devices) => string.Join(";", devices.Select(d => d.Name + "|" + d.Kind));

        private void Show()
        {
            // pointing devices first, then keyboards
            List<LogitechDevice> devices = _devices.Devices.OrderBy(d => IsKeyboard(d.Kind) ? 1 : 0).ToList();
            Visibility = devices.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            string signature = Signature(devices);
            if (signature != _signature)
            {
                _signature = signature;
                _panel.Children.Clear();
                _rings.Clear();
                foreach (LogitechDevice d in devices) Add(d);
            }
            for (int i = 0; i < _rings.Count; i++)
            {
                LogitechDevice d = devices[i];
                (_, BatteryRing ring, FrameworkElement item) = _rings[i];
                _rings[i] = (d, ring, item);
                ring.Percent = d.BatteryPercent;
                ring.Charging = d.Charging;
                ring.Opacity = d.Online ? 1 : 0.45;
                string hint = IsKeyboard(d.Kind) ? "Click for keyboard settings." : "Click for your mouse and keyboard.";
                item.ToolTip = d.BatteryPercent is int pct ? $"{d.Name}: {pct} %. {hint}" : $"{d.Name}. {hint}";
            }
        }

        private void Add(LogitechDevice d)
        {
            bool keyboard = IsKeyboard(d.Kind);
            var ring = new BatteryRing(RingSize)
            {
                Glyph = keyboard ? KeyboardGlyph : MouseGlyph, GlyphBody = keyboard ? KeyboardBody : MouseBody, GlyphSolid = keyboard ? null : MouseWheel,
                GlyphFillsDisc = true, VerticalAlignment = VerticalAlignment.Center
            };
            if (OnRail) ring.LayoutTransform = new ScaleTransform(RailScale, RailScale);
            FrameworkElement item = IsKeyboard(d.Kind) ? KeyboardButton(ring) : MouseRing(ring);
            Roda.Common.Localization.AccessibleNames.Say(item is Menu menu ? (MenuItem)menu.Items[0] : item, d.Name);   // the line in the menu, not the menu, has the keyboard
            _panel.Children.Add(item);
            _rings.Add((d, ring, item));
        }

        private FrameworkElement KeyboardButton(BatteryRing ring)
        {
            var button = new Button { Content = new Border { Child = ring, Padding = OnRail ? new Thickness(0) : new Thickness(8, 3, 8, 3) } };
            BarObjectUi.UseStripStyle(button);
            button.Click += (s, e) => BarObjects.OpenSettingsTab?.Invoke("keys");
            return button;
        }

        private FrameworkElement MouseRing(BatteryRing ring)
        {
            var flyout = new MouseFlyout();
            var item = new MenuItem { Header = new Border { Child = ring, Padding = OnRail ? new Thickness(0) : new Thickness(8, 0, 8, 0) } };
            item.SetResourceReference(ItemsControl.ItemContainerStyleProperty, "RodaMenuItemContainerStyle");
            ToolTipService.SetPlacement(item, System.Windows.Controls.Primitives.PlacementMode.Bottom);
            item.Items.Add(flyout);
            Roda.Common.PanelColumn.Follow(item);   // opens in the status panel's column, as the keyboard layout list does
            item.SubmenuOpened += async (s, e) =>
            {
                if (e.OriginalSource == item) await flyout.ReadAllAsync();
            };
            var menu = new Menu { Items = { item } };
            menu.SetResourceReference(StyleProperty, "RodaMenuBarMainContainerStyle");
            return menu;
        }
    }
}
