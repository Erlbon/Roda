using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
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

        // 24 Dec 2026: after a change to or from a Wood theme the icons kept the old theme's plate and colour
        [Fact]
        public void An_icon_takes_a_new_themes_plate_and_colour_and_gives_them_back()
        {
            OnWpfThread(() =>
            {
                Brush brass = Frozen(Colors.Goldenrod), enamel = Frozen(Colors.Black);
                var frame = new Border();
                var icon = new Button { Content = frame };
                var bar = new StackPanel();
                bar.Children.Add(icon);
                IconFrame.Attach(icon, frame);
                Brush own = icon.Foreground;

                foreach (var (key, brush) in new[] { ("RodaIconPlate", brass), ("RodaIconGlyph", enamel), ("RodaIconInk", enamel) }) bar.Resources[key] = brush;
                IconFrame.Refresh(icon);
                Assert.Same(brass, frame.Background);
                Assert.Same(enamel, icon.Foreground);

                // 4339A: the close cross in an open menu stays enamel, though the icon that opened the menu is lit
                bar.Resources["RodaIconGlyphHover"] = Frozen(Colors.Ivory);
                var crossFrame = new Border();
                var cross = new Button { Content = crossFrame };
                frame.Child = cross;
                IconFrame.Attach(cross, crossFrame);
                IconFrame.SetOpen(icon, true);
                IconFrame.Refresh(cross);
                Assert.Same(enamel, crossFrame.TryFindResource("RodaIconInk"));
                IconFrame.SetOpen(icon, false);

                bar.Resources.Clear();
                IconFrame.Refresh(icon);
                Assert.Equal(Brushes.Transparent, frame.Background);
                Assert.Same(own, icon.Foreground);
            });
        }

        // the real theme files, with the pictures dropped (they live in the Roda assembly, which this project does not reference)
        internal static ResourceDictionary Theme(string file)
        {
            string dir = AppContext.BaseDirectory;
            while (dir != null && !File.Exists(Path.Combine(dir, "Roda.sln")) && !Directory.Exists(Path.Combine(dir, "Roda.Taskbar")))
                dir = Path.GetDirectoryName(dir);
            Assert.NotNull(dir);
            string xaml = File.ReadAllText(Path.Combine(dir, "Roda", "Themes", file));
            return (ResourceDictionary)XamlReader.Parse(Regex.Replace(xaml, "ImageSource=\"[^\"]*\"|<BitmapImage [^>]*/>", ""));
        }

        private static T InTheme<T>(string theme, T control) where T : FrameworkElement
        {
            var place = new StackPanel();
            place.Resources.MergedDictionaries.Add(Theme("Default.xaml"));
            place.Resources.MergedDictionaries.Add(Theme(theme));
            place.Children.Add(control);
            place.Measure(new Size(400, 400));
            place.Arrange(new Rect(place.DesiredSize));
            return control;
        }

        // 24 Dec 2026: a switched-on button's text kept its colour on the accent, 2.4:1 in Metal Light, and no theme reached 4.5:1;
        // a list's chosen line kept Windows' light grey under the dark themes' light text
        [Theory]
        [InlineData("Dark.xaml")]
        [InlineData("Light.xaml")]
        [InlineData("Glass.xaml")]
        [InlineData("Metal Light.xaml")]
        [InlineData("Metal Dark.xaml")]
        [InlineData("Wood Light.xaml")]
        [InlineData("Wood Dark.xaml")]
        public void What_is_switched_on_or_chosen_can_be_read_in_every_theme(string theme)
        {
            OnWpfThread(() =>
            {
                var button = new ToggleButton { Content = new TextBlock { Text = "On" }, IsChecked = true };
                button.SetResourceReference(FrameworkElement.StyleProperty, "RodaToggle");
                InTheme(theme, button);
                CanBeRead(((TextBlock)button.Content).Foreground, ((Border)button.Template.FindName("bd", button)).Background);

                var list = new ListView { View = new GridView(), ItemsSource = new[] { "a line" }, SelectedIndex = 0 };
                list.SetResourceReference(FrameworkElement.StyleProperty, "SettingsListView");
                InTheme(theme, list);
                var line = (ListViewItem)list.ItemContainerGenerator.ContainerFromIndex(0);
                CanBeRead(line.Foreground, line.Background);

                var link = new Hyperlink(new Run("Windows colours..."));
                TextBlock text = InTheme(theme, new TextBlock(link));
                CanBeRead(link.Foreground, (Brush)text.FindResource("SettingsContentBackground"));
            });
        }

        private static void CanBeRead(Brush text, Brush ground)
        {
            Color ink = ((SolidColorBrush)text).Color, fill = ((SolidColorBrush)ground).Color;
            byte Seen(byte over, byte under) => (byte)((over * ink.A + under * (255 - ink.A)) / 255);   // Glass's colour lets a little through
            double a = Luminance(Color.FromRgb(Seen(ink.R, fill.R), Seen(ink.G, fill.G), Seen(ink.B, fill.B))), b = Luminance(fill);
            double contrast = (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
            Assert.True(contrast >= 4.5, $"{contrast:0.0}:1, {ink} on {fill}");
        }

        private static double Luminance(Color c)
        {
            double Linear(byte part) => part <= 10 ? part / 255.0 / 12.92 : Math.Pow((part / 255.0 + 0.055) / 1.055, 2.4);
            return 0.2126 * Linear(c.R) + 0.7152 * Linear(c.G) + 0.0722 * Linear(c.B);
        }

        // 24 Dec 2026: a desktop called my_desktop was "mydesktop" in the menu
        [Fact]
        public void A_name_keeps_its_underscore_on_a_menu_line_and_a_button()
        {
            OnWpfThread(() =>
            {
                Assert.Equal("my_desktop", ShownText(InTheme("Dark.xaml", new MenuItem { Header = "my_desktop" })));
                var button = new Button { Content = "my_desktop" };
                button.SetResourceReference(FrameworkElement.StyleProperty, "RodaButton");
                Assert.Equal("my_desktop", ShownText(InTheme("Dark.xaml", button)));
            });
        }

        private static string ShownText(DependencyObject under)
        {
            if (under is AccessText) return "(an underscore is taken for a shortcut mark)";
            if (under is TextBlock text && text.Text.Length > 0) return text.Text;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(under); i++)
                if (ShownText(VisualTreeHelper.GetChild(under, i)) is string found) return found;
            return null;
        }

        // 24 Dec 2026, seen in the test VM: Esc on the closed list of themes chose its first one, and the closed list of languages read "[English, en_US]"
        [Fact]
        public void A_closed_list_box_shows_its_line_as_the_list_does_and_keeps_it_at_Esc()
        {
            OnWpfThread(() =>
            {
                IconFrame.InstallKeys();
                var box = new ComboBox { ItemsSource = new Dictionary<string, string> { ["English"] = "en_US", ["Norsk"] = "nb_NO" }, DisplayMemberPath = "Key", SelectedIndex = 1 };
                box.SetResourceReference(FrameworkElement.StyleProperty, "RodaComboBox");
                Assert.Equal("Norsk", ShownText(InTheme("Dark.xaml", box)));
                box.RaiseEvent(new TextCompositionEventArgs(InputManager.Current.PrimaryKeyboardDevice, new TextComposition(InputManager.Current, box, "\u001b")) { RoutedEvent = UIElement.TextInputEvent });
                Assert.Equal(1, box.SelectedIndex);
            });
        }

        [Fact]
        public void A_box_that_acts_as_a_button_is_one_to_a_screen_reader_and_a_frame_is_nothing()
        {
            OnWpfThread(() =>
            {
                int pressed = 0;
                var box = new DecoBorder();
                Assert.Null(UIElementAutomationPeer.CreatePeerForElement(box));
                IconFrame.MakeKeyboardButton(box, () => pressed++, "Balanced");
                AutomationPeer peer = UIElementAutomationPeer.CreatePeerForElement(box);
                Assert.Equal((AutomationControlType.Button, "Balanced"), (peer.GetAutomationControlType(), peer.GetName()));
                ((IInvokeProvider)peer.GetPattern(PatternInterface.Invoke)).Invoke();
                Pump(box.Dispatcher);
                Assert.Equal(1, pressed);
            });
        }

        // 24 Dec 2026, seen in the test VM: after Space the button had done its job, but no key did anything any more
        [Fact]
        public void Space_presses_a_button_in_a_menu_as_Enter_does()
        {
            OnWpfThread(() =>
            {
                IconFrame.InstallKeys();
                int pressed = 0;
                var button = new Button { Content = "Edit" };
                button.Click += (s, e) => pressed++;
                var menu = new Menu();
                menu.Items.Add(button);
                var window = new Window
                {
                    Left = -32000, Top = -32000, Width = 120, Height = 60, WindowStyle = WindowStyle.None, AllowsTransparency = true,
                    Opacity = 0, ShowActivated = false, ShowInTaskbar = false, Content = menu
                };
                window.Show();
                try
                {
                    var space = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window), 0, Key.Space) { RoutedEvent = Keyboard.PreviewKeyDownEvent };
                    button.RaiseEvent(space);
                    Assert.Equal(1, pressed);
                    Assert.True(space.Handled, "WPF's own press by Space, after which a menu loses the keyboard, does not run");
                }
                finally { window.Close(); }
            });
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

        [DllImport("user32.dll")]
        private static extern IntPtr SetFocus(IntPtr window);

        /// <summary>The menu in a window of its own, with the keyboard. The window is message-only and WS_EX_NOACTIVATE: it neither takes the keyboard from the
        /// program in front, as an ordinary window off the screen can, nor loses it to one. It is as large as the menu: a size here would be in pixels, and too
        /// small on a scaled screen.</summary>
        internal static HwndSource KeyWindow(Menu menu)
        {
            var window = new HwndSource(new HwndSourceParameters("keys") { ParentWindow = (IntPtr)(-3), WindowStyle = 0, ExtendedWindowStyle = 0x08000000 }) { RootVisual = menu };
            SetFocus(window.Handle);
            return window;
        }

        /// <summary>A bar button in the real style, given keyboard focus by a Tab key as WPF does it; then the colour and thickness of the line
        /// the frame has at that moment.</summary>
        private static (Brush line, Thickness thickness, bool focused) FrameAfterTab(string theme)
        {
            var item = new MenuItem { Header = new TextBlock { Text = "Developer channel on" } };
            item.SetResourceReference(FrameworkElement.StyleProperty, "RodaMenuItemButtonMenuStyle");
            FlatMenuButton.Apply(item);
            var menu = new Menu();
            menu.Resources.MergedDictionaries.Add(Theme("Default.xaml"));
            menu.Resources.MergedDictionaries.Add(Theme(theme));
            menu.Items.Add(item);
            using HwndSource window = KeyWindow(menu);
            // a real key message to the window (Shift, which moves nothing), so WPF's own keyboard provider records the keyboard as the last input
            PostMessage(window.Handle, 0x0100, (IntPtr)0x10, IntPtr.Zero);
            Pump(window.Dispatcher);
            item.Focus();
            Pump(window.Dispatcher);
            var frame = (Border)item.Template.FindName("Border", item);
            return (frame.BorderBrush, frame.BorderThickness, item.IsKeyboardFocused);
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
