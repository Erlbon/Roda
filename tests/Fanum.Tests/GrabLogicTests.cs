// Roda addition (new file). Licensed under the Apache License 2.0.
// Moved to Spoke-Fanum on 11 Dec 2026 from Roda (src/Roda.ScreenGrab.Tests/GrabLogicTests.cs); the dates and cards below are Roda's.
// Tests for the screen grabber's rules (GrabLogic): Erlend's answers of 4 Dec 2026, cards 922C-925B.

using Fanum.Engine;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using Xunit;

namespace Fanum.Tests
{
    public class GrabLogicTests
    {
        private static readonly DateTime When = new DateTime(2026, 12, 4, 14, 15, 3);

        [Fact]
        public void FileName_IsDateTimeDashName_JpgByDefault()
        {
            Assert.Equal("2026-12-04 141503 - Notepad.jpg", GrabLogic.FileName(When, "Notepad", null));
            Assert.Equal("2026-12-04 141503 - Notepad.jpg", GrabLogic.FileName(When, "Notepad", "jpg"));
            Assert.Equal("2026-12-04 141503 - Notepad.png", GrabLogic.FileName(When, "Notepad", "PNG"));
            Assert.Equal("2026-12-04 141503 - Notepad.jpg", GrabLogic.FileName(When, "Notepad", "bmp"));
        }

        [Fact]
        public void FileName_UsesTwentyFourHourClock()
        {
            Assert.Equal("2026-12-04 090502 - X.jpg", GrabLogic.FileName(new DateTime(2026, 12, 4, 9, 5, 2), "X", "jpg"));
            Assert.Equal("2026-12-04 230000 - X.jpg", GrabLogic.FileName(new DateTime(2026, 12, 4, 23, 0, 0), "X", "jpg"));
        }

        [Fact]
        public void FileName_WithoutName_IsDateAndTimeOnly()
        {
            Assert.Equal("2026-12-04 141503.jpg", GrabLogic.FileName(When, null, "jpg"));
            Assert.Equal("2026-12-04 141503.jpg", GrabLogic.FileName(When, "   ", "jpg"));
            Assert.Equal("2026-12-04 141503.jpg", GrabLogic.FileName(When, "<>:\"/|?*", "jpg"));
        }

        [Fact]
        public void CleanName_ForbiddenCharactersBecomeOneSpace()
        {
            Assert.Equal("C Temp report.txt - Notepad", GrabLogic.CleanName("C:\\Temp\\report.txt - Notepad"));
            Assert.Equal("a b", GrabLogic.CleanName("a<>:\"/|?*b"));
            Assert.Equal("https example.com page - Google Chrome", GrabLogic.CleanName("https://example.com/page - Google Chrome"));
        }

        [Fact]
        public void CleanName_CollapsesWhiteSpaceAndTrimsEnd()
        {
            Assert.Equal("a b c", GrabLogic.CleanName("  a \t\r\n b   c  "));
            Assert.Equal("Loading", GrabLogic.CleanName("Loading..."));
        }

        [Fact]
        public void CleanName_IsCapped()
        {
            string s = GrabLogic.CleanName(new string('x', 300));
            Assert.Equal(GrabLogic.MaxNameLength, s.Length);
        }

        [Fact]
        public void NameFor_TitleFirstThenProgram()
        {
            Assert.Equal("Inbox", GrabLogic.NameFor(new WindowInfo { Title = " Inbox ", Program = "Outlook" }));
            Assert.Equal("Outlook", GrabLogic.NameFor(new WindowInfo { Title = "", Program = "Outlook" }));
            Assert.Equal("", GrabLogic.NameFor(null));
        }

        [Fact]
        public void AfterGrab_SavesAndCopies()
        {
            Assert.True(GrabLogic.Saves(AfterGrab.SaveAndCopy));
            Assert.True(GrabLogic.Copies(AfterGrab.SaveAndCopy));
            Assert.True(GrabLogic.Saves(AfterGrab.SaveOnly));
            Assert.False(GrabLogic.Copies(AfterGrab.SaveOnly));
            Assert.False(GrabLogic.Saves(AfterGrab.CopyOnly));
            Assert.True(GrabLogic.Copies(AfterGrab.CopyOnly));
        }

