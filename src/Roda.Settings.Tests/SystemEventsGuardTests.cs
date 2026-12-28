using Microsoft.Win32;
using Roda.Common;
using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Xunit;

namespace Roda.Settings.Tests
{
    // 19 Dec 2026, the start-up deadlock: SystemEvents calls Send on the context a handler was added with.
    [Collection("Screen messages")]
    public class SystemEventsGuardTests
    {
        private sealed class UiThread : SynchronizationContext
        {
            public volatile bool Posted;
            public volatile bool WaitedFor;
            public override void Post(SendOrPostCallback d, object state) => Posted = true;
            public override void Send(SendOrPostCallback d, object state) => WaitedFor = true;
        }

        [Fact]
        public void AHandlerAddedByAUiThreadIsPostedToItAndNeverWaitedFor()
        {
            SystemEventsGuard.Install();
            SynchronizationContext before = SynchronizationContext.Current;
            var ui = new UiThread();
            EventHandler handler = (_, _) => { };
            SynchronizationContext.SetSynchronizationContext(ui);
            try { SystemEvents.DisplaySettingsChanging += handler; }
            finally { SynchronizationContext.SetSynchronizationContext(before); }

            try
            {
                // a screen change, told to this process's own events window only
                SendMessageTimeoutW(EventsWindow(), 0x7E /* WM_DISPLAYCHANGE */, 32, 0, 0, 5000, out _);

                Assert.True(SpinWait.SpinUntil(() => ui.Posted || ui.WaitedFor, 5000), "the handler was not called");
                Assert.False(ui.WaitedFor);
            }
            finally { SystemEvents.DisplaySettingsChanging -= handler; }
        }

        private static nint EventsWindow()
        {
            nint found = 0;
            EnumWindows((window, _) =>
            {
                GetWindowThreadProcessId(window, out uint process);
                var name = new StringBuilder(128);
                GetClassNameW(window, name, name.Capacity);
                if (process == Environment.ProcessId && name.ToString().StartsWith(".NET-BroadcastEventWindow", StringComparison.Ordinal))
                {
                    found = window;
                }
                return true;
            }, 0);
            Assert.NotEqual(0, found);
            return found;
        }

        private delegate bool EnumProc(nint window, nint state);
        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc each, nint state);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint window, out uint process);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassNameW(nint window, StringBuilder name, int max);
        [DllImport("user32.dll")] private static extern nint SendMessageTimeoutW(nint window, uint message, nint w, nint l, uint flags, uint milliseconds, out nint result);
    }
}
