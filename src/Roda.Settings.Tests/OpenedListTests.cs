// Roda addition (25 Dec 2026, card 4255A): what "Where was I" reads from Windows' own list (OpenedList.cs).
using System;
using System.IO;
using System.Linq;
using System.Threading;
using ManagedShell.ShellFolders;
using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    public class OpenedListTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "roda-opened-" + Guid.NewGuid().ToString("N"));

        public OpenedListTests() => Directory.CreateDirectory(Path.Combine(_root, "Recent"));

        public void Dispose()
        {
            // ShellLinkHelper leaves its shell objects to the garbage collector, and until then they hold the shortcuts open
            GC.Collect();
            GC.WaitForPendingFinalizers();
            Directory.Delete(_root, true);
        }

        private string Link(string name, string target, DateTime opened)
        {
            string link = Path.Combine(_root, "Recent", name + ".lnk");
            ShellLinkHelper.CreateAndSave(target, link);
            File.SetLastWriteTime(link, opened);
            return link;
        }

        [Fact]
        public void The_list_is_newest_first_with_each_file_once_and_leaves_the_shortcuts_as_they_were()
        {
            string letter = Path.Combine(_root, "Bank", "letter.txt"), gone = Path.Combine(_root, "Bank", "gone.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(letter));
            File.WriteAllText(letter, "");
            File.WriteAllText(gone, "");
            DateTime day = new DateTime(2026, 12, 22, 14, 10, 0);
            string first = Link("letter", letter, day);
            Link("letter (2)", letter, day.AddHours(-3));
            Link("Bank", Path.GetDirectoryName(letter), day.AddHours(1));
            string away = Link("gone", gone, day.AddDays(-1));
            File.Delete(gone);
            File.WriteAllText(Path.Combine(_root, "Recent", "no shortcut.lnk"), "x");
            byte[] before = File.ReadAllBytes(away);

            var list = OpenedList.Read(Path.Combine(_root, "Recent"), CancellationToken.None);

            Assert.Equal(new[] { ("Bank", true), ("letter.txt", false), ("gone.txt", false) }, list.Select(f => (f.Name, f.IsFolder)).ToArray());
            Assert.Equal(day, list[1].Opened);
            Assert.Equal(Path.GetDirectoryName(letter), list[1].Folder);
            Assert.True(OpenedList.Matches(list[1], "LETT bank"));
            Assert.False(OpenedList.Matches(list[1], "letter tax"));
            Assert.Equal(before, File.ReadAllBytes(away));
            Assert.Equal(day, File.GetLastWriteTime(first));
        }
    }
}