        [Theory]
        [InlineData(0, AfterGrab.SaveAndCopy)]
        [InlineData(1, AfterGrab.SaveOnly)]
        [InlineData(2, AfterGrab.CopyOnly)]
        [InlineData(3, AfterGrab.SaveAndCopy)]
        [InlineData(-1, AfterGrab.SaveAndCopy)]
        public void AfterFromSetting_UnknownIsDefault(int value, AfterGrab expected)
        {
            Assert.Equal(expected, GrabLogic.AfterFromSetting(value));
        }

        [Theory]
        [InlineData(0, 0)]
        [InlineData(3, 3)]
        [InlineData(5, 5)]
        [InlineData(10, 10)]
        [InlineData(4, 0)]
        [InlineData(-3, 0)]
        public void DelayFromSetting_OnlyOfferedValues(int value, int expected)
        {
            Assert.Equal(expected, GrabLogic.DelayFromSetting(value));
        }

        [Fact]
        public void WindowAt_TakesTopMost()
        {
            var top = new WindowInfo { Title = "top", Bounds = new Rectangle(100, 100, 200, 200) };
            var under = new WindowInfo { Title = "under", Bounds = new Rectangle(0, 0, 1000, 1000) };
            var list = new List<WindowInfo> { top, under };
            Assert.Same(top, GrabLogic.WindowAt(list, new Point(150, 150)));
            Assert.Same(under, GrabLogic.WindowAt(list, new Point(50, 50)));
            Assert.Null(GrabLogic.WindowAt(list, new Point(2000, 50)));
        }

        [Fact]
        public void NameForArea_IsWindowUnderCentre()
        {
            var list = new List<WindowInfo>
            {
                new WindowInfo { Title = "small", Bounds = new Rectangle(0, 0, 50, 50) },
                new WindowInfo { Title = "big", Bounds = new Rectangle(0, 0, 1000, 1000) }
            };
            Assert.Equal("big", GrabLogic.NameForArea(list, new Rectangle(0, 0, 400, 400)));
            Assert.Equal("small", GrabLogic.NameForArea(list, new Rectangle(0, 0, 40, 40)));
        }

        [Fact]
        public void Span_AnyDirection()
        {
            Assert.Equal(new Rectangle(10, 20, 30, 40), GrabLogic.Span(new Point(10, 20), new Point(40, 60)));
            Assert.Equal(new Rectangle(10, 20, 30, 40), GrabLogic.Span(new Point(40, 60), new Point(10, 20)));
            Assert.Equal(new Rectangle(10, 20, 30, 40), GrabLogic.Span(new Point(40, 20), new Point(10, 60)));
        }

        [Fact]
        public void Clip_ToScreensIncludingNegativeOrigin()
        {
            var screens = new Rectangle(-1920, 0, 3840, 1080);
            Assert.Equal(new Rectangle(-1920, 0, 100, 100), GrabLogic.Clip(new Rectangle(-2000, -50, 180, 150), screens));
            Assert.Equal(Rectangle.Empty, GrabLogic.Clip(new Rectangle(5000, 0, 10, 10), screens));
        }

        [Fact]
        public void ScreenAt_ContainingElseNearest()
        {
            var left = new Rectangle(-1920, 0, 1920, 1080);
            var main = new Rectangle(0, 0, 2560, 1440);
            var screens = new List<Rectangle> { main, left };
            Assert.Equal(left, GrabLogic.ScreenAt(screens, new Point(-5, 500)));
            Assert.Equal(main, GrabLogic.ScreenAt(screens, new Point(0, 0)));
            // below the left screen (it is shorter): far left the left screen is nearest, close to 0 the main one
            Assert.Equal(left, GrabLogic.ScreenAt(screens, new Point(-1000, 1300)));
            Assert.Equal(main, GrabLogic.ScreenAt(screens, new Point(-100, 1300)));
            Assert.Null(GrabLogic.ScreenAt(new List<Rectangle>(), new Point(0, 0)));
        }

