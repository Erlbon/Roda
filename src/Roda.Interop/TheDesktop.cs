// Roda addition (new file, 19 Dec 2026). Licensed under the Apache License 2.0.
using System;
using System.Runtime.InteropServices;

namespace Roda.Interop
{
    /// <summary>The window that is the desktop. Windows' shell window is it, except where Windows' app host
    /// (WindowsAppsHost) holds that registration: its window shows nothing, and Roda's own is the desktop.</summary>
    public static class TheDesktop
    {
        /// <summary>Roda's own desktop window while it has one.</summary>
        public static IntPtr Own { get; set; }

        public static IntPtr Window => Own != IntPtr.Zero ? Own : GetShellWindow();

        [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();
    }
}
