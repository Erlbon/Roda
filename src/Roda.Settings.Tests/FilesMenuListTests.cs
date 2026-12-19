// Roda addition (18 Dec 2026, 3840A-3845A): the Files menu's boxes as a list (FilesMenuList.cs).
using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    public class FilesMenuListTests
    {
        private static string Show(System.Collections.Generic.IEnumerable<string> list) => string.Join(",", list);

        [Fact]
        public void Nothing_saved_is_the_standard_four_and_the_standard_four_are_saved_as_nothing()
        {
            Assert.Equal("recent,documents,downloads,desktop", Show(FilesMenuList.Read(null)));
            Assert.Null(FilesMenuList.ToSave(FilesMenuList.Read(null)));
            Assert.Equal(new[] { "documents", "recent" }, FilesMenuList.ToSave(new[] { "documents", "recent" }));
        }

        [Fact]
        public void A_saved_list_loses_blanks_and_repeats_but_may_be_empty()
        {
            Assert.Equal("music,D:\\Work", Show(FilesMenuList.Read(new[] { "Music", " ", "MUSIC", "D:\\Work", "d:\\work" })));
            Assert.Empty(FilesMenuList.Read(new string[0]));
        }

        [Fact]
        public void A_box_moves_a_step_but_not_past_the_ends()
        {
            var list = FilesMenuList.Read(null);
            Assert.Equal("documents,recent,downloads,desktop", Show(FilesMenuList.Move(list, "recent", 1)));
            Assert.Equal("recent,documents,downloads,desktop", Show(FilesMenuList.Move(list, "recent", -1)));
            Assert.Equal("recent,documents,downloads,desktop", Show(FilesMenuList.Move(list, "desktop", 1)));
        }

        [Fact]
        public void A_box_dropped_on_another_takes_its_place_and_dropped_on_nothing_goes_last()
        {
            var list = FilesMenuList.Read(null);
            Assert.Equal("documents,downloads,recent,desktop", Show(FilesMenuList.MoveTo(list, "recent", "downloads")));
            Assert.Equal("desktop,recent,documents,downloads", Show(FilesMenuList.MoveTo(list, "desktop", "recent")));
            Assert.Equal("documents,downloads,desktop,recent", Show(FilesMenuList.MoveTo(list, "recent", null)));
        }

        [Fact]
        public void A_box_taken_off_is_offered_again_before_the_other_folders()
        {
            var list = FilesMenuList.Remove(FilesMenuList.Read(null), "downloads");
            Assert.Equal("downloads,music,pictures,videos,home", Show(FilesMenuList.Chips(list)));
            Assert.Equal("recent,documents,desktop,downloads", Show(FilesMenuList.Add(list, "downloads")));
            Assert.Equal(Show(list), Show(FilesMenuList.Add(list, "DESKTOP")));
        }

        [Fact]
        public void A_whole_drive_or_the_Windows_folder_cannot_be_a_box()
        {
            Assert.NotNull(FilesMenuList.Refuse("D:\\", "C:\\Windows"));
            Assert.NotNull(FilesMenuList.Refuse("C:\\Windows", "C:\\Windows"));
            Assert.NotNull(FilesMenuList.Refuse("C:\\Windows\\System32", "C:\\Windows"));
            Assert.Null(FilesMenuList.Refuse("C:\\WindowsApps", "C:\\Windows"));
            Assert.Null(FilesMenuList.Refuse("D:\\Work\\Taxes", "C:\\Windows"));
        }
    }
}
