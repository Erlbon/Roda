// Roda addition (10 Dec 2026, 2652B). Licensed under the Apache License 2.0.
// "Roda.exe /add-apk <file>": a double-click on an .apk in Explorer (Roda is the program for .apk files for the user's
// account) hands the file to the Roda running in this Windows session, whose Android room asks "Add OpenCalc 3.2.0 to
// Roda?" first. It starts nothing itself: with no Roda running it says so and ends.
// How: the file's path is written to a small queue folder in %LOCALAPPDATA%\Roda\add-apk, then a named event in this
// session is set; the running Roda reads and deletes the queued files.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace Roda
{
    internal static class ApkSignal
    {
        private const string EventName = "Roda.AddApk";   // this session only, like the quit event

        private static readonly object _takeLock = new object();
        private static EventWaitHandle _event;
        private static RegisteredWaitHandle _wait;

        private static string QueueFolder => Roda.Places.RodaFolder.ApkQueue;

        /// <summary>True when the command line is "/add-apk &lt;file&gt;"; exitCode is then Main's exit code
        /// (0 handed over, 2 no Roda running, 1 no file given).</summary>
        internal static bool TryRunFromCommandLine(string[] args, out int exitCode)
        {
            exitCode = 0;
            if (!args.Any(a => string.Equals(a, "/add-apk", StringComparison.OrdinalIgnoreCase))) return false;
            string apk = Roda.Machines.AndroidShortcuts.ApkFromCommandLine(args);
            if (string.IsNullOrEmpty(apk)) { exitCode = 1; return true; }

            if (!EventWaitHandle.TryOpenExisting(EventName, out EventWaitHandle signal))
            {
                System.Windows.MessageBox.Show(Roda.Machines.MachinesText.L("Roda is not running. Start Roda, then open the APK again."),
                    Roda.Machines.MachinesText.L("Android apps"), System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Information);
                exitCode = 2;
                return true;
            }
            Directory.CreateDirectory(QueueFolder);
            File.WriteAllText(Path.Combine(QueueFolder, Guid.NewGuid().ToString("N") + ".txt"), Path.GetFullPath(apk));
            // this copy has the click that started it, so it hands the running Roda the right to bring its question to the front
            AllowSetForegroundWindow(ASFW_ANY);
            using (signal) signal.Set();
            return true;
        }

        private const int ASFW_ANY = -1;

        [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool AllowSetForegroundWindow(int dwProcessId);

        /// <summary>In the running Roda: calls add (on a thread-pool thread) for each APK handed over.</summary>
        internal static void Listen(Action<string> add)
        {
            _event = new EventWaitHandle(false, EventResetMode.AutoReset, EventName);
            _wait = ThreadPool.RegisterWaitForSingleObject(_event, (s, timedOut) =>
            {
                foreach (string apk in Take()) add(apk);
            }, null, Timeout.Infinite, false);
        }

        private static List<string> Take()
        {
            var list = new List<string>();
            lock (_takeLock)
            {
                try
                {
                    if (!Directory.Exists(QueueFolder)) return list;
                    foreach (string f in Directory.GetFiles(QueueFolder, "*.txt").OrderBy(File.GetCreationTimeUtc))
                    {
                        try
                        {
                            string apk = File.ReadAllText(f).Trim();
                            File.Delete(f);
                            if (apk.EndsWith(".apk", StringComparison.OrdinalIgnoreCase) && File.Exists(apk)) list.Add(apk);
                        }
                        catch { }
                    }
                }
                catch { }
            }
            return list;
        }
    }
}
#endif
