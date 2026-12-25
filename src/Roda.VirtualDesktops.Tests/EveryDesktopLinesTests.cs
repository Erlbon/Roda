// Roda addition (11 Dec 2026, the UX review's W3, card 2200A). The two window-menu lines on every desktop.
using System;
using System.Linq;
using Xunit;

namespace Roda.VirtualDesktops.Tests
{
    public class EveryDesktopLinesTests
    {
        private sealed class FakePins : IEveryDesktopPins
        {
            public bool WindowOn, ProgramOn;
            public int SetWindowCalls, SetProgramCalls;
            public bool? IsWindowOnEveryDesktop(IntPtr hwnd) => WindowOn;
            public bool? IsProgramOnEveryDesktop(IntPtr hwnd) => ProgramOn;
            public bool SetWindowOnEveryDesktop(IntPtr hwnd, bool on) { SetWindowCalls++; WindowOn = on; return true; }
            public bool SetProgramOnEveryDesktop(IntPtr hwnd, bool on) { SetProgramCalls++; ProgramOn = on; return true; }
        }

        [Fact]
        public void A_window_menu_has_the_window_line_and_the_program_line() // 2200A
        {
            var lines = EveryDesktopLines.Build(new FakePins(), new IntPtr(7), windowLine: true, "Google Chrome", enabled: true);
            Assert.Equal(new[] { "Show this window on every desktop", "Show Google Chrome on every desktop" }, lines.Select(l => l.Text));
            Assert.All(lines, l => Assert.True(l.Enabled));
        }

        [Fact]
        public void A_menu_for_several_windows_has_only_the_program_line() // 2200A
        {
            var lines = EveryDesktopLines.Build(new FakePins(), new IntPtr(7), windowLine: false, "Notepad", enabled: true);
            Assert.Equal(new[] { "Show Notepad on every desktop" }, lines.Select(l => l.Text));
        }

        [Fact]
        public void With_no_program_name_there_is_no_program_line() // 2200A
        {
            var lines = EveryDesktopLines.Build(new FakePins(), new IntPtr(7), windowLine: true, null, enabled: true);
            Assert.Equal(new[] { "Show this window on every desktop" }, lines.Select(l => l.Text));
        }

        [Fact]
        public void A_line_is_ticked_when_it_is_on_and_sets_what_its_tick_is_turned_to() // 2200A
        {
            var pins = new FakePins { WindowOn = true, ProgramOn = false };
            var lines = EveryDesktopLines.Build(pins, new IntPtr(7), windowLine: true, "Mail", enabled: true);
            Assert.True(lines[0].Checked);
            Assert.False(lines[1].Checked);
            lines[0].Set(false);
            lines[1].Set(true);
            Assert.False(pins.WindowOn);
            Assert.True(pins.ProgramOn);
            Assert.Equal(1, pins.SetWindowCalls);
            Assert.Equal(1, pins.SetProgramCalls);
            lines[0].Set(true);   // a screen reader's toggle leaves the menu open, so the same line is turned back
            Assert.True(pins.WindowOn);
        }

        [Fact]
        public void On_a_Windows_that_cannot_manage_desktops_the_lines_are_dimmed() // 2200A
        {
            var lines = EveryDesktopLines.Build(new FakePins(), new IntPtr(7), windowLine: true, "Mail", enabled: false);
            Assert.Equal(2, lines.Count);
            Assert.All(lines, l => Assert.False(l.Enabled));
        }

        [Fact]
        public void No_service_gives_no_lines() // 2200A
        {
            Assert.Empty(EveryDesktopLines.Build(null, new IntPtr(7), true, "Mail", true));
        }
    }
}