        [Fact]
        public void StartFolder_LastUsedThenScreenshotsThenPictures()
        {
            string pictures = Path.Combine("P", "Pictures");
            string shots = Path.Combine(pictures, "Screenshots");
            var existing = new HashSet<string> { "D:\\Grabs", shots, pictures };

            Assert.Equal("D:\\Grabs", GrabLogic.StartFolder("D:\\Grabs", null, pictures, existing.Contains));
            Assert.Equal(shots, GrabLogic.StartFolder("D:\\Gone", null, pictures, existing.Contains));
            Assert.Equal(shots, GrabLogic.StartFolder("", "", pictures, existing.Contains));

            existing.Remove(shots);
            Assert.Equal(pictures, GrabLogic.StartFolder(null, null, pictures, existing.Contains));
        }

        [Fact]
        public void StartFolder_PE_StickFirstAndNoMissingPictures()
        {
            var existing = new HashSet<string> { "E:\\", "D:\\Grabs" };
            string pictures = "X:\\windows\\system32\\config\\systemprofile\\Pictures";

            // the last folder still wins; with none, the stick; with no stick either, the box's own choice
            Assert.Equal("D:\\Grabs", GrabLogic.StartFolder("D:\\Grabs", "E:\\", pictures, existing.Contains));
            Assert.Equal("E:\\", GrabLogic.StartFolder("", "E:\\", pictures, existing.Contains));
            Assert.Equal("E:\\", GrabLogic.StartFolder("F:\\Gone", "E:\\", pictures, existing.Contains));
            Assert.Equal("", GrabLogic.StartFolder("", "G:\\", pictures, existing.Contains));
        }

        [Fact]
        public void FreePath_TwoGrabsInOneSecondGetTwoNames()
        {
            string folder = Path.Combine("E:", "Screen grabs");
            string first = Path.Combine(folder, "2026-12-04 141503 - Disk General.jpg");
            var existing = new HashSet<string>();

            Assert.Equal(first, GrabLogic.FreePath(folder, "2026-12-04 141503 - Disk General.jpg", existing.Contains));
            existing.Add(first);
            string second = GrabLogic.FreePath(folder, "2026-12-04 141503 - Disk General.jpg", existing.Contains);
            Assert.Equal(Path.Combine(folder, "2026-12-04 141503 - Disk General (2).jpg"), second);
            existing.Add(second);
            Assert.Equal(Path.Combine(folder, "2026-12-04 141503 - Disk General (3).jpg"),
                         GrabLogic.FreePath(folder, "2026-12-04 141503 - Disk General.jpg", existing.Contains));
        }

        // 2215A-2217A (7 Dec 2026): the keys Roda's key watcher takes, and the ones it leaves alone
        [Theory]
        [InlineData(0x2C, false, false, false, false, GrabKind.Crop)]
        [InlineData(0x2C, false, true, false, false, GrabKind.Window)]
        [InlineData(0x2C, true, false, false, false, GrabKind.Screen)]
        [InlineData(0x2C, true, false, true, false, GrabKind.AllScreens)]
        [InlineData(0x53, false, false, true, true, GrabKind.Crop)]
        public void KeyToGrab_TakesTheGrabKeys(int vk, bool ctrl, bool alt, bool shift, bool win, GrabKind expected)
        {
            Assert.Equal(expected, GrabLogic.KeyToGrab(vk, ctrl, alt, shift, win));
        }

        [Theory]
        [InlineData(0x2C, false, false, true, false)]   // Shift+Print Screen: Send to AI's own key (2135A)
        [InlineData(0x2C, false, false, false, true)]   // Win+Print Screen: Windows'
        [InlineData(0x2C, true, true, false, false)]    // Ctrl+Alt+Print Screen
        [InlineData(0x53, false, false, false, false)]  // typing an s
        [InlineData(0x53, false, false, true, false)]   // typing an S
        [InlineData(0x53, false, false, false, true)]   // Win+S: Windows' search
        [InlineData(0x53, true, false, true, true)]     // Win+Ctrl+Shift+S
        [InlineData(0x41, false, false, false, false)]  // any other key
        public void KeyToGrab_LeavesOtherKeysAlone(int vk, bool ctrl, bool alt, bool shift, bool win)
        {
            Assert.Null(GrabLogic.KeyToGrab(vk, ctrl, alt, shift, win));
        }

