// Roda addition (26 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.IO;
using System.Linq;
using Roda.Interop;

namespace Roda.Common
{
    /// <summary>
    /// The windows of Linux programs. WSL shows every one through its own copy of Remote Desktop (msrdc.exe in WSL's folder), so the
    /// program file says "Remote Desktop" for all of them; what the program is called and its icon stand on the window itself.
    /// </summary>
    public static class LinuxWindows
    {
        public static bool Is(string exePath) =>
            exePath != null && exePath.EndsWith("\\msrdc.exe", StringComparison.OrdinalIgnoreCase)
            && (exePath.EndsWith("\\WSL\\msrdc.exe", StringComparison.OrdinalIgnoreCase)
                || exePath.Contains("WindowsSubsystemForLinux", StringComparison.OrdinalIgnoreCase));   // WSL from the Microsoft Store

        /// <summary>"gedit (Ubuntu)"; null while the window has no name yet.</summary>
        public static string NameOf(IntPtr window) => WindowInterop.GetAppUserModelText(window, 4);

        /// <summary>The .ico file WSL made of the program's icon; null when the window names none.</summary>
        public static string IconFileOf(IntPtr window) => LocalIcon(WindowInterop.GetAppUserModelText(window, 3));

        /// <summary>The window itself says where its icon is, so only an icon file on this PC is opened: a path to another computer
        /// would send the user's sign-in there.</summary>
        public static string LocalIcon(string file) =>
            file != null && file.Length > 3 && char.IsAsciiLetter(file[0]) && file[1] == ':' && file[2] == Path.DirectorySeparatorChar
            && file.EndsWith(".ico", StringComparison.OrdinalIgnoreCase) ? file : null;

        public static bool AnyOpen() => WindowInterop.FindTaskbarWindows().Any(h => Is(WindowInterop.GetWindowProcessImagePath(h)));
    }
}
