using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using ManagedShell.Interop;
using ManagedShell.WindowsTray;
using Roda.ActionCentre;
using Roda.Application.Interfaces;
using Roda.Application.Structs;
using Roda.Common;
using Roda.MenuBarExtensions;
using Xunit;

namespace Roda.Network.Tests
{
    // alone: WPF's loader of compiled XAML is not safe while other tests use it on their own threads
    [CollectionDefinition(nameof(RailTrayTests), DisableParallelization = true)]
    public class RailTrayTestsRunAlone { }

    /// <summary>The program icons on the status panel's rail: the tray is built, and each row of its "All program icons"
    /// list works its icon through it. No tray window is made (EnableSysTray is off).</summary>
    [Collection(nameof(RailTrayTests))]
    public class RailTrayTests
    {
        internal static void OnSta(Action act)
        {
            Exception failed = null;
            var thread = new Thread(() => { try { act(); } catch (Exception ex) { failed = ex; } });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            Assert.True(thread.Join(TimeSpan.FromSeconds(60)), "the test hung");
            Assert.Null(failed);
        }

        internal static T Find<T>(DependencyObject at) where T : DependencyObject
        {
            if (at is T found) return found;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(at); i++)
                if (Find<T>(VisualTreeHelper.GetChild(at, i)) is T inner) return inner;
            return null;
        }

        private static NotificationArea NewArea()
        {
            // the styles the tray and its icons take from the theme as they are made
            var app = System.Windows.Application.Current ?? new System.Windows.Application();
            app.Resources["RodaSystrayExpanderStyle"] = new Style(typeof(ToggleButton));
            app.Resources["RodaMenuBorderStyle"] = new Style(typeof(Border));
            app.Resources["NotifyIconBalloonPopupInnerBorder"] = new Style(typeof(Border));
            return new NotificationArea(Array.Empty<string>(), new TrayService(), new ExplorerTrayService());
        }

        /// <summary>A menu bar, or the rail, that can move: the tray asks it where it is when it tells Windows.</summary>
        private sealed class MovingHost : IMenuBar
        {
            public event EventHandler PositionChanged;
            public bool Primary = true;
            private MenuBarDimensions _where;

            public IntPtr GetHandle() => IntPtr.Zero;
            public bool GetIsPrimaryDisplay() => Primary;
            public MenuBarDimensions GetDimensions() => _where;
            public void PeekDuringAutoHide(int msToPeek = 1000) { }

