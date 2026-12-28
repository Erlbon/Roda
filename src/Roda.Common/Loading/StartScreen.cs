// Roda addition (11 Dec 2026): the wheel in the middle of the main screen while Roda starts. It runs on a thread of its
// own, because the UI thread is busy with the start itself. It never takes the focus, clicks go through it, and it goes
// away when Roda is ready, or after LongestMs whatever happens (a question or an error must not stay under it).
// It is a bare drawing, not a WPF window: Roda's translation and theme hooks, which belong to the UI thread, never see it.
// 25 Dec 2026, 4323A: as the shell it stands with Roda's name on the theme's colour, which covers every screen (StartCover), over
// Roda's own bars and desktop until all of them are ready. Any other window that comes up meanwhile ends it at once: a message or
// an alert of Roda's, a question from the watchdog or from Windows, a program.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using ManagedShell.Common.Logging;
using Roda.Common.Logging;

namespace Roda.Common.Loading
{
    public static class StartScreen
    {
        internal const int LongestMs = 20000;
        private const double PartOfScreen = 0.4;
        private const double WithName = 1.36, NameTop = 1.1, NameSize = 0.2;   // parts of the wheel's size
        private const int WS_POPUP = unchecked((int)0x80000000);
        private const int WS_EX_TOPMOST = 0x8, WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000;
        private const uint EVENT_OBJECT_SHOW = 0x8002, EVENT_OBJECT_LOCATIONCHANGE = 0x800B;
        internal const int ExStyle = WS_EX_TOPMOST | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;

        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int index);

        /// <param name="theme">As the shell: the theme Roda starts in, whose colour covers the screens. Null: only the wheel.</param>
        public static void Show(string theme = null)
        {
            int w = GetSystemMetrics(0), h = GetSystemMetrics(1);
            int size = (int)(Math.Min(w, h) * PartOfScreen);
            Show((w - size) / 2, (h - size) / 2, size, theme: theme);
        }

        /// <summary>The error it ended with, for the tests; a start never fails because of its wheel.</summary>
        internal static Exception Failed { get; private set; }

        /// <summary>The last window <see cref="EndFor"/> was called with; ScreenCurtain ends for it too.</summary>
        internal static volatile string Alert;

        /// <summary>A window of Roda's comes up that must be seen, but looks like one of its bars to Windows (WindowsToSee).</summary>
        public static void EndFor(string window) => Alert = "Roda, " + window;

        internal static Thread Show(int x, int y, int size, bool visible = true, string theme = null)
        {
            Failed = null;
            var thread = new Thread(() =>
            {
                try { Run(x, y, size, visible, theme, LongestMs); }
                catch (Exception ex) { Failed = ex; }
            })
            { IsBackground = true, Name = "Roda start" };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            return thread;
        }

        internal static void Run(int x, int y, int size, bool visible, string theme, int longestMs)
        {
            var clock = Stopwatch.StartNew();
            Alert = null;
            WindowsToSee windows = theme == null ? null : new WindowsToSee();
            string there = windows?.New(IntPtr.Zero, IntPtr.Zero, out _), end = "Roda was ready";
            // with a window there already (Roda started again among open programs) only the wheel, which hides nothing
            bool covers = theme != null && there == null;
            var (ground, text) = covers ? StartCover.Colours(theme, AppContext.BaseDirectory, RodaPaths.DataFolder) : default;
            using StartCover cover = covers ? new StartCover(ground) : null;
            cover?.Show();
            // should this thread hang as well: Windows makes the cover clear without asking it
            using Timer guard = covers ? new Timer(_ => cover.Opacity(0), null, longestMs, Timeout.Infinite) : null;
            string covered = covers ? $"over all screens after {clock.ElapsedMilliseconds} ms" : $"only the wheel, {there} was there";

            int height = covers ? (int)(size * WithName) : size;
            var parameters = new HwndSourceParameters("Roda start", size, height)
            {
                PositionX = x,
                PositionY = y - (height - size) / 2,
                WindowStyle = WS_POPUP,   // made visible, WPF gives it the keyboard
                ExtendedWindowStyle = ExStyle,
                UsesPerPixelOpacity = true,
            };
            using (var source = new HwndSource(parameters))
            {
                double side = size / source.CompositionTarget.TransformToDevice.M11;
                var both = new ContainerVisual();
                var visual = new DrawingVisual();
                var name = new DrawingVisual();
                both.Children.Add(visual);
                both.Children.Add(name);
                if (covers)
                    using (var dc = name.RenderOpen()) DrawName(dc, side, new SolidColorBrush(text));
                source.RootVisual = both;

                var dispatcher = Dispatcher.CurrentDispatcher;
                int index = -1;
                double since = 0, shown = 0, ready = -1;
                List<ScreenNow> opens = null;
                void Look()
                {
                    if (windows == null) return;
                    string came = windows.New(cover?.Handle ?? IntPtr.Zero, source.Handle, out bool barOver) ?? Alert
                        ?? (clock.ElapsedMilliseconds > longestMs ? "Roda was not ready in time" : null);
                    if (came != null)
                    {
                        end = came;
                        dispatcher.BeginInvokeShutdown(DispatcherPriority.Send);
                    }
                    else if (covers && barOver) cover.ToTop(source.Handle);
                }
                var timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
                void Frame()
                {
                    Look();
                    double now = clock.Elapsed.TotalMilliseconds;
                    string last = StartupMarks.Last;
                    int at = last == null ? -1 : StartProgress.IndexOf(last);
                    if (at > index) { index = at; since = now; }
                    if (ready < 0 && (last == StartProgress.LastLap || now > longestMs)) ready = now;

                    double target = ready >= 0 ? 1 : StartProgress.At(index, now - since);
                    shown = Math.Max(shown, shown + (target - shown) * 0.25);   // glides, never back
                    double fade = 1;
                    if (ready >= 0)
                    {
                        if (now - ready > 300) shown = 1;
                        fade = 1 - Math.Clamp((now - ready - 500) / 300, 0, 1);   // whole for a moment, then fades
                        if (covers)   // the desktop is there: the colour and the name do not wait for the wheel
                        {
                            opens ??= ScreenNow.All();
                            name.Opacity = cover.Open(SystemParameters.ClientAreaAnimation ? now - ready : StartCover.OpeningMs, opens);
                            timer.Interval = TimeSpan.FromMilliseconds(15);
                        }
                    }
                    using (var dc = visual.RenderOpen()) WheelArt.Draw(dc, side, shown, WheelArt.Amber, WheelArt.Gold);
                    visual.Opacity = fade;
                    if (fade <= 0) dispatcher.BeginInvokeShutdown(DispatcherPriority.Send);
                }

                timer.Tick += (s, e) => Frame();
                timer.Start();
                // a bar is put under the colour as it shows or takes its place, not at the next frame, when it has been seen
                using ObjectEvents shows = covers ? new ObjectEvents(EVENT_OBJECT_SHOW, EVENT_OBJECT_LOCATIONCHANGE, (uint)Environment.ProcessId, false, (_, _) => Look()) : null;
                Frame();
                if (visible) StartCover.ShowWindow(source.Handle, StartCover.SW_SHOWNOACTIVATE);
                Dispatcher.Run();
            }
            if (theme != null) ShellLogger.Info($"Start screen: {covered}, gone after {clock.ElapsedMilliseconds} ms: {end}");
        }

