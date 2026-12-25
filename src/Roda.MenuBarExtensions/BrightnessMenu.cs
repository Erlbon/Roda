// Roda addition (15 Dec 2026, 3137A, 3138A). Licensed under the Apache License 2.0.
// The Brightness button of the status panel. A click opens the flyout (BrightnessFlyout); the wheel over the button changes
// every screen, 2 % a notch and 1 % with Shift, as the volume does. The desktop build only.
// 4273A (24 Dec 2026): always there. It used to hide while no screen answered brightness (a monitor that will not take it
// over its cable is not offered); the flyout also holds Night light, which every screen can have.

using Roda.ActionCentre;
using Roda.Common;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Roda.MenuBarExtensions
{
    public sealed class BrightnessMenu : UserControl
    {
        private readonly MenuItem _item = new MenuItem();
        private readonly BrightnessFlyout _flyout = new BrightnessFlyout();
        private readonly WheelSteps _wheel = new WheelSteps();
        private readonly DispatcherTimer _write;
        private List<ScreenMonitor> _screens = new List<ScreenMonitor>();
        private bool _writing;

        public BrightnessMenu()
        {
            var glyph = new Path { Data = Geometry.Parse("M12 8a4 4 0 1 0 0 8a4 4 0 1 0 0-8 M12 2.5v2.5 M12 19v2.5 M2.5 12H5 M19 12h2.5 M5.3 5.3l1.8 1.8 M16.9 16.9l1.8 1.8 M5.3 18.7l1.8-1.8 M16.9 7.1l1.8-1.8"), StrokeThickness = 1.6, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, Width = 24, Height = 24, Stretch = Stretch.None };
            glyph.SetResourceReference(Shape.StrokeProperty, "MenuItemForeground");
            _item.Header = new Border { Child = new Viewbox { Width = 22, Height = 22, Child = glyph }, Padding = new Thickness(8, 0, 8, 0) };
            _item.SetResourceReference(ItemsControl.ItemContainerStyleProperty, "RodaMenuItemContainerStyle");
            _item.Items.Add(_flyout);
            PanelColumn.Follow(_item);
            _item.SubmenuOpened += async (s, e) =>
            {
                if (e.OriginalSource == _item) await _flyout.ReadAsync();
            };
            _flyout.Read += Show;
            _flyout.ScreensRequested += () => { _item.IsSubmenuOpen = false; ScreensWindow.ShowOne(); };
            var menu = new Menu { Items = { _item } };
            menu.SetResourceReference(StyleProperty, "RodaMenuBarMainContainerStyle");
            Content = menu;
            MouseWheel += OnWheel;

            _write = new DispatcherTimer(TimeSpan.FromMilliseconds(350), DispatcherPriority.Background, async (s, e) => await WriteWheelAsync(), Dispatcher) { IsEnabled = false };
            // a screen that did not answer at sign-in or while waking is asked again when Windows reports a change of screens
            Loaded += async (s, e) =>
            {
                Microsoft.Win32.SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
                Show(await Task.Run(ScreenMonitors.Read));
            };
            Unloaded += (s, e) => Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        }

        private void OnDisplaySettingsChanged(object sender, EventArgs e) =>
            Dispatcher.InvokeAsync(async () => Show(await Task.Run(ScreenMonitors.Read)));

        private void Show(List<ScreenMonitor> screens)
        {
            _screens = screens;
            _item.ToolTip = screens.Count == 0 ? "Night light. Click to set it." : string.Format("Brightness: {0}. Click for screens, or turn the wheel.", string.Join(", ", screens.Select(m => m.Percent + " %")));
        }

        private void OnWheel(object sender, MouseWheelEventArgs e)
        {
            int notches = _wheel.Add(e.Delta);
            if (notches == 0 || _screens.Count == 0) return;
            bool shift = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
            _screens = _screens.Select(m => new ScreenMonitor { Id = m.Id, Name = m.Name, BuiltIn = m.BuiltIn, Percent = VolumeLogic.Percent(VolumeLogic.Wheel(m.Percent / 100f, notches, shift)) }).ToList();
            Show(_screens);
            _write.Stop();
            _write.Start();
            e.Handled = true;
        }

        private async Task WriteWheelAsync()
        {
            _write.Stop();
            if (_writing) { _write.Start(); return; }
            _writing = true;
            List<ScreenMonitor> now = _screens;
            await Task.Run(() => { foreach (ScreenMonitor m in now) ScreenMonitors.Set(m.Id, m.Percent); });
            _writing = false;
        }
    }
}
