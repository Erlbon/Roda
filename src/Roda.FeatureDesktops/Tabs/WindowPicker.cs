// Roda addition (17 Dec 2026, card 3708A). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Roda.FeatureDesktops.Tabs
{
    /// <summary>One top-level window of a program, as the tab host reads it.</summary>
    public readonly struct WindowInfo
    {
        public WindowInfo(IntPtr handle, bool visible, string windowClass, int width, int height, bool owned)
        {
            Handle = handle; Visible = visible; WindowClass = windowClass ?? ""; Width = width; Height = height; Owned = owned;
        }

        public IntPtr Handle { get; }
        public bool Visible { get; }
        public string WindowClass { get; }
        public int Width { get; }
        public int Height { get; }
        public bool Owned { get; }
    }

    /// <summary>
    /// Which of a program's windows is the one that goes in a tab. Not Process.MainWindowHandle: ScummVM has a console
    /// window as well, and in a test (17 Dec 2026) that property gave no window for one of two instances. The window is
    /// the biggest visible top-level window that has no owner and is not a console or an input-method helper.
    /// </summary>
    public static class WindowPicker
    {
        private static readonly string[] NotAWindow = { "PseudoConsoleWindow", "ConsoleWindowClass", "IME", "MSCTFIME UI" };

        public static IntPtr Pick(IEnumerable<WindowInfo> windows) =>
            windows.Where(w => w.Visible && !w.Owned && w.Width > 0 && w.Height > 0
                               && !NotAWindow.Contains(w.WindowClass, StringComparer.Ordinal))
                   .OrderByDescending(w => (long)w.Width * w.Height)
                   .Select(w => w.Handle)
                   .FirstOrDefault();
    }
}
