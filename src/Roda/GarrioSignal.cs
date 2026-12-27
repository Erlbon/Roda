// Roda addition (27 Dec 2026). Licensed under the Apache License 2.0.
// "Roda.exe /garrio", what Garrio's line in the Start menu runs (GarrioShortcut): asks the Roda running in this Windows
// session to open Garrio, and starts nothing itself. As /add-apk (ApkSignal), without a file to hand over.
#if !RODAPE
using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Roda.Common.Localization;

namespace Roda
{
    internal static class GarrioSignal
    {
        private const string EventName = "Roda.OpenGarrio";   // this session only, like the quit event

        private static EventWaitHandle _event;
        private static RegisteredWaitHandle _wait;

        [DllImport("user32.dll")] private static extern bool AllowSetForegroundWindow(int processId);

        /// <summary>True when the command line is "/garrio"; exitCode is then Main's exit code (0 asked, 2 no Roda running).</summary>
        internal static bool TryRunFromCommandLine(string[] args, out int exitCode)
        {
            exitCode = 0;
            if (!args.Contains(Roda.Machines.GarrioShortcut.StartArgument, StringComparer.OrdinalIgnoreCase)) return false;
            if (!EventWaitHandle.TryOpenExisting(EventName, out EventWaitHandle signal))
            {
                System.Windows.MessageBox.Show(AutoTranslate.Text("Roda is not running. Start Roda, then open Garrio again."), "Garrio",
                    System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Information);
                exitCode = 2;
                return true;
            }
            AllowSetForegroundWindow(-1);   // this copy has the click that started it; the running Roda shows the window
            using (signal) signal.Set();
            return true;
        }

        /// <summary>In the running Roda: calls open (on a thread-pool thread) each time Garrio is asked for.</summary>
        internal static void Listen(Action open)
        {
            _event = new EventWaitHandle(false, EventResetMode.AutoReset, EventName);
            _wait = ThreadPool.RegisterWaitForSingleObject(_event, (s, timedOut) => open(), null, Timeout.Infinite, false);
        }
    }
}
#endif
