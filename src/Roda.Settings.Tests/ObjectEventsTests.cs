using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Interop;
using System.Windows.Threading;
using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    public class ObjectEventsTests
    {
        private const uint Destroyed = 0x8001, Shown = 0x8002, Hidden = 0x8003;
        private const int Row = -4;   // OBJID_CLIENT: an item inside a window, such as a row of a list

        [Fact]
        public void A_busy_window_thread_gets_each_window_event_once_and_no_rows()
        {
            var got = new List<(uint Event, IntPtr Window, int Thread)>();
            using var started = new ManualResetEventSlim();
            using var first = new ManualResetEventSlim();
            using var last = new ManualResetEventSlim();
            Dispatcher dispatcher = null;
            IntPtr window = IntPtr.Zero;
            var thread = new Thread(() =>
            {
                dispatcher = Dispatcher.CurrentDispatcher;
                window = new HwndSource(new HwndSourceParameters("events") { WindowStyle = 0 }).Handle;
                using var events = new ObjectEvents(Destroyed, Hidden, (uint)Environment.ProcessId, false, (evt, hwnd) =>
                {
                    if (hwnd != window) return;
                    got.Add((evt, hwnd, Environment.CurrentManagedThreadId));
                    if (evt == Shown) first.Set();
                    if (evt == Hidden) last.Set();
                });
                started.Set();
                Dispatcher.Run();
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            try
            {
                Assert.True(started.Wait(10_000));
                // the hook is set on its own thread, a moment later
                for (int i = 0; i < 100 && !first.IsSet; i++) { NotifyWinEvent(Shown, window, 0, 0); first.Wait(100); }
                Assert.True(first.IsSet);
                dispatcher.Invoke(got.Clear, DispatcherPriority.ApplicationIdle);

                using (var busy = new ManualResetEventSlim())
                {
                    dispatcher.BeginInvoke(new Action(busy.Wait));
                    for (int row = 1; row <= 20; row++) NotifyWinEvent(Destroyed, window, Row, row);
                    for (int i = 0; i < 5; i++) NotifyWinEvent(Destroyed, window, 0, 0);
                    NotifyWinEvent(Hidden, window, 0, 0);
                    Thread.Sleep(500);
                    busy.Set();
                }

                Assert.True(last.Wait(10_000));
                Assert.Equal(new[] { (Destroyed, window, thread.ManagedThreadId), (Hidden, window, thread.ManagedThreadId) }, got);
            }
            finally
            {
                started.Wait();   // later than the ten seconds on a busy PC: a hook that is never ended ends the whole test run
                dispatcher.InvokeShutdown();
                thread.Join();
            }
        }

        [DllImport("user32.dll")] private static extern void NotifyWinEvent(uint evt, IntPtr hwnd, int idObject, int idChild);
    }
}