            public void MoveTo(int edge, double left, double top, double width, double height)
            {
                _where = new MenuBarDimensions { ScreenEdge = edge, DpiScale = 1.5, Left = left, Top = top, Width = width, Height = height };
                PositionChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        /// <summary>Where a program that asks Windows for the notification area (ABM_GETTASKBARPOS) is told it is: edge, then rectangle.</summary>
        private static string Where(NotificationArea area)
        {
            var asked = new NativeMethods.APPBARDATAV2();
            area.FillTrayHostSizeData(ref asked);
            return $"{asked.uEdge}: {asked.rc.Left},{asked.rc.Top},{asked.rc.Right},{asked.rc.Bottom}";
        }

        [Fact]
        public void The_rails_tray_is_built_and_its_list_has_working_rows_one_below_the_other_and_a_second_row_of_icons_gets_room_and_a_balloon_becomes_an_alert() => OnSta(() =>
        {
            var area = NewArea();
            // its icon lists, as Initialize makes them, without the tray window that call would also make. Only this test
            // makes them: ManagedShell has one TrayIcons list for every NotificationArea, and a view of it belongs to the
            // thread that made it
            typeof(NotificationArea).GetMethod("prepareCollections", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(area, null);

            var tray = new SystemTray(null, area, new Settings { EnableSysTray = false }, vertical: true);

            ItemsControl list = TrayList.Rows(tray);
            var under = new Grid { Resources = tray.Resources };   // as the popup is: the tray's styles reach into it
            under.Children.Add(list);
            list.ItemsPanel.Seal();
            Assert.Equal(Orientation.Vertical, ((StackPanel)list.ItemsPanel.LoadContent()).Orientation);
            list.ItemTemplate.Seal();   // as the ItemsControl does before it loads a row
            var row = (FrameworkElement)list.ItemTemplate.LoadContent();
            row.Measure(new Size(400, 40));
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
            Assert.Same(tray, Find<SystemTrayIcon>(row).Host);

            // stand-in icons (the real picture reads the person's settings): the list's button and one icon are one row
            tray.Resources.Remove(typeof(ItemsControl));
            var rail = new Border { Child = tray };
            rail.Measure(new Size(56, 400));
            rail.Arrange(new Rect(0, 0, 56, 400));
            var space = (FrameworkElement)tray.Content;
            void Add()
            {
                area.TrayIcons.Add(new NotifyIcon(area));
                rail.UpdateLayout();
                Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
                rail.UpdateLayout();
            }
            Add();
            Assert.Equal(30, space.DesiredSize.Height);
            Add();
            Assert.Equal(60, space.DesiredSize.Height);

            // 3880B: a balloon is one of the panel's alerts, with a dot on its icon until the alert is dismissed
            var center = new AlertCenter();
            var host = RuntimeHelpers.GetUninitializedObject(typeof(ActionCentreHost));
            const BindingFlags Private = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic;
            typeof(ActionCentreHost).GetField("<Center>k__BackingField", Private).SetValue(host, center);
            typeof(ActionCentreHost).GetField("_instance", Private).SetValue(null, host);
            try
            {
                var say = typeof(NotificationArea).GetMethod("SysTrayCallback", Private).CreateDelegate<SystrayDelegate>(area);
                say(0 /* NIM_ADD */, new SafeNotifyIconData { hWnd = 1, uID = 1, uFlags = NativeMethods.NIF.TIP, szTip = "Backup" });
                say(0, new SafeNotifyIconData { hWnd = 1, uID = 2, uFlags = NativeMethods.NIF.TIP, szTip = "Sync" });
                NotifyIcon backup = area.TrayIcons.Single(i => i.Title == "Backup");
                var other = new SystemTrayIcon { DataContext = area.TrayIcons.Single(i => i.Title == "Sync"), Host = tray };
                other.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
                var icon = new SystemTrayIcon { DataContext = backup, Host = tray };
                icon.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
                tray.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));

                say(1 /* NIM_MODIFY */, new SafeNotifyIconData { hWnd = 1, uID = 1, uFlags = NativeMethods.NIF.INFO,
                    szInfoTitle = "Backup finished", szInfo = "312 files copied.", dwInfoFlags = NativeMethods.NIIF.NOSOUND });

                Alert alert = Assert.Single(center.Active);
                Assert.Equal(("Backup", "Backup finished", "312 files copied.", "Open"), (alert.Source, alert.Title, alert.Message, alert.ActionText));
                Assert.Null(icon.Balloon);   // listed, so not shown cut off beside the icon as well
                var dot = (UIElement)icon.FindName("BalloonDot");
                Assert.Equal(Visibility.Visible, dot.Visibility);
                Assert.Equal(Visibility.Collapsed, ((UIElement)other.FindName("BalloonDot")).Visibility);   // same program, other icon
                center.Dismiss(alert.Id);
                Assert.Equal(Visibility.Collapsed, dot.Visibility);

                // the program behind a listed balloon is told it was shown, and how its alert ended
                var heard = new List<int>();
                using var program = new HwndSource(new HwndSourceParameters("rail balloon test"));
                program.AddHook((IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled) =>
                {
                    if (msg == 0x8001) heard.Add((int)(lParam.ToInt64() & 0xFFFF));
                    return IntPtr.Zero;
                });
                var data = new SafeNotifyIconData { hWnd = program.Handle, uID = 3, uCallbackMessage = 0x8001, szTip = "Copy",
                    uFlags = NativeMethods.NIF.TIP | NativeMethods.NIF.MESSAGE };
                say(0, data);
                data.uFlags = NativeMethods.NIF.INFO;
                data.szInfoTitle = "Copy finished";
                data.szInfo = "1 file copied.";
                data.dwInfoFlags = NativeMethods.NIIF.NOSOUND;
                say(1, data);
                center.Dismiss(Assert.Single(center.Active).Id);
                Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
                Assert.Equal(new[] { 0x402, 0x403 }, heard);

                // one that was up beside the icon when it moved to the rail: the alert ends it, not that icon's timer,
                // and its button is a click, with no "closed" before it
                heard.Clear();
                var balloon = new NotificationBalloon(data, area.TrayIcons.Single(i => i.Title == "Copy"));
                var beside = new SystemTrayIcon();
                const BindingFlags Own = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(SystemTrayIcon).GetMethod("showBalloon", Own).Invoke(beside, new object[] { balloon });
                tray.ListBalloon(balloon);
                typeof(SystemTrayIcon).GetMethod("BalloonTimer_Tick", Own).Invoke(beside, new object[] { null, EventArgs.Empty });
                center.RunAction(Assert.Single(center.Active).Id);
                Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
                Assert.Equal(new[] { 0x402, 0x405 }, heard);
            }
            finally { typeof(ActionCentreHost).GetField("_instance", Private).SetValue(null, null); }
        });

