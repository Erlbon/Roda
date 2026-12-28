// Roda addition (28 Dec 2026, 4410A). Licensed under the Apache License 2.0, like the rest of this tree.
// While the screens change, the wallpaper alone stands over those that changed, in their new size, with a small rolling wheel, and
// what Windows and Roda move about meanwhile is not seen. Then it opens from the middle outwards (4411A, StartCover). It has a
// thread of its own, as the start screen: Roda's own is busy moving the bars.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ManagedShell.Common.Logging;
using Brush = System.Windows.Media.Brush;

namespace Roda.Common.Loading
{
    public sealed class ScreenCurtain
    {
        internal const int LongestMs = 3000;
        private const double PartOfScreen = 44 / 540.0;   // the wheel, of the screen's height

        private static Func<Brush> _wallpaper;
        private static List<ScreenNow> _known;
        private static ScreenCurtain _now;   // from the first message of a change until all is in place, also when it has gone before that
        private static int _count;

        /// <param name="wallpaper">What the desktop shows on the screens as they are now, one frozen brush over all of them, or null when it
        /// cannot be read in time. Called on the curtain's own thread.</param>
        public static void Start(Func<Brush> wallpaper)
        {
            _wallpaper = wallpaper;
            _known = ScreenNow.All();
            ScreenWait.Changing += OnChanging;
            ScreenWait.Done += OnDone;
        }

        private static void OnChanging()
        {
            List<ScreenNow> now = ScreenNow.All();
            if (now.Any(s => s.Name == "WinDisc")) return;   // a disconnected session's stand-in: nobody sees it
            List<ScreenNow> changed = now.Where(s => !_known.Any(s.IsAs) || _now?._screens.Any(c => c.Name == s.Name) == true).ToList();
            if (changed.Count == 0) return;
            if (_now != null)
            {
                if (changed.Count != _now._screens.Count || !changed.All(s => _now._screens.Any(s.IsAs))) _now._screens = changed;   // else only one more message of the same change
            }
            else (_now = new ScreenCurtain(_wallpaper, changed, LongestMs)).Begin();
        }

        private static void OnDone()
        {
            _known = ScreenNow.All();
            if (_now == null) return;
            _now._ready = true;
            _now = null;
        }

        private readonly Func<Brush> _picture;
        private readonly int _longestMs;
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private volatile List<ScreenNow> _screens;
        private volatile bool _ready;

        internal ScreenCurtain(Func<Brush> wallpaper, List<ScreenNow> screens, int longestMs)
        {
            _picture = wallpaper;
            _screens = screens;
            _longestMs = longestMs;
        }

        /// <summary>All is in place: the curtain opens.</summary>
        internal void Ready() => _ready = true;

        private void Begin()
        {
            OnThread("Roda curtain", () => ShellLogger.Info($"Curtain: {Run()}"),
                ex => ShellLogger.Warning("Curtain: " + ex));   // the change goes on without it
        }

        private static Thread OnThread(string name, Action act, Action<Exception> failed)
        {
            var thread = new Thread(() =>
            {
                try { act(); }
                catch (Exception ex) { failed(ex); }
                finally { Dispatcher.CurrentDispatcher.InvokeShutdown(); }   // WPF's own windows go with it
            }) { IsBackground = true, Name = name };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            return thread;
        }

        /// <summary>Until it has opened or something ends it; what that was, for the log.</summary>
        internal string Run()
        {
            StartScreen.Alert = null;
            var windows = new WindowsToSee(onlyNew: true);
            StartCover last = null;
            try
            {
                while (true)
                {
                    List<ScreenNow> screens = _screens;
                    if (FullScreenInFront(screens)) return "none, a full-screen program is in front";
                    Rectangle place = screens.Select(s => s.Bounds).Aggregate(Rectangle.Union);
                    if (_picture() is not { } picture) return "none, the wallpaper could not be read";
                    (IntPtr brush, bool light) = Paint(picture, screens, place);
                    var cover = new StartCover("Roda curtain " + Interlocked.Increment(ref _count), brush, place);
                    if (_ready && last == null || !ReferenceEquals(screens, _screens))   // too late to hide anything, or the screens are others already
                    {
                        cover.Dispose();
                        if (_ready && last == null) return $"none, all was in place after {_clock.ElapsedMilliseconds} ms";
                        continue;
                    }
                    cover.Open(0, screens);
                    long shown = _clock.ElapsedMilliseconds;
                    cover.Show();
                    if (last != null) DwmFlush();   // the new one is on the screen before the old one goes
                    last?.Dispose();
                    last = cover;
                    if (Stand(cover, screens, light, windows) is { } end)
                        return $"over {screens.Count} screens after {shown} ms, gone after {_clock.ElapsedMilliseconds} ms: {end}";
                }
            }
            finally { last?.Dispose(); }
        }

