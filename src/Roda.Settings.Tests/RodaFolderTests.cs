using System;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using Roda.Common;
using Roda.Places;
using Xunit;

namespace Roda.Settings.Tests
{
    /// <summary>
    /// 2770A step 1 (12 Dec 2026): every place Roda keeps something is asked of Roda.Places.RodaFolder; no code outside
    /// Roda.Places may build a Roda folder from Windows' profile folders itself. Step 5 (2775A 2776A): an installed Roda
    /// keeps its small files in Home and finds its folder from where it runs.
    /// </summary>
    public class RodaFolderTests : IDisposable
    {
        private readonly TempDir _temp = new TempDir();

        public void Dispose() => _temp.Dispose();

        private static string Local => Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        private static string Roaming => Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

        [Fact]
        public void The_small_files_are_in_Home_for_an_installed_Roda_and_in_the_profile_for_a_test_run()
        {
            Assert.Null(RodaFolder.RootOverride);
            Assert.Null(RodaFolder.DataOverride);
            Assert.Null(RodaFolder.FromProgram);   // the tests do not run from a Roda folder's System
            Assert.Equal(Path.Combine(Path.GetPathRoot(Environment.SystemDirectory), "Roda"), RodaFolder.DefaultRoot);
            Assert.Equal(RodaFolder.Chosen ?? RodaFolder.DefaultRoot, RodaFolder.Root);   // 2773: the chosen folder wins
            Assert.Equal(Path.Combine(RodaFolder.Root, "Home", Environment.UserName), RodaFolder.Home);   // 2775A
            Assert.Equal(Path.Combine(RodaFolder.Root, "Spokes"), RodaFolder.Spokes);   // 2771B

            bool home = RodaFolder.UsesHomeFor(null, RodaFolder.Home);
            Assert.Equal(home ? RodaFolder.Home : Path.Combine(Local, "Roda"), RodaFolder.LocalData);
            Assert.Equal(home ? RodaFolder.Home : Path.Combine(Roaming, "Roda"), RodaFolder.RoamingData);
            Assert.Equal(Path.Combine(RodaFolder.LocalData, "Updates"), RodaFolder.Updates);

            // 2776A: Roda.exe in <folder>\System means <folder>; anywhere else, the note decides
            Assert.Equal(@"D:\Roda", RodaFolder.RootOf(@"D:\Roda\System\"));
            Assert.Equal(@"E:\Stick\Roda", RodaFolder.RootOf(@"E:\Stick\Roda\system"));
            Assert.Null(RodaFolder.RootOf(@"D:\Dev\roda\src\Roda\bin\x64\Release\net10.0-windows\"));

            string empty = Temp("home");
            Assert.True(RodaFolder.UsesHomeFor(@"C:\Roda", empty));
            Assert.False(RodaFolder.UsesHomeFor(null, empty));
            File.WriteAllText(Path.Combine(empty, "settings.json"), "{}");
            Assert.True(RodaFolder.UsesHomeFor(null, empty));   // an installed Roda moved them already
        }

        [Fact]
        public void A_Home_left_behind_is_fetched_only_when_Roda_is_gone_from_there()
        {
            string old = Temp("old"), here = Temp("here");
            Directory.CreateDirectory(Path.Combine(old, "Home", "me"));
            Assert.Null(RodaFolder.LeftBehindIn(old, here, "me"));   // no settings
            File.WriteAllText(Path.Combine(old, "Home", "me", "settings.json"), "{}");
            Assert.Equal(old, RodaFolder.LeftBehindIn(old, here, "me"));
            Assert.Null(RodaFolder.LeftBehindIn(old, old, "me"));
            Assert.Null(RodaFolder.LeftBehindIn(null, here, "me"));
            Directory.CreateDirectory(Path.Combine(old, "System"));
            File.WriteAllText(Path.Combine(old, "System", "Roda.exe"), "");
            Assert.Null(RodaFolder.LeftBehindIn(old, here, "me"));   // a Roda of its own stands there: its settings stay with it
        }

        [Fact]
        public void The_old_small_files_move_into_Home_one_by_one_and_one_in_use_stays()
        {
            string old = Temp("Local"), home = Temp("Home");
            File.WriteAllText(Path.Combine(old, "settings.json"), "{\"a\":1}");
            Directory.CreateDirectory(Path.Combine(old, "Logs"));
            File.WriteAllText(Path.Combine(old, "Logs", "12-13-2026.log"), "log");
            File.WriteAllText(Path.Combine(old, "info-stamp.json"), "w11ppi");
            Directory.CreateDirectory(Path.Combine(old, "Spoke-Ego"));
            File.WriteAllText(Path.Combine(old, "Spoke-Ego", "vault.json"), "vault");
            File.WriteAllText(Path.Combine(old, "busy.txt"), "busy");
            using (new FileStream(Path.Combine(old, "busy.txt"), FileMode.Open, FileAccess.Read, FileShare.None))
                RodaPaths.MoveInto(old, home, "info-stamp.json", "Spoke-Ego");

            Assert.Equal("{\"a\":1}", File.ReadAllText(Path.Combine(home, "settings.json")));
            Assert.Equal("log", File.ReadAllText(Path.Combine(home, "Logs", "12-13-2026.log")));
            Assert.Equal("w11ppi", File.ReadAllText(Path.Combine(old, "info-stamp.json")));   // W11PPI reads it there
            Assert.Equal("vault", File.ReadAllText(Path.Combine(old, "Spoke-Ego", "vault.json")));   // and Spoke-Ego its vault
            Assert.True(File.Exists(Path.Combine(old, "busy.txt")));
            Assert.False(File.Exists(Path.Combine(old, "settings.json")));
        }

        [Fact]
        public void A_move_leaves_Roda_itself_for_its_new_copy()
        {
            string from = Temp("from"), to = Path.Combine(Temp("dest"), "Roda");
            Directory.CreateDirectory(Path.Combine(from, "System"));
            File.WriteAllText(Path.Combine(from, "System", "Roda.exe"), "running");
            Directory.CreateDirectory(Path.Combine(from, "Home", "Erl"));
            File.WriteAllText(Path.Combine(from, "Home", "Erl", "settings.json"), "{}");
            RodaFolderMove.CopyFolder(Path.Combine(from, "System"), Path.Combine(to, "System"), null, CancellationToken.None);

            var left = RodaFolderMove.Move(from, to, RodaFolderMove.Measure(from), null, CancellationToken.None, copy: true, keep: "System");
            Assert.Empty(left);
            Assert.Equal("{}", File.ReadAllText(Path.Combine(to, "Home", "Erl", "settings.json")));
            Assert.Equal("running", File.ReadAllText(Path.Combine(to, "System", "Roda.exe")));
            Assert.Equal("running", File.ReadAllText(Path.Combine(from, "System", "Roda.exe")));   // the new copy deletes it
            Assert.False(Directory.Exists(Path.Combine(from, "Home")));
        }

        [Fact]
        public void RodaPaths_asks_RodaFolder()
        {
            Assert.Equal(RodaFolder.LocalData, RodaPaths.DataFolder);
            Assert.Equal(Path.Combine(RodaFolder.LocalData, "settings.json"), RodaPaths.SettingsFile);
            Assert.Equal(Path.Combine(RodaFolder.LocalData, "Logs"), RodaPaths.LogsFolder);
            Assert.Equal(Path.Combine(RodaFolder.RoamingData, "AppConfig.xml"), RodaPaths.AppConfigFile);
            Assert.Equal(Path.Combine(RodaFolder.RoamingData, "StacksConfig.xml"), RodaPaths.StacksConfigFile);
        }

        // ---- 2772A (step 3): moving the folder ----

        [Fact]
        public void Paths_in_the_old_folder_move_and_others_stay()
        {
            Assert.Equal(@"D:\Roda\QEMU\qemu.exe", RodaFolderMove.Rebase(@"C:\Roda\QEMU\qemu.exe", @"C:\Roda", @"D:\Roda"));
            Assert.Equal(@"D:\Roda", RodaFolderMove.Rebase(@"c:\roda", @"C:\Roda\", @"D:\Roda"));
            Assert.Equal(@"C:\Roda2\x", RodaFolderMove.Rebase(@"C:\Roda2\x", @"C:\Roda", @"D:\Roda"));
            Assert.Equal(@"E:\iso\a.iso", RodaFolderMove.Rebase(@"E:\iso\a.iso", @"C:\Roda", @"D:\Roda"));
            Assert.Equal(@"--prefix ""D:\Roda\Android"" launch com.x",
                RodaFolderMove.RebaseText(@"--prefix ""C:\Roda\Android"" launch com.x", @"C:\Roda", @"D:\Roda"));
            Assert.Equal(@"D:\Roda", RodaFolderMove.Target(@"D:\"));
            Assert.Equal(@"D:\Games\Roda", RodaFolderMove.Target(@"D:\Games\Roda\"));
        }

        [Fact]
        public void A_move_is_refused_into_itself_onto_a_clash_or_without_room()
        {
            string from = Temp("from"), to = Temp("to");
            File.WriteAllText(Path.Combine(from, "a.txt"), "a");
            var m = new FolderMeasure { Bytes = 1000 };
            Assert.Null(RodaFolderMove.Check(from, to, m));
            Assert.NotNull(RodaFolderMove.Check(from, from, m));
            Assert.NotNull(RodaFolderMove.Check(from, Path.Combine(from, "inner"), m));
            Assert.NotNull(RodaFolderMove.Check(from, @"D:\Elsewhere", m, freeOverride: 999));
            File.WriteAllText(Path.Combine(to, "a.txt"), "already");
            Assert.Equal("{0} has a {1} already. Pick an empty folder, or a new one.", RodaFolderMove.Check(from, to, m).Text);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Everything_arrives_and_the_old_folder_goes(bool copy)
        {
            string from = Temp("from"), to = Path.Combine(Temp("dest"), "Roda");
            Directory.CreateDirectory(Path.Combine(from, "Machines", "Box"));
            File.WriteAllText(Path.Combine(from, "Machines", "Box", "disk.qcow2"), new string('x', 3000));
            File.WriteAllText(Path.Combine(from, "top.txt"), "top");
            var m = RodaFolderMove.Measure(from);
            long last = 0;
            var left = RodaFolderMove.Move(from, to, m, new SyncProgress(b => last = b), CancellationToken.None, copy);
            Assert.Empty(left);
            Assert.Equal(new string('x', 3000), File.ReadAllText(Path.Combine(to, "Machines", "Box", "disk.qcow2")));
            Assert.Equal("top", File.ReadAllText(Path.Combine(to, "top.txt")));
            Assert.False(Directory.Exists(from));
            Assert.Equal(m.Bytes, last);
        }

        // One file an administrator's run had made stopped the whole move to another drive (found in the VM).
        [Fact]
        public void A_file_this_account_may_not_read_stays_and_the_rest_moves()
        {
            string from = Temp("from"), to = Path.Combine(Temp("dest"), "Roda");
            string work = Path.Combine(from, "Home", "me", "FreeSpace");
            Directory.CreateDirectory(work);
            File.WriteAllText(Path.Combine(work, "look.json"), "look");
            var locked = new FileInfo(Path.Combine(work, "clean.json"));
            File.WriteAllText(locked.FullName, "clean");
            var rules = locked.GetAccessControl();
            rules.AddAccessRule(new FileSystemAccessRule(WindowsIdentity.GetCurrent().User, FileSystemRights.ReadData, AccessControlType.Deny));
            locked.SetAccessControl(rules);

            var left = RodaFolderMove.Move(from, to, RodaFolderMove.Measure(from), null, CancellationToken.None, copy: true);

            Assert.Equal(new[] { locked.FullName }, left);
            Assert.Equal(new[] { locked.FullName }, Directory.GetFiles(from, "*", SearchOption.AllDirectories));
            Assert.Equal(new[] { Path.Combine(to, "Home", "me", "FreeSpace", "look.json") }, Directory.GetFiles(to, "*", SearchOption.AllDirectories));
            Assert.Throws<UnauthorizedAccessException>(() => RodaFolderMove.CopyFolder(from, Path.Combine(to, "System"), null, CancellationToken.None));   // Roda itself comes whole or not at all
        }

        // On one drive the whole Home was renamed, and the other account's Roda looked for its own at the old place (found in the VM).
        [Theory]
        [InlineData(false, false)]
        [InlineData(true, false)]
        [InlineData(false, true)]
        public void Another_accounts_folder_stays_and_the_rest_moves_or_comes_back(bool copy, bool fails)
        {
            string from = Temp("from"), to = Path.Combine(Temp("dest"), "Roda"), home = Path.Combine(from, "Home");
            RodaFolderAccess.SetShared(from);
            Directory.CreateDirectory(Path.Combine(home, "me"));
            File.WriteAllText(Path.Combine(home, "me", "settings.json"), "{}");
            RodaFolderAccess.SetShared(home);
            string last = Path.Combine("Zlast", "a.txt");
            Directory.CreateDirectory(Path.Combine(from, "Zlast"));
            File.WriteAllText(Path.Combine(from, last), "last");
            var other = Directory.CreateDirectory(Path.Combine(home, "other"));
            File.WriteAllText(Path.Combine(other.FullName, "settings.json"), "{}");
            var mine = new FileSystemAccessRule(WindowsIdentity.GetCurrent().User, FileSystemRights.ListDirectory, AccessControlType.Deny);
            var rules = other.GetAccessControl();
            rules.AddAccessRule(mine);
            other.SetAccessControl(rules);
            try
            {
                var m = RodaFolderMove.Measure(from);
                if (fails)
                {
                    using (File.Open(Path.Combine(from, last), FileMode.Open, FileAccess.Read, FileShare.None))
                        Assert.Throws<IOException>(() => RodaFolderMove.Move(from, to, m, null, CancellationToken.None, copy));
                    Assert.True(File.Exists(Path.Combine(home, "me", "settings.json")));
                    Assert.Empty(Directory.EnumerateFileSystemEntries(to));
                }
                else
                {
                    Assert.Equal(new[] { other.FullName }, RodaFolderMove.Move(from, to, m, null, CancellationToken.None, copy));
                    Assert.True(File.Exists(Path.Combine(to, "Home", "me", "settings.json")));
                    Assert.True(File.Exists(Path.Combine(to, last)));
                    Assert.Equal(new[] { home }, Directory.GetFileSystemEntries(from));
                }
                Assert.False(Directory.Exists(Path.Combine(to, "Home", "other")));
            }
            finally
            {
                rules.RemoveAccessRule(mine);
                other.SetAccessControl(rules);
            }
            Assert.True(File.Exists(Path.Combine(other.FullName, "settings.json")));
        }

        [Fact]
        public void A_cancelled_copy_leaves_the_old_folder_whole_and_no_half_copy()
        {
            string from = Temp("from"), dest = Temp("dest"), to = Path.Combine(dest, "Roda"), home = Path.Combine(from, "Home");
            Directory.CreateDirectory(home);
            File.WriteAllText(Path.Combine(home, "a.txt"), "a");
            File.WriteAllText(Path.Combine(home, "b.txt"), "b");
            RodaFolderAccess.SetShared(from);
            RodaFolderAccess.SetShared(dest);   // as C:\ does, it leaves deleting what lies in it to that folder's own rules
            using var cancel = new CancellationTokenSource();
            var m = RodaFolderMove.Measure(from);
            Assert.Throws<OperationCanceledException>(() =>
                RodaFolderMove.Move(from, to, m, new SyncProgress(_ => cancel.Cancel()), cancel.Token, copy: true));
            Assert.Equal("a", File.ReadAllText(Path.Combine(home, "a.txt")));
            Assert.Equal("b", File.ReadAllText(Path.Combine(home, "b.txt")));
            Assert.Empty(Directory.EnumerateFileSystemEntries(to));
            Directory.Delete(to);   // stayed for good before, empty (found in the VM)
        }

        // ---- 2773 (step 4): the first put asks only while no folder is set ----

        // Home and Machines have rules that give their maker no right to rename or delete them (found in the VM).
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_shared_folder_Roda_made_moves_too(bool copy)
        {
            string from = Temp("from"), to = Path.Combine(Temp("dest"), "Roda");
            RodaFolderAccess.SetShared(from);
            string home = Path.Combine(from, "Home");
            Directory.CreateDirectory(Path.Combine(home, "me"));
            File.WriteAllText(Path.Combine(home, "me", "settings.json"), "{}");
            RodaFolderAccess.SetShared(home);

            RodaFolderMove.Move(from, to, RodaFolderMove.Measure(from), null, CancellationToken.None, copy);

            Assert.True(File.Exists(Path.Combine(to, "Home", "me", "settings.json")));
            Assert.False(Directory.Exists(from));
        }

        [Fact]
        public void The_first_put_asks_only_when_nothing_is_set_and_the_folder_is_empty()
        {
            string root = Temp("root");
            Assert.Equal(FolderStep.Go, RodaFolder.FirstPut(chosen: true, root));
            Assert.Equal(FolderStep.Ask, RodaFolder.FirstPut(chosen: false, root));
            Assert.Equal(FolderStep.Ask, RodaFolder.FirstPut(chosen: false, Path.Combine(root, "not-there")));
            Directory.CreateDirectory(Path.Combine(root, "System"));
            Directory.CreateDirectory(Path.Combine(root, "Home"));
            Assert.Equal(FolderStep.Ask, RodaFolder.FirstPut(chosen: false, root));   // 2775A: Roda and its homes are not things
            Directory.CreateDirectory(Path.Combine(root, "QEMU"));
            Assert.Equal(FolderStep.KeepQuietly, RodaFolder.FirstPut(chosen: false, root));
            Assert.True(RodaFolderMove.IsInside(Path.Combine(root, "Spokes", "Vigil"), root));
            Assert.False(RodaFolderMove.IsInside(root + "2", root));
        }

        [Fact]
        public void Deleting_a_folder_with_a_junction_in_it_removes_the_link_and_not_its_target()
        {
            string roda = Temp("rodafolder"), outside = Temp("outside");
            File.WriteAllText(Path.Combine(outside, "precious.txt"), "keep");
            string link = Path.Combine(roda, "link");
            using (var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{outside}\"") { CreateNoWindow = true, UseShellExecute = false }))
                p.WaitForExit();
            Assert.True(Directory.Exists(link));

            RodaFolderMove.Delete(roda);

            Assert.False(Directory.Exists(roda));
            Assert.Equal("keep", File.ReadAllText(Path.Combine(outside, "precious.txt")));
        }

        private sealed class SyncProgress : IProgress<long>
        {
            private readonly Action<long> _report;
            public SyncProgress(Action<long> report) { _report = report; }
            public void Report(long value) => _report(value);
        }

        private string Temp(string name)
        {
            string dir = Path.Combine(_temp.Path, name);
            Directory.CreateDirectory(dir);
            return dir;
        }

        [Fact]
        public void No_code_builds_a_Roda_folder_in_the_profile_itself()
        {
            string src = AppContext.BaseDirectory;
            while (src != null && !File.Exists(Path.Combine(src, "Roda.sln"))) src = Path.GetDirectoryName(src);
            Assert.NotNull(src);
            string[] bad = Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
                .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                         && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")
                         && !f.Contains(".Tests" + Path.DirectorySeparatorChar)
                         && !f.Contains("Roda.Places" + Path.DirectorySeparatorChar))
                .SelectMany(f => File.ReadLines(f).Select((line, i) => (f, line, i)))
                .Where(x => x.line.Contains("\"Roda\"")
                         && (x.line.Contains("SpecialFolder.LocalApplicationData") || x.line.Contains("SpecialFolder.ApplicationData")))
                .Select(x => $"{Path.GetRelativePath(src, x.f)}:{x.i + 1}")
                .ToArray();
            Assert.True(bad.Length == 0, "Ask Roda.Places.RodaFolder instead: " + string.Join(", ", bad));
        }
    }
}
