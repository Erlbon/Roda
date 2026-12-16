// Licensed under the Apache License 2.0, like the rest of this tree. The Recycle Bin on the desktop (900).
using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    public class RecycleBinTests
    {
        private const string Desktop = @"C:\Users\x\Desktop";
        private const string PublicDesktop = @"C:\Users\Public\Desktop";

        [Fact]
        public void The_Recycle_Bin_is_a_desktop_icon_though_it_is_not_in_a_desktop_folder()
        {
            Assert.True(FolderView.ShownOnDesktop("::{645FF040-5081-101B-9F08-00AA002F954E}", Desktop, PublicDesktop));
            Assert.True(RecycleBin.IsBin("::{645ff040-5081-101b-9f08-00aa002f954e}"));
        }

        [Fact]
        public void The_files_of_both_desktops_stay_and_the_other_places_stay_out()
        {
            Assert.True(FolderView.ShownOnDesktop(Desktop + @"\Notes.txt", Desktop, PublicDesktop));
            Assert.True(FolderView.ShownOnDesktop(PublicDesktop + @"\Steam.lnk", Desktop, PublicDesktop));
            Assert.False(FolderView.ShownOnDesktop("::{20D04FE0-3AEA-1069-A2D8-08002B30309D}", Desktop, PublicDesktop));   // This PC
            Assert.False(FolderView.ShownOnDesktop(@"C:\Users\x\Documents", Desktop, PublicDesktop));
            Assert.False(FolderView.ShownOnDesktop(Desktop, Desktop, PublicDesktop));   // newer Windows 11 lists the Desktop itself
        }
    }
}
