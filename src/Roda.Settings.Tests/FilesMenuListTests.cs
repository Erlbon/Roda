// Roda addition (18 Dec 2026, 3840A-3845A): the Files menu's boxes as a list (FilesMenuList.cs).
using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    public class FilesMenuListTests
    {
        private static string Show(System.Collections.Generic.IEnumerable<string> list) => string.Join(",", list);

        [Fact]
        public void Nothing_saved_is_the_standard_boxes_and_they_are_saved_as_nothing()
        {
            Assert.Equal("recent,drives,documents,downloads,desktop", Show(FilesMenuList.Read(null)));
            Assert.Null(FilesMenuList.ToSave(FilesMenuList.Read(null)));
            Assert.Equal(new[] { "drives", "recent" }, FilesMenuList.ToSave(new[] { "drives", "recent" }));
        }

        [Fact]
        public void A_list_saved_before_the_Drives_box_gets_it_and_one_that_took_it_off_does_not()   // 4319C
        {
            Assert.Equal("music,recent,drives,desktop", Show(FilesMenuList.Read(new[] { "music", "recent", "desktop" })));
            var without = new[] { "recent", "documents", "downloads", "desktop" };
            Assert.Equal(Show(without), Show(FilesMenuList.Read(FilesMenuList.ToSave(without))));
        }

        [Fact]
        public void A_saved_list_loses_blanks_and_repeats_but_may_be_empty()
        {
            Assert.Equal("drives,music,D:\\Work", Show(FilesMenuList.Read(new[] { "Drives", "Music", " ", "MUSIC", "D:\\Work", "d:\\work" })));
            Assert.Empty(FilesMenuList.Read(FilesMenuList.ToSave(new string[0])));
        }

        [Fact]
        public void A_standard_box_the_list_lacks_is_missing_and_the_other_folders_are_offered()
        {
            var list = FilesMenuList.Read(new[] { "recent", "drives", "documents", "desktop", "music" });
            Assert.Equal("downloads", Show(FilesMenuList.Missing(list)));
            Assert.Equal("pictures,videos,home", Show(FilesMenuList.Chips(list)));
            Assert.Equal("recent,drives,documents,desktop,music,downloads", Show(FilesMenuList.Add(list, "downloads")));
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