        // 2219A: only the old default moves to copy only
        [Theory]
        [InlineData(0, 2)]
        [InlineData(1, 1)]
        [InlineData(2, 2)]
        public void MovedToCopyOnly_MovesOnlySaveAndCopy(int stored, int expected)
        {
            Assert.Equal(expected, GrabLogic.MovedToCopyOnly(stored));
        }

        // 2218B: the corner picture
        [Fact]
        public void CornerFor_IsBottomRightOfTheWorkArea()
        {
            var work = new Rectangle(1920, 29, 2560, 1371);   // a second screen, menu bar at the top
            Assert.Equal(new Point(1920 + 2560 - 240 - 16, 29 + 1371 - 160 - 16), GrabLogic.CornerFor(work, new Size(240, 160), 16));
        }

        [Fact]
        public void FitInside_KeepsTheShapeAndNeverEnlarges()
        {
            Assert.Equal(new Size(220, 124), GrabLogic.FitInside(new Size(2560, 1440), new Size(220, 124)));
            Assert.Equal(new Size(62, 124), GrabLogic.FitInside(new Size(500, 1000), new Size(220, 124)));
            Assert.Equal(new Size(100, 50), GrabLogic.FitInside(new Size(100, 50), new Size(220, 124)));
        }

        // Text extractor (9 Dec 2026)

        [Fact]
        public void OcrScale_EnlargesSmallGrabs_ShrinksTooLargeOnes()
        {
            Assert.Equal(2.0, GrabLogic.OcrScale(new Size(400, 60), 10000));
            Assert.Equal(1.0, GrabLogic.OcrScale(new Size(1920, 1080), 10000));
            Assert.Equal(0.5, GrabLogic.OcrScale(new Size(20000, 3000), 10000));
            Assert.Equal(1.25, GrabLogic.OcrScale(new Size(800, 100), 1000));   // 2x would pass the reader's limit
            Assert.Equal(1.0, GrabLogic.OcrScale(new Size(0, 0), 10000));
        }

        [Fact]
        public void WritesWithoutSpaces_OnlyChineseAndJapanese()
        {
            Assert.True(GrabLogic.WritesWithoutSpaces("zh-Hans-CN"));
            Assert.True(GrabLogic.WritesWithoutSpaces("ja"));
            Assert.False(GrabLogic.WritesWithoutSpaces("ko"));
            Assert.False(GrabLogic.WritesWithoutSpaces("nb-NO"));
            Assert.False(GrabLogic.WritesWithoutSpaces(null));
        }

        [Fact]
        public void JoinOcrLines_OneLinePerLine_SkipsEmpty()
        {
            var lines = new[] { new[] { "Hello", "world" }, new string[0], new[] { " second ", "", "line" } };
            Assert.Equal("Hello world" + Environment.NewLine + "second line", GrabLogic.JoinOcrLines(lines, false));
            Assert.Equal("日本語", GrabLogic.JoinOcrLines(new[] { new[] { "日", "本", "語" } }, true));
            Assert.Equal("", GrabLogic.JoinOcrLines(null, false));
        }

        [Fact]
        public void ReaderFor_UsesTheChosenReaderOnlyWhenInstalled()
        {
            var installed = new List<string> { "en-US", "nb", "fr-FR" };
            Assert.Equal("fr-FR", GrabLogic.ReaderFor("fr-FR", installed));
            Assert.Equal("fr-FR", GrabLogic.ReaderFor(" FR-fr ", installed));   // Windows' spelling of the tag comes back
            Assert.Equal("", GrabLogic.ReaderFor("es-ES", installed));          // removed from Windows: Windows' choice
            Assert.Equal("", GrabLogic.ReaderFor("", installed));
            Assert.Equal("", GrabLogic.ReaderFor(null, installed));
            Assert.Equal("", GrabLogic.ReaderFor("nb", null));
        }

        [Fact]
        public void TextNote_CountsLines()
        {
            Assert.Equal("No text found", GrabLogic.TextNote(""));
            Assert.Equal("Copied 1 line of text", GrabLogic.TextNote("one"));
            Assert.Equal("Copied 2 lines of text", GrabLogic.TextNote("one" + Environment.NewLine + "two"));
        }
    }
}
