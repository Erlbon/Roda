// Roda addition (25 Dec 2026, 1860C): who is asked "Keep Roda as your shell?", on a registry key of the test's own.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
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

        // 1859A, the uninstaller and other accounts. The administrator script's Reset-Shell runs in a PowerShell of its own
        // on keys under the test's own key; no real hive and no other account is opened.
        private void OtherAccount(string name, string shell)
        {
            using RegistryKey key = _user.CreateSubKey(name + @"\" + LogonShell.WinlogonKey);
            key.SetValue("Userinit", @"C:\Windows\system32\userinit.exe,");
            if (shell != null) key.SetValue("Shell", shell);
        }

        private string OtherShell(string name)
        {
            using RegistryKey key = _user.OpenSubKey(name + @"\" + LogonShell.WinlogonKey);
            return key?.GetValue("Shell") as string;
        }

        [Fact]
        public void Another_account_gets_Explorer_back_only_when_its_shell_names_the_Roda_that_goes_and_nothing_else_changes()
        {
            OtherAccount("quoted", "\"" + Exe + "\"");
            OtherAccount("bare", Exe.ToUpperInvariant());
            OtherAccount("other-roda", @"""D:\Mine\Roda.exe""");
            OtherAccount("explorer", "explorer.exe");
            OtherAccount("none", null);
            _user.CreateSubKey("no-winlogon").Dispose();

            string calls = string.Concat(new[] { "quoted", "bare", "other-roda", "explorer", "none", "no-winlogon" }
                .Select(n => $"Write-Output ('{n}=' + (Reset-Shell ([Microsoft.Win32.Registry]::CurrentUser.OpenSubKey('{_path}\\{n}', $true)) '{Exe}'))\n"));
            string[] said = RunPowerShell(AdministratorScript.OnlyWindowsCommands + OtherUsersShell.Functions + "\n" + calls);

            Assert.Equal(new[] { "quoted=reset", "bare=reset", "other-roda=none", "explorer=none", "none=none", "no-winlogon=none" }, said);
            Assert.Null(OtherShell("quoted"));
            Assert.Null(OtherShell("bare"));
            Assert.Equal(@"""D:\Mine\Roda.exe""", OtherShell("other-roda"));
            Assert.Equal("explorer.exe", OtherShell("explorer"));
            using RegistryKey kept = _user.OpenSubKey(@"quoted\" + LogonShell.WinlogonKey);
            Assert.Equal(@"C:\Windows\system32\userinit.exe,", kept.GetValue("Userinit"));
        }

        [Fact]
        public void The_administrator_step_names_who_could_not_be_put_back_and_never_runs_unasked()
        {
            const string Sid = "S-1-5-21-1-2-3-";
            var accounts = new[] { new OtherUsersShell.Account(Sid + "1001", "ann", @"D:\Accounts\ann"), new OtherUsersShell.Account(Sid + "1002", "bob", @"D:\Accounts\bob"),
                new OtherUsersShell.Account(Sid + "1003", "cy", @"D:\Accounts\cy"), new OtherUsersShell.Account(Sid + "1004", "ann", @"D:\Other\ann") };
            string script = null;
            var outcome = OtherUsersShell.Run(Exe, Sid + "1000", accounts, true, (s, pipe) =>
            {
                script = s;
                return new[] { "reset\t" + Sid + "1001", "stuck\t" + Sid + "1002", "failed\t" + Sid + "1003\tits registry could not be opened", "none\t" + Sid + "1004", "failed\tS-1-5-21-9-9-9-1\tnot ours" };
            });
            Assert.Equal(OtherUsersShell.Status.NotAllDone, outcome.Status);
            Assert.Equal(new[] { "cy" }, outcome.Failed);
            Assert.Equal(new[] { "bob" }, outcome.Restart);   // Explorer is back, but Windows kept its registry: restart first
            Assert.Empty(RunPowerShell("$errors = $null; [void][System.Management.Automation.Language.Parser]::ParseInput([Console]::In.ReadToEnd(), [ref]$null, [ref]$errors); $errors | ForEach-Object { $_.Message }", script));

            // an account that gave no answer could not be answered for; answers go by SID, not by folder name
            var silent = OtherUsersShell.Run(Exe, Sid + "1000", accounts, true, (s, pipe) => new[] { "reset\t" + Sid + "1001" });
            Assert.Equal(new[] { "bob", "cy", "ann" }, silent.Failed);

            Assert.Equal(OtherUsersShell.Status.NotRun, OtherUsersShell.Run(Exe, Sid + "1000", accounts, true, (s, pipe) => null).Status);   // No at Windows' question
            bool called = false;
            var unasked = OtherUsersShell.Run(Exe, Sid + "1000", accounts, false, (s, pipe) => { called = true; return Array.Empty<string>(); });
            if (!OtherUsersShell.IsAdministrator())
            {
                Assert.False(called);
                Assert.Equal(OtherUsersShell.Status.NotRun, unasked.Status);
                Assert.Equal(4, unasked.Failed.Count);
            }
        }

        [Fact]
        public void A_name_cannot_end_the_administrator_scripts_string_early_not_even_with_typographic_quotes()
        {
            string[] names = { "O\u2019Brien", "a'b", "\u2018x\u201A\u201B\u2019", "D:\\x\u2019; Write-Output pwned; \u2019y\\Roda.exe", "J\u00F8rgen" };
            string script = string.Concat(names.Select(n =>
                $"[Console]::WriteLine([Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes({AdministratorScript.PsLiteral(n)})))\n"));
            Assert.Equal(names.Select(n => Convert.ToBase64String(Encoding.UTF8.GetBytes(n))), RunPowerShell(script));
        }

        [Fact]
        public void Only_accounts_with_a_profile_folder_other_than_the_own_are_looked_at()
        {
            string folder = Directory.CreateTempSubdirectory("roda-profile-").FullName;
            try
            {
                using (RegistryKey list = _user.CreateSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList"))
                {
                    void Profile(string sid, string path) { using RegistryKey k = list.CreateSubKey(sid); k.SetValue("ProfileImagePath", path); }
                    Profile("S-1-5-21-1-2-3-1001", folder);                                  // the other account
                    Profile("S-1-5-21-1-2-3-1000", folder);                                  // the own account
                    Profile("S-1-5-21-1-2-3-1002.bak", folder);                              // a profile kept after a failed load
                    Profile("S-1-5-18", folder);                                             // SYSTEM
                    Profile("S-1-5-21-1-2-3-1003", Path.Combine(folder, "gone"));            // its folder is not there
                }
                var found = OtherUsersShell.OtherAccounts(_user, "S-1-5-21-1-2-3-1000");
                Assert.Equal(new[] { "S-1-5-21-1-2-3-1001" }, found.Select(a => a.Sid));
                Assert.Equal(Path.GetFileName(folder), found[0].Name);

                // the administrator script's own filter gives the same accounts: not the own SID, no .bak, no system account
                string listed = AdministratorScript.OnlyWindowsCommands + OtherUsersShell.SidPatternLine + OtherUsersShell.Functions
                    + $"\n$list = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey('{_path}\\SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\ProfileList')\n"
                    + "Get-Accounts $list 'S-1-5-21-1-2-3-1000' | ForEach-Object { [Console]::WriteLine($_.Sid + '|' + $_.Path) }\n";
                Assert.Equal(found.Select(a => a.Sid + "|" + a.Profile), RunPowerShell(listed));

                // a reset that failed and a hive Windows kept open are both reported: the failure decides
                var one = new[] { new OtherUsersShell.Account("S-1-5-21-1-2-3-1001", "ann", folder) };
                var both = OtherUsersShell.Run(Exe, "S-1-5-21-1-2-3-1000", one, true, (s, pipe) => new[] { "failedstuck\tS-1-5-21-1-2-3-1001", "failed\tS-1-5-21-1-2-3-1001" });
                Assert.Equal(OtherUsersShell.Status.NotAllDone, both.Status);
                Assert.Equal(new[] { "ann" }, both.Failed);
                Assert.Equal(new[] { "ann" }, both.Restart);
            }
            finally { Directory.Delete(folder, true); }
        }

        private static string[] RunPowerShell(string script, string input = null)
        {
            var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe"),
                "-NoProfile -NonInteractive -EncodedCommand " + Convert.ToBase64String(Encoding.Unicode.GetBytes(script)))
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardInput = input != null };
            using var p = Process.Start(start);
            if (input != null) { p.StandardInput.Write(input); p.StandardInput.Close(); }
            string said = p.StandardOutput.ReadToEnd();
            p.WaitForExit();
            return said.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        }
    }
}