        /// <summary>Roda's name under a wheel of the size <paramref name="side"/>.</summary>
        internal static void DrawName(DrawingContext dc, double side, Brush colour)
        {
            double scale = side * NameSize / 1000;
            dc.PushTransform(new MatrixTransform(scale, 0, 0, scale, (side - NameWidth * scale) / 2, side * NameTop));
            dc.DrawGeometry(colour, null, Name);
            dc.Pop();
        }

        // RODA in Jost, 1000 to the letters' size. Drawn, not written: RodaFonts cannot be used before WPF's Application is set up,
        // and one try too early breaks it for the whole run.
        private const double NameWidth = 3095;
        private static readonly Geometry Name = Geometry.Parse(
            "M165,445L165,715,270,715C300,715,326,710,350,699,372,688,390,673,404,653,416,633,423,609,423,580,423,551,416,527,404,507,390,487,372,472,350" +
            ",461,326,450,300,445,270,445L165,445ZM80,370L127,370,165,370,270,370C315,370,356,378,392,396,427,412,456,437,476,468,498,499,508,537,508,580" +
            ",508,623,498,660,476,692,456,723,427,748,392,764L341,781,550,1070,445,1070,250,790,165,790,165,1070,80,1070,80,370ZM1090,445C1039,445,994,45" +
            "7,954,481,914,505,882,538,860,579,836,620,825,667,825,720,825,773,836,820,860,861,882,902,914,935,954,959,994,983,1039,995,1090,995,1141,995" +
            ",1187,983,1226,959,1266,935,1298,902,1320,861,1344,820,1355,773,1355,720,1355,667,1344,620,1320,579,1298,538,1266,505,1226,481,1187,457,1141" +
            ",445,1090,445ZM1090,360C1141,360,1188,369,1232,388,1274,406,1312,431,1344,464,1376,496,1401,534,1418,578,1436,621,1445,669,1445,720,1445,771" +
            ",1436,818,1418,862,1401,906,1376,944,1344,976,1312,1009,1274,1034,1232,1052,1188,1071,1141,1080,1090,1080,1039,1080,992,1071,949,1052,906,10" +
            "34,868,1009,836,976,804,944,779,906,762,862,744,818,735,771,735,720,735,669,744,621,762,578,779,534,804,496,836,464,868,431,906,406,949,388," +
            "992,369,1039,360,1090,360ZM1785,455L1785,985,1910,985C1949,985,1985,979,2018,966,2051,954,2079,936,2102,914,2125,890,2143,863,2156,830,2169," +
            "797,2175,761,2175,720,2175,679,2169,643,2156,610,2143,577,2125,550,2102,526,2079,504,2051,486,2018,474,1985,461,1949,455,1910,455L1785,455ZM" +
            "1700,370L1747,370,1785,370,1910,370C1978,370,2038,385,2091,414,2144,443,2185,484,2215,536,2245,589,2260,650,2260,720,2260,790,2245,851,2215," +
            "904,2185,956,2144,997,2091,1026,2038,1055,1978,1070,1910,1070L1785,1070,1747,1070,1700,1070,1700,370ZM2765,528L2658,780,2872,780,2765,528ZM2" +
            "765,335L3090,1070,2995,1070,2906,860,2624,860,2535,1070,2440,1070,2765,335Z");
    }
}
