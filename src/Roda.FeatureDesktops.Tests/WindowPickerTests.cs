// Roda addition (17 Dec 2026, card 3708A): which of a program's windows goes in a tab.
using System;
using Roda.FeatureDesktops.Tabs;
using Xunit;

namespace Roda.FeatureDesktops.Tests
{
    public class WindowPickerTests
    {
        private static WindowInfo W(int handle, string cls, int w, int h, bool visible = true, bool owned = false) =>
            new WindowInfo(new IntPtr(handle), visible, cls, w, h, owned);

        [Fact]
        public void ScummVmsGameWindowIsPickedNotItsConsoleOrInputHelpers()
        {
            IntPtr pick = WindowPicker.Pick(new[]
            {
                W(1, "PseudoConsoleWindow", 1200, 800),
                W(2, "SDL_app", 640, 480),
                W(3, "IME", 0, 0, visible: false),
                W(4, "MSCTFIME UI", 0, 0, visible: false),
            });
            Assert.Equal(new IntPtr(2), pick);
        }

        [Fact]
        public void TheBiggestVisibleWindowWinsAndAnOwnedOrHiddenOneNeverDoes()
        {
            IntPtr pick = WindowPicker.Pick(new[]
            {
                W(1, "Main", 800, 600),
                W(2, "Splash", 400, 300),
                W(3, "Dialog", 1600, 900, owned: true),
                W(4, "Hidden", 1600, 900, visible: false),
            });
            Assert.Equal(new IntPtr(1), pick);
        }

        [Fact]
        public void NoSuitableWindowGivesNoHandle()
        {
            Assert.Equal(IntPtr.Zero, WindowPicker.Pick(new[] { W(1, "ConsoleWindowClass", 700, 400) }));
            Assert.Equal(IntPtr.Zero, WindowPicker.Pick(Array.Empty<WindowInfo>()));
        }
    }
}