        /// <summary>Null when the screens changed again.</summary>
        private string Stand(StartCover cover, List<ScreenNow> screens, bool light, WindowsToSee windows)
        {
            // should this thread hang: Windows makes the cover clear without asking it
            using var guard = new System.Threading.Timer(_ => cover.Opacity(0), null, Math.Max(0, _longestMs - _clock.ElapsedMilliseconds) + 200, Timeout.Infinite);
            Rectangle main = Main(screens).Bounds;
            int size = (int)(main.Height * PartOfScreen);
            using var source = new HwndSource(new HwndSourceParameters("Roda curtain", size, size)
            {
                PositionX = main.X + (main.Width - size) / 2,
                PositionY = main.Y + (main.Height - size) / 2,
                WindowStyle = unchecked((int)0x80000000),   // WS_POPUP; made visible, WPF gives it the keyboard
                ExtendedWindowStyle = StartScreen.ExStyle,
                UsesPerPixelOpacity = true,
            });
            double side = size / source.CompositionTarget.TransformToDevice.M11;
            var turn = new RotateTransform(0, side / 2, side / 2);
            var wheel = new DrawingVisual { Transform = turn, Opacity = 0 };
            Brush ink = new SolidColorBrush(light ? System.Windows.Media.Color.FromRgb(0x2A, 0x33, 0x40) : System.Windows.Media.Color.FromRgb(0xF2, 0xF3, 0xF5));
            using (DrawingContext dc = wheel.RenderOpen()) WheelArt.Draw(dc, side, 1, ink, ink);
            source.RootVisual = wheel;

            bool animate = SystemParameters.ClientAreaAnimation;
            var loop = new DispatcherFrame();
            var timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
            string end = null;
            double since = _clock.Elapsed.TotalMilliseconds, opening = -1;
            void Look()
            {
                string came = windows.New(cover.Handle, source.Handle, out bool barOver) ?? StartScreen.Alert
                    ?? (FullScreenInFront(screens) ? "a full-screen program" : null)
                    ?? (opening < 0 && _clock.ElapsedMilliseconds > _longestMs ? "Roda was not ready in time" : null);
                if (came != null) End(came);
                else if (barOver) cover.ToTop(source.Handle);
            }
            void End(string why)
            {
                end ??= why;
                loop.Continue = false;
            }
            void Frame()
            {
                Look();
                double now = _clock.Elapsed.TotalMilliseconds;
                if (opening < 0 && !ReferenceEquals(screens, _screens)) loop.Continue = false;
                else if (opening < 0 && _ready)
                {
                    opening = now;
                    screens = Fresh(screens);
                    timer.Interval = TimeSpan.FromMilliseconds(15);
                }
                turn.Angle = now * 0.09;   // a turn in 4 s
                double seen = animate ? Math.Clamp((now - since - 120) / 140, 0, 1) : 1;
                if (opening >= 0)
                {
                    double at = animate ? now - opening : StartCover.OpeningMs;
                    seen *= 1 - Math.Clamp(at / 120, 0, 1);
                    cover.Open(at, screens);
                    if (at >= StartCover.OpeningMs) End("all was in place");
                }
                wheel.Opacity = seen;
            }
            timer.Tick += (s, e) => Frame();
            timer.Start();
            // a bar is put under the curtain as it shows or takes its place, not at the next frame, when it has been seen
            using var shows = new ObjectEvents(0x8002 /* show */, 0x800B /* moved */, (uint)Environment.ProcessId, false, (_, _) => Look());
            Frame();
            StartCover.ShowWindow(source.Handle, StartCover.SW_SHOWNOACTIVATE);
            Dispatcher.PushFrame(loop);
            timer.Stop();
            return end;
        }

        private static ScreenNow Main(List<ScreenNow> screens) => screens.FirstOrDefault(s => s.Bounds.Location.IsEmpty) ?? screens[0];

        // with the work areas the bars have left by now
        private static List<ScreenNow> Fresh(List<ScreenNow> screens)
        {
            List<ScreenNow> now = ScreenNow.All();
            return screens.Select(s => now.FirstOrDefault(s.IsAs) ?? s).ToList();
        }

