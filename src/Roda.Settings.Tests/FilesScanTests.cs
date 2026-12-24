// Roda addition (13 Dec 2026, 3000A): what the Files menu reads from a folder (FilesScan.cs).
using System;
using System.IO;
using System.Linq;
using System.Threading;
using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    public class FilesScanTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "roda-files-" + Guid.NewGuid().ToString("N"));

        public FilesScanTests() => Directory.CreateDirectory(_root);

        public void Dispose() => Directory.Delete(_root, true);

        private string Put(string relative, int bytes, DateTime changed)
        {
            string path = Path.Combine(_root, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, new byte[bytes]);
            File.SetLastWriteTime(path, changed);
            return path;
        }

        [Fact]
        public void The_walk_sizes_each_subfolder_and_finds_the_newest_work_anywhere_below()
        {
            DateTime day = new DateTime(2026, 12, 13, 12, 0, 0);
            Put(@"Taxes\receipts.xlsx", 1000, day.AddDays(-3));
            Put(@"Taxes\2025\bank.pdf", 500, day.AddDays(-1));
            Put(@"Club\.git\index", 4000, day);                    // a tool's own folder: counted in the size, never "recent"
            Put(@"Club\letter.docx", 200, day.AddHours(-1));
            Put(@"Club\~$letter.docx", 10, day.AddMinutes(-5));    // Word's lock file
            Put(@"notes.txt", 50, day.AddDays(-2));

            FolderWalk walk = FilesScan.Walk(_root, 3, CancellationToken.None);

            Assert.Equal(1500, walk.Sizes[Path.Combine(_root, "Taxes")]);
            Assert.Equal(4210, walk.Sizes[Path.Combine(_root, "Club")]);
            Assert.Equal(new[] { "letter.docx", "bank.pdf", "notes.txt" }, walk.Newest.Select(f => f.Name).ToArray());

            FolderTop top = FilesScan.Top(_root, 5);
            Assert.Equal(new[] { "Club", "Taxes" }, top.Subfolders.Select(Path.GetFileName).ToArray());
            Assert.Equal(new[] { "notes.txt" }, top.Files.Select(f => f.Name).ToArray());
        }

        // 24 Dec 2026: the Files menu left such a folder out, though it can be opened
        [Fact]
        public void A_folder_with_nothing_in_it_is_told_from_one_that_only_weighs_nothing()
        {
            Directory.CreateDirectory(Path.Combine(_root, "New folder"));
            Put(@"Marks\empty.txt", 0, DateTime.Now);
            Put(@"Taxes\bank.pdf", 500, DateTime.Now);

            FolderWalk walk = FilesScan.Walk(_root, 3, CancellationToken.None);

            Assert.Equal(new[] { Path.Combine(_root, "New folder") }, walk.Empty);
            Assert.Equal(0, walk.Sizes[Path.Combine(_root, "Marks")]);
        }

        [Fact]
        public void A_junction_is_not_followed_out_of_the_folder()
        {
            string outside = Path.Combine(Path.GetTempPath(), "roda-files-out-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(outside);
            try
            {
                File.WriteAllBytes(Path.Combine(outside, "big.bin"), new byte[5000]);
                Put(@"Real\a.bin", 100, DateTime.Now);
                MakeJunction(Path.Combine(_root, "Real", "Link"), outside);
                MakeJunction(Path.Combine(_root, "TopLink"), outside);

                FolderWalk walk = FilesScan.Walk(_root, 5, CancellationToken.None);

                Assert.Equal(100, walk.Sizes[Path.Combine(_root, "Real")]);
                Assert.False(walk.Sizes.ContainsKey(Path.Combine(_root, "TopLink")));
            }
            finally
            {
                Directory.Delete(Path.Combine(_root, "Real", "Link"));   // a junction: removes the link only
                Directory.Delete(Path.Combine(_root, "TopLink"));
                Directory.Delete(outside, true);
            }
        }

        private static void MakeJunction(string link, string target)
        {
            using var mk = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", "/c mklink /J \"" + link + "\" \"" + target + "\"") { UseShellExecute = false, CreateNoWindow = true });
            mk.WaitForExit();
            Assert.True(Directory.Exists(link));
        }

        [Fact]
        public void A_walk_that_runs_out_of_time_gives_no_size_rather_than_a_wrong_one()
        {
            Put(@"Big\a.bin", 100, DateTime.Now);
            using var stop = new CancellationTokenSource();
            stop.Cancel();

            FolderWalk walk = FilesScan.Walk(_root, 3, stop.Token);

            Assert.False(walk.Sizes.ContainsKey(Path.Combine(_root, "Big")));
        }
    }
}
