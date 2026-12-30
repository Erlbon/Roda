// Roda addition (27 Dec 2026). Licensed under the Apache License 2.0.
// "Roda.exe /garrio" and "/changeboard", what a shortcut of Roda's own runs (RodaShortcut): asks the Roda running in this
// Windows session to open the window, and starts nothing itself. As /add-apk (ApkSignal), without a file to hand over.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Roda.Common.Localization;
using Roda.Machines;

namespace Roda
{
    internal static class ShortcutSignal
    {
        private static readonly List<(EventWaitHandle, RegisteredWaitHandle)> _listening = new();

        [DllImport("user32.dll")] private static extern bool AllowSetForegroundWindow(int processId);

        private static string EventName(string argument) => "Roda.Open" + argument;   // this session only, like the quit event

        /// <summary>True when the command line is one of the shortcuts'; exitCode is then Main's (0 asked, 2 no Roda running).</summary>
        internal static bool TryRunFromCommandLine(string[] args, out int exitCode)
        {
            exitCode = 0;
            var (argument, name) = new[] { (RodaShortcut.Garrio, "Garrio"), (RodaShortcut.ChangeBoard, "Change board") }
                .FirstOrDefault(s => args.Contains(s.Item1, StringComparer.OrdinalIgnoreCase));
            if (argument == null) return false;
            if (!EventWaitHandle.TryOpenExisting(EventName(argument), out EventWaitHandle signal))
            {
                string shown = AutoTranslate.Text(name);
                System.Windows.MessageBox.Show(string.Format(AutoTranslate.Text("Roda is not running. Start Roda, then open {0} again."), shown), shown,
                    System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Information);
                exitCode = 2;
                return true;
            }
            AllowSetForegroundWindow(-1);   // this copy has the click that started it; the running Roda shows the window
            using (signal) signal.Set();
            return true;
        }

        /// <summary>In the running Roda: calls open (on a thread-pool thread) each time the shortcut is started.</summary>
        internal static void Listen(string argument, Action open)
        {
            var signal = new EventWaitHandle(false, EventResetMode.AutoReset, EventName(argument));
            _listening.Add((signal, ThreadPool.RegisterWaitForSingleObject(signal, (s, timedOut) => open(), null, Timeout.Infinite, false)));
        }
    }
}
#endif
