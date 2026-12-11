// Roda addition (11 Dec 2026): Roda's sign-in start as a scheduled task (SignInStartTask).
using System.Xml.Linq;
using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    public class SignInStartTaskTests
    {
        private const string Exe = @"C:\Users\A & B\Roda\Roda.exe";

        [Fact]
        public void Xml_IsValidAndSafeForALaptop()
        {
            XElement task = XDocument.Parse(SignInStartTask.BuildXml(@"PC\A & B", Exe, @"C:\Users\A & B\Roda")).Root;
            XNamespace ns = task.Name.Namespace;
            string Value(string name) => Assert.Single(task.Descendants(ns + name)).Value;
            Assert.Equal(Exe, Value("Command"));
            Assert.Equal(SignInStartTask.SignInArg, Value("Arguments"));
            Assert.Equal("LeastPrivilege", Value("RunLevel"));
            Assert.Equal("false", Value("DisallowStartIfOnBatteries"));
            Assert.Equal("false", Value("StopIfGoingOnBatteries"));
            Assert.Equal("PT0S", Value("ExecutionTimeLimit"));
            Assert.Equal("4", Value("Priority"));
        }

        [Fact]
        public void Args_AreRead()
        {
            Assert.True(SignInStartTask.HasSignInArg(new[] { SignInStartTask.SignInArg }));
            Assert.False(SignInStartTask.HasSignInArg(new[] { "/signin-start=on" }));
            Assert.True(SignInStartTask.AskedFor(new[] { "/signin-start=on" }));
            Assert.False(SignInStartTask.AskedFor(new[] { "/signin-start=off" }));
            Assert.Null(SignInStartTask.AskedFor(new[] { SignInStartTask.SignInArg }));
        }

        [Fact]
        public void RunValue_MovesOnlyWhenItIsThisRodasAndOn()
        {
            Assert.True(SignInStartTask.ShouldMove(Exe, null, Exe));
            Assert.True(SignInStartTask.ShouldMove("\"" + Exe.ToUpperInvariant() + "\"", new byte[] { 2, 0 }, Exe));
            Assert.False(SignInStartTask.ShouldMove(Exe, new byte[] { 3, 0 }, Exe));            // off in Task Manager
            Assert.False(SignInStartTask.ShouldMove(@"C:\Other\Roda.exe", null, Exe));          // another Roda's
            Assert.False(SignInStartTask.ShouldMove(null, null, Exe));
        }

        [Fact]
        public void ARodaTheTaskStarted_IsNotStartedAgainByExplorer() =>
            Assert.False(ShellRelaunchRule.ShouldRelaunch(new[] { SignInStartTask.SignInArg }, false, 1000, "explorer", 2000, "svchost"));
    }
}
