// Roda addition (25 Dec 2026, 4276A). Licensed under the Apache License 2.0, like the rest of this tree.
using ManagedShell.Interop;
using System;
using System.Runtime.InteropServices;

namespace Roda.Infrastructure.ObjectModel
{
    /// <summary>
    /// Windows 11 does not tell a tool window that its screen has got another scale (dotnet/wpf#10422), and Roda's bars and its
    /// desktop are tool windows. So the screen is asked, and the window is sent the message Windows left out: WPF and
    /// ManagedShell both take the scale from it. The caller gives the window its place and size afterwards.
    /// </summary>
    public static class ScreenScale
    {
        /// <summary>Whether <paramref name="scale"/> is another one than the screen has now.</summary>
        public static bool IsOld(double scale, IntPtr monitor) => Dpi(monitor) is uint dpi && dpi / 96d != scale;

        public static void Follow(IntPtr window, double scale, IntPtr monitor)
        {
            if (!IsOld(scale, monitor)) return;

            uint dpi = Dpi(monitor).Value;
            NativeMethods.GetWindowRect(window, out NativeMethods.Rect asItIs);
            SendMessage(window, (int)NativeMethods.WM.DPICHANGED, (IntPtr)(dpi | dpi << 16), ref asItIs);
        }

        private static uint? Dpi(IntPtr monitor) => GetDpiForMonitor(monitor, MDT_EFFECTIVE_DPI, out uint dpi, out _) == 0 ? dpi : null;

        private const int MDT_EFFECTIVE_DPI = 0;

        [DllImport("shcore.dll")]
        private static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint dpiX, out uint dpiY);

        [DllImport("user32.dll", EntryPoint = "SendMessageW")]
        private static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr wParam, ref NativeMethods.Rect lParam);
    }
}
