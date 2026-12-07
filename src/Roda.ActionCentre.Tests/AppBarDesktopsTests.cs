using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Roda.ActionCentre.Tests
{
    // 1845B, 1824B, 2200A (7 Dec 2026): the app bar and virtual desktops
    public class AppBarDesktopsTests
    {
        private static readonly Guid One = Guid.NewGuid(), Two = Guid.NewGuid();

        private static OpenWindow W(int h, Guid? desktop, bool every = false, string exe = @"C:\p\a.exe") =>
            new OpenWindow { Handle = new IntPtr(h), ExePath = exe, DesktopId = desktop, OnEveryDesktop = every, Title = "w" + h };

        [Fact]
        public void Only_this_desktops_windows_unless_all()
        {
            var windows = new[] { W(1, One), W(2, Two), W(3, Two, every: true), W(4, null) };
            Assert.Equal(new[] { 1, 3, 4 }, AppBarLines.OnDesktop(windows, One, allDesktops: false).Select(w => (int)w.Handle).ToArray());
            Assert.Equal(4, AppBarLines.OnDesktop(windows, One, allDesktops: true).Count);
            Assert.Equal(4, AppBarLines.OnDesktop(windows, null, allDesktops: false).Count);   // no desktops known: all
        }

        [Fact]
        public void A_line_shows_its_windows_desktops_in_list_order()
        {
            var line = AppBarLines.Build(new List<PinnedProgram>(), new[] { W(1, Two), W(2, One), W(3, Two), W(4, One, every: true) })[0];
            Assert.Equal(new[] { One, Two }, AppBarLines.DesktopsOf(line, new List<Guid> { One, Two }));
            Assert.Empty(AppBarLines.DesktopsOf(new ProgramLine(), new List<Guid> { One }));
        }
    }
}
