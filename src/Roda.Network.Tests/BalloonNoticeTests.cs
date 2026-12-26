using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using ManagedShell.Interop;
using ManagedShell.WindowsTray;
using Roda.MenuBarExtensions;
using Xunit;

namespace Roda.Network.Tests
{
    /// <summary>The program behind a tray balloon is told that it was shown and how it ended (NIN_BALLOON*).</summary>
    [Collection(nameof(RailTrayTests))]   // alone, as it is: both load compiled XAML
    public class BalloonNoticeTests
    {
        private const int Callback = 0x8001;   // WM_APP + 1
        private const int Shown = 0x402, Hidden = 0x403, TimedOut = 0x404, Clicked = 0x405;

        [Fact]
        public void A_balloon_on_two_icons_tells_its_program_each_notice_once()
        {
            Exception error = null;
            var thread = new Thread(() =>
            {
                try { Run(); }
                catch (Exception ex) { error = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            Assert.Null(error);
        }

        private static void Run()
        {
            // the two styles the icon's XAML takes from the theme
            var app = System.Windows.Application.Current ?? new System.Windows.Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            app.Resources["RodaMenuBorderStyle"] = new Style(typeof(Border));
            app.Resources["NotifyIconBalloonPopupInnerBorder"] = new Style(typeof(Border));

            var heard = new List<int>();
            using var program = new HwndSource(new HwndSourceParameters("balloon test") { WindowStyle = 0 });   // never shown: the default style is a visible window, and that takes the keyboard
            program.AddHook((IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled) =>
            {
                if (msg == Callback) heard.Add((int)(lParam.ToInt64() & 0xFFFF));
                return IntPtr.Zero;
            });
            var icon = new NotifyIcon(null, program.Handle) { CallbackMessage = Callback };
            // the same balloon reaches every control for the icon: the bar's, the rail's, the tray list's
            SystemTrayIcon bar = new SystemTrayIcon(), list = new SystemTrayIcon();

            NotificationBalloon Show()
            {
                heard.Clear();
                var balloon = new NotificationBalloon(new SafeNotifyIconData { szInfoTitle = "Title", szInfo = "Text", dwInfoFlags = NativeMethods.NIIF.NOSOUND }, icon);
                Call(bar, "showBalloon", balloon);
                Call(list, "showBalloon", balloon);
                return balloon;
            }
            void TimeOut(SystemTrayIcon control) => Call(control, "BalloonTimer_Tick", null, EventArgs.Empty);

            Show();
            TimeOut(bar);
            TimeOut(list);
            Assert.Equal(new[] { Shown, TimedOut }, heard);
            Assert.Null(bar.Balloon);

            Show();
            Call(bar, "Button_Click", null, new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            TimeOut(list);
            Assert.Equal(new[] { Shown, Hidden }, heard);

            Show();
            Call(bar, "TextBlock_MouseLeftButtonUp", null, new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent });
            TimeOut(bar);
            Assert.Equal(new[] { Shown, Clicked }, heard);
        }

        private static void Call(SystemTrayIcon control, string method, params object[] args) =>
            typeof(SystemTrayIcon).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(control, args);
    }
}
