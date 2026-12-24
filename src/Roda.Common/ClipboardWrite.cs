// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// 12 Dec 2026, card 2833 (finding B6 in docs/shell-robustness.md): a write to the clipboard fails while another
// program holds it open (clipboard managers, remote desktop). That is ordinary, short-lived and not Roda's fault:
// try again a few times, then give up quietly and let the caller decide what to say.
// 13 Dec 2026 (1643A): log who held the clipboard open (GetOpenClipboardWindow) when retries fail so dropped copies
// can be diagnosed in Roda's log.
using ManagedShell.Common.Logging;
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace Roda.Common
{
    public static class ClipboardWrite
    {
        public const int DefaultTries = 10;
        public const int DefaultWaitMs = 100;

        [DllImport("user32.dll")]
        private static extern IntPtr GetOpenClipboardWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        /// <summary>
        /// Names the process currently holding the Windows clipboard open, or "unknown" if Windows reports none.
        /// Used in diagnostics when a copy or paste hits CLIPBRD_E_CANT_OPEN.
        /// </summary>
        public static string DescribeLockHolder()
        {
            try
            {
                IntPtr hwnd = GetOpenClipboardWindow();
                if (hwnd == IntPtr.Zero) return "none";
                GetWindowThreadProcessId(hwnd, out uint pid);
                if (pid == 0) return $"hwnd=0x{hwnd.ToInt64():X}";
                try
                {
                    using Process p = Process.GetProcessById((int)pid);
                    return $"{p.ProcessName} (pid {pid})";
                }
                catch
                {
                    return $"pid {pid}";
                }
            }
            catch
            {
                return "unknown";
            }
        }

        /// <summary>
        /// Copies plain Unicode text to the clipboard with retries and flush (copy: true) so it stays available
        /// even if the owning window closes.
        /// </summary>
        public static bool TrySetText(string text, int tries = DefaultTries, int waitMs = DefaultWaitMs)
            => Try(() => System.Windows.Clipboard.SetDataObject(text ?? "", true), tries, waitMs);

        /// <summary>
        /// Copies a password or a key, and takes it off the clipboard again after <paramref name="keep"/> unless something
        /// else was copied meanwhile. Called on the UI thread.
        /// </summary>
        public static bool TrySetSecret(string secret, TimeSpan keep)
        {
            if (!Try(() => System.Windows.Clipboard.SetDataObject(SecretData(secret), true))) return false;
            Dispatcher dispatcher = Dispatcher.CurrentDispatcher;
            Task.Delay(keep).ContinueWith(_ => dispatcher.BeginInvoke(new Action(() => Try(() =>
            {
                if (System.Windows.Clipboard.GetText() == secret) System.Windows.Clipboard.Clear();
            }))));
            return true;
        }

        /// <summary>The text with the formats that make Windows' clipboard history and cloud sync, and Roda's own history,
        /// leave it alone (card 3407); each holds a 0.</summary>
        internal static DataObject SecretData(string secret)
        {
            var data = new DataObject();
            data.SetText(secret);
            foreach (string format in new[] { "ExcludeClipboardContentFromMonitorProcessing", "CanIncludeInClipboardHistory", "CanUploadToCloudClipboard" })
                data.SetData(format, new MemoryStream(new byte[4]));
            return data;
        }

        /// <summary>
        /// Runs the write, again after a short wait when the clipboard was busy. True when it went through; false
        /// when it was still busy after the last try. Only "the clipboard is busy" errors are taken; anything else
        /// is the caller's to see.
        /// </summary>
        public static bool Try(Action write, int tries = DefaultTries, int waitMs = DefaultWaitMs, Action<int> wait = null)
        {
            if (write == null) throw new ArgumentNullException(nameof(write));
            wait ??= Thread.Sleep;
            for (int i = 1; ; i++)
            {
                try
                {
                    write();
                    if (i > 1)
                    {
                        ShellLogger.Info($"ClipboardWrite: succeeded on attempt {i}/{tries}.");
                    }
                    return true;
                }
                catch (ExternalException) when (i < tries)   // CLIPBRD_E_CANT_OPEN and its kin
                {
                    wait(waitMs);
                }
                catch (ExternalException ex)
                {
                    ShellLogger.Warning($"ClipboardWrite: failed after {tries} tries (hr=0x{ex.ErrorCode:X8}, held by {DescribeLockHolder()}): {ex.Message}");
                    return false;
                }
            }
        }
    }
}
