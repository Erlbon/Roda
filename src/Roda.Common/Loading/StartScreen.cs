// Roda addition (11 Dec 2026): the wheel in the middle of the main screen while Roda starts. It runs on a thread of its
// own, because the UI thread is busy with the start itself. It never takes the focus, clicks go through it, and it goes
// away when Roda is ready, or after LongestMs whatever happens (a question or an error must not stay under it).
// It is a bare drawing, not a WPF window: Roda's translation and theme hooks, which belong to the UI thread, never see it.
// 25 Dec 2026, 4323A: as the shell it stands with Roda's name on the theme's colour, which covers every screen (StartCover).
// A window that comes up meanwhile ends it at once: a message of Roda's, a question from the watchdog or from Windows, a program.
using System;
using System.Diagnostics;
using System.Globalization;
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
        private const double WithName = 1.36, NameTop = 1.1, NameSize = 0.2, NameSpacing = 0.027;   // parts of the wheel's size
        private const int WS_POPUP = unchecked((int)0x80000000);
        private const int WS_EX_TOPMOST = 0x8, WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000;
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
            WindowsToSee windows = theme == null ? null : new WindowsToSee();
            string there = windows?.New(), end = "Roda was ready";
            // with a window there already (Roda started again among open programs) only the wheel, which hides nothing
            bool covers = theme != null && there == null;
            var (ground, text) = covers ? StartCover.Colours(theme, AppContext.BaseDirectory, RodaPaths.DataFolder) : default;
            using StartCover cover = covers ? new StartCover(ground) : null;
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
                void Frame()
                {
                    double now = clock.Elapsed.TotalMilliseconds;
                    if (windows != null)
                    {
                        string came = windows.New() ?? (now > longestMs ? "Roda was not ready in time" : null);
                        if (came != null)
                        {
                            end = came;
                            dispatcher.BeginInvokeShutdown(DispatcherPriority.Send);
                            return;
                        }
                    }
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
                            name.Opacity = 1 - Math.Clamp((now - ready) / 300, 0, 1);
                            cover.Opacity(name.Opacity);
                        }
                    }
                    using (var dc = visual.RenderOpen()) WheelArt.Draw(dc, side, shown, WheelArt.Amber, WheelArt.Gold);
                    visual.Opacity = fade;
                    if (fade <= 0) dispatcher.BeginInvokeShutdown(DispatcherPriority.Send);
                }

                var timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
                timer.Tick += (s, e) => Frame();
                timer.Start();
                Frame();
                if (visible) StartCover.ShowWindow(source.Handle, StartCover.SW_SHOWNOACTIVATE);
                Dispatcher.Run();
            }
            if (theme != null) ShellLogger.Info($"Start screen: {covered}, gone after {clock.ElapsedMilliseconds} ms: {end}");
        }

        /// <summary>Roda's name under a wheel of the size <paramref name="side"/>.</summary>
        internal static void DrawName(DrawingContext dc, double side, Brush colour)
        {
            var letters = Array.ConvertAll("RODA".ToCharArray(), c => new FormattedText(c.ToString(), CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight, new Typeface(RodaFonts.Text, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), side * NameSize, colour, 1));
            double width = (letters.Length - 1) * side * NameSpacing;
            foreach (var letter in letters) width += letter.Width;
            double x = (side - width) / 2;
            foreach (var letter in letters)
            {
                dc.DrawText(letter, new Point(x, side * NameTop));
                x += letter.Width + side * NameSpacing;
            }
        }
    }
}
