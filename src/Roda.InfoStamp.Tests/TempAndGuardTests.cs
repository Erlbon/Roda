using System;
using System.IO;
using System.Linq;
using System.Text;
using Roda.InfoStamp;
using Xunit;

namespace Roda.InfoStamp.Tests
{
    /// <summary>2338B's temperature picking and HWiNFO's layout; 2325C's guard. Files only in each test's own temp folder.</summary>
    public class TempAndGuardTests
    {
        [Fact]
        public void Pick_prefers_the_named_reading_and_else_takes_the_highest()
        {
            var cpu = new[] { ("Core #1", 51.0), ("CPU Package", 47.0), ("Core #2", 55.0) };
            Assert.Equal(47.0, TempReader.Pick(cpu, "Tctl/Tdie", "Package"));
            Assert.Equal(55.0, TempReader.Pick(cpu, "Nothing like it"));
            Assert.Null(TempReader.Pick(new[] { ("Broken", 0.0), ("Broken too", 255.0) }, "Broken"));
        }

        /// <summary>A small HWiNFO shared memory: header, one sensor, three readings (a temperature in °C, a voltage, one in °F).</summary>
        private static byte[] Hwinfo(uint signature)
        {
            const int sensorOffset = 44, sensorSize = 264, readingOffset = sensorOffset + sensorSize, readingSize = 316;
            var b = new byte[readingOffset + 3 * readingSize];
            void U32(int at, uint v) => BitConverter.GetBytes(v).CopyTo(b, at);
            void Text(int at, string s) => Encoding.ASCII.GetBytes(s).CopyTo(b, at);
            U32(0, signature);
            U32(20, sensorOffset); U32(24, sensorSize); U32(28, 1);
            U32(32, readingOffset); U32(36, readingSize); U32(40, 3);
            Text(sensorOffset + 8, "CPU [#0]: AMD Ryzen 5 PRO 4650G: Enhanced");
            void Reading(int i, uint type, string label, string unit, double value)
            {
                int at = readingOffset + i * readingSize;
                U32(at, type);
                U32(at + 4, 0);
                Text(at + 12, label);
                Text(at + 268, unit);
                BitConverter.GetBytes(value).CopyTo(b, at + 284);
            }
            Reading(0, 1, "CPU (Tctl/Tdie)", "C", 49.5);
            Reading(1, 2, "CPU Core Voltage", "V", 1.2);
            Reading(2, 1, "GPU Temperature", "F", 131);
            return b;
        }

        [Fact]
        public void HWiNFO_temperatures_are_read_from_its_layout()
        {
            var t = TempReader.HwinfoTemperatures(UnmanagedMemoryAccessorLike.Of(Hwinfo(0x53695748)));
            Assert.Equal(2, t.Count);   // the voltage is not a temperature
            Assert.Equal("CPU (Tctl/Tdie)", t[0].Label);
            Assert.Equal(49.5, t[0].Value);
            Assert.StartsWith("CPU [#0]", t[0].Sensor);
            Assert.Equal(55.0, t[1].Value, 1);   // 131 °F
        }

        [Fact]
        public void HWiNFO_memory_marked_dead_gives_nothing()
            => Assert.Null(TempReader.HwinfoTemperatures(UnmanagedMemoryAccessorLike.Of(Hwinfo(0x44414544))));

        [Fact]
        public void The_panel_counts_as_drawn_only_after_the_stamp_came_on()
        {
            var on = new DateTime(2026, 12, 7, 19, 3, 51);
            Assert.False(W11ppiHandover.PanelDrawnSince(null, on));
            Assert.False(W11ppiHandover.PanelDrawnSince(on.AddMinutes(-5), on));   // from before
            Assert.False(W11ppiHandover.PanelDrawnSince(on.AddSeconds(40), on));   // under way when it came on
            Assert.True(W11ppiHandover.PanelDrawnSince(on.AddMinutes(6), on));     // 6 min later, after the stamp came on
        }

        [Fact]
        public void The_stamp_comes_back_when_W11PPI_has_stopped_drawing()
        {
            string cache = @"C:\Users\x\AppData\Local\W11PPI";
            var last = new DateTime(2026, 12, 7, 19, 10, 28);
            Assert.False(W11ppiHandover.PanelGone(last, last.AddMinutes(11), cache + @"\base.jpg", cache));       // it draws every 10 minutes
            Assert.False(W11ppiHandover.PanelGone(last, last.AddMinutes(30), cache + @"\info-1.png", cache));     // its picture is still up
            Assert.True(W11ppiHandover.PanelGone(last, last.AddMinutes(16), cache + @"\base.jpg", cache));
            Assert.True(W11ppiHandover.PanelGone(null, last, @"C:\pictures\wheel.jpg", cache));
        }

        [Fact]
        public void Newest_panel_picture_is_found_in_the_folder()
        {
            string dir = Path.Combine(Path.GetTempPath(), "roda-stamp-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                Assert.Null(W11ppiHandover.NewestPanelPicture(dir));
                string a = Path.Combine(dir, "info-20261207190449.png"), b = Path.Combine(dir, "info-20261207191028.png");
                File.WriteAllText(a, "");
                File.WriteAllText(b, "");
                File.WriteAllText(Path.Combine(dir, "base.jpg"), "");
                File.SetLastWriteTime(a, new DateTime(2026, 12, 7, 19, 4, 49));
                File.SetLastWriteTime(b, new DateTime(2026, 12, 7, 19, 10, 28));
                Assert.Equal(new DateTime(2026, 12, 7, 19, 10, 28), W11ppiHandover.NewestPanelPicture(dir));
                Assert.Null(W11ppiHandover.NewestPanelPicture(Path.Combine(dir, "missing")));
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }
    }
}
