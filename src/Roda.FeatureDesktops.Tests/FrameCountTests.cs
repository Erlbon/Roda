// Roda addition (28 Dec 2026, card 4250B): PresentMon's lines are counted per second, only while the game is in front.
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using Roda.Common.Spokes;
using Roda.FeatureDesktops.Games;
using Xunit;

namespace Roda.FeatureDesktops.Tests
{
    public class FrameCountTests
    {
        // the column names as PresentMon 2.6.1 wrote them in the VM on 28 Dec 2026
        private const string Names = "Application,ProcessID,SwapChainAddress,PresentRuntime,SyncInterval,PresentFlags,TimeInMs,MsBetweenSimulationStart,MsBetweenPresents";

        private static void Second(FrameCount count, int second, int frames, bool inFront = true, string chain = "0x1")
        {
            for (int i = 0; i < frames; i++)
                count.Line("a, b.exe,42," + chain + ",DXGI,0,0," + (second * 1000 + i * 1000.0 / frames).ToString("F4", CultureInfo.InvariantCulture) + ",NA,16.6", inFront);
        }

        [Fact]
        public void A_play_has_its_average_and_the_lowest_of_the_whole_seconds_in_front()
        {
            var count = new FrameCount();
            count.Line(Names, true);
            Second(count, 0, 7);                                // the trace began inside this second
            for (int s = 1; s <= 80; s++) Second(count, s, s == 40 ? 30 : 60);
            Second(count, 10, 5, chain: "0x2");                 // a second, slower picture of the same program
            for (int s = 81; s <= 90; s++) Second(count, s, 10, inFront: false);
            for (int s = 95; s <= 99; s++) Second(count, s, 60);   // after a pause without frames

            Assert.Equal(60, count.Now());
            FrameRun run = count.Result(DateTime.UtcNow);
            Assert.Equal(30, run.Lowest);
            Assert.Equal(60, run.Average);                      // 81 seconds of 60 and one of 30
        }

        [Fact]
        public void One_loading_screen_in_a_long_play_is_not_the_lowest()
        {
            var count = new FrameCount();
            count.Line(Names, true);
            for (int s = 0; s <= 400; s++) Second(count, s, s == 200 ? 1 : s % 10 == 0 ? 45 : 60);
            Assert.Equal(45, count.Result(DateTime.UtcNow).Lowest);
        }

        [Fact]
        public void Less_than_a_minute_says_nothing()
        {
            var count = new FrameCount();
            count.Line(Names, true);
            for (int s = 0; s < 50; s++) Second(count, s, 60);
            Assert.Null(count.Result(DateTime.UtcNow));
        }

        [Fact]
        public void The_play_that_started_last_is_kept_and_survives_a_save()
        {
            string file = Path.Combine(Path.GetTempPath(), "roda-frames-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                DateTime launcher = new DateTime(2026, 12, 28, 10, 0, 0, DateTimeKind.Utc);
                FrameRuns runs = FrameRuns.Load(file);
                runs.Add("steam:1", new FrameRun(launcher.AddMinutes(1), 90, 60));
                runs.Add("steam:1", new FrameRun(launcher, 30, 30));   // the launcher ends after its game
                runs.Save(file);
                Assert.Equal(new FrameRun(launcher.AddMinutes(1), 90, 60), FrameRuns.Load(file).Of("steam:1"));
            }
            finally { File.Delete(file); }
        }

        [Fact]
        public void The_part_in_the_list_is_the_file_Roda_starts() =>
            Assert.Equal(FeatureDesktopHost.PresentMonFile, SpokeList.BuiltInList().Single(p => p.Id == FeatureDesktopHost.PresentMonPart).Check);
    }
}
