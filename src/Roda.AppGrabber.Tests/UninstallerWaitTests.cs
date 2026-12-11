// Roda addition (new file, 11 Dec 2026). Licensed under the Apache License 2.0.
// Waiting for an uninstaller that starts a copy of itself and ends at once (as NSIS's do). No windows are shown.
using System;
using System.Diagnostics;
using Roda.AppGrabber;
using Xunit;

namespace Roda.AppGrabber.Tests
{
    public class UninstallerWaitTests
    {
        // cmd ends at once; the ping it started runs for about four seconds
        private static ProcessStartInfo HandsOver() =>
            new ProcessStartInfo("cmd.exe", "/c start /b ping.exe -n 5 127.0.0.1") { UseShellExecute = false, CreateNoWindow = true };

        private static TimeSpan Time(Func<bool> isDone, TimeSpan longest)
        {
            var watch = Stopwatch.StartNew();
            Assert.Equal(0, ProgramUninstaller.RunAndWaitForAll(HandsOver(), isDone, longest));
            return watch.Elapsed;
        }

        [Fact]
        public void Waits_for_the_copy_the_uninstaller_started() =>
            Assert.True(Time(() => false, TimeSpan.FromSeconds(30)) > TimeSpan.FromSeconds(2.5));

        [Fact]
        public void Stops_waiting_when_the_program_is_gone() =>
            Assert.True(Time(() => true, TimeSpan.FromSeconds(30)) < TimeSpan.FromSeconds(2.5));

        [Fact]
        public void Stops_waiting_after_the_longest_wait() =>
            Assert.True(Time(() => false, TimeSpan.FromSeconds(0.5)) < TimeSpan.FromSeconds(2.5));
    }
}
