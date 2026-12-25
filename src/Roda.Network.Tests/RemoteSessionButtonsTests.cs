using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Roda.MenuBar;
using Xunit;

namespace Roda.Network.Tests
{
    /// <summary>The menu bar's buttons for a remote session. No session is asked: the test is the client.</summary>
    [Collection(nameof(RailTrayTests))]
    public class RemoteSessionButtonsTests
    {
        /// <summary>24 Dec 2026: on a bad line the window thread waited for the client until the watchdog ended Roda.</summary>
        [Fact]
        public void The_bar_does_not_wait_for_the_client_and_its_button_comes_with_the_answer() => RailTrayTests.OnSta(() =>
        {
            using var answer = new ManualResetEventSlim();
            MenuItem[] items = null;
            Dispatcher.CurrentDispatcher.Invoke(() => items = new RemoteSessionButtons(() => true, () => answer.Wait(5_000)).Items);
            Assert.Equal(new[] { Visibility.Collapsed, Visibility.Visible, Visibility.Visible }, items.Select(i => i.Visibility));

            answer.Set();   // in time only when this thread did not wait for it
            for (int i = 0; i < 500 && items[0].Visibility != Visibility.Visible; i++)
            {
                Thread.Sleep(10);
                Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.Background);
            }
            Assert.Equal(Visibility.Visible, items[0].Visibility);
        });
    }
}
