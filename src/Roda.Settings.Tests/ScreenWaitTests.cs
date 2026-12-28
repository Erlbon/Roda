using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows.Threading;
using ManagedShell.Interop;
using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    // the guard's test sends Windows' message that the screens changed, which this one counts
    [Collection("Screen messages")]
    public class ScreenWaitTests
    {
        /// <summary>Lets the thread's own work go on for a while.</summary>
        private static void Pass(int milliseconds)
        {
            var frame = new DispatcherFrame();
            var end = new DispatcherTimer(TimeSpan.FromMilliseconds(milliseconds), DispatcherPriority.Normal, (s, e) => frame.Continue = false, Dispatcher.CurrentDispatcher);
            Dispatcher.PushFrame(frame);
            end.Stop();
        }

        // one test: the wait belongs to the thread that first asked for it
        [Fact]
        public void A_change_in_several_messages_is_acted_on_once_in_order_and_never_for_a_disconnected_sessions_stand_in()
        {
            Exception failed = null;
            var thread = new Thread(() =>
            {
                Func<string> real = ScreenWait.MainScreen;
                try
                {
                    var heard = new List<string>();
                    ScreenWait.MainScreen = () => @"\\.\DISPLAY1";
                    ScreenWait.Settled += (s, e) => heard.Add("bars");
                    ScreenWait.Settled += (s, e) => heard.Add("rooms");
                    int changing = 0, done = 0;
                    ScreenWait.Changing += () => changing++;
                    ScreenWait.Done += () => { done++; Assert.Equal(2, heard.Count); };

                    for (int i = 0; i < 4; i++) { ScreenWait.Heard(); Pass(100); }
                    Assert.Empty(heard);
                    Assert.Equal((4, 0), (changing, done));
                    Pass(600);
                    Assert.Equal(new[] { "bars", "rooms" }, heard);
                    Assert.Equal((4, 1), (changing, done));

                    heard.Clear();
                    ScreenWait.MainScreen = () => "WinDisc";
                    ScreenWait.Heard();
                    Pass(700);
                    Assert.Empty(heard);
                    ScreenWait.MainScreen = () => @"\\.\DISPLAY1";   // connected again, and no message says so
                    Pass(2500);
                    Assert.Equal(new[] { "bars", "rooms" }, heard);
                }
                catch (Exception ex) { failed = ex; }
                finally { ScreenWait.MainScreen = real; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            Assert.Null(failed);
        }

        [Fact]
        public void The_trays_own_message_is_not_a_new_Explorer()
        {
            int message = NativeMethods.RegisterWindowMessage("TaskbarCreated");
            bool whileItStarts = true;
            AppBars.StartTray(() => whileItStarts = AppBars.IsNewExplorer(message));
            Assert.False(whileItStarts);
            Assert.True(AppBars.IsNewExplorer(message));
        }
    }
}
