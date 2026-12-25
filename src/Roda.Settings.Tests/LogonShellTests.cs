// Roda addition (25 Dec 2026, 1860C): who is asked "Keep Roda as your shell?", on a registry key of the test's own.
using System;
using Microsoft.Win32;
using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    public class LogonShellTests : IDisposable
    {
        private const string Exe = @"C:\Roda\System\Roda.exe";
        private readonly string _path = @"Software\RodaTests-" + Guid.NewGuid().ToString("N");
        private readonly RegistryKey _user;

        public LogonShellTests() => _user = Registry.CurrentUser.CreateSubKey(_path);

        public void Dispose()
        {
            _user.Dispose();
            Registry.CurrentUser.DeleteSubKeyTree(_path);
        }

        private string Shell
        {
            get
            {
                using RegistryKey key = _user.OpenSubKey(LogonShell.WinlogonKey);
                return key?.GetValue("Shell") as string;
            }
        }

        [Fact]
        public void Asked_until_somebody_says_keep()
        {
            LogonShell.SetRoda(_user, Exe);
            Assert.True(LogonShell.IsRoda(_user));
            Assert.True(LogonShell.MustAsk(_user));   // and again at the next sign-in, after a sign-out with no answer
            using (RegistryKey locked = Registry.CurrentUser.OpenSubKey(_path)) Assert.False(LogonShell.Keep(locked));
            Assert.True(LogonShell.MustAsk(_user));   // it could not be written: Roda stays the shell, and is asked about again
            Assert.True(LogonShell.IsRoda(_user));
            Assert.True(LogonShell.Keep(_user));
            Assert.False(LogonShell.MustAsk(_user));
            Assert.Equal("\"" + Exe + "\"", Shell);
        }

        [Fact]
        public void Somebody_who_had_Roda_before_this_version_is_not_asked()
        {
            using (RegistryKey key = _user.CreateSubKey(LogonShell.WinlogonKey)) key.SetValue("Shell", "\"" + Exe + "\"");
            Assert.False(LogonShell.MustAsk(_user));
            LogonShell.SetRoda(_user, Exe);
            Assert.False(LogonShell.MustAsk(_user));
        }

        [Fact]
        public void Not_kept_gives_Explorer_back_and_the_way_to_Roda_stays_until_it_is_read_or_taken()
        {
            LogonShell.SetRoda(_user, Exe);
            LogonShell.SetExplorer(_user, notKept: true);
            Assert.Null(Shell);
            Assert.False(LogonShell.MustAsk(_user));
            Assert.True(LogonShell.WasNotKept(_user));

            LogonShell.SetRoda(_user, Exe);   // taken: asked anew
            Assert.False(LogonShell.WasNotKept(_user));
            Assert.True(LogonShell.MustAsk(_user));
        }
    }
}