        /// <summary>The screens' part of the wallpaper as a brush of Windows' own, and whether it is light where the wheel comes.</summary>
        internal static (IntPtr Brush, bool Light) Paint(Brush wallpaper, List<ScreenNow> screens, Rectangle place)
        {
            Rectangle all = System.Windows.Forms.SystemInformation.VirtualScreen;
            bool light = false;
            int stride = place.Width * 4;
            var form = new BITMAPINFOHEADER { Size = Marshal.SizeOf<BITMAPINFOHEADER>(), Width = place.Width, Height = -place.Height, Planes = 1, Bits = 32 };   // the first row on top
            IntPtr bitmap = CreateDIBSection(IntPtr.Zero, ref form, 0, out IntPtr pixels, IntPtr.Zero, 0);
            if (bitmap == IntPtr.Zero) throw new OutOfMemoryException($"no picture of {place}");

            // each on a thread of its own: WPF paints a screen in a tenth of a second or more. Not the pool's: WPF gives a thread that
            // paints a window, and a thread that stays and answers no messages holds up every program that sends one to all windows.
            Exception failed = null;
            List<Thread> painting = screens.Select(screen =>
            {
                Rectangle at = screen.Bounds;
                IntPtr into = pixels + (at.Y - place.Y) * stride + (at.X - place.X) * 4;
                bool main = screen == Main(screens);
                return OnThread("Roda curtain picture", () =>
                {
                    var visual = new DrawingVisual();
                    using (DrawingContext dc = visual.RenderOpen())
                    {
                        dc.PushTransform(new TranslateTransform(all.X - at.X, all.Y - at.Y));
                        if (wallpaper is DrawingBrush { Drawing: { } whole }) dc.DrawDrawing(whole);   // in the desktop's pixels already; as a brush it takes much longer
                        else dc.DrawRectangle(wallpaper, null, new Rect(0, 0, all.Width, all.Height));
                    }
                    var picture = new RenderTargetBitmap(at.Width, at.Height, 96, 96, PixelFormats.Pbgra32);
                    picture.Render(visual);
                    picture.CopyPixels(new Int32Rect(0, 0, at.Width, at.Height), into, stride * at.Height - (at.X - place.X) * 4, stride);
                    if (main) light = IsLight(picture);
                }, ex => failed = ex);
            }).ToList();
            try
            {
                painting.ForEach(t => t.Join());
                if (failed != null) throw new InvalidOperationException("the wallpaper could not be painted", failed);
                return (CreatePatternBrush(bitmap), light);   // a copy
            }
            finally { DeleteObject(bitmap); }
        }

        private static bool IsLight(BitmapSource picture)
        {
            int wheel = (int)(picture.PixelHeight * PartOfScreen);
            var middle = new CroppedBitmap(picture, new Int32Rect((picture.PixelWidth - wheel) / 2, (picture.PixelHeight - wheel) / 2, wheel, wheel));
            var small = new TransformedBitmap(middle, new ScaleTransform(8.0 / wheel, 8.0 / wheel));
            var pixels = new byte[small.PixelWidth * small.PixelHeight * 4];
            small.CopyPixels(pixels, small.PixelWidth * 4, 0);
            return pixels.Where((_, i) => i % 4 != 3).Average(b => b) > 150;
        }

        /// <summary>A game or a film: it changes the screen itself, and is not to be covered.</summary>
        private static bool FullScreenInFront(List<ScreenNow> screens)
        {
            IntPtr front = GetForegroundWindow();
            GetWindowThreadProcessId(front, out int process);
            if (process == Environment.ProcessId || !GetWindowRect(front, out RECT at) || !screens.Any(s => s.Bounds == Rectangle.FromLTRB(at.Left, at.Top, at.Right, at.Bottom))) return false;
            var kind = new StringBuilder(32);
            GetClassNameW(front, kind, kind.Capacity);
            return kind.ToString() is not ("Progman" or "WorkerW");   // Windows' desktop
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out RECT rect);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out int process);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassNameW(IntPtr window, StringBuilder name, int max);
        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAPINFOHEADER
        {
            public int Size, Width, Height;
            public short Planes, Bits;
            public int Compression, SizeImage, XPerMetre, YPerMetre, Used, Important;
        }

        [DllImport("dwmapi.dll")] private static extern int DwmFlush();
        [DllImport("gdi32.dll")] private static extern IntPtr CreateDIBSection(IntPtr dc, ref BITMAPINFOHEADER form, int usage, out IntPtr pixels, IntPtr section, int offset);
        [DllImport("gdi32.dll")] private static extern IntPtr CreatePatternBrush(IntPtr bitmap);
        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr thing);
    }

    /// <summary>A screen as Windows has it at this moment, on any thread; Windows Forms' list can be an old one.</summary>
    internal sealed record ScreenNow(string Name, Rectangle Bounds, Rectangle Work, double Scale)
    {
        /// <summary>The same screen, place, size and scale; the bars may have taken other room.</summary>
        internal bool IsAs(ScreenNow other) => (Name, Bounds, Scale) == (other.Name, other.Bounds, other.Scale);

        internal static List<ScreenNow> All()
        {
            var screens = new List<ScreenNow>();
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr monitor, IntPtr dc, IntPtr place, IntPtr data) =>
            {
                var info = new MONITORINFOEXW { Size = Marshal.SizeOf<MONITORINFOEXW>() };
                if (GetMonitorInfoW(monitor, ref info) && GetDpiForMonitor(monitor, 0, out uint dpi, out _) == 0)
                    screens.Add(new ScreenNow(info.Device, info.Bounds.Box, info.Work.Box, dpi / 96d));
                return true;
            }, IntPtr.Zero);
            return screens;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left, Top, Right, Bottom;
            public readonly Rectangle Box => Rectangle.FromLTRB(Left, Top, Right, Bottom);
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct MONITORINFOEXW
        {
            public int Size;
            public RECT Bounds, Work;
            public uint Flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device;
        }

        private delegate bool MonitorProc(IntPtr monitor, IntPtr dc, IntPtr place, IntPtr data);
        [DllImport("user32.dll")] private static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonitorProc callback, IntPtr data);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfoW(IntPtr monitor, ref MONITORINFOEXW info);
        [DllImport("shcore.dll")] private static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint x, out uint y);
    }
}
