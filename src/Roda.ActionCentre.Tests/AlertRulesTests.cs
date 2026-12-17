using Xunit;

namespace Roda.ActionCentre.Tests
{
    public class AlertRulesTests
    {
        private const long GB = 1024L * 1024 * 1024;

        // --- disk (1769) ---
        [Theory]
        [InlineData(100, null)]     // 100 % free
        [InlineData(10, null)]      // exactly 10 % free: not under 10
        [InlineData(9.9, AlertColour.Yellow)]
        [InlineData(5, AlertColour.Yellow)]   // exactly 5 %: not under 5
        [InlineData(4.9, AlertColour.Red)]
        [InlineData(0, AlertColour.Red)]
        public void Disk_colourByFreePercent(double freePercent, object expected)
        {
            long total = 1000 * GB;
            long free = (long)(total * freePercent / 100.0);
            Alert a = AlertRules.Disk(@"C:\", free, total);
            if (expected == null) Assert.Null(a);
            else Assert.Equal((AlertColour)expected, a.Colour);
        }

        [Fact]
        public void Disk_redIsUrgentAndMayToast_yellowIsNeither()
        {
            Alert red = AlertRules.Disk(@"D:\", 4 * GB, 100 * GB);
            Assert.Equal(AlertUrgency.Urgent, red.Urgency);
            Assert.True(red.MayToastOverFullscreen);
            Alert yellow = AlertRules.Disk(@"D:\", 8 * GB, 100 * GB);
            Assert.Equal(AlertUrgency.Normal, yellow.Urgency);
            Assert.False(yellow.MayToastOverFullscreen);
            Assert.Equal("disk:D:", red.Key);
            Assert.Equal(red.Key, yellow.Key);   // yellow -> red replaces the alert
        }

        [Fact]
        public void Disk_zeroSizedDrive_noAlert() => Assert.Null(AlertRules.Disk(@"E:\", 0, 0));

        // --- CPU (1770) ---
        [Theory]
        [InlineData(40, null)]
        [InlineData(70, null)]
        [InlineData(70.4, null)]               // rounds to 70: green
        [InlineData(70.5, AlertColour.Yellow)] // rounds to 71
        [InlineData(71, AlertColour.Yellow)]
        [InlineData(84, AlertColour.Yellow)]
        [InlineData(84.4, AlertColour.Yellow)]
        [InlineData(84.5, AlertColour.Red)]    // rounds to 85
        [InlineData(85, AlertColour.Red)]
        [InlineData(100, AlertColour.Red)]
        public void Cpu_colourByDegrees(double c, object expected)
        {
            Alert a = AlertRules.CpuTemperature(c);
            if (expected == null) Assert.Null(a);
            else Assert.Equal((AlertColour)expected, a.Colour);
        }

        [Fact]
        public void Cpu_redIsUrgentAndMayToast()
        {
            Alert a = AlertRules.CpuTemperature(90);
            Assert.Equal(AlertUrgency.Urgent, a.Urgency);
            Assert.True(a.MayToastOverFullscreen);
            Assert.Equal(AlertUrgency.Normal, AlertRules.CpuTemperature(75).Urgency);
        }

        // --- Windows Update (1771) ---
        [Fact]
        public void Update_colours_failedWins_thenRestart_thenWaiting()
        {
            Assert.Null(AlertRules.WindowsUpdate(new UpdateFacts()));
            Assert.Equal(AlertColour.Yellow, AlertRules.WindowsUpdate(new UpdateFacts { WaitingCount = 3 }).Colour);
            Assert.Equal(AlertColour.Blue, AlertRules.WindowsUpdate(new UpdateFacts { WaitingCount = 3, RebootRequired = true }).Colour);
            Assert.Equal(AlertColour.Red, AlertRules.WindowsUpdate(new UpdateFacts { WaitingCount = 3, RebootRequired = true, FailedTitle = "KB1" }).Colour);
        }

        [Fact]
        public void Update_neverUrgent_neverToastsOverFullscreen()
        {
            foreach (var f in new[]
            {
                new UpdateFacts { FailedTitle = "KB1" },
                new UpdateFacts { RebootRequired = true },
                new UpdateFacts { WaitingCount = 1 }
            })
            {
                Alert a = AlertRules.WindowsUpdate(f);
                Assert.Equal(AlertUrgency.Normal, a.Urgency);
                Assert.False(a.MayToastOverFullscreen);
                Assert.Equal("windows-update", a.Key);
            }
        }

        // --- the gate ---
        [Fact]
        public void LevelTracker_postsOnChangeOnly_andAgainAfterRecovery()
        {
            var t = new LevelTracker();
            Alert y = AlertRules.Disk(@"C:\", 8 * GB, 100 * GB);
            Alert r = AlertRules.Disk(@"C:\", 2 * GB, 100 * GB);

            Assert.True(t.ShouldPost("disk:C:", y));
            Assert.False(t.ShouldPost("disk:C:", AlertRules.Disk(@"C:\", 7 * GB, 100 * GB)));   // same colour again: no
            Assert.True(t.ShouldPost("disk:C:", r));                                           // worse: yes
            Assert.False(t.ShouldPost("disk:C:", null));                                       // recovered: forget
            Assert.True(t.ShouldPost("disk:C:", y));                                           // dropped again: yes
        }

        [Fact]
        public void LevelTracker_postsAgainWhenTheDetailChanges_forAKeyThatPassesOne()
        {
            var t = new LevelTracker();
            Alert a = AlertRules.WindowsUpdate(new UpdateFacts { FailedTitle = "Update A" });
            Alert b = AlertRules.WindowsUpdate(new UpdateFacts { FailedTitle = "Update B" });

            Assert.True(t.ShouldPost("windows-update", a, "Update A"));
            Assert.False(t.ShouldPost("windows-update", a, "Update A"));
            Assert.True(t.ShouldPost("windows-update", b, "Update B"));   // a different update failed, same colour
        }
    }
}
