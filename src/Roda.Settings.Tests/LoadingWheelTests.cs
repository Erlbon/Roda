using System;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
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
    }
}
