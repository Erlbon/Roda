// Roda addition (new file, 6 Dec 2026). Licensed under the Apache License 2.0. Desktop build only.
// 1807A: while Roda runs beside Explorer, it puts Explorer's taskbar on auto-hide and puts the user's own setting back
// when it ends cleanly (ManagedShell's ExplorerHelper). A crash or a killed process skips that, and the taskbar stays
// hidden (seen in the live test, 6 Dec 2026). So Roda notes the setting in a file at start and deletes the note on a
// clean end. A note still there means the last Roda did not tidy up: the watchdog (after an unexpected end) and the
// next Roda start put the noted setting back. Roda also hides the taskbar's windows, which a killed Roda leaves hidden
// (19 Dec 2026: no taskbar and no Roda after a second hang), so the watchdog shows them again.

#if !RODAPE
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Roda.Common;

namespace Roda
{
    internal static class TaskbarNote
    {
        private static string NotePath => Path.Combine(RodaPaths.DataFolder, "explorer-taskbar-note.txt");

        /// <summary>At Roda's start, before its taskbar hides Explorer's: put back a setting a crashed Roda left behind,
        /// or note the present one.</summary>
        internal static void AtStart()
        {
            try
            {
                if (File.Exists(NotePath))
                {
                    // the noted setting is the user's own one; the present one is what the crashed Roda left
                    if (TryReadNote(out int noted))
                    {
                        SetState(noted);
                        SetSaved(noted);
                    }
                    return;   // the note stays as it is: it still holds the user's own setting
                }
                IntPtr tray = ExplorerTray();
                if (tray == IntPtr.Zero) return;   // no Explorer taskbar (Roda is the shell): nothing to put back later
                Directory.CreateDirectory(RodaPaths.DataFolder);
                File.WriteAllText(NotePath, GetState(tray).ToString());
            }
            catch { }
        }

        /// <summary>After a clean end: Roda (ManagedShell) has put Explorer's setting back itself, but that message can go to
        /// Roda's own tray window (same class name, Shell_TrayWnd) while it still exists, and miss Explorer (seen in the
        /// live test, 9 Dec 2026: the taskbar stayed on auto-hide after a clean quit). Roda's windows are gone by now, so
        /// the noted setting is sent once more, then the note is deleted.</summary>
        internal static void AtCleanEnd()
        {
            try
            {
                bool known = TryReadNote(out int noted);
                if (known) SetState(noted);
                File.Delete(NotePath);   // before the registry, which may refuse: an old note would overrule a later choice
                if (known) SetSaved(noted);
            }
            catch { }
        }

        /// <summary>For the watchdog, after Roda ended unexpectedly: put the noted setting back and drop the note (a
        /// restarted Roda notes it again).</summary>
        internal static bool PutBackAfterCrash()
        {
            try
            {
                if (!TryReadNote(out int noted)) return false;
                SetState(noted);
                foreach (IntPtr tray in ExplorerWindows("Shell_TrayWnd").Concat(ExplorerWindows("Shell_SecondaryTrayWnd")))
                    ShowWindow(tray, SW_SHOWNA);
                File.Delete(NotePath);
                SetSaved(noted);
                return true;
            }
            catch { return false; }
        }

        private static bool TryReadNote(out int state)
        {
            state = 0;
            return File.Exists(NotePath) && int.TryParse(File.ReadAllText(NotePath).Trim(), out state);
        }

        private static void SetState(int state)
        {
            IntPtr tray = ExplorerTray();
            if (tray == IntPtr.Zero) return;
            var d = new APPBARDATA { cbSize = Marshal.SizeOf<APPBARDATA>(), hWnd = tray, lParam = new IntPtr(state) };
            SHAppBarMessage(ABM_SETSTATE, ref d);
        }

        /// <summary>The setting as Explorer keeps it for its next start. The message above does not change that one, and an
        /// Explorer that was ended and came back while Roda ran has saved auto-hide there (seen 25 Dec 2026).</summary>
        private static void SetSaved(int state)
        {
            using RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\StuckRects3", true);
            if (key?.GetValue("Settings") is not byte[] saved || saved.Length <= SavedFlags) return;
            byte flags = (byte)(saved[SavedFlags] & ~ABS_AUTOHIDE | state & ABS_AUTOHIDE);
            if (flags == saved[SavedFlags]) return;
            saved[SavedFlags] = flags;
            key.SetValue("Settings", saved, RegistryValueKind.Binary);
        }

        private static int GetState(IntPtr tray)
        {
            var d = new APPBARDATA { cbSize = Marshal.SizeOf<APPBARDATA>(), hWnd = tray };
            return SHAppBarMessage(ABM_GETSTATE, ref d).ToInt32();
        }

        /// <summary>Explorer's main taskbar window, or zero.</summary>
        private static IntPtr ExplorerTray() => ExplorerWindows("Shell_TrayWnd").FirstOrDefault();

        /// <summary>Only Explorer's: when Roda is the shell, its own tray window has the same class name.</summary>
        private static IEnumerable<IntPtr> ExplorerWindows(string className)
        {
            IntPtr h = IntPtr.Zero;
            while ((h = FindWindowEx(IntPtr.Zero, h, className, null)) != IntPtr.Zero)
            {
                GetWindowThreadProcessId(h, out uint pid);
                bool explorers = false;
                try
                {
                    using var p = Process.GetProcessById((int)pid);
                    explorers = p.ProcessName.Equals("explorer", StringComparison.OrdinalIgnoreCase);
                }
                catch { }
                if (explorers) yield return h;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct APPBARDATA
        {
            public int cbSize;
            public IntPtr hWnd;
            public uint uCallbackMessage;
            public uint uEdge;
            public int left, top, right, bottom;
            public IntPtr lParam;
        }
        private const uint ABM_GETSTATE = 4, ABM_SETSTATE = 10;
        private const int SW_SHOWNA = 8, ABS_AUTOHIDE = 1, SavedFlags = 8;
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hwnd, int command);
        [DllImport("shell32.dll")] private static extern IntPtr SHAppBarMessage(uint msg, ref APPBARDATA data);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    }
}
#endif
