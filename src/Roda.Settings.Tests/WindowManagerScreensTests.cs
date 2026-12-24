using System;
using System.Collections.Generic;
using System.Drawing;
using ManagedShell.AppBar;
using Roda.Infrastructure.Services;
using Xunit;

namespace Roda.Settings.Tests
{
    public class WindowManagerScreensTests
    {
        private static List<AppBarScreen> TwoScreens(int secondHMonitor = 202, int secondLeft = 1920) => new List<AppBarScreen>
        {
            new AppBarScreen { DeviceName = "DISPLAY1", Bounds = new Rectangle(0, 0, 1920, 1080), Primary = true, HMonitor = (IntPtr)101 },
            new AppBarScreen { DeviceName = "DISPLAY2", Bounds = new Rectangle(secondLeft, 0, 1920, 1080), Primary = false, HMonitor = (IntPtr)secondHMonitor },
        };

        [Fact]
        public void The_same_screens_are_no_change()
        {
            Assert.True(WindowManager.SameScreens(TwoScreens(), TwoScreens()));
        }

        // Windows can give a screen another HMONITOR with the same name and place; the taskbar's per-monitor buttons
        // follow the handle, so the windows have to be given the new one.
        [Fact]
        public void A_screen_with_another_HMonitor_is_a_change()
        {
            Assert.False(WindowManager.SameScreens(TwoScreens(secondHMonitor: 202), TwoScreens(secondHMonitor: 303)));
        }

        [Fact]
        public void A_moved_or_a_missing_screen_is_a_change()
        {
            Assert.False(WindowManager.SameScreens(TwoScreens(), TwoScreens(secondLeft: 0)));
            Assert.False(WindowManager.SameScreens(TwoScreens(), TwoScreens().GetRange(0, 1)));
        }
    }
}
