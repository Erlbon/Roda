using System;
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
        public void The_rails_tray_is_built_and_a_list_rows_icon_has_it_as_host() => OnSta(() =>
        {
            // the styles the tray and its icons take from the theme as they are made
            var app = System.Windows.Application.Current ?? new System.Windows.Application();
            app.Resources["RodaSystrayExpanderStyle"] = new Style(typeof(ToggleButton));
            app.Resources["RodaMenuBorderStyle"] = new Style(typeof(Border));
            app.Resources["NotifyIconBalloonPopupInnerBorder"] = new Style(typeof(Border));
            var area = new NotificationArea(Array.Empty<string>(), new TrayService(), new ExplorerTrayService());

            var tray = new SystemTray(null, area, new Settings { EnableSysTray = false }, vertical: true);

            DataTemplate rows = TrayList.RowTemplate(tray);
            rows.Seal();   // as the list's ItemsControl does before it loads a row
            var row = (FrameworkElement)rows.LoadContent();
            row.Measure(new Size(400, 40));
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
            Assert.Same(tray, Find<SystemTrayIcon>(row).Host);
        });
    }
}
