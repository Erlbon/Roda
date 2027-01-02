using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Roda.Common;
using Roda.DynamicDesktop;
using Xunit;

namespace Roda.Settings.Tests
{
    /// <summary>Card 2833 (B2): an icon that does not come in time costs only itself; the worker is replaced and the
    /// rest of the queue goes on, and a kind that missed twice gets the plain icon for the session.</summary>
    public class IconWorkTests
    {
        private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);

        [Fact]
        public async Task An_icon_that_comes_in_time_is_given_back()
        {
            var work = new IconWork(TimeSpan.FromSeconds(5));
            Assert.Equal("icon", await work.Run(".txt", () => "icon").WaitAsync(Wait));
            Assert.Equal(0, work.Abandoned);
        }

        [Fact]
        public async Task Icons_run_on_a_single_threaded_apartment()
        {
            var work = new IconWork(TimeSpan.FromSeconds(5));
            string apartment = await work.Run(".txt", () => Thread.CurrentThread.GetApartmentState().ToString()).WaitAsync(Wait);
            Assert.Equal("STA", apartment);
        }

        [Fact]
        public async Task A_hung_icon_gives_null_and_the_queue_behind_it_goes_on()
        {
            var work = new IconWork(TimeSpan.FromMilliseconds(200));
            using var release = new ManualResetEventSlim(false);
            Task<string> hung = work.Run(".bad", () => { release.Wait(); return "late"; });
            Task<string> next = work.Run(".txt", () => "next");

            Assert.Null(await hung.WaitAsync(Wait));
            Assert.Equal("next", await next.WaitAsync(Wait));
            Assert.Equal(1, work.Abandoned);
            release.Set();
        }

        [Fact]
        public async Task A_kind_that_missed_twice_is_given_up_and_not_asked_again()
        {
            var work = new IconWork(TimeSpan.FromSeconds(5));
            Assert.Null(await work.Run<string>(".bad", () => throw new InvalidOperationException("handler")).WaitAsync(Wait));
            Assert.False(work.GivenUp(".bad"));
            Assert.Null(await work.Run<string>(".bad", () => throw new InvalidOperationException("handler")).WaitAsync(Wait));
            Assert.True(work.GivenUp(".bad"));

            bool asked = false;
            Assert.Null(await work.Run(".bad", () => { asked = true; return "x"; }).WaitAsync(Wait));
            Assert.False(asked);
            Assert.Equal("ok", await work.Run(".txt", () => "ok").WaitAsync(Wait));
        }

        [Fact]
        public async Task No_icon_from_the_handler_is_not_a_miss()
        {
            var work = new IconWork(TimeSpan.FromSeconds(5));
            for (int i = 0; i < 3; i++) Assert.Null(await work.Run<string>(".none", () => null).WaitAsync(Wait));
            Assert.False(work.GivenUp(".none"));
        }

