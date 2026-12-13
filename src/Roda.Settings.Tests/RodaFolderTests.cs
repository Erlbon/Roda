using System;
using System.IO;
using System.Linq;
using System.Threading;
using Roda.Common;
using Roda.Places;
using Xunit;

namespace Roda.Settings.Tests
{
    /// <summary>
    /// 2770A step 1 (12 Dec 2026): every place Roda keeps something is asked of Roda.Places.RodaFolder. Step 1 moves
    /// nothing, so the places are the ones Roda used before; and no code outside Roda.Places may build a Roda folder
    /// from Windows' profile folders itself, so the later steps (the chosen folder, everything in it) change one file.
    /// </summary>
    public class RodaFolderTests
    {
        private static string Local => Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        private static string Roaming => Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

        [Fact]
        public void Step_one_keeps_every_place_where_it_was()
        {
            Assert.Null(RodaFolder.RootOverride);
            Assert.Null(RodaFolder.DataOverride);
            Assert.Equal(Path.Combine(Path.GetPathRoot(Environment.SystemDirectory), "Roda"), RodaFolder.DefaultRoot);
            Assert.Equal(RodaFolder.Chosen ?? RodaFolder.DefaultRoot, RodaFolder.Root);   // 2773: the chosen folder wins
            Assert.Equal(Path.Combine(Local, "Roda"), RodaFolder.LocalData);
            Assert.Equal(Path.Combine(Roaming, "Roda"), RodaFolder.RoamingData);
            Assert.Equal(Path.Combine(Local, "Roda", "Updates"), RodaFolder.Updates);
            Assert.Equal(Path.Combine(Local, "Roda", "add-apk"), RodaFolder.ApkQueue);
            Assert.Equal(Path.Combine(Local, "Roda", "AiPictures"), RodaFolder.AiPictures);
            Assert.Equal(Path.Combine(Local, "Roda", "Web"), RodaFolder.Web);
            Assert.Equal(Path.Combine(Local, "Roda", "AiClients"), RodaFolder.InLocalData("AiClients"));
            Assert.Equal(Path.Combine(RodaFolder.Root, "Spokes"), RodaFolder.Spokes);   // 2771B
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

        [Fact]
        public void A_cancelled_copy_leaves_the_old_folder_whole_and_no_half_copy()
        {
            string from = Temp("from"), to = Path.Combine(Temp("dest"), "Roda");
            File.WriteAllText(Path.Combine(from, "a.txt"), "a");
            File.WriteAllText(Path.Combine(from, "b.txt"), "b");
            using var cancel = new CancellationTokenSource();
            var m = RodaFolderMove.Measure(from);
            Assert.Throws<OperationCanceledException>(() =>
                RodaFolderMove.Move(from, to, m, new SyncProgress(_ => cancel.Cancel()), cancel.Token, copy: true));
            Assert.Equal("a", File.ReadAllText(Path.Combine(from, "a.txt")));
            Assert.Equal("b", File.ReadAllText(Path.Combine(from, "b.txt")));
            Assert.Empty(Directory.EnumerateFileSystemEntries(to));
        }

        // ---- 2773 (step 4): the first put asks only while no folder is set ----

        [Fact]
        public void The_first_put_asks_only_when_nothing_is_set_and_the_folder_is_empty()
        {
            string root = Temp("root");
            Assert.Equal(FolderStep.Go, RodaFolder.FirstPut(chosen: true, root));
            Assert.Equal(FolderStep.Ask, RodaFolder.FirstPut(chosen: false, root));
            Assert.Equal(FolderStep.Ask, RodaFolder.FirstPut(chosen: false, Path.Combine(root, "not-there")));
            Directory.CreateDirectory(Path.Combine(root, "QEMU"));
            Assert.Equal(FolderStep.KeepQuietly, RodaFolder.FirstPut(chosen: false, root));
            Assert.True(RodaFolderMove.IsInside(Path.Combine(root, "Spokes", "Vigil"), root));
            Assert.False(RodaFolderMove.IsInside(root + "2", root));
        }

        private sealed class SyncProgress : IProgress<long>
        {
            private readonly Action<long> _report;
            public SyncProgress(Action<long> report) { _report = report; }
            public void Report(long value) => _report(value);
        }

        private static string Temp(string name)
        {
            string dir = Path.Combine(Path.GetTempPath(), "roda-folder-tests", Guid.NewGuid().ToString("N"), name);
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
