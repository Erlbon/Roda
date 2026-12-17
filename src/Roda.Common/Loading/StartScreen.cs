// Roda addition (11 Dec 2026): the wheel in the middle of the main screen while Roda starts. It runs on a thread of its
// own, because the UI thread is busy with the start itself. It never takes the focus, clicks go through it, and it goes
// away when Roda is ready, or after LongestMs whatever happens (a question or an error must not stay under it).
// It is a bare drawing, not a WPF window: Roda's translation and theme hooks, which belong to the UI thread, never see it.
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Roda.Common.Logging;

namespace Roda.Common.Loading
{
    public static class StartScreen
    {
        private const int LongestMs = 20000;
        private const double PartOfScreen = 0.4;
        private const int WS_POPUP = unchecked((int)0x80000000), WS_VISIBLE = 0x10000000;
        private const int WS_EX_TOPMOST = 0x8, WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000;

        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int index);

        public static void Show()
        {
            int w = GetSystemMetrics(0), h = GetSystemMetrics(1);
            int size = (int)(Math.Min(w, h) * PartOfScreen);
            Show((w - size) / 2, (h - size) / 2, size);
        }

        /// <summary>The error it ended with, for the tests; a start never fails because of its wheel.</summary>
        internal static Exception Failed { get; private set; }

        internal static Thread Show(int x, int y, int size, bool visible = true)
        {
            Failed = null;
            var thread = new Thread(() =>
            {
                try { Run(x, y, size, visible); }
                catch (Exception ex) { Failed = ex; }
            })
            { IsBackground = true, Name = "Roda start" };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            return thread;
        }

        private static void Run(int x, int y, int size, bool visible)
        {
            var parameters = new HwndSourceParameters("Roda start", size, size)
            {
                PositionX = x,
                PositionY = y,
                WindowStyle = visible ? WS_POPUP | WS_VISIBLE : WS_POPUP,
                ExtendedWindowStyle = WS_EX_TOPMOST | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE,
                UsesPerPixelOpacity = true,
            };
            using (var source = new HwndSource(parameters))
            {
                double side = size / source.CompositionTarget.TransformToDevice.M11;
                var visual = new DrawingVisual();
                source.RootVisual = visual;

                var dispatcher = Dispatcher.CurrentDispatcher;
                var clock = Stopwatch.StartNew();
                int index = -1;
                double since = 0, shown = 0, ready = -1;
                void Frame()
                {
                    double now = clock.Elapsed.TotalMilliseconds;
                    string last = StartupMarks.Last;
                    int at = last == null ? -1 : StartProgress.IndexOf(last);
                    if (at > index) { index = at; since = now; }
                    if (ready < 0 && (last == StartProgress.LastLap || now > LongestMs)) ready = now;

                    double target = ready >= 0 ? 1 : StartProgress.At(index, now - since);
                    shown = Math.Max(shown, shown + (target - shown) * 0.25);   // glides, never back
                    double fade = 1;
                    if (ready >= 0)
                    {
                        if (now - ready > 300) shown = 1;
                        fade = 1 - Math.Clamp((now - ready - 500) / 300, 0, 1);   // whole for a moment, then fades
                    }
                    using (var dc = visual.RenderOpen()) WheelArt.Draw(dc, side, shown, WheelArt.Amber, WheelArt.Gold);
                    visual.Opacity = fade;
                    if (fade <= 0) dispatcher.BeginInvokeShutdown(DispatcherPriority.Send);
                }

                var timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
                timer.Tick += (s, e) => Frame();
                timer.Start();
                Frame();
                Dispatcher.Run();
            }
        }
    }
}
