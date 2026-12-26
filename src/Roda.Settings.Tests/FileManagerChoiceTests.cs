// Licensed under the Apache License 2.0, like the rest of this tree. Dossier as the file manager (121B, 123A).
using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    public class FileManagerChoiceTests
    {
        [Theory]
        [InlineData("%WINDIR%\\explorer.exe", false)]
        [InlineData("C:\\Roda\\Dossier\\dossier.exe", true)]
        [InlineData("\"C:\\Program Files\\Dossier\\DOSSIER.EXE\"", true)]
        [InlineData("", false)]
        [InlineData(null, false)]
        public void Only_dossier_exe_counts_as_Dossier(string fileManager, bool expected)
        {
            Assert.Equal(expected, FileManagerChoice.IsDossier(fileManager));
        }

        [Fact]
        public void A_folder_goes_to_Dossier_as_it_is()
        {
            Assert.Equal("D:\\Pictures", FileManagerChoice.DossierTarget("D:\\Pictures"));
            Assert.Equal("--explorer \"D:\\Pictures\"", FileManagerChoice.DossierArguments("D:\\Pictures"));
        }

        [Fact]
        public void A_drive_root_keeps_its_closing_quote()
        {
            Assert.Equal("\"D:\\\\\"", FileManagerChoice.QuotedPath("D:\\"));
            Assert.Equal("--explorer \"D:\\\\\"", FileManagerChoice.DossierArguments("D:\\"));
            Assert.Equal("\"D:\\Pictures\"", FileManagerChoice.QuotedPath("D:\\Pictures"));
            // File Explorer opens Documents for "D:\\" (seen in a VM, 26 Dec 2026)
            Assert.Equal("\"D:\\\"", FileManagerChoice.Arguments(@"C:\Windows\explorer.exe", "D:\\"));
            Assert.Equal("\"D:\\\\\"", FileManagerChoice.Arguments(@"C:\Tools\files.exe", "D:\\"));
        }

        [Fact]
        public void This_PC_and_the_Recycle_Bin_become_Dossiers_Home_page_and_Trash()
        {
            Assert.Equal("home://", FileManagerChoice.DossierTarget("::{20D04FE0-3AEA-1069-A2D8-08002B30309D}"));
            Assert.Equal("trash://", FileManagerChoice.DossierTarget("shell:::{645FF040-5081-101B-9F08-00AA002F954E}"));
        }

        [Fact]
        public void Windows_only_places_are_left_to_Explorer()
        {
            Assert.Null(FileManagerChoice.DossierTarget("::{26EE0668-A00A-44D7-9371-BEB064C98683}"));   // Control Panel
            Assert.Null(FileManagerChoice.DossierTarget("shell:Fonts"));
            Assert.Null(FileManagerChoice.DossierTarget(""));
        }
    }
}
