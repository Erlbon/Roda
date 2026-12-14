using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows.Threading;
using Xunit;

namespace Roda.VirtualDesktops.Tests
{
    public class DesktopReaderTests
    {
        [Fact]
        public void TheReadIsOffTheCallingThreadAndItsResultComesBackToIt()
        {
            int caller = Environment.CurrentManagedThreadId, readOn = caller, doneOn = 0;
            var frame = new DispatcherFrame();
            var reader = new DesktopReader(Dispatcher.CurrentDispatcher,
                () => { readOn = Environment.CurrentManagedThreadId; return new List<DesktopInfo>(); },
                _ => { doneOn = Environment.CurrentManagedThreadId; frame.Continue = false; },
                ex => throw ex);

            reader.Request();
            Run(frame);

            Assert.NotEqual(caller, readOn);
            Assert.Equal(caller, doneOn);
        }

        [Fact]
        public void AReadRunningWhenTheUiThreadReadForItselfIsNotHandedOver()
        {
            var running = new ManualResetEventSlim();
            var release = new ManualResetEventSlim();
            var results = new List<string>();
            var frame = new DispatcherFrame();
            int reads = 0;
            var reader = new DesktopReader(Dispatcher.CurrentDispatcher,
                () =>
                {
                    string name = ++reads == 1 ? "old" : "new";
                    if (name == "old") { running.Set(); release.Wait(); }
                    return new List<DesktopInfo> { new DesktopInfo { Name = name } };
                },
                list => { results.Add(list[0].Name); frame.Continue = false; },
                ex => throw ex);

            reader.Request();
            Assert.True(running.Wait(TimeSpan.FromSeconds(10)));
            reader.Discard();
            reader.Request();
            release.Set();
            Run(frame);

            Assert.Equal(new[] { "new" }, results);
        }

        private static void Run(DispatcherFrame frame)
        {
            var limit = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
            limit.Tick += (s, e) => frame.Continue = false;
            limit.Start();
            Dispatcher.PushFrame(frame);
            limit.Stop();
        }
    }
}
