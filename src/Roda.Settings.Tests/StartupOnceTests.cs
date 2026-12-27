// Roda addition (25 Dec 2026): the startup programs start once per sign-in (StartupOnce). Nothing is started here, and the
// marks go under a registry key of the test's own.
using System;
using System.IO;
using Microsoft.Win32;
using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    public sealed class StartupOnceTests : IDisposable
    {
        private const string Session = StartupOnce.SessionsKey + "7";
        private readonly string _path = @"Software\Roda.Tests\" + Guid.NewGuid().ToString("N");
        private readonly RegistryKey _user;
        private string _started = "";

        public StartupOnceTests() => _user = Registry.CurrentUser.CreateSubKey(_path);

        public void Dispose()
        {
            _user.Dispose();
            Registry.CurrentUser.DeleteSubKeyTree(_path);
        }

        private void SignIn(Func<bool> hostIsUp, TimeSpan wait = default) =>
            StartupOnce.Run(_user, Session, hostIsUp, wait, () => _started += "everything ", () => _started += "folders ");

        private void MarkAsWindowsDoes(string mark) => _user.CreateSubKey(Session + "\\" + mark, true, RegistryOptions.Volatile).Dispose();

        private bool Marked(string mark)
        {
            using RegistryKey key = _user.OpenSubKey(Session + "\\" + mark);
            return key != null;
        }

        [Fact]
        public void WindowsAppHostStartsTheRunKeys_RodaOnlyTheFolders()
        {
            int looks = 0;
            SignIn(() =>
            {
                Assert.False(Marked(StartupOnce.FoldersMark));   // a Roda that ends here leaves them to Explorer
                if (++looks == 2) MarkAsWindowsDoes(StartupOnce.RunKeysMark);
                return true;
            }, TimeSpan.FromMinutes(1));
            Assert.Equal("folders ", _started);
            Assert.True(Marked(StartupOnce.FoldersMark));
        }

        [Theory]
        [InlineData(false)]   // safe mode, RodaPE, a host that ended
        [InlineData(true)]    // a host that does not come round to it
        public void WithoutTheAppHost_RodaStartsEverything_AndOnlyOnce(bool hostIsUp)
        {
            SignIn(() => hostIsUp);
            SignIn(() => hostIsUp);   // Roda again after a crash
            Assert.Equal("everything ", _started);
            StartupOnce.HostEnded(_user, Session, TimeSpan.FromMinutes(1));   // the mark is Roda's own: it did start them
            Assert.True(Marked(StartupOnce.RunKeysMark) && Marked(StartupOnce.FoldersMark));   // Explorer, later, starts nothing twice
        }

        [Fact]
        public void AfterExplorer_NothingIsStarted()
        {
            MarkAsWindowsDoes(StartupOnce.RunKeysMark);
            MarkAsWindowsDoes(StartupOnce.FoldersMark);
            SignIn(() => false);
            Assert.Equal("", _started);
        }

        [Theory]
        [InlineData(45, false)]   // ended before it can have started them: they are left to Explorer, or to the next Roda
        [InlineData(0, true)]     // ended long after it started them: never again
        public void AnAppHostEndedTooSoon_HasNotStartedTheRunKeys(int startsWithinSeconds, bool staysMarked)
        {
            MarkAsWindowsDoes(StartupOnce.RunKeysMark);
            SignIn(() => true);
            StartupOnce.HostEnded(_user, Session, TimeSpan.FromSeconds(startsWithinSeconds));
            Assert.Equal(staysMarked, Marked(StartupOnce.RunKeysMark));
            Assert.True(Marked(StartupOnce.FoldersMark));

            SignIn(() => false);   // Roda in safe mode, without the app host
            Assert.Equal(staysMarked ? "folders " : "folders everything ", _started);
        }

        [Fact]
        public void ARegistryThatRefuses_StopsNoShell()
        {
            MarkAsWindowsDoes(StartupOnce.RunKeysMark);
            using RegistryKey locked = Registry.CurrentUser.OpenSubKey(_path);
            Assert.NotNull(StartupOnce.HostEnded(locked, Session, TimeSpan.FromMinutes(1)));   // told, not thrown
        }

        [Fact]
        public void TheMarksAreGoneAfterARestart()
        {
            SignIn(() => false);
            using RegistryKey mark = _user.OpenSubKey(Session + "\\" + StartupOnce.FoldersMark, true);
            Assert.Throws<IOException>(() => mark.CreateSubKey("lasting"));   // Windows takes no lasting key under a volatile one
        }
    }
}
