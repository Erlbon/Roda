using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    /// <summary>3280D to 3285A (16 Dec 2026): every icon on the rail and the menu bar is framed by IconFrame, and a theme may
    /// set its own looks; one that sets none gets the depth rule of docs/design.md section 6.</summary>
    public class IconFrameTests
    {
        private static void OnWpfThread(Action test)
        {
            Exception failed = null;
            var thread = new Thread(() =>
            {
                try { test(); }
                catch (Exception ex) { failed = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            Assert.True(thread.Join(TimeSpan.FromSeconds(30)), "the frame test hung");
            Assert.Null(failed);
        }

        private static Border Icon(params (string key, Brush brush)[] theme)
        {
            var icon = new Border();
            foreach (var (key, brush) in theme) icon.Resources[key] = brush;
            IconFrame.Attach(icon, icon);
            return icon;
        }

        private static Brush Frozen(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }

        private static readonly Brush Raised = Frozen(Colors.White), Sunken = Frozen(Colors.Gray), Active = Frozen(Colors.LightBlue);

        [Fact]
        public void An_icon_is_flat_at_rest_and_pushed_in_while_its_flyout_is_open_in_a_theme_that_sets_nothing()
        {
            OnWpfThread(() =>
            {
                Border icon = Icon(("MenuHeaderButtonRaised", Raised), ("MenuHeaderButtonSunken", Sunken));
                IconFrame.Refresh(icon);
                Assert.Equal(Brushes.Transparent, icon.Background);

                IconFrame.SetOpen(icon, true);
                Assert.Same(Sunken, icon.Background);

                IconFrame.SetOpen(icon, false);
                Assert.Equal(Brushes.Transparent, icon.Background);
            });
        }

        [Fact]
        public void A_theme_that_sets_its_own_open_look_wins_over_the_default_depth_rule_3280D()
        {
            OnWpfThread(() =>
            {
                Brush own = Frozen(Colors.SaddleBrown);
                Border icon = Icon(("MenuHeaderButtonSunken", Sunken), ("RodaIconOpen", own));
                IconFrame.SetOpen(icon, true);
                Assert.Same(own, icon.Background);
            });
        }

        [Fact]
        public void A_switched_on_icon_shows_the_active_plate_but_an_open_flyout_comes_first_3282A()
        {
            OnWpfThread(() =>
            {
                Border icon = Icon(("RodaBarActive", Active), ("MenuHeaderButtonSunken", Sunken));
                IconFrame.SetSelected(icon, true);
                Assert.Same(Active, icon.Background);

                IconFrame.SetOpen(icon, true);
                Assert.Same(Sunken, icon.Background);
            });
        }

        [Fact]
        public void A_disabled_icon_is_dimmed_and_is_restored_when_it_is_enabled_again_3283A()
        {
            OnWpfThread(() =>
            {
                Border icon = Icon();
                icon.IsEnabled = false;
                Assert.Equal(IconFrame.DisabledOpacity, icon.Opacity);
                icon.IsEnabled = true;
                Assert.Equal(1.0, icon.Opacity);
            });
        }

        [Fact]
        public void An_icon_that_dims_itself_is_left_alone_while_it_is_enabled()
        {
            OnWpfThread(() =>
            {
                Border icon = Icon();
                icon.Opacity = 0.4;
                IconFrame.Refresh(icon);
                Assert.Equal(0.4, icon.Opacity);
            });
        }

        [Fact]
        public void An_icon_with_its_own_opacity_gets_it_back_after_a_disable_and_enable_3503()
        {
            OnWpfThread(() =>
            {
                Border icon = Icon();
                icon.Opacity = 0.4;
                icon.IsEnabled = false;
                IconFrame.Refresh(icon);
                Assert.Equal(IconFrame.DisabledOpacity, icon.Opacity);
                icon.IsEnabled = true;
                IconFrame.Refresh(icon);
                Assert.Equal(0.4, icon.Opacity);
            });
        }

        // the real theme files, with the picture sources dropped (they live in the Roda assembly, which this project does not reference)
        internal static ResourceDictionary Theme(string file)
        {
            string dir = AppContext.BaseDirectory;
            while (dir != null && !File.Exists(Path.Combine(dir, "Roda.sln")) && !Directory.Exists(Path.Combine(dir, "Roda.Taskbar")))
                dir = Path.GetDirectoryName(dir);
            Assert.NotNull(dir);
            string xaml = File.ReadAllText(Path.Combine(dir, "Roda", "Themes", file));
            return (ResourceDictionary)XamlReader.Parse(Regex.Replace(xaml, "ImageSource=\"[^\"]*\"", ""));
        }

        [DllImport("user32.dll")]
        private static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

        private static void Pump(Dispatcher dispatcher)
        {
            var frame = new DispatcherFrame();
            var timer = new DispatcherTimer(TimeSpan.FromMilliseconds(150), DispatcherPriority.Normal, (s, e) => frame.Continue = false, dispatcher);
            Dispatcher.PushFrame(frame);
            timer.Stop();
        }

        /// <summary>A bar button in the real style, in an off-screen window that is never activated, given keyboard focus by a Tab key
        /// as WPF does it; then the colour and thickness of the line the frame has at that moment.</summary>
        private static (Brush line, Thickness thickness, bool focused) FrameAfterTab(string theme)
        {
            var window = new Window
            {
                Left = -32000, Top = -32000, Width = 120, Height = 60, WindowStyle = WindowStyle.None, AllowsTransparency = true,
                Opacity = 0, ShowActivated = false, ShowInTaskbar = false
            };
            window.Resources.MergedDictionaries.Add(Theme("Default.xaml"));
            window.Resources.MergedDictionaries.Add(Theme(theme));
            var item = new MenuItem { Header = new TextBlock { Text = "Developer channel on" } };
            item.SetResourceReference(FrameworkElement.StyleProperty, "RodaMenuItemButtonMenuStyle");
            FlatMenuButton.Apply(item);
            var menu = new Menu();
            menu.Items.Add(item);
            window.Content = menu;
            window.Show();
            try
            {
                // a real key message to the window (Shift, which moves nothing), so WPF's own keyboard provider records the keyboard as the last input
                IntPtr handle = ((HwndSource)PresentationSource.FromVisual(window)).Handle;
                PostMessage(handle, 0x0100, (IntPtr)0x10, IntPtr.Zero);
                Pump(window.Dispatcher);
                item.Focus();
                Pump(window.Dispatcher);
                var frame = (Border)item.Template.FindName("Border", item);
                return (frame.BorderBrush, frame.BorderThickness, item.IsKeyboardFocused);
            }
            finally { window.Close(); }
        }

        [Fact]
        public void The_keyboard_focus_frame_is_drawn_on_a_bar_button_in_Wood_Dark()
        {
            OnWpfThread(() =>
            {
                var (line, thickness, focused) = FrameAfterTab("Wood Dark.xaml");
                Assert.True(focused, "the button took keyboard focus");
                Assert.True(thickness.Left > 0 && thickness.Top > 0, "the frame has a line to draw");
                Assert.True(Color.FromRgb(0x14, 0x0C, 0x03) == (line as SolidColorBrush)?.Color, "line is " + line + " ; last input " + InputManager.Current.MostRecentInputDevice);
            });
        }
    }
}
