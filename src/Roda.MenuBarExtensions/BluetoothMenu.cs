// Roda addition (15 Dec 2026, 3136A). Licensed under the Apache License 2.0.
// The Bluetooth button of the status panel: shown only on a PC that has a Bluetooth radio, dimmed while it is off. A click opens
// the flyout (BluetoothFlyout): the switch, the connected devices, a link to Windows' Bluetooth settings. The desktop build only.

using Roda.ActionCentre;
using Roda.Common;
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Roda.MenuBarExtensions
{
    public sealed class BluetoothMenu : UserControl
    {
        private readonly Path _glyph;
        private readonly MenuItem _item = new MenuItem();
        private readonly BluetoothFlyout _flyout = new BluetoothFlyout();
        private readonly DispatcherTimer _poll;

        public BluetoothMenu()
        {
            Visibility = Visibility.Collapsed;
            _glyph = new Path { Data = Geometry.Parse("M7 8l10 8-5 4V4l5 4-10 8"), StrokeThickness = 1.6, StrokeLineJoin = PenLineJoin.Round, Width = 24, Height = 24, Stretch = Stretch.None };
            _glyph.SetResourceReference(Shape.StrokeProperty, Roda.Common.IconFrame.HasGlyph ? "RodaIconGlyph" : "MenuItemForeground");
            _item.Header = new Border { Child = new Viewbox { Width = 22, Height = 22, Child = _glyph }, Padding = new Thickness(8, 0, 8, 0) };
            _item.SetResourceReference(ItemsControl.ItemContainerStyleProperty, "RodaMenuItemContainerStyle");
            _item.Items.Add(_flyout);
            Roda.Common.PanelColumn.Follow(_item);   // opens in the status panel's column
            _item.SubmenuOpened += async (s, e) =>
            {
                if (e.OriginalSource == _item) await _flyout.ReadAsync();
            };
            _flyout.StateRead += Show;
            var menu = new Menu { Items = { _item } };
            menu.SetResourceReference(StyleProperty, "RodaMenuBarMainContainerStyle");
            Content = menu;

            // Windows changes the radio too (the keyboard key, Settings); a slow look keeps the dimming right
            _poll = new DispatcherTimer(TimeSpan.FromSeconds(20), DispatcherPriority.Background, async (s, e) => await ReadAsync(), Dispatcher) { IsEnabled = false };
            Loaded += async (s, e) => { _poll.Start(); await ReadAsync(); };
            Unloaded += (s, e) => _poll.Stop();
        }

        private async System.Threading.Tasks.Task ReadAsync()
        {
            bool? on = await Radios.IsOnAsync(PcRadio.Bluetooth);
            if (on == null) Visibility = Visibility.Collapsed;
            else Show(on == true);
        }

        private void Show(bool on)
        {
            Visibility = Visibility.Visible;
            _glyph.Opacity = on ? 1 : 0.4;
            _item.ToolTip = on ? "Bluetooth: on. Click for devices." : "Bluetooth: off. Click to switch it on.";
        }
    }
}
