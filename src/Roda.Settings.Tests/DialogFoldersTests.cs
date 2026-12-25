// Roda addition (25 Dec 2026, card 4254A): the folders offered beside another program's Open or Save box (DialogFolders.cs).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    public class DialogFoldersTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "roda-dialog-" + Guid.NewGuid().ToString("N"));

        public DialogFoldersTests() => Directory.CreateDirectory(_root);

        public void Dispose() => Directory.Delete(_root, true);

        private string Folder(string name) => Directory.CreateDirectory(Path.Combine(_root, name)).FullName;

        private string Dossier(params string[] panel)
        {
            string file = Path.Combine(_root, "dossier.ini");
            File.WriteAllLines(file, new[] { "[home]", @"left=C:\\Not this one", "[panel]" }.Concat(panel).Append("[view]").Append(@"current=C:\\Nor this"));
            return file;
        }

        [Fact]
        public void Dossiers_folder_is_the_one_it_is_in_and_from_an_older_Dossier_its_left_panel_at_closing()
        {
            Assert.Equal(@"D:\Skjema æøå\2026", DialogFolders.InDossier(Dossier(@"current=D:\\Skjema æøå\\2026", @"left=C:\\Old")));
            Assert.Equal(@"C:\Bills, paid", DialogFolders.InDossier(Dossier(@"left=""C:\\Bills, paid""", @"left_tabs=C:\\x, C:\\y")));
            Assert.Null(DialogFolders.InDossier(Path.Combine(_root, "no Dossier here.ini")));
            Assert.Null(DialogFolders.NowInDossier(Dossier(@"left=C:\\Old")));   // where it was when it last closed, not now (4253A)
        }

        [Fact]
        public void The_programs_own_folder_is_its_newest_entry_in_Windows_list()
        {
            var entries = new Dictionary<string, byte[]>
            {
                ["0"] = Entry("writer.exe", Folder("older")), ["1"] = Entry("Writer.exe", Folder("newer")), ["2"] = Entry("other.exe", Folder("another")),
            };
            byte[] order = MemoryMarshal.AsBytes(new[] { 2, 1, 0, -1 }.AsSpan()).ToArray();

            Assert.Equal(Path.Combine(_root, "newer"), DialogFolders.LastUsed("writer.EXE", order, n => entries[n]));
            Assert.Null(DialogFolders.LastUsed("new.exe", order, n => entries[n]));
        }

        [Fact]
        public async Task A_folder_is_offered_once_and_one_that_is_gone_not_at_all()
        {
            string work = Folder("work");

            var same = await DialogFolders.Read("roda-no-such-program.exe", Dossier("current=" + work.Replace(@"\", @"\\")), work.ToUpperInvariant() + @"\");
            var gone = await DialogFolders.Read("roda-no-such-program.exe", Dossier(@"current=sftp://server/work"), Path.Combine(_root, "gone"));

            Assert.Equal(new[] { new DialogFolder("In Dossier", work) }, same);
            Assert.Empty(gone);
        }

        private static byte[] Entry(string program, string folder)
        {
            IntPtr items = ILCreateFromPath(folder);
            var list = new byte[ILGetSize(items)];
            Marshal.Copy(items, list, 0, list.Length);
            ILFree(items);
            return Encoding.Unicode.GetBytes(program + "\0").Concat(list).ToArray();
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr ILCreateFromPath(string path);
        [DllImport("shell32.dll")] private static extern int ILGetSize(IntPtr items);
        [DllImport("shell32.dll")] private static extern void ILFree(IntPtr items);
    }
}