        [Theory]
        [InlineData(@"C:\a\b.txt", false, ".txt")]
        [InlineData(@"C:\a\B.TXT", false, ".txt")]
        [InlineData(@"C:\a\b.exe", false, @".exe@c:\")]
        [InlineData(@"D:\a\b.lnk", false, @".lnk@d:\")]
        [InlineData(@"\\server\share\b.txt", false, @".txt@\\server\share")]
        [InlineData(@"C:\a\b", true, @"folder@c:\")]
        [InlineData("", false, "")]
        public void Kinds_keep_one_dead_share_from_costing_every_shortcut(string path, bool folder, string kind)
        {
            Assert.Equal(kind, IconWork.KindOf(path, folder));
        }
    }

    /// <summary>Card 2833 (B5): the Places folders are asked on their own threads; one that does not answer in time
    /// leaves only its own slot empty.</summary>
    public class StaWorkTests
    {
        [Fact]
        public async Task Answers_come_back_in_order_and_slow_or_failing_ones_are_unanswered()
        {
            using var release = new ManualResetEventSlim(false);
            var work = new List<Func<string>>
            {
                () => Thread.CurrentThread.GetApartmentState().ToString(),
                () => { release.Wait(); return "late"; },
                () => throw new InvalidOperationException("no folder"),
                () => null,
            };
            var started = DateTime.UtcNow;
            StaAnswer<string>[] answers = await StaWork.All(work, TimeSpan.FromMilliseconds(300));
            release.Set();

            Assert.True(DateTime.UtcNow - started < TimeSpan.FromSeconds(5));
            Assert.Equal(4, answers.Length);
            Assert.True(answers[0].Answered);
            Assert.Equal("STA", answers[0].Value);
            Assert.False(answers[1].Answered);
            Assert.False(answers[2].Answered);
            Assert.True(answers[3].Answered);
            Assert.Null(answers[3].Value);
        }

        [Fact]
        public async Task A_piece_that_throws_is_not_left_to_the_unobserved_exception_handler()
        {
            var unobserved = new List<Exception>();
            void Collect(object s, UnobservedTaskExceptionEventArgs e) => unobserved.Add(e.Exception);
            TaskScheduler.UnobservedTaskException += Collect;
            try
            {
                await StaWork.All(new List<Func<string>> { () => throw new InvalidOperationException("no folder") }, TimeSpan.FromSeconds(5));
                for (int i = 0; i < 3; i++)
                {
                    GC.Collect();
                    GC.WaitForPendingFinalizers();
                }
            }
            finally { TaskScheduler.UnobservedTaskException -= Collect; }

            Assert.Empty(unobserved);
        }

        [Fact]
        public async Task When_all_answer_it_does_not_wait_for_the_limit()
        {
            // no clock: on a busy PC the test itself can wait many seconds for a free thread
            StaAnswer<int>[] answers = await StaWork.All(new List<Func<int>> { () => 1, () => 2 }, Timeout.InfiniteTimeSpan).WaitAsync(TimeSpan.FromMinutes(2));
            Assert.Equal(new[] { 1, 2 }, new[] { answers[0].Value, answers[1].Value });
        }

        [Theory]
        [InlineData(@"C:\Users\a\Music", "Music")]
        [InlineData(@"\\server\share\", "share")]
        [InlineData(@"C:\", @"C:\")]
        [InlineData("::{20D04FE0-3AEA-1069-A2D8-08002B30309D}", "::{20D04FE0-3AEA-1069-A2D8-08002B30309D}")]
        [InlineData("", "")]
        public void A_folder_that_did_not_answer_is_shown_under_its_last_part(string path, string name)
        {
            Assert.Equal(name, PathNames.LastPart(path));
        }
    }

    /// <summary>2 Jan 2027: a program's name is read from its file, which can lie on a drive that does not answer. The
    /// caller then goes on without the name, and gets it once the drive has answered.</summary>
    public class ProgramNameTests
    {
        [Fact]
        public void A_name_does_not_wait_for_a_drive_that_does_not_answer()
        {
            string exe = Path.Combine(Path.GetTempPath(), $"roda-slow-{Guid.NewGuid():N}", "slow.exe");
            using var drive = new ManualResetEventSlim(false);
            int reads = 0;
            Func<string, string> real = ProgramNames.ReadDescription;
            ProgramNames.ReadDescription = file => { Interlocked.Increment(ref reads); drive.Wait(); return "Slow Program"; };
            try
            {
                Assert.Null(ProgramNames.Resolve(IntPtr.Zero, exe));   // waited a short while, then went on
                Assert.Null(ProgramNames.Resolve(IntPtr.Zero, exe));   // still out: no second read beside the first
                Assert.True(Volatile.Read(ref reads) <= 1);
                drive.Set();
                Assert.True(SpinWait.SpinUntil(() => ProgramNames.Resolve(IntPtr.Zero, exe) != null, TimeSpan.FromMinutes(2)), "the name never came");
                Assert.Equal("Slow Program", ProgramNames.Resolve(IntPtr.Zero, exe));
                Assert.Equal(1, Volatile.Read(ref reads));
            }
            finally
            {
                drive.Set();
                ProgramNames.ReadDescription = real;
            }
        }

        [Fact]
        public void A_tasks_name_does_not_wait_for_a_drive_that_does_not_answer()
        {
            string exe = Path.Combine(Path.GetTempPath(), $"roda-slow-{Guid.NewGuid():N}", "task.exe");
            using var drive = new ManualResetEventSlim(false);
            int reads = 0;
            Func<string, string> real = ProgramNames.ReadDescription;
            ProgramNames.ReadDescription = file => { Interlocked.Increment(ref reads); drive.Wait(); return "Slow Task"; };
            try
            {
                Assert.Null(ProgramNames.OfTask(0, exe));   // the Tasks window then shows the task's own name
                Assert.Null(ProgramNames.OfTask(0, exe));   // asked again at the next reading: no second read beside the first
                Assert.True(Volatile.Read(ref reads) <= 1);
                drive.Set();
                Assert.True(SpinWait.SpinUntil(() => ProgramNames.OfTask(0, exe) != null, TimeSpan.FromMinutes(2)), "the name never came");
            }
            finally
            {
                drive.Set();
                ProgramNames.ReadDescription = real;
            }
        }
    }

    /// <summary>Card 2833 (B7): a wallpaper is decoded no larger than the screen needs.</summary>
    public class WallpaperDecodeTests
    {
        [Theory]
        [InlineData(8000, 6000, 1920, 1080, true, 1920)]   // scale 0.24 (the width decides): 1920 x 1440
        [InlineData(1920, 1080, 1920, 1080, true, 0)]      // already the right size
        [InlineData(1280, 720, 1920, 1080, true, 0)]       // smaller: never scaled up at decode
        [InlineData(8000, 6000, 1920, 1080, false, 0)]     // centre and tile show it at its own size
        [InlineData(0, 0, 1920, 1080, true, 0)]            // size unknown
        [InlineData(10000, 1000, 3840, 1080, true, 0)]     // a wide strip is shorter than the screen: decoded whole
        [InlineData(6000, 8000, 1920, 1080, true, 1920)]   // upright: the width decides too, 1920 x 2560
        public void Decode_width_covers_the_screen(int iw, int ih, int sw, int sh, bool scaled, int width)
        {
            Assert.Equal(width, WallpaperDecode.Width(iw, ih, sw, sh, scaled));
        }

        [Fact]
        public void The_decoded_picture_still_covers_the_screen()
        {
            int w = WallpaperDecode.Width(8000, 6000, 1920, 1080, true);
            Assert.True(w >= 1920);
            Assert.True(6000.0 * w / 8000 >= 1080);
        }

        /// <summary>Ianitor redraws its picture under the same file name when the PC gets an address.</summary>
        [Fact]
        public void A_picture_saved_again_under_the_same_name_is_read_again()
        {
            string file = Path.Combine(Path.GetTempPath(), $"roda-wallpaper-{Guid.NewGuid():N}.bmp");
            try
            {
                Save(file, Colors.Red);
                BitmapImage shown = Desktop.DecodeWallpaper(new Uri(file), true, new System.Drawing.Size(32, 32));
                Save(file, Colors.Blue);
                Assert.Equal(Colors.Blue, FirstPixel(Desktop.DecodeWallpaper(new Uri(file), true, new System.Drawing.Size(32, 32))));
                Assert.Equal(Colors.Red, FirstPixel(shown));   // the picture on the desktop is still in memory here
            }
            finally { File.Delete(file); }
        }

        private static void Save(string file, Color color)
        {
            var pixels = new byte[64 * 64 * 4];
            for (int i = 0; i < pixels.Length; i += 4) (pixels[i], pixels[i + 1], pixels[i + 2]) = (color.B, color.G, color.R);
            var encoder = new BmpBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(64, 64, 96, 96, PixelFormats.Bgr32, null, pixels, 64 * 4)));
            using var stream = File.Create(file);
            encoder.Save(stream);
        }

        private static Color FirstPixel(BitmapSource picture)
        {
            var pixel = new byte[4];
            new FormatConvertedBitmap(picture, PixelFormats.Bgr32, null, 0).CopyPixels(new Int32Rect(0, 0, 1, 1), pixel, 4, 0);
            return Color.FromRgb(pixel[2], pixel[1], pixel[0]);
        }
    }
}
