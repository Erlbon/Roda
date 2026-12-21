using System;
using System.Linq;
using Roda.InfoStamp;
using Xunit;

namespace Roda.InfoStamp.Tests
{
    /// <summary>3184B, 3182A: the shared CPU and memory reader's arithmetic, and the busiest-programs list.</summary>
    public class SystemLoadTests
    {
        [Fact]
        public void Cpu_share_is_the_busy_part_of_the_time_that_passed()
        {
            Assert.Equal(0.25, SystemLoad.CpuShare(0, 0, 300, 100));
            Assert.Null(SystemLoad.CpuShare(500, 500, 500, 500));
        }

        [Fact]
        public void Memory_can_be_read()
        {
            Assert.True(SystemLoad.TryReadMemory(out ulong total, out ulong available));
            Assert.True(total > 0 && available <= total);
        }

        [Fact]
        public void Cpu_memory_and_disk_history_grow_together_while_the_reader_is_held()
        {
            var load = SystemLoad.Instance;
            load.Acquire();
            try
            {
                var until = DateTime.UtcNow.AddSeconds(8);
                while (load.CpuHistory().Length < 2 && DateTime.UtcNow < until) System.Threading.Thread.Sleep(200);
                var cpu = load.CpuHistory();
                Assert.True(cpu.Length >= 2);
                Assert.Equal(cpu.Length, load.MemoryHistory().Length);
                Assert.Equal(cpu.Length, load.DiskHistory().Length);
                Assert.All(load.MemoryHistory().Concat(cpu).Concat(load.DiskHistory()), v => Assert.InRange(v, 0.0, 1.0));
                Assert.True(load.MemoryHistory().All(v => v > 0));
            }
            finally { load.Release(); }
        }

        private static ProcessSample P(int id, string name, long ticks, ulong bytes) => new ProcessSample(id, name, ticks, bytes);

        [Fact]
        public void Programs_with_several_processes_count_together_and_are_listed_busiest_first()
        {
            var before = new[] { P(10, "chrome", 0, 0), P(11, "chrome", 0, 0), P(20, "code", 0, 0) };
            var after = new[] { P(10, "chrome", 10_000_000, 300), P(11, "Chrome", 10_000_000, 200), P(20, "code", 5_000_000, 900), P(30, "new", 99_000_000, 100) };
            // one second on two processors: 2 * 10 000 000 ticks of machine time
            var (byCpu, byMemory) = BusiestPrograms.Top(before, after, TimeSpan.FromSeconds(1), 2, 5);

            Assert.Equal(new[] { "chrome", "code" }, byCpu.Select(p => p.Name.ToLowerInvariant()));
            Assert.Equal(1.0, byCpu[0].Cpu, 3);
            Assert.Equal(0.25, byCpu[1].Cpu, 3);
            Assert.Equal("code", byMemory[0].Name);
            Assert.Equal(500UL, byMemory.First(p => p.Name.Equals("chrome", StringComparison.OrdinalIgnoreCase)).Bytes);
            Assert.DoesNotContain(byCpu, p => p.Name == "new");   // not in the first reading: no share yet
        }
    }
}
