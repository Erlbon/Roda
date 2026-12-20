using System;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using ManagedShell.WindowsTray;
using Roda.Common;
using Roda.MenuBarExtensions;
using Xunit;

namespace Roda.Network.Tests
{
    /// <summary>The program icons on the status panel's rail: the tray is built, and each row of its "All program icons"
    /// list works its icon through it. No tray window is made (EnableSysTray is off).</summary>
    public class RailTrayTests
    {
        private static void OnSta(Action act)
        {
            Exception failed = null;
            var thread = new Thread(() => { try { act(); } catch (Exception ex) { failed = ex; } });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            Assert.True(thread.Join(TimeSpan.FromSeconds(60)), "the tray test hung");
            Assert.Null(failed);
        }

        private static T Find<T>(DependencyObject at) where T : DependencyObject
        {
            if (at is T found) return found;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(at); i++)
                if (Find<T>(VisualTreeHelper.GetChild(at, i)) is T inner) return inner;
            return null;
        }

        [Fact]
        public void The_rails_tray_is_built_and_its_list_has_working_rows_one_below_the_other_and_a_second_row_of_icons_gets_room() => OnSta(() =>
        {
            // the styles the tray and its icons take from the theme as they are made
            var app = System.Windows.Application.Current ?? new System.Windows.Application();
            app.Resources["RodaSystrayExpanderStyle"] = new Style(typeof(ToggleButton));
            app.Resources["RodaMenuBorderStyle"] = new Style(typeof(Border));
            app.Resources["NotifyIconBalloonPopupInnerBorder"] = new Style(typeof(Border));
            var area = new NotificationArea(Array.Empty<string>(), new TrayService(), new ExplorerTrayService());
            // its icon lists, as Initialize makes them, without the tray window that call would also make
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
        });
    }
}
