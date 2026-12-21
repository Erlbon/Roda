using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using Roda.SupportingClasses;
using Xunit;

namespace Roda.Settings.Tests
{
    public class OwnerOnlyDialogsTests
    {
        [DllImport("user32.dll")]
        private static extern bool IsWindowEnabled(IntPtr window);

        private static bool Enabled(Window window) => IsWindowEnabled(new WindowInteropHelper(window).Handle);

        private static Window OffScreen(Window owner = null) => new Window
        {
            Owner = owner, Left = -20000, Top = -20000, Width = 100, Height = 100,
            ShowInTaskbar = false, ShowActivated = false, Content = new TextBlock()
        };

        [Fact]
        public void A_dialog_holds_only_the_window_it_is_on()
        {
            Exception failed = null;
            var thread = new Thread(() =>
            {
                try
                {
                    OwnerOnlyDialogs.Install();
                    var other = OffScreen();
                    var owner = OffScreen();
                    other.Show();
                    owner.Show();

                    var first = OffScreen(owner);
                    first.ContentRendered += (s, e) =>
                    {
                        Assert.True(Enabled(other), "another window is frozen");
                        Assert.False(Enabled(owner), "the dialog's own window takes input");
                        // A second dialog, opened elsewhere while the first is still up, leaves the first one's owner held
                        var second = OffScreen(other);
                        second.ContentRendered += (s2, e2) =>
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
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            Assert.True(thread.Join(30000), "hung");
            Assert.Null(failed);
        }
    }
}
