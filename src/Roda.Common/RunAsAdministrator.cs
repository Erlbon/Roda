// Roda addition (12 Dec 2026, 868 and "Run as administrator" on the right-click menus). Licensed under the Apache
// License 2.0, like the rest of this tree.
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows.Input;
using ManagedShell.Common.Logging;

namespace Roda.Common
{
    /// <summary>
    /// Starts a program with administrator rights. Roda itself runs without them, so Windows asks (its own UAC box);
    /// Roda never sees a password. Answering no is not an error. Used by the program panel, the window bar and their
    /// Ctrl+Shift+click (868). The window bar's middle-click starts a plain new copy through it too.
    /// </summary>
    public static class RunAsAdministrator
    {
        private const int ErrorCancelled = 1223;   // the UAC box was answered no
        private const string FrameHost = "ApplicationFrameHost.exe";

        /// <summary>Ctrl+Shift+click starts a program as administrator (868), as on Windows' own taskbar.</summary>
        public static bool IsRequested(ModifierKeys modifiers) =>
            (modifiers & (ModifierKeys.Control | ModifierKeys.Shift)) == (ModifierKeys.Control | ModifierKeys.Shift);

        /// <summary>A program file Windows can start as administrator: not empty, and not the host of Windows' Store
        /// apps (its windows name ApplicationFrameHost.exe, which is not the app).</summary>
        public static bool CanRun(string path) =>
            !string.IsNullOrWhiteSpace(path) &&
            !string.Equals(Path.GetFileName(path.Trim()), FrameHost, StringComparison.OrdinalIgnoreCase);

        /// <summary>Starts the program as administrator. False when it did not start (the box was answered no, or the
        /// file is gone); the reason is logged, the user is not bothered.</summary>
        public static bool Start(string path, string workingDirectory = null) => StartWithVerb(path, workingDirectory, "runas");

        /// <summary>868 (16 Dec 2026): a new copy with Roda's own rights, for the window bar's middle-click; the same
        /// checks and logging as the administrator start.</summary>
        public static bool StartNewCopy(string path) => StartWithVerb(path, null, null);

        private static bool StartWithVerb(string path, string workingDirectory, string verb)
        {
            if (!CanRun(path)) return false;
            try
            {
                var info = new ProcessStartInfo(path) { UseShellExecute = true, Verb = verb ?? "" };
                if (string.IsNullOrEmpty(workingDirectory))
                {
                    try { workingDirectory = Path.GetDirectoryName(path); } catch { workingDirectory = null; }
                }
                if (!string.IsNullOrEmpty(workingDirectory) && Directory.Exists(workingDirectory)) info.WorkingDirectory = workingDirectory;
                Process.Start(info)?.Dispose();
                return true;
            }
            catch (Win32Exception ex) when (ex.NativeErrorCode == ErrorCancelled)
            {
                return false;
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"RunAsAdministrator: could not start {path}: {ex.Message}");
                return false;
            }
        }
    }
}
