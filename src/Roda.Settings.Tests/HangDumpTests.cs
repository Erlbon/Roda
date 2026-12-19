using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    public class HangDumpTests
    {
        [Fact]
        public void The_newest_three_dumps_stay_and_nothing_else_is_touched()
        {
            using var temp = new TempDir();
            string other = Path.Combine(temp.Path, "other.dmp");
            File.WriteAllText(other, "not ours");
            using var waiting = Process.Start(new ProcessStartInfo("cmd.exe", "/c pause")
                { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true });
            try
            {
                var start = new DateTime(2026, 12, 19, 12, 0, 0);
                string newest = null;
                for (int i = 0; i < 4; i++) newest = HangDump.Write(waiting, temp.Path, start.AddMinutes(i));

                Assert.Equal("MDMP", new string(File.ReadAllText(newest).Take(4).ToArray()));
                Assert.Equal(new[] { "roda-hang-20261219-120100.dmp", "roda-hang-20261219-120200.dmp", "roda-hang-20261219-120300.dmp" },
                    Directory.GetFiles(temp.Path, "roda-hang-*.dmp").Select(Path.GetFileName).OrderBy(n => n));
                Assert.True(File.Exists(other));
            }
            finally { waiting.Kill(); }
        }
    }
}
