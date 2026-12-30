// Roda addition (17 Dec 2026, cards 3402 and 3404): the protected folder administrators run programs from.
// The ACL rule is tried as a pure function; the elevated script's install logic is run for real in Windows PowerShell
// on temporary folders, with only its Lock-Folder swapped for a plain CreateDirectory (a test is not an administrator,
// so the real ACL work and the GitHub download are not run here).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    public class ProtectedFolderTests : IDisposable
    {
        private readonly string _temp = Path.Combine(Path.GetTempPath(), "roda-protected-" + Guid.NewGuid().ToString("N"));

        public ProtectedFolderTests() => Directory.CreateDirectory(_temp);

        public void Dispose() => Directory.Delete(_temp, recursive: true);

        private static SecurityIdentifier Sid(WellKnownSidType type) => new(type, null);
        private static readonly SecurityIdentifier Admins = Sid(WellKnownSidType.BuiltinAdministratorsSid);
        private static readonly SecurityIdentifier System_ = Sid(WellKnownSidType.LocalSystemSid);
        private static readonly SecurityIdentifier Users = Sid(WellKnownSidType.BuiltinUsersSid);

        private static (SecurityIdentifier, int, bool) Rule(SecurityIdentifier sid, FileSystemRights rights) => (sid, (int)rights, true);

        // ---- who may write ----

        [Fact]
        public void AdministratorsWrite_UsersOnlyReadAndRun_IsAccepted()
        {
            var rules = new[] { Rule(System_, FileSystemRights.FullControl), Rule(Admins, FileSystemRights.FullControl), Rule(Users, FileSystemRights.ReadAndExecute) };
            Assert.Null(ProtectedFolder.AccessProblem(Admins, rules));
        }

        [Theory]
        [InlineData(FileSystemRights.Modify)]
        [InlineData(FileSystemRights.WriteData)]
        [InlineData(FileSystemRights.AppendData)]
        [InlineData(FileSystemRights.Delete)]
        [InlineData(FileSystemRights.DeleteSubdirectoriesAndFiles)]
        [InlineData(FileSystemRights.ChangePermissions)]
        [InlineData(FileSystemRights.TakeOwnership)]
        public void AFolderUsersCanChange_IsRefused(FileSystemRights usersGet)
        {
            var rules = new[] { Rule(Admins, FileSystemRights.FullControl), Rule(Users, usersGet) };
            Assert.StartsWith("writable by", ProtectedFolder.AccessProblem(Admins, rules));
        }

        [Fact]
        public void AFolderOwnedByAUser_OrWithAGenericWriteEntry_IsRefused()
        {
            var me = WindowsIdentity.GetCurrent().User;
            Assert.StartsWith("owned by", ProtectedFolder.AccessProblem(me, new[] { Rule(Admins, FileSystemRights.FullControl) }));
            // the generic GENERIC_WRITE form Windows keeps on inherit-only entries
            Assert.StartsWith("writable by", ProtectedFolder.AccessProblem(Admins, new[] { (Users, 0x40000000, true) }));
        }

        // ---- is it protected ----

        [Fact]
        public void IsProtected_RefusesPathsOutsideTheFolder_DotDotAndTheUsersOwnFolders()
        {
            string program = Path.Combine(_temp, "mine", "python.exe");
            Directory.CreateDirectory(Path.GetDirectoryName(program));
            File.WriteAllText(program, "x");
            Assert.False(ProtectedFolder.IsProtected(program));                       // a user's folder
            Assert.False(ProtectedFolder.IsProtected(null));
            Assert.False(ProtectedFolder.IsProtected(Path.Combine(ProtectedFolder.PathOf("peroxide"), "..", "..", "Windows")));
            Assert.False(ProtectedFolder.IsProtected(Path.Combine(ProtectedFolder.Root, "PEroxide", "..", "PEroxide", "python.exe")));
            Assert.False(ProtectedFolder.IsProtected(ProtectedFolder.Root));          // not inside a part folder
        }

        [Fact]
        public void ProgramToElevate_NeverFallsBackToTheOwnFolderWhenThereIsAProblem_OnlyWhenTheReleaseIsNotOnGitHub()
        {
            const string own = "own-folder-Roda.exe";
            Assert.Null(ProtectedFolder.ProgramToElevate(new ProtectedCopy(null, false, "Roda could not ask GitHub: offline", false), "roda", "Roda.exe", own, out string offline));
            Assert.Equal("Roda could not ask GitHub: offline", offline);
            Assert.Null(ProtectedFolder.ProgramToElevate(new ProtectedCopy(null, false, null, true), "roda", "Roda.exe", own, out string no));
            Assert.Null(no);
            Assert.Equal(own, ProtectedFolder.ProgramToElevate(new ProtectedCopy(null, true, null, false), "roda", "Roda.exe", own, out string noRelease));
            Assert.Null(noRelease);
            // a copy that was reported but does not pass the check (here: it is not there) is never elevated
            Assert.Null(ProtectedFolder.ProgramToElevate(new ProtectedCopy(ProtectedFolder.PathOf("roda"), false, null, false), "roda", "Roda.exe", own, out string failed));
            Assert.Contains("did not pass", failed);
        }

        [Fact]
        public void WhyNot_NeedsAnExistingFileInAFolderThatPassesTheAccessCheck()
        {
            string root = Path.Combine(_temp, "Roda");
            string program = Path.Combine(root, "PEroxide", "python.exe");
            Directory.CreateDirectory(Path.GetDirectoryName(program));
            File.WriteAllText(program, "x");

            Assert.Null(ProtectedFolder.WhyNot(program, root, _ => null));
            Assert.Contains("not there", ProtectedFolder.WhyNot(Path.Combine(root, "PEroxide", "missing.exe"), root, _ => null));
            Assert.Equal("writable by users", ProtectedFolder.WhyNot(program, root, f => f.EndsWith("PEroxide") ? "writable by users" : null));
            Assert.Equal("owned by someone", ProtectedFolder.WhyNot(program, root, f => f == root ? "owned by someone" : null));
        }

        [Fact]
        public void WhyNot_RefusesAFolderThatIsALink()
        {
            string root = Path.Combine(_temp, "Roda");
            string elsewhere = Path.Combine(_temp, "elsewhere");
            Directory.CreateDirectory(root);
            Directory.CreateDirectory(elsewhere);
            File.WriteAllText(Path.Combine(elsewhere, "python.exe"), "x");
            string link = Path.Combine(root, "PEroxide");
            using (var p = Process.Start(new ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{elsewhere}\"") { CreateNoWindow = true, UseShellExecute = false }))
                p.WaitForExit();
            try { Assert.Contains("a link", ProtectedFolder.WhyNot(Path.Combine(link, "python.exe"), root, _ => null)); }
            finally { Directory.Delete(link); }
        }

        // ---- a folder for what an administrator step keeps ----

        [Fact]
        public void TheRightsOfALockedFolder_LetEveryoneReadAndOnlyAdministratorsWrite()
        {
            var rights = ProtectedFolder.LockedRights();
            var rules = rights.GetAccessRules(true, true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>().ToList();
            Assert.True(rights.AreAccessRulesProtected);
            Assert.Null(ProtectedFolder.AccessProblem((SecurityIdentifier)rights.GetOwner(typeof(SecurityIdentifier)),
                rules.Select(r => ((SecurityIdentifier)r.IdentityReference, (int)r.FileSystemRights, true))));
            Assert.Contains(rules, r => r.IdentityReference.Equals(Users) && r.FileSystemRights.HasFlag(FileSystemRights.Read));
        }

        [Fact]
        public void Locked_MakesTheFolder_ButDoesNotUseOneThatOthersCanWriteOrThatIsALink()
        {
            string root = Path.Combine(_temp, "Roda");
            var locked = new List<string>();
            void Lock(string f) { locked.Add(f); Directory.CreateDirectory(f); }
            string Problem(string f) => locked.Contains(f) ? null : "writable by somebody";

            Assert.Equal(Path.Combine(root, "List"), ProtectedFolder.Locked("List", root, Problem, Lock));
            Assert.Equal(new[] { root, Path.Combine(root, "List") }, locked);

            // there first, made by somebody else: not used, and not made to look right
            Directory.CreateDirectory(Path.Combine(root, "Theirs"));
            Assert.Throws<IOException>(() => ProtectedFolder.Locked("Theirs", root, Problem, Lock));
            Assert.DoesNotContain(Path.Combine(root, "Theirs"), locked);

            string link = Path.Combine(root, "Link");
            using (var p = Process.Start(new ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{_temp}\"") { CreateNoWindow = true, UseShellExecute = false }))
                p.WaitForExit();
            try { Assert.Contains("a link", Assert.Throws<IOException>(() => ProtectedFolder.Locked("Link", root, _ => null, Lock)).Message); }
            finally { Directory.Delete(link); }
        }

        // ---- the elevated script's install logic, run in Windows PowerShell ----

        private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

        private static byte[] Zip(params (string Name, string Text)[] files)
        {
            using var ms = new MemoryStream();
            using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
                foreach (var (name, text) in files)
                    using (var w = new StreamWriter(zip.CreateEntry(name).Open())) w.Write(text);
            return ms.ToArray();
        }

        private (int Exit, string Output) Install(string root, byte[] zip, string hash, string tag = "peroxide-2026-12-17")
        {
            string zipFile = Path.Combine(_temp, "package.zip");
            File.WriteAllBytes(zipFile, zip);
            return Run("function Lock-Folder([string]$path) { [void][System.IO.Directory]::CreateDirectory($path) }\n"
                + $"try {{ Install-Zip '{root}' 'PEroxide' 'python.exe' '{tag}' ([System.IO.File]::ReadAllBytes('{zipFile}')) '{hash}' }} catch {{ Write-Output $_.Exception.Message; exit 1 }}\n");
        }

        private static (int Exit, string Output) Run(string code)
        {
            string script = ProtectedFolder.Functions + "\n" + code;
            var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe"),
                "-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand " + Convert.ToBase64String(Encoding.Unicode.GetBytes(script)))
            { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
            using var p = Process.Start(start);
            string output = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
            p.WaitForExit();
            return (p.ExitCode, output);
        }

        [Fact]
        public void Install_WithTheRightHash_UnpacksTheFilesAndRecordsTheRelease()
        {
            string root = Path.Combine(_temp, "Roda");
            byte[] zip = Zip(("python.exe", "new"), ("app/peroxide.py", "script"));
            var (exit, output) = Install(root, zip, Hash(zip).ToUpperInvariant());

            Assert.True(exit == 0, output);
            Assert.Equal("new", File.ReadAllText(Path.Combine(root, "PEroxide", "python.exe")));
            Assert.Equal("script", File.ReadAllText(Path.Combine(root, "PEroxide", "app", "peroxide.py")));
            Assert.Equal("peroxide-2026-12-17", File.ReadAllText(Path.Combine(root, "PEroxide", ".roda-tag")));
            Assert.False(Directory.Exists(Path.Combine(root, "PEroxide.new")));
        }

        [Fact]
        public void Install_WithAWrongHash_InstallsNothingAndKeepsTheEarlierCopy()
        {
            string root = Path.Combine(_temp, "Roda");
            Directory.CreateDirectory(Path.Combine(root, "PEroxide"));
            File.WriteAllText(Path.Combine(root, "PEroxide", "python.exe"), "earlier");
            byte[] zip = Zip(("python.exe", "tampered"));
            var (exit, output) = Install(root, zip, Hash(Zip(("python.exe", "the real one"))));

            Assert.NotEqual(0, exit);
            Assert.Contains("SHA256SUMS", output);
            Assert.Equal("earlier", File.ReadAllText(Path.Combine(root, "PEroxide", "python.exe")));
            Assert.False(Directory.Exists(Path.Combine(root, "PEroxide.new")));
        }

        [Fact]
        public void Install_WithAFileOfTheEarlierCopyInUse_KeepsIt()
        {
            string root = Path.Combine(_temp, "Roda"), earlier = Path.Combine(root, "PEroxide", "python.exe");
            Directory.CreateDirectory(Path.GetDirectoryName(earlier));
            File.WriteAllText(earlier, "earlier");
            byte[] zip = Zip(("python.exe", "new"));
            using var inUse = File.Open(earlier, FileMode.Open, FileAccess.Read, FileShare.Read);
            var (exit, output) = Install(root, zip, Hash(zip));

            Assert.NotEqual(0, exit);
            Assert.Contains("in use by another program", output);
            Assert.Equal(new[] { Path.Combine(root, "PEroxide") }, Directory.GetDirectories(root));
            Assert.Equal("earlier", new StreamReader(inUse).ReadToEnd());
        }

        [Fact]
        public void Install_WithNoHashInTheRelease_InstallsNothing()
        {
            string root = Path.Combine(_temp, "Roda");
            var (exit, _) = Install(root, Zip(("python.exe", "x")), "");
            Assert.NotEqual(0, exit);
            Assert.False(Directory.Exists(Path.Combine(root, "PEroxide")));
        }

        [Fact]
        public void Install_OfAPackageWithAFileOutsideItsFolder_InstallsNothingAndKeepsTheEarlierCopy()
        {
            string root = Path.Combine(_temp, "Roda");
            Directory.CreateDirectory(Path.Combine(root, "PEroxide"));
            File.WriteAllText(Path.Combine(root, "PEroxide", "python.exe"), "earlier");
            byte[] zip = Zip(("python.exe", "new"), ("../outside.txt", "evil"));
            var (exit, output) = Install(root, zip, Hash(zip));

            Assert.NotEqual(0, exit);
            Assert.Contains("outside its folder", output);
            Assert.False(File.Exists(Path.Combine(root, "outside.txt")));
            Assert.Equal("earlier", File.ReadAllText(Path.Combine(root, "PEroxide", "python.exe")));
        }

        [Fact]
        public void Install_OfAPackageWithoutItsProgram_InstallsNothing()
        {
            string root = Path.Combine(_temp, "Roda");
            byte[] zip = Zip(("readme.txt", "no program here"));
            var (exit, output) = Install(root, zip, Hash(zip));

            Assert.NotEqual(0, exit);
            Assert.Contains("python.exe", output);
            Assert.False(Directory.Exists(Path.Combine(root, "PEroxide")));
        }

        // a running program cannot be replaced, and a download that is not the release's must not stop the one that works
        [Theory]
        [InlineData(true, "sensors ended, new made", "new", true)]
        [InlineData(false, "", "old", true)]
        [InlineData(true, "sensors ended, ", "new", false)]
        public void APartWithAWindowsTask_HasItEndedBeforeAndMadeAfter(bool rightHash, string expected, string left, bool canMake)
        {
            string root = Path.Combine(_temp, "Roda"), zipFile = Path.Combine(_temp, "package.zip");
            Directory.CreateDirectory(Path.Combine(root, "Sincere"));
            File.WriteAllText(Path.Combine(root, "Sincere", "sincere.exe"), "old");
            File.WriteAllText(Path.Combine(root, "Sincere", ".roda-tag"), "v1");
            byte[] zip = Zip(("sincere.exe", "new"));
            File.WriteAllBytes(zipFile, zip);
            var (_, output) = Run("function Lock-Folder([string]$path) { [void][System.IO.Directory]::CreateDirectory($path) }\n"
                + "function Get-Text { '" + Hash(rightHash ? zip : new byte[] { 1 }) + "  Spoke-Sincere-9.9-sensors.zip' }\n"
                + $"function Get-Bytes {{ ,[System.IO.File]::ReadAllBytes('{zipFile}') }}\n"
                + "function Stop-Task($name, $exe) { [Console]::Write($name.Split(' ')[1] + ' ended, ') }\nfunction Remove-Task { }\n"
                + "function Add-Task($exe, $how) { if ($how -ne 'serve --install') { throw $how }; " + (canMake ? "" : "throw 'no'; ") + "[Console]::Write([System.IO.File]::ReadAllText($exe) + ' made') }\n"
                + $"$root = '{root}'; try {{ Install-Part 'sincere' 'v9.9' }} catch {{ exit 1 }}\n");
            Assert.Equal(expected, output.Split("#<")[0]);   // PowerShell writes its progress behind it
            Assert.Equal(left, File.ReadAllText(Path.Combine(root, "Sincere", "sincere.exe")));
            Assert.Equal(canMake, File.Exists(Path.Combine(root, "Sincere", ".roda-tag")));   // without it the next try starts over
        }

        // the search helper has no console and makes its task for the person, whoever typed the administrator password
        [Fact]
        public void TheSearchHelper_MakesItsTaskForThePerson_AndIsWaitedFor()
        {
            string script = ProtectedFolder.Script("aliquid", "v9.9");
            using var me = WindowsIdentity.GetCurrent();
            Assert.Contains($"$person = '{me.User.Value}'", script);

            // Windows' own script host is a program without a console, as the helper is: it ends with 7 after a moment when it gets the name
            string js = Path.Combine(_temp, "helper.js");
            File.WriteAllText(js, $"WScript.Sleep(1500); WScript.Quit(WScript.Arguments(1) == '{me.Name.Replace(@"\", @"\\")}' ? 7 : 8);");
            var (_, output) = Run($"$person = '{me.User.Value}'\ntry {{ Add-Task '{Path.Combine(Environment.SystemDirectory, "wscript.exe")}' '{js} --install PERSON' }} catch {{ [Console]::Write($_.Exception.Message) }}\n");
            Assert.Contains("ended with 7", output);
        }

        [Fact]
        public void APartTakenAway_LeavesTheOthers()
        {
            string root = Path.Combine(_temp, "Roda");
            foreach (string part in new[] { "Sincere", "PEroxide" }) Directory.CreateDirectory(Path.Combine(root, part, "app"));
            string license = Path.Combine(root, "Sincere", "app", "LICENSE");
            File.WriteAllText(license, "");
            File.WriteAllText(Path.Combine(root, "Sincere", "sincere.exe"), "");
            string remove = "function Stop-Task { }\nfunction Remove-Task { [Console]::Write('task gone') }\n" + $"$root = '{root}'; try {{ Remove-Part 'sincere' }} catch {{ [Console]::Write($_.Exception.Message); exit 1 }}\n";

            using (File.OpenRead(license))   // a file in use: nothing is taken away, also not the task
            {
                var (failed, why) = Run(remove);
                Assert.Equal(1, failed);
                Assert.Contains("in use by another program", why);
                Assert.DoesNotContain("task gone", why);
                Assert.True(File.Exists(Path.Combine(root, "Sincere", "sincere.exe")));
            }

            var (exit, output) = Run(remove);
            Assert.True(exit == 0, output);
            Assert.Contains("task gone", output);
            Assert.Equal(new[] { Path.Combine(root, "PEroxide") }, Directory.GetDirectories(root));
        }

        [Fact]
        public void TheScriptTakesTheOneFileTheSumsListForThePart()
        {
            string a = new string('a', 64), b = new string('b', 64);
            string Find(string sums) => Run($"try {{ $f = Find-InSums \"{sums}\" 'roda-*-x64.zip'; Write-Output ($f.Name + ' ' + $f.Hash) }} catch {{ Write-Output 'refused' }}\n").Output.Split('\r')[0];

            Assert.Equal("roda-0.4.1481-x64.zip " + b, Find($"{a} *RodaSetup-0.4.1481-x64.exe`n{b} *roda-0.4.1481-x64.zip`r`n"));
            Assert.Equal("refused", Find($"{a}  roda-1-x64.zip`n{b}  roda-2-x64.zip"));
            Assert.Equal("refused", Find($"{a}  roda-/../x-x64.zip"));
        }

        [Fact]
        public void TheScriptTakesOnlyAKnownPartAndATagWithoutQuotes()
        {
            Assert.Throws<ArgumentException>(() => ProtectedFolder.Script("python", "peroxide-2026-12-17"));
            Assert.Throws<ArgumentException>(() => ProtectedFolder.Script("peroxide", "x'; calc; '"));
            Assert.Throws<ArgumentException>(() => ProtectedFolder.Script("peroxide", "../x"));
            Assert.Contains("Install-Part 'roda' 'roda-0.4.1090'", ProtectedFolder.Script("roda", "roda-0.4.1090"));
        }
    }
}
