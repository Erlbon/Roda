using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Roda.Common.Loading;
using Roda.Common.Logging;
using Xunit;

namespace Roda.Settings.Tests
{
    // Roda addition (11 Dec 2026): the loading wheel. Nothing here shows on the screen: the drawings go to pictures in
    // memory, and the start screen is put far outside the screen.
    public class LoadingWheelTests
    {
        private static void OnSta(Action act)
        {
            Exception failed = null;
            var thread = new Thread(() => { try { act(); } catch (Exception ex) { failed = ex; } });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            Assert.True(thread.Join(30000), "hung");
            if (failed != null) throw new Exception(failed.Message, failed);
        }

        private static RenderTargetBitmap Picture(double sweep, int size = 200)
        {
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen()) WheelArt.Draw(dc, size, sweep, WheelArt.Amber, WheelArt.Gold);
            var picture = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
            picture.Render(visual);
            return picture;
        }

        private static byte Alpha(BitmapSource picture, double degrees)
        {
            double a = degrees * Math.PI / 180;   // on the rim's middle, clockwise from 3 o'clock
            double r = picture.PixelWidth / 2.0 * 31 / 34.5;
            var pixel = new byte[4];
            picture.CopyPixels(new Int32Rect((int)(picture.PixelWidth / 2.0 + r * Math.Cos(a)), (int)(picture.PixelHeight / 2.0 + r * Math.Sin(a)), 1, 1), pixel, 4, 0);
            return pixel[3];
        }

        /// <summary>2698A: an idle Roda drew 20 times a second for a blink that was over.</summary>
        [Fact]
        public void A_blink_that_was_taken_off_draws_no_more() => OnSta(() =>
        {
            int drawings = 0;
            var light = new System.Windows.Shapes.Ellipse { Width = 4, Height = 4, Fill = Brushes.Red };
            using var source = NeverShown(light);
            Dispatcher.CurrentDispatcher.Hooks.OperationCompleted += (s, e) => { if (e.Operation.Priority == DispatcherPriority.Render) drawings++; };
            var blink = new System.Windows.Media.Animation.DoubleAnimation(1, 0, TimeSpan.FromSeconds(1)) { RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever };
            object clock = null;
            blink.CurrentTimeInvalidated += (s, e) => clock = s;   // held, so that a garbage collection does not end it for us
            Roda.Common.EndlessAnimation.Run(light, UIElement.OpacityProperty, blink);
            var lit = System.Diagnostics.Stopwatch.StartNew();
            while (drawings < 6 && lit.ElapsedMilliseconds < 15000) Wait(100);   // slower on a busy PC
            Assert.True(drawings >= 6, $"{drawings} while it blinked");
            int aSecondOrMore = Math.Max(1000, (int)lit.ElapsedMilliseconds);
            Roda.Common.EndlessAnimation.Run(light, UIElement.OpacityProperty, null);
            Wait(300);
            drawings = 0;
            Wait(aSecondOrMore);
            Assert.True(drawings <= 1, $"{drawings} after it was taken off");
            Assert.Equal(1.0, light.Opacity);
            GC.KeepAlive(clock);
        });

        [Fact]
        public void Two_lights_with_the_same_blink_blink_in_step_and_one_goes_on_when_the_other_is_put_out() => OnSta(() =>
        {
            var clocks = new HashSet<object>();
            var blink = new System.Windows.Media.Animation.DoubleAnimation(1, 0, TimeSpan.FromSeconds(1)) { RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever };
            blink.CurrentTimeInvalidated += (s, e) => clocks.Add(s);
            var sent = new System.Windows.Shapes.Ellipse { Width = 4, Height = 4, Fill = Brushes.Red };
            var received = new System.Windows.Shapes.Ellipse { Width = 4, Height = 4, Fill = Brushes.Red };
            using var source = NeverShown(new System.Windows.Controls.StackPanel { Children = { sent, received } });
            void Until(Func<bool> so) { var asked = System.Diagnostics.Stopwatch.StartNew(); while (!so() && asked.ElapsedMilliseconds < 15000) Wait(50); Assert.True(so()); }
            void Blink(UIElement light, bool on) => Roda.Common.EndlessAnimation.Run(light, UIElement.OpacityProperty, on ? blink : null);

            Blink(sent, true);
            Until(() => sent.Opacity < 0.9);
            Blink(received, true);
            Until(() => received.Opacity < 0.9);
            Assert.Single(clocks);
            Assert.Equal(sent.Opacity, received.Opacity);

            Blink(sent, false);
            Assert.Equal(1.0, sent.Opacity);
            double then = received.Opacity;
            Until(() => received.Opacity != then);
            Blink(received, false);
        });