        [Fact]
        public void A_tray_tells_Windows_where_its_host_is_when_it_loads_and_each_time_the_host_moves_and_stops_when_it_is_unloaded() => OnSta(() =>
        {
            var area = NewArea();
            var rail = new MovingHost();
            rail.MoveTo(2, 600, 0, 40, 500);   // ABE_RIGHT, at a scale of 150 %
            var tray = new SystemTray(rail, area, new Settings { EnableSysTray = false }, vertical: true);
            Assert.StartsWith("1: 0,0,", Where(area));   // until it loads: ManagedShell's strip along the top of the screen

            tray.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
            Assert.Equal("2: 900,0,960,750", Where(area));

            rail.MoveTo(2, 500, 100, 40, 400);
            Assert.Equal("2: 750,150,810,750", Where(area));

            tray.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));
            rail.MoveTo(2, 100, 0, 40, 100);
            Assert.Equal("2: 750,150,810,750", Where(area));   // an old tray, left behind when the bar made its items again, says nothing
        });

        [Fact]
        public void A_menu_bars_tray_on_a_screen_that_is_not_the_main_one_leaves_the_place_to_the_main_screens_tray() => OnSta(() =>
        {
            var area = NewArea();
            var bar = new MovingHost { Primary = false };
            var tray = new SystemTray(bar, area, new Settings { EnableSysTray = false });
            string untold = Where(area);

            tray.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
            bar.MoveTo(1, 0, 0, 800, 24);
            Assert.Equal(untold, Where(area));

            bar.Primary = true;   // the screens were arranged again: this one is the main screen now
            bar.MoveTo(1, 0, 0, 1024, 24);
            Assert.Equal("1: 0,0,1536,36", Where(area));
        });

        [Fact]
        public void The_trays_arrow_turns_once_for_a_screen_readers_toggle_and_once_for_a_click_and_the_setting_folds_it_again() => OnSta(() =>
        {
            var settings = new Settings { EnableSysTray = false };
            var tray = new SystemTray(new MovingHost(), NewArea(), settings);
            tray.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
            var arrow = (ToggleButton)tray.FindName("btnToggle");
            var others = (UIElement)tray.FindName("UnpinnedItems");
            var promoted = (UIElement)tray.FindName("PromotedItems");
            void ScreenReader() => ((IToggleProvider)UIElementAutomationPeer.CreatePeerForElement(arrow).GetPattern(PatternInterface.Toggle)).Toggle();
            void Click() => typeof(ButtonBase).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(arrow, null);   // where a click and Space end
            void IsOpen(bool open)
            {
                Assert.Equal(open ? Visibility.Visible : Visibility.Collapsed, others.Visibility);
                Assert.Equal(open ? Visibility.Collapsed : Visibility.Visible, promoted.Visibility);
            }

            IsOpen(false);
            ScreenReader(); IsOpen(true);
            Click(); IsOpen(false);
            Click(); IsOpen(true);
            settings.SysTrayAlwaysExpanded = true; IsOpen(true);
            settings.SysTrayAlwaysExpanded = false; IsOpen(false);
            ScreenReader(); IsOpen(true);   // the arrow was folded with the list, so one toggle opens it
        });

        [Fact]
        public void Safe_modes_button_has_a_menu_to_open() => OnSta(() =>
        {
            // with a style that has no menu, "Start everything again" could not be reached (seen in a VM, 26 Dec 2026)
            string dir = AppContext.BaseDirectory;
            while (!System.IO.Directory.Exists(System.IO.Path.Combine(dir, "Roda.Taskbar"))) dir = System.IO.Path.GetDirectoryName(dir);
            string xaml = System.IO.File.ReadAllText(System.IO.Path.Combine(dir, "Roda", "Themes", "Default.xaml"));
            xaml = System.Text.RegularExpressions.Regex.Replace(xaml, "ImageSource=\"[^\"]*\"|<BitmapImage [^>]*/>", "");

            UserControl control = new SafeModeMenuBarExtension(null).StartControl(null);
            control.Resources = (ResourceDictionary)System.Windows.Markup.XamlReader.Parse(xaml);
            control.Measure(new Size(400, 60));
            var item = (MenuItem)((Menu)control.Content).Items[0];
            Assert.IsType<Popup>(item.Template.FindName("SubMenuPopup", item));
        });
    }
}
