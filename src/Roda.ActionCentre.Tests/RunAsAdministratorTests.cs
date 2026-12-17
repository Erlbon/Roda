using System.Windows.Input;
using Roda.Common;
using Xunit;

namespace Roda.ActionCentre.Tests
{
    /// <summary>"Run as administrator" on the right-click menus and Ctrl+Shift+click (868).</summary>
    public class RunAsAdministratorTests
    {
        [Theory]
        [InlineData(ModifierKeys.Control | ModifierKeys.Shift, true)]
        [InlineData(ModifierKeys.Control | ModifierKeys.Shift | ModifierKeys.Alt, true)]
        [InlineData(ModifierKeys.Shift, false)]   // Shift+click is a new copy
        [InlineData(ModifierKeys.Control, false)]
        [InlineData(ModifierKeys.None, false)]
        public void Ctrl_Shift_click_asks_for_administrator(ModifierKeys modifiers, bool expected) =>
            Assert.Equal(expected, RunAsAdministrator.IsRequested(modifiers));

        [Theory]
        [InlineData(@"C:\Windows\System32\notepad.exe", true)]
        [InlineData(@"C:\Users\x\Desktop\Tool.lnk", true)]
        [InlineData(@"C:\Windows\System32\ApplicationFrameHost.exe", false)]   // the Store apps' host, not the app
        [InlineData(@"C:\Windows\System32\applicationframehost.EXE", false)]
        [InlineData(@"C:\Windows\explorer.exe", false)]   // File Explorer windows: a bare explorer.exe runs as a second shell (VM 17 Dec)
        [InlineData(@"C:\Windows\EXPLORER.EXE", false)]
        [InlineData("", false)]
        [InlineData("  ", false)]
        [InlineData(null, false)]
        public void Only_a_real_program_file_can_run_as_administrator(string path, bool expected) =>
            Assert.Equal(expected, RunAsAdministrator.CanRun(path));

        [Fact]
        public void Nothing_to_start_is_not_started() => Assert.False(RunAsAdministrator.Start(""));

        [Theory]
        [InlineData(@"C:\Windows\explorer.exe")]
        [InlineData(@"C:\Windows\System32\ApplicationFrameHost.exe")]
        public void A_middle_click_new_copy_of_Explorer_or_a_Store_app_starts_nothing(string path) =>
            Assert.False(RunAsAdministrator.StartNewCopy(path));
    }
}
