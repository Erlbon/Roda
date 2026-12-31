// Roda addition (22 Dec 2026, 935A, 1303). Licensed under the Apache License 2.0, like the rest of this tree.
using ManagedShell.Common.Logging;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.ServiceProcess;
using System.Threading;

namespace Roda.Common
{
    /// <summary>
    /// Which programs use the microphone, the camera, location or capture the screen now, from Windows' privacy records
    /// (CapabilityAccessManager\ConsentStore): in use = a start time with no stop time after it.
    /// </summary>
    public static class PrivacyUse
    {
        public const string Microphone = "microphone";
        public const string Camera = "webcam";
        public const string Location = "location";
        // the two ways a program asks Windows to capture the screen; other ways leave no record
        public const string ScreenCapture = "graphicsCaptureProgrammatic";
        public const string BorderlessScreenCapture = "graphicsCaptureWithoutBorder";

        private static readonly string[] Watched = { Microphone, Camera, Location, ScreenCapture, BorderlessScreenCapture };

        private const string Store = @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\";
        private const string NonPackaged = "NonPackaged";
        private const int REG_NOTIFY_CHANGE_NAME = 0x1;
        private const int REG_NOTIFY_CHANGE_LAST_SET = 0x4;

        [DllImport("advapi32.dll")]
        private static extern int RegNotifyChangeKeyValue(SafeRegistryHandle hKey, bool bWatchSubtree, int dwNotifyFilter, SafeWaitHandle hEvent, bool fAsynchronous);

        private static int _started;

        /// <summary>Raised on a background thread when Windows' records change.</summary>
        public static event Action Changed;

        /// <summary>Whether this Windows keeps records for <paramref name="device"/> at all.</summary>
        public static bool Records(string device)
        {
            foreach (RegistryKey hive in new[] { Registry.CurrentUser, Registry.LocalMachine })
            {
                using RegistryKey key = hive.OpenSubKey(Store + device);
                if (key != null) return true;
            }
            return false;
        }

        /// <summary>The record names of the programs that use any of <paramref name="devices"/> now.</summary>
        public static List<string> InUse(params string[] devices)
        {
            var found = new List<string>();
            foreach (RegistryKey hive in new[] { Registry.CurrentUser, Registry.LocalMachine })
                foreach (string device in devices)
                {
                    using RegistryKey key = hive.OpenSubKey(Store + device);
                    if (key != null) found.AddRange(InUseUnder(key).Where(record => !LeftOpen(device, record, CameraServiceStopped)));
                }
            return found.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        /// <summary>When the camera service crashes, its record stays open (11 minutes on 31 Dec 2026, after waking to
        /// face sign-in), so it counts only while the service runs. Other programs' records always count.</summary>
        internal static bool LeftOpen(string device, string record, Func<bool> cameraServiceStopped) =>
            device == Camera && IsServiceHost(record) && cameraServiceStopped();

        private static bool IsServiceHost(string record) => record.EndsWith("#System32#svchost.exe", StringComparison.OrdinalIgnoreCase);

        private static bool CameraServiceStopped()
        {
            try
            {
                using var service = new ServiceController("FrameServer");
                return service.Status == ServiceControllerStatus.Stopped;
            }
            catch (InvalidOperationException)
            {
                return false;   // no such service, or not readable: keep the sign
            }
        }

        /// <summary>One device's records: a key per Windows app, and the ordinary programs under NonPackaged.</summary>
        public static IEnumerable<string> InUseUnder(RegistryKey device)
        {
            foreach (string name in device.GetSubKeyNames())
            {
                using RegistryKey app = device.OpenSubKey(name);
                if (app == null) continue;
                if (name == NonPackaged)
                {
                    foreach (string inner in InUseUnder(app)) yield return inner;
                }
                else if (app.GetValue("LastUsedTimeStart") is long start && start != 0
                         && app.GetValue("LastUsedTimeStop") is long stop && stop == 0)
                {
                    yield return name;
                }
            }
        }

        /// <summary>A record's program as a person knows it. An ordinary program's record is its path with # for \;
        /// a Windows app's is its package family name (Publisher.App_hash).</summary>
        public static string ProgramName(string record)
        {
            if (record.Contains('#'))
            {
                string path = record.Replace('#', '\\');
                try
                {
                    string described = File.Exists(path) ? FileVersionInfo.GetVersionInfo(path).FileDescription : null;
                    if (!string.IsNullOrWhiteSpace(described)) return described.Trim();
                }
                catch (Exception ex) { ShellLogger.Debug($"PrivacyUse: no description for a program: {ex.Message}"); }
                return Path.GetFileNameWithoutExtension(path);
            }
            string package = record.Split('_')[0];
            return package.Substring(package.LastIndexOf('.') + 1);
        }

        /// <summary>Starts the watch of the records, once.</summary>
        public static void StartWatching()
        {
            if (Interlocked.Exchange(ref _started, 1) == 1) return;
            new Thread(Watch) { IsBackground = true, Name = "Roda privacy record watch", Priority = ThreadPriority.BelowNormal }.Start();
        }

        private static void Watch()
        {
            try
            {
                var keys = new List<RegistryKey>();
                foreach (RegistryKey hive in new[] { Registry.CurrentUser, Registry.LocalMachine })
                    foreach (string device in Watched)
                        if (hive.OpenSubKey(Store + device) is RegistryKey key) keys.Add(key);
                if (keys.Count == 0) return;

                WaitHandle[] signals = keys.Select(_ => (WaitHandle)new AutoResetEvent(false)).ToArray();
                for (int i = 0; i < keys.Count; i++) Arm(keys[i], signals[i]);
                while (true)
                {
                    // a crash of the camera service changes no record, so look again while the service holds the camera
                    int i = WaitHandle.WaitAny(signals, InUse(Camera).Any(IsServiceHost) ? 5000 : Timeout.Infinite);
                    if (i != WaitHandle.WaitTimeout) Arm(keys[i], signals[i]);
                    else if (InUse(Camera).Any(IsServiceHost)) continue;
                    Changed?.Invoke();
                }
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"PrivacyUse: the watch stopped: {ex.Message}");
            }
        }

        private static void Arm(RegistryKey key, WaitHandle signal)
        {
            int result = RegNotifyChangeKeyValue(key.Handle, true, REG_NOTIFY_CHANGE_NAME | REG_NOTIFY_CHANGE_LAST_SET, signal.SafeWaitHandle, true);
            if (result != 0) ShellLogger.Warning($"PrivacyUse: could not watch a privacy record (error {result})");
        }
    }
}
