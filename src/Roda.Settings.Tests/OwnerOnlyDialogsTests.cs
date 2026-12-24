using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using Roda.SupportingClasses;
using Xunit;

namespace Roda.Settings.Tests
{
    public class OwnerOnlyDialogsTests
    {
        [DllImport("user32.dll")]
        private static extern bool IsWindowEnabled(IntPtr window);

        private static bool Enabled(Window window) => IsWindowEnabled(new WindowInteropHelper(window).Handle);

        // Invisible (layered, fully transparent), off the screen, never activated: nothing shows and the keyboard stays where it is.
        private static Window Invisible(List<Window> made, Window owner = null)
        {
            var window = new Window
            {
                Owner = owner, Left = -20000, Top = -20000, Width = 100, Height = 100, WindowStyle = WindowStyle.None,
                AllowsTransparency = true, Opacity = 0, ShowInTaskbar = false, ShowActivated = false, Content = new TextBlock()
            };
            made.Add(window);
            return window;
        }

        [Fact]
        public void A_dialog_holds_only_the_window_it_is_on()
        {
            Exception failed = null;
            bool timedOut = false;
            var thread = new Thread(() =>
            {
                var made = new List<Window>();
                // A dialog that never gets its turn would block ShowDialog for good: the watchdog closes every window
                // so the test ends and fails. Loaded, not ContentRendered, because ContentRendered waits for a frame to be
                // presented, which does not happen while the desktop is locked or the screen is off.
                var watchdog = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
                watchdog.Tick += (s, e) =>
                {
                    watchdog.Stop();
                    timedOut = true;
                    foreach (var window in Enumerable.Reverse(made).ToList()) window.Close();
                };
                try
                {
                    OwnerOnlyDialogs.Install();
                    watchdog.Start();
                    var other = Invisible(made);
                    var owner = Invisible(made);
                    other.Show();
                    owner.Show();

                    var first = Invisible(made, owner);
                    first.Loaded += (s, e) =>
                    {
                        Assert.True(Enabled(other), "another window is frozen");
                        Assert.False(Enabled(owner), "the dialog's own window takes input");
                        // A second dialog, opened elsewhere while the first is still up, leaves the first one's owner held
                        var second = Invisible(made, other);
                        second.Loaded += (s2, e2) =>
                        {
                            Assert.True(Enabled(first));
                            Assert.False(Enabled(other));
                            Assert.False(Enabled(owner));
                            second.Close();
                        };
                        second.ShowDialog();
                        first.Close();
                    };
                    first.ShowDialog();

                    Assert.True(Enabled(owner));
                    Assert.True(Enabled(other));
                    other.Close();
                    owner.Close();
                }
                catch (Exception ex) { failed = ex; }
                finally { watchdog.Stop(); }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.IsBackground = true; // a thread stuck in ShowDialog must not keep the test process alive
            thread.Start();
            Assert.True(thread.Join(60000), "hung");
            Assert.False(timedOut, "a dialog did not come up within 15 seconds");
            Assert.Null(failed);
        }
    }
}
