using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Roda.InfoStamp;
using Xunit;

namespace Roda.InfoStamp.Tests
{
    /// <summary>Card 918: who keeps a file from being deleted or moved.</summary>
    public sealed class FileHoldersTests : IDisposable
    {
        private readonly string _folder = Directory.CreateTempSubdirectory("roda-holders-").FullName;

        public void Dispose() => Directory.Delete(_folder, true);

        private static Process Start(string program, string arguments) =>
            Process.Start(new ProcessStartInfo(program, arguments) { CreateNoWindow = true, UseShellExecute = false });

        [Fact]
        public void A_file_a_program_writes_to_names_the_program_until_it_ends()
        {
            string held = Path.Combine(_folder, "held.txt"), free = Path.Combine(_folder, "free.txt");
            File.WriteAllText(free, "x");
            using Process program = Start("cmd.exe", $"/c ping -n 60 127.0.0.1 > \"{held}\"");
            try
            {
                Assert.True(SpinWait(() => FileHolders.Stopping(held, true).Any(h => h.Task.Name.Equals("ping", StringComparison.OrdinalIgnoreCase))));
                Assert.All(FileHolders.Stopping(held, false), h => Assert.Equal(EndRisk.Normal, h.Risk));
                Assert.True(File.Exists(held));
                Assert.Empty(FileHolders.Stopping(free, true));
                Assert.Empty(FileHolders.Stopping(_folder, true));   // Windows does not answer for folders
            }
            finally
            {
                program.Kill(true);
                program.WaitForExit();
            }
            Assert.True(SpinWait(() => FileHolders.Stopping(held, true).Count == 0));
        }

        [Fact]
        public void A_running_program_stops_its_own_file_from_being_deleted_but_not_moved()
        {
            string file = Path.Combine(_folder, "runs.exe");
            File.Copy(Path.Combine(Environment.SystemDirectory, "ping.exe"), file);
            using Process program = Start(file, "-n 60 127.0.0.1");
            try
            {
                Assert.Equal(program.Id, Assert.Single(FileHolders.Stopping(file, true)).Task.Pid);
                Assert.Empty(FileHolders.Stopping(file, false));
            }
            finally
            {
                program.Kill();
                program.WaitForExit();
            }
            Assert.True(SpinWait(() => FileHolders.Stopping(file, true).Count == 0));
        }

        private static bool SpinWait(Func<bool> until) => System.Threading.SpinWait.SpinUntil(until, TimeSpan.FromSeconds(10));
    }
}
