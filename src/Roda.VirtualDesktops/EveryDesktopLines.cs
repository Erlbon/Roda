// Roda addition (11 Dec 2026, the UX review's W3, card 2200A). Licensed under the Apache License 2.0, like the rest of
// this tree. The two window-menu lines "Show this window on every desktop" and "Show <program> on every desktop", one
// piece for the app bar's right-click menu and the menu bar's front-program menu (1925A), free of WPF so it can be tested.

using System;
using System.Collections.Generic;

namespace Roda.VirtualDesktops
{
    /// <summary>What the two lines ask of Windows: whether a window, or all windows of its program, are on every desktop,
    /// and to set it. <see cref="DesktopService"/> is the real one.</summary>
    public interface IEveryDesktopPins
    {
        bool? IsWindowOnEveryDesktop(IntPtr hwnd);
        bool? IsProgramOnEveryDesktop(IntPtr hwnd);
        bool SetWindowOnEveryDesktop(IntPtr hwnd, bool on);
        bool SetProgramOnEveryDesktop(IntPtr hwnd, bool on);
    }

    /// <summary>One line: its text, whether it can be used, whether it is on now (shown as a tick) and what turns it on or off.</summary>
    public sealed class EveryDesktopLine
    {
        public string Text { get; set; }
        public bool Enabled { get; set; }
        public bool Checked { get; set; }
        public Action<bool> Set { get; set; }
    }

    public static class EveryDesktopLines
    {
        /// <summary>The line for one window. It is left out when the menu stands for several windows (the app bar's
        /// program line), where only the program's own line makes sense.</summary>
        public const string WindowText = "Show this window on every desktop";

        public static string ProgramText(string programName) => $"Show {programName} on every desktop";

        /// <param name="windowLine">True when the menu is for one window.</param>
        /// <param name="programName">Null when there is no program line (a window the program of which has no name).</param>
        /// <param name="enabled">False on a Windows that cannot manage desktops yet: the lines are shown, dimmed.</param>
        public static List<EveryDesktopLine> Build(IEveryDesktopPins pins, IntPtr hwnd, bool windowLine, string programName, bool enabled)
        {
            var lines = new List<EveryDesktopLine>();
            if (pins == null) return lines;
            if (windowLine)
            {
                bool on = pins.IsWindowOnEveryDesktop(hwnd) == true;
                lines.Add(new EveryDesktopLine { Text = WindowText, Enabled = enabled, Checked = on, Set = wanted => pins.SetWindowOnEveryDesktop(hwnd, wanted) });
            }
            if (programName != null)
            {
                bool on = pins.IsProgramOnEveryDesktop(hwnd) == true;
                lines.Add(new EveryDesktopLine { Text = ProgramText(programName), Enabled = enabled, Checked = on, Set = wanted => pins.SetProgramOnEveryDesktop(hwnd, wanted) });
            }
            return lines;
        }
    }
}