        private static System.Windows.Interop.HwndSource NeverShown(Visual root) =>
            new System.Windows.Interop.HwndSource(new System.Windows.Interop.HwndSourceParameters("", 40, 40) { WindowStyle = unchecked((int)0x80000000) }) { RootVisual = root };   // a popup

        private static void Wait(int ms)
        {
            var frame = new DispatcherFrame();
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
            timer.Tick += (s, e) => { timer.Stop(); frame.Continue = false; };
            timer.Start();
            Dispatcher.PushFrame(frame);
        }

        [Fact]
        public void The_sweep_goes_clockwise_from_three_oclock() => OnSta(() =>
        {
            var half = Picture(0.5);
            Assert.True(Alpha(half, 90) > 250, "6 o'clock is drawn at half way");
            Assert.True(Alpha(half, 270) < 60, "12 o'clock is still a ghost at half way");
            var more = Picture(0.8);
            Assert.True(Alpha(more, 270) > 250);
            Assert.True(Alpha(more, 330) < 60);
            foreach (int d in new[] { 10, 90, 180, 270, 350 }) Assert.True(Alpha(Picture(1), d) > 250);

            string save = Environment.GetEnvironmentVariable("RODA_WHEEL_PICTURES");
            if (string.IsNullOrEmpty(save)) return;
            var sheet = new DrawingVisual();
            using (var dc = sheet.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0x17, 0x1C, 0x27)), null, new Rect(0, 0, 900, 220));
                dc.DrawRectangle(Brushes.White, null, new Rect(900, 0, 300, 220));
                double x = 10;
                foreach (var (s, z) in new[] { (0.1, 200), (0.4, 200), (0.75, 200), (1.0, 200), (1.0, 32), (1.0, 16), (0.75, 200), (1.0, 32), (1.0, 16) })
                {
                    if (x > 850 && x < 900) x = 910;
                    dc.PushTransform(new TranslateTransform(x, 10));
                    WheelArt.Draw(dc, z, s, WheelArt.Amber, WheelArt.Gold);
                    dc.Pop();
                    x += z + 10;
                }
            }
            var picture = new RenderTargetBitmap(1200, 220, 96, 96, PixelFormats.Pbgra32);
            picture.Render(sheet);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(picture));
            using (var file = File.Create(save)) png.Save(file);
        });

        [Fact]
        public void The_cover_has_the_colours_of_the_themes_file()
        {
            string roda = BarLookTests.SrcPath("Roda");
            Assert.Equal((Color.FromRgb(0xF5, 0xF6, 0xFA), Color.FromRgb(0x1D, 0x23, 0x30)), StartCover.Colours("Light", "no such folder", roda));
            Assert.Equal(StartCover.Colours("Default", roda), StartCover.Colours("Dark", roda));   // Dark's are the base layer's, which has no file of its own beside Roda
            Assert.Equal(StartCover.Colours("Dark", roda), StartCover.Colours("no such theme", roda));
        }

        [Fact]
        public void Progress_only_grows_and_reaches_one_with_the_last_lap()
        {
            int last = StartProgress.IndexOf(StartProgress.LastLap);
            double before = -1;
            for (int i = -1; i <= last; i++)
            {
                double at = StartProgress.At(i, 0), late = StartProgress.At(i, 60000);
                Assert.True(at > before, "lap " + i);
                Assert.True(late >= at);
                if (i < last) Assert.True(late < StartProgress.At(i + 1, 0));
                before = at;
            }
            Assert.Equal(1, StartProgress.At(last, 0));
            Assert.Equal(-1, StartProgress.IndexOf("no such lap"));
        }

        [Fact]
        public void The_rolling_wheel_draws_in_a_window() => OnSta(() =>
        {
            var wheel = new RodaWheel();
            Assert.Same(WheelArt.Amber, wheel.Brush);   // no theme here: the amber
            wheel.Measure(new Size(16, 16));
            wheel.Arrange(new Rect(0, 0, 16, 16));
            var picture = new RenderTargetBitmap(16, 16, 96, 96, PixelFormats.Pbgra32);
            picture.Render(wheel);
            Assert.True(Alpha(picture, 45) > 100);
        });
    }

    // StartupMarks is static and StartupMarksTests uses it too: the same class, so they run one after another
    public partial class StartupMarksTests
    {
        [Fact]
        public void The_start_screen_goes_away_by_itself_when_Roda_is_ready()
        {
            StartupMarks.Start();
            var thread = StartScreen.Show(0, 0, 200, visible: false);
            StartupMarks.Mark("host build");
            Thread.Sleep(700);
            Assert.True(thread.IsAlive, StartScreen.Failed?.ToString() ?? "ended too soon");
            StartupMarks.Mark(StartProgress.LastLap);
            StartupMarks.TakeDetail();
            Assert.True(thread.Join(10000), "still there after Roda was ready");
            Assert.Null(StartScreen.Failed);
        }

        // 4323A. On a desktop of its own, which is never the one shown: the windows are real and nobody sees them.
        [Fact]
        public void As_the_shell_it_covers_every_screen_until_something_asks() => OnHiddenDesktop(desktop =>
        {
            StartupMarks.Start();
            var start = StartHere(desktop, 20000, out var thread);
            IntPtr cover = CoverWithin(10000);
            Assert.NotEqual(IntPtr.Zero, cover);
            Assert.True(GetWindowRect(cover, out RECT at));
            Assert.Equal((GetSystemMetrics(76), GetSystemMetrics(77), GetSystemMetrics(78), GetSystemMetrics(79)), (at.Left, at.Top, at.Right - at.Left, at.Bottom - at.Top));

            IntPtr bar = Window("Static", WS_EX_TOOLWINDOW | WS_EX_TOPMOST);   // as Roda's bars
            Thread.Sleep(1000);
            Assert.True(thread.IsAlive, start()?.ToString() ?? "ended for a bar");
            var fromTheTop = new List<IntPtr>();
            EnumWindows((window, _) => { fromTheTop.Add(window); return true; }, IntPtr.Zero);
            Assert.Equal(new[] { WheelOf(cover), cover, bar }, fromTheTop.Where(w => w == cover || w == bar || w == WheelOf(cover)));
            var keyboard = new GUITHREADINFO { Size = Marshal.SizeOf<GUITHREADINFO>() };
            Assert.True(GetGUIThreadInfo(GetWindowThreadProcessId(cover, IntPtr.Zero), ref keyboard));
            Assert.Equal((IntPtr.Zero, IntPtr.Zero), (keyboard.Active, keyboard.Focus));

            var question = new Window { Width = 300, Height = 100, WindowStyle = WindowStyle.None, ShowInTaskbar = false };
            question.Show();
            Assert.True(thread.Join(3000), "still there over a question");
            Assert.Null(start());
            question.Close();
            DestroyWindow(bar);
        });

        [Fact]
        public void As_the_shell_it_goes_at_once_for_an_alert() => OnHiddenDesktop(desktop =>
        {
            StartupMarks.Start();
            var start = StartHere(desktop, 20000, out var thread);
            Assert.NotEqual(IntPtr.Zero, CoverWithin(10000));
            StartScreen.EndFor("ToastWindow");
            Assert.True(thread.Join(3000), "still there over an alert");
            Assert.Null(start());
        });

        // the start screen's other window; its class has a name of WPF's own making
        private static IntPtr WheelOf(IntPtr cover)
        {
            IntPtr wheel = FindWindowW(null, "Roda start");
            return wheel != cover ? wheel : FindWindowExW(IntPtr.Zero, cover, null, "Roda start");
        }

        [Fact]
        public void As_the_shell_it_goes_in_time_when_Roda_hangs_and_covers_no_window_that_was_there() => OnHiddenDesktop(desktop =>
        {
            StartupMarks.Start();
            StartHere(desktop, 1500, out var hung);
            Assert.NotEqual(IntPtr.Zero, CoverWithin(10000));
            Assert.True(hung.Join(5000), "still there after its time");

            IntPtr program = Window("Static", WS_EX_APPWINDOW);
            var start = StartHere(desktop, 1500, out var again);
            Assert.Equal(IntPtr.Zero, CoverWithin(1000));
            Assert.True(again.Join(10000));
            Assert.Null(start());
            DestroyWindow(program);
        });

        [Fact]
        public void As_the_shell_its_colour_goes_in_time_when_its_own_thread_hangs() => OnHiddenDesktop(desktop =>
        {
            Assert.InRange(StartScreen.LongestMs, 1, 20000);
            StartupMarks.Start();
            StartHere(desktop, 4000, out var thread);
            IntPtr cover = CoverWithin(2000);
            Assert.NotEqual(IntPtr.Zero, cover);
            using var hangs = new ManualResetEvent(false);
            using var goOn = new ManualResetEvent(false);
            Dispatcher its;
            while ((its = Dispatcher.FromThread(thread)) == null) Thread.Sleep(10);
            its.BeginInvoke(() => { hangs.Set(); goOn.WaitOne(); });
            Assert.True(hangs.WaitOne(2000));
            Assert.Equal(255, Alpha(cover));
            Thread.Sleep(4500);
            byte after = Alpha(cover);
            goOn.Set();
            Assert.Equal(0, after);
            Assert.True(thread.Join(5000));
        });

        // 4410A 4411A
        [Fact]
        public void The_curtain_shows_the_wallpaper_over_what_is_there_and_opens_when_all_is_in_place() => OnHiddenDesktop(desktop =>
        {
            IntPtr program = Window("Static", WS_EX_APPWINDOW);
            ScreenCurtain curtain = CurtainHere(desktop, 20000, out var thread, out var end);
            IntPtr cover = CurtainWithin(10000);
            Assert.True(cover != IntPtr.Zero, end());
            ScreenNow main = ScreenNow.All()[0];
            IntPtr dc = GetDC(cover);
            Assert.Equal(0x3080C0, GetPixel(dc, main.Bounds.Width / 4, main.Bounds.Height / 4));   // the wallpaper's colour, as Windows writes it
            ReleaseDC(cover, dc);
            ShowWindow(program, 0);
            ShowWindow(program, 4);   // as when Windows moves it
            Thread.Sleep(500);
            Assert.True(thread.IsAlive, end());

            curtain.Ready();
            Assert.True(thread.Join(3000), "did not open");
            Assert.EndsWith("all was in place", end());
            DestroyWindow(program);
        });

        [Fact]
        public void The_curtain_goes_at_once_for_a_question_or_an_alert_and_in_time_when_Roda_hangs() => OnHiddenDesktop(desktop =>
        {
            CurtainHere(desktop, 20000, out var thread, out var end);
            Assert.True(CurtainWithin(10000) != IntPtr.Zero, end());
            IntPtr question = Window("Static", WS_EX_APPWINDOW);
            Assert.True(thread.Join(3000), "still there over a question");
            DestroyWindow(question);

            CurtainHere(desktop, 20000, out thread, out end);
            Assert.True(CurtainWithin(10000) != IntPtr.Zero, end());
            StartScreen.EndFor("ToastWindow");
            Assert.True(thread.Join(3000), "still there over an alert");

            Assert.InRange(ScreenCurtain.LongestMs, 1, 3000);
            CurtainHere(desktop, 2000, out thread, out end);
            Assert.True(thread.Join(12000), "still there after its time");
            Assert.EndsWith("not ready in time", end());
        });

        private static ScreenCurtain CurtainHere(IntPtr desktop, int longestMs, out Thread thread, out Func<string> end)
        {
            var wallpaper = new SolidColorBrush(Color.FromRgb(0xC0, 0x80, 0x30));
            wallpaper.Freeze();
            var curtain = new ScreenCurtain(() => wallpaper, ScreenNow.All(), longestMs);
            string ended = null;
            thread = StartOn(desktop, () =>
            {
                try { ended = curtain.Run(); }
                catch (Exception ex) { ended = ex.ToString(); }
            });
            end = () => ended;
            return curtain;
        }

        private static IntPtr CurtainWithin(int ms)
        {
            IntPtr cover = IntPtr.Zero;
            for (var clock = Stopwatch.StartNew(); cover == IntPtr.Zero && clock.ElapsedMilliseconds < ms; Thread.Sleep(10))
                EnumWindows((window, _) =>
                {
                    var kind = new System.Text.StringBuilder(64);
                    GetClassNameW(window, kind, kind.Capacity);
                    if (kind.ToString().StartsWith("Roda curtain") && IsWindowVisible(window)) cover = window;
                    return cover == IntPtr.Zero;
                }, IntPtr.Zero);
            return cover;
        }

        [Fact]
        public void A_cover_opens_the_top_bar_from_its_middle_then_the_sides_then_the_bottom_bar_and_the_programs_last()
        {
            var screen = new System.Drawing.Rectangle(1920, -100, 1000, 800);
            var work = System.Drawing.Rectangle.FromLTRB(1930, -70, 2860, 660);
            bool Covered(double ms, int x, int y) => StartCover.Covered(ms, screen, work).Any(r => r.Contains(screen.X + x, screen.Y + y));
            (int X, int Y) button = (500, 10), corner = (5, 10), rail = (970, 400), strip = (4, 400), barRight = (930, 790), barLeft = (20, 790), program = (500, 400);
            var all = new[] { button, corner, rail, strip, barRight, barLeft, program };

            Assert.All(all, p => Assert.True(Covered(0, p.X, p.Y)));
            var open = new List<(int, int)>();
            for (int ms = 0; ms <= StartCover.OpeningMs; ms += 5) open.AddRange(all.Where(p => !open.Contains(p) && !Covered(ms, p.X, p.Y)));
            Assert.Equal(new[] { button, corner, rail, strip, barRight, barLeft }, open);   // the programs fade
        }

        // 4412A
        [Fact]
        public void A_bar_slides_out_over_its_edge_before_it_goes_under_and_comes_in_the_same_way() => OnHiddenDesktop(desktop =>
        {
            foreach (bool seeThrough in new[] { true, false })
            {
                var bar = new Window { Width = 400, Height = 40, WindowStyle = WindowStyle.None, AllowsTransparency = seeThrough, ShowInTaskbar = false, ShowActivated = false };
                bar.Show();
                Pass(100);
                bool under = false;
                Roda.Common.AppBars.Slide(bar, ManagedShell.AppBar.AppBarEdge.Top, goes: true, then: () => under = true);
                var move = ((UIElement)VisualTreeHelper.GetChild(bar, 0)).RenderTransform as TranslateTransform;
                Assert.Equal(SystemParameters.ClientAreaAnimation, move != null);
                if (move != null)
                {
                    Assert.False(under);
                    Pass(600);
                    Assert.Equal(-bar.ActualHeight, move.Y);
                }
                Assert.True(under);
                Roda.Common.AppBars.Slide(bar, ManagedShell.AppBar.AppBarEdge.Top, goes: false);
                Pass(600);
                Assert.Equal(0, move?.Y ?? 0);
                IntPtr handle = new System.Windows.Interop.WindowInteropHelper(bar).Handle;
                Assert.Equal(0, GetWindowRgnBox(handle, out _));   // none: the whole bar shows
                bar.Close();
            }
        });

        private static void Pass(int milliseconds)
        {
            var frame = new DispatcherFrame();
            var end = new DispatcherTimer(TimeSpan.FromMilliseconds(milliseconds), DispatcherPriority.Normal, (s, e) => frame.Continue = false, Dispatcher.CurrentDispatcher);
            Dispatcher.PushFrame(frame);
            end.Stop();
        }

        private static byte Alpha(IntPtr window)
        {
            Assert.True(GetLayeredWindowAttributes(window, out _, out byte alpha, out _));
            return alpha;
        }

        private static Func<Exception> StartHere(IntPtr desktop, int longestMs, out Thread thread)
        {
            Exception failed = null;
            thread = StartOn(desktop, () =>
            {
                try { StartScreen.Run(0, 0, 200, true, "Light", longestMs); }
                catch (Exception ex) { failed = ex; }
            });
            return () => failed;
        }

        private static IntPtr CoverWithin(int ms)
        {
            IntPtr cover = IntPtr.Zero;
            for (var clock = Stopwatch.StartNew(); cover == IntPtr.Zero && clock.ElapsedMilliseconds < ms; Thread.Sleep(10))
                cover = FindWindowW("Roda start cover", null);
            return cover;
        }

        private static IntPtr Window(string kind, uint exStyle)
        {
            IntPtr window = CreateWindowExW(exStyle, kind, null, WS_POPUP | WS_VISIBLE, 0, 0, 300, 100, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
            Assert.NotEqual(IntPtr.Zero, window);
            return window;
        }

        // one for each test and each run, so that what a failed one leaves behind, or a run at the same time shows, is not in the next one's way
        internal static void OnHiddenDesktop(Action<IntPtr> act, [CallerMemberName] string name = null)
        {
            IntPtr desktop = CreateDesktopW(name + " " + Environment.ProcessId, IntPtr.Zero, IntPtr.Zero, 0, GENERIC_ALL, IntPtr.Zero);
            Assert.NotEqual(IntPtr.Zero, desktop);
            Exception failed = null;
            Thread thread = StartOn(desktop, () =>
            {
                try { act(desktop); }
                catch (Exception ex) { failed = ex; }
            });
            Assert.True(thread.Join(60000), "hung");
            if (failed != null) throw new Exception(failed.Message, failed);
        }

        private static Thread StartOn(IntPtr desktop, Action act)
        {
            const int ERROR_BUSY = 170;
            while (true)
            {
                int refused = 0;
                var tried = new ManualResetEvent(false);
                var thread = new Thread(() =>
                {
                    if (!SetThreadDesktop(desktop)) refused = Marshal.GetLastWin32Error();
                    tried.Set();
                    if (refused == 0) act();
                    // COM keeps a window on one such thread of the process, and a thread with a window cannot change its desktop.
                    // While this one lives (Join answers the window's messages, Sleep would not) the next one is not given it
                    else Thread.CurrentThread.Join(60000);
                }) { IsBackground = true };
                thread.SetApartmentState(ApartmentState.STA);
                thread.Start();
                tried.WaitOne();
                if (refused == 0) return thread;
                Assert.Equal(ERROR_BUSY, refused);
            }
        }

        [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)]
        private struct GUITHREADINFO { public int Size, Flags; public IntPtr Active, Focus, Capture, MenuOwner, MoveSize, Caret; public RECT CaretAt; }

        private const uint GENERIC_ALL = 0x10000000, WS_POPUP = 0x80000000, WS_VISIBLE = 0x10000000, WS_EX_TOPMOST = 8, WS_EX_TOOLWINDOW = 0x80, WS_EX_APPWINDOW = 0x40000;
        private delegate bool EnumWindowsProc(IntPtr window, IntPtr data);
        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr data);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindowExW(IntPtr parent, IntPtr after, string kind, string title);
        [DllImport("user32.dll")] private static extern bool GetLayeredWindowAttributes(IntPtr window, out int key, out byte alpha, out int flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr CreateDesktopW(string name, IntPtr device, IntPtr mode, int flags, uint access, IntPtr security);
        [DllImport("user32.dll", SetLastError = true)] private static extern bool SetThreadDesktop(IntPtr desktop);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindowW(string kind, string title);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out RECT rect);
        [DllImport("user32.dll")] private static extern int GetSystemMetrics(int index);
        [DllImport("user32.dll")] private static extern int GetWindowThreadProcessId(IntPtr window, IntPtr process);
        [DllImport("user32.dll")] private static extern bool GetGUIThreadInfo(int thread, ref GUITHREADINFO info);
        [DllImport("user32.dll")] private static extern bool DestroyWindow(IntPtr window);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr window, int how);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassNameW(IntPtr window, System.Text.StringBuilder name, int max);
        [DllImport("user32.dll")] private static extern int GetWindowRgnBox(IntPtr window, out RECT box);
        [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr window);
        [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr window, IntPtr dc);
        [DllImport("gdi32.dll")] private static extern int GetPixel(IntPtr dc, int x, int y);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr CreateWindowExW(uint exStyle, string kind, string title, uint style, int x, int y, int width, int height, IntPtr parent, IntPtr menu, IntPtr module, IntPtr data);
    }
}
