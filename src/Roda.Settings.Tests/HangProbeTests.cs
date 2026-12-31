using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    // It asks every window of the process, and other tests close theirs while they are asked, so it runs alone.
    [CollectionDefinition(nameof(HangProbeTests), DisableParallelization = true)]
    [Collection(nameof(HangProbeTests))]
    public class HangProbeTests
    {
        [Fact]
        public void A_window_thread_waiting_on_a_task_takes_sent_messages_but_is_not_answering()
        {
            var release = new TaskCompletionSource();
            using var listening = new ManualResetEventSlim();
            Dispatcher dispatcher = null;
            IntPtr window = IntPtr.Zero;
            var thread = new Thread(() =>
            {
                dispatcher = Dispatcher.CurrentDispatcher;
                HangProbe.Listen();
                window = new System.Windows.Interop.HwndSource(new System.Windows.Interop.HwndSourceParameters("waiting") { WindowStyle = 0 }).Handle;
                listening.Set();
                Dispatcher.Run();
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            try
            {
                Assert.True(listening.Wait(10_000));
                Assert.True(Answers(out string silent), silent);

                dispatcher.BeginInvoke(new Action(() => release.Task.GetAwaiter().GetResult()));
                Thread.Sleep(500);

                Assert.NotEqual(IntPtr.Zero, SendMessageTimeoutW(window, 0, IntPtr.Zero, IntPtr.Zero, 0x3, 2000, out _));   // what was asked before
                Assert.False(Answers(out silent));
                Assert.Equal("its window thread takes no clicks or keys", silent);

                release.SetResult();
                dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);   // the late answer is in
                Assert.True(Answers(out silent), silent);

                // slow, not stuck (26 Dec 2026: four screens came back and Roda was ended while it built its bars): the answer
                // to the last question came too late for it, and the thread is busy again at this one
                var first = new TaskCompletionSource();
                dispatcher.BeginInvoke(new Action(() => first.Task.GetAwaiter().GetResult()));
                Thread.Sleep(500);
                Assert.False(Answers(out silent));
                first.SetResult();
                var second = new TaskCompletionSource();
                try
                {
                    dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                    dispatcher.BeginInvoke(new Action(() => second.Task.GetAwaiter().GetResult()));
                    Thread.Sleep(500);
                    Assert.True(Answers(out silent), silent);
                    Assert.False(Answers(out silent));   // counted once: from here on it is stuck
                }
                finally { second.SetResult(); }

                // a wait said to be on purpose (sign-out saving the machines) is left alone
                var saved = new TaskCompletionSource();
                dispatcher.BeginInvoke(new Action(() => HangProbe.WaitOnPurpose(() => saved.Task.GetAwaiter().GetResult())));
                Thread.Sleep(500);
                Assert.True(Answers(out silent), silent);
                saved.SetResult();
            }
            finally
            {
                release.TrySetResult();
                dispatcher?.InvokeShutdown();
                thread.Join();
            }
        }

        [Fact]
        public void One_stuck_thread_among_several_is_not_answering()
        {
            using var stuck = new ManualResetEventSlim();
            using var ready = new CountdownEvent(2);
            Dispatcher[] dispatchers = new Dispatcher[2];
            Thread[] threads = new Thread[2];
            for (int i = 0; i < 2; i++)
            {
                int me = i;
                threads[i] = new Thread(() =>
                {
                    dispatchers[me] = Dispatcher.CurrentDispatcher;
                    for (int w = 0; w < 2; w++) _ = new System.Windows.Interop.HwndSource(new System.Windows.Interop.HwndSourceParameters("window") { WindowStyle = 0 });
                    ready.Signal();
                    Dispatcher.Run();
                });
                threads[i].SetApartmentState(ApartmentState.STA);
                threads[i].Start();
            }
            try
            {
                Assert.True(ready.Wait(10_000));
                Assert.True(HangProbe.Answers(Environment.ProcessId, 2000, askPosted: false, out string silent), silent);

                dispatchers[1].BeginInvoke(new Action(() => { while (!stuck.IsSet) Thread.SpinWait(1000); }));   // takes no messages at all
                Thread.Sleep(300);
                Assert.False(HangProbe.Answers(Environment.ProcessId, 500, askPosted: false, out silent));
                Assert.StartsWith("window class", silent);
            }
            finally
            {
                stuck.Set();
                foreach (Dispatcher d in dispatchers) d?.InvokeShutdown();
                foreach (Thread t in threads) t.Join();
            }
        }

        [Fact]
        public void The_thread_of_Wines_Direct3D_helper_window_is_not_asked()
        {
            using var done = new ManualResetEventSlim();
            using var ready = new ManualResetEventSlim();
            IntPtr window = IntPtr.Zero;
            var thread = new Thread(() =>
            {
                var helper = new WindowClass { Procedure = NativeLibrary.GetExport(NativeLibrary.Load("user32.dll"), "DefWindowProcW"), Name = "WineD3D_OpenGL" };
                RegisterClassW(ref helper);
                window = CreateWindowExW(0, helper.Name, null, 0, 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
                ready.Set();
                done.Wait();   // never reads its messages
            });
            thread.Start();
            try
            {
                Assert.True(ready.Wait(10_000));
                Assert.NotEqual(IntPtr.Zero, window);
                Assert.Equal(IntPtr.Zero, SendMessageTimeoutW(window, 0, IntPtr.Zero, IntPtr.Zero, 0x3, 500, out _));
                Assert.True(HangProbe.Answers(Environment.ProcessId, 500, askPosted: false, out string silent), silent);
            }
            finally
            {
                done.Set();
                thread.Join();
            }
        }

        private static bool Answers(out string silent) => HangProbe.Answers(Environment.ProcessId, 2000, askPosted: true, out silent);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WindowClass
        {
            public uint Style;
            public IntPtr Procedure;
            public int ClassExtra, WindowExtra;
            public IntPtr Instance, Icon, Cursor, Background;
            public string Menu, Name;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern ushort RegisterClassW(ref WindowClass windowClass);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr CreateWindowExW(uint exStyle, string className, string title, uint style, int x, int y, int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);
        [DllImport("user32.dll")]
        private static extern IntPtr SendMessageTimeoutW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam, uint flags, uint timeoutMs, out IntPtr result);
    }
}
