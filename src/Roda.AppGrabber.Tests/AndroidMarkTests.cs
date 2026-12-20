// Tests for the green mark on Android apps among the programs (10 Dec 2026, 2650A): an app made by the Android room is a
// shortcut in a Start menu folder "Android apps" (2651A).
using Roda.AppGrabber;
using Xunit;

namespace Roda.AppGrabber.Tests
{
    public class AndroidMarkTests
    {
        [Fact]
        public void AShortcutInTheAndroidAppsFolderIsAnAndroidApp()
        {
            Assert.True(ApplicationInfo.IsAndroidShortcut(@"C:\Users\u\AppData\Roaming\Microsoft\Windows\Start Menu\Programs\Android apps\OpenCalc.lnk"));
            Assert.True(ApplicationInfo.IsAndroidShortcut(@"C:\x\android APPS\a.LNK"));
        }

        [Fact]
        public void OtherProgramsAreNot()
        {
            Assert.False(ApplicationInfo.IsAndroidShortcut(@"C:\Users\u\AppData\Roaming\Microsoft\Windows\Start Menu\Programs\Notepad.lnk"));
            Assert.False(ApplicationInfo.IsAndroidShortcut(@"C:\x\Android apps\tool.exe"));
            Assert.False(ApplicationInfo.IsAndroidShortcut(@"C:\x\Android apps\Sub\a.lnk"));
            Assert.False(ApplicationInfo.IsAndroidShortcut(null));
            Assert.False(ApplicationInfo.IsAndroidShortcut("appx:Microsoft.WindowsCalculator"));
        }

        [Fact]
        public void AShortcutInTheWebAppsFolderIsAWebAppAndNotAnAndroidApp()   // 3910C
        {
            Assert.True(ApplicationInfo.IsWebAppShortcut(@"C:\Users\u\AppData\Roaming\Microsoft\Windows\Start Menu\Programs\Web apps\Notes.lnk"));
            Assert.False(ApplicationInfo.IsAndroidShortcut(@"C:\x\Web apps\Notes.lnk"));
            Assert.False(ApplicationInfo.IsWebAppShortcut(@"C:\x\Android apps\OpenCalc.lnk"));
            Assert.False(ApplicationInfo.IsWebAppShortcut(@"C:\x\Web apps\Sub\a.lnk"));
            Assert.False(ApplicationInfo.IsWebAppShortcut(null));
        }
    }
}
