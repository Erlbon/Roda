// Roda addition (19 Dec 2026): whose shell window it is decides whether Roda restarts itself after a crash.
using System;
using System.Diagnostics;
using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    public class WindowsAppsHostTests
    {
        [Theory]
        [InlineData("explorer", true)]
        [InlineData("ShellAppRuntime", false)]   // Windows' app host is not a shell: Roda still is
        [InlineData(null, true)]                 // a window whose owner cannot be read is left alone
        public void WhoCountsAsAnotherShell(string owner, bool another) =>
            Assert.Equal(another, WindowsAppsHost.IsAnotherShell(owner));

        // 1859A: an Explorer that starts and never becomes the desktop must be told apart, or the screen stays black
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Only_a_shell_that_really_comes_counts(bool comes)
        {
            Process madeUp = null;
            try
            {
                bool came = WindowsAppsHost.Comes(
                    () => madeUp = Process.Start(new ProcessStartInfo("ping.exe", "-n 30 127.0.0.1") { UseShellExecute = false, CreateNoWindow = true }),
                    () => comes && !madeUp.HasExited, TimeSpan.FromMilliseconds(200));
                Assert.Equal(comes, came);
            }
            finally
            {
                madeUp?.Kill();
                madeUp?.Dispose();
            }
        }
    }
}
