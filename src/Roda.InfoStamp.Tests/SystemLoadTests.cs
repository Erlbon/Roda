using System;
using System.Linq;
using Roda.InfoStamp;
using Xunit;

namespace Roda.InfoStamp.Tests
{
    /// <summary>3184B: the shared load reader's arithmetic.</summary>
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
    }
}
