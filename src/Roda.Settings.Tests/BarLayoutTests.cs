// Roda addition (10 Dec 2026, cards 2612B, 2616A). The menu bar's layout rules: the centre, the » fold, the folder marks
// and what a file dropped on a folder button does. Paths are made up; nothing is read or written.
using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    public class BarLayoutTests
    {
        [Fact]
        public void The_desktop_button_sits_in_the_middle_and_never_moves() // 2612B
        {
            Assert.Equal(710, BarLayout.CentreLeft(1646, 226));
            Assert.Equal(0, BarLayout.CentreLeft(100, 300));   // never below the left edge
            // the button's centre is the bar's centre whatever its own width
            foreach (double w in new[] { 120.0, 226.0, 301.5 })
                Assert.Equal(1646 / 2.0, BarLayout.CentreLeft(1646, w) + w / 2, 6);
        }

        [Fact]
        public void Every_folder_shows_when_there_is_room() // 2612B
        {
            Assert.Equal(5, BarLayout.FoldedVisibleCount(5, 32, 160, 30));
            Assert.Equal(5, BarLayout.FoldedVisibleCount(5, 32, 161, 30));
            Assert.Equal(0, BarLayout.FoldedVisibleCount(0, 32, 100, 30));
        }

        [Fact]
        public void The_last_folders_fold_into_the_more_menu() // 2612B
        {
            // 6 folders of 32 need 192; 150 leaves room for 3 beside the » button of 30 (3 x 32 + 30 = 126; 4 x 32 + 30 = 158)
            Assert.Equal(3, BarLayout.FoldedVisibleCount(6, 32, 150, 30));
            // exactly enough for 4 with the » button
            Assert.Equal(4, BarLayout.FoldedVisibleCount(6, 32, 158, 30));
            // with no room at all every folder is folded, never a negative count
            Assert.Equal(0, BarLayout.FoldedVisibleCount(6, 32, 10, 30));
            // one folder too many folds exactly one, and the » button takes its place
            Assert.Equal(5, BarLayout.FoldedVisibleCount(6, 32, 191, 30));
        }

        [Fact]
        public void A_page_marks_Documents_and_an_arrow_Downloads() // 2616A
        {
            const string docs = @"X:\Alice\Documents", down = @"X:\Alice\Downloads";
            Assert.Equal(FolderMarkKind.Page, BarLayout.MarkFor(docs, "Documents", docs, down).Kind);
            Assert.Equal(FolderMarkKind.Page, BarLayout.MarkFor(docs + @"\", "Whatever", docs, down).Kind);
            Assert.Equal(FolderMarkKind.Arrow, BarLayout.MarkFor(down, "Downloads", docs, down).Kind);
            Assert.Equal(FolderMarkKind.Arrow, BarLayout.MarkFor(@"Y:\Elsewhere\Nedlastinger", "Nedlastinger", docs, down).Kind);
        }

        [Fact]
        public void A_folder_of_your_own_gets_its_first_letter() // 2616A
        {
            FolderMark m = BarLayout.MarkFor(@"X:\Alice\work notes", "work notes", @"X:\Alice\Documents", @"X:\Alice\Downloads");
            Assert.Equal(FolderMarkKind.Letter, m.Kind);
            Assert.Equal("W", m.Letter);
            Assert.Equal("5", BarLayout.MarkFor(@"X:\5-things", "", @"X:\d", @"X:\e").Letter);   // no display name: the folder's own
            Assert.Equal("?", BarLayout.MarkFor("", "", "", "").Letter);
            Assert.Equal("Æ", BarLayout.MarkFor(@"X:\æble", "æble", "", "").Letter);
        }

        [Fact]
        public void A_drop_moves_on_the_same_drive_and_copies_from_another() // 2616A
        {
            string[] fromX = { @"X:\Alice\Desktop\a.txt" };
            Assert.Equal(DropAction.Move, BarLayout.DropActionFor(fromX, @"X:\Projects", false, false));
            Assert.Equal(DropAction.Copy, BarLayout.DropActionFor(fromX, @"Y:\Projects", false, false));
            Assert.Equal(DropAction.Copy, BarLayout.DropActionFor(fromX, @"X:\Projects", true, false));   // Ctrl: copy
            Assert.Equal(DropAction.Move, BarLayout.DropActionFor(fromX, @"Y:\Projects", false, true));    // Shift: move
        }

        [Fact]
        public void Nothing_happens_when_the_file_is_already_there_or_is_the_folder() // 2616A
        {
            Assert.Equal(DropAction.None, BarLayout.DropActionFor(new[] { @"X:\Projects\a.txt" }, @"X:\Projects", false, false));
            Assert.Equal(DropAction.None, BarLayout.DropActionFor(new[] { @"X:\Projects" }, @"X:\Projects", false, false));
            Assert.Equal(DropAction.None, BarLayout.DropActionFor(new string[0], @"X:\Projects", false, false));
            Assert.Equal(DropAction.None, BarLayout.DropActionFor(null, @"X:\Projects", false, false));
            // one that is already there plus one that is not: the drop still happens
            Assert.Equal(DropAction.Move, BarLayout.DropActionFor(new[] { @"X:\Projects\a.txt", @"X:\Other\b.txt" }, @"X:\Projects", false, false));
        }
    }
}
