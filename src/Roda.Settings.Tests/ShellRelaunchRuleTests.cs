// Roda addition (9 Dec 2026): when a Roda has Explorer start it again (ShellRelaunchRule).
using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    public class ShellRelaunchRuleTests
    {
        private const int Shell = 1000;

        private static bool Should(string[] args = null, bool debugger = false, int shellPid = Shell, string shellName = "explorer",
            int parentPid = 2000, string parentName = "powershell") =>
            ShellRelaunchRule.ShouldRelaunch(args ?? new string[0], debugger, shellPid, shellName, parentPid, parentName);

        [Fact] public void StartedByAThreadsShell_Relaunches() => Assert.True(Should());

        [Fact] public void StartedByAShortLivedExplorerCopy_Relaunches() => Assert.True(Should(parentPid: 3000, parentName: "explorer"));

        [Fact] public void StarterAlreadyEnded_Relaunches() => Assert.True(Should(parentPid: 4000, parentName: null));

        [Fact] public void StartedByTheShellsExplorer_Stays() => Assert.False(Should(parentPid: Shell, parentName: "explorer"));

        [Fact] public void StartedByRoda_WatchdogOrSelfRestart_Stays() => Assert.False(Should(parentName: "Roda"));

        [Fact] public void NoShellYet_LogonStart_Stays() => Assert.False(Should(shellPid: 0, shellName: null, parentName: "userinit"));

        [Fact] public void RodaIsTheShell_Stays() => Assert.False(Should(shellName: "Roda"));

        [Fact] public void DebuggerAttached_Stays() => Assert.False(Should(debugger: true));

        [Theory]
        [InlineData("/viashell=true")]
        [InlineData("-viashell=TRUE")]
        public void ViaShellArg_Stays(string arg) => Assert.False(Should(new[] { arg }));

        [Fact]
        public void BuildArguments_KeepsArgsQuotesSpacesAndAddsMarker()
        {
            string built = ShellRelaunchRule.BuildArguments(new[] { "/noshell=true", "a b", "" });
            Assert.Equal("/noshell=true \"a b\" \"\" /viashell=true", built);
        }

        [Fact] public void BuildArguments_NoArgs_OnlyMarker() => Assert.Equal("/viashell=true", ShellRelaunchRule.BuildArguments(null));

        [Fact] public void TheNewCopy_NeverRelaunchesAgain() =>
            Assert.False(Should(ShellRelaunchRule.BuildArguments(new[] { "/x=1" }).Split(' ')));
    }
}
