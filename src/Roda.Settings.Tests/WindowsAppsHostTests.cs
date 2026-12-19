// Roda addition (19 Dec 2026): whose shell window it is decides whether Roda restarts itself after a crash.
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
    }
}
