// Roda addition (new file, 8 Dec 2026, 2371A). Licensed under the Apache License 2.0. Desktop build only (WinPE has no
// Store apps).
// Tells the shared program list when a Store app is installed or removed for this user. Windows writes each install
// and removal to the user's package repository in the registry (HKCU\Software\Classes\Local Settings\Software\
// Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages); RegNotifyChangeKeyValue wakes a background thread
// when that key changes. (The package catalog's own install events need the WinRT projections, which Roda does not
// carry.)

using System;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;
using ManagedShell.Common.Logging;

namespace Roda.AppGrabber
{
    internal static class StoreAppWatch
    {
        private const string PackagesKey = @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages";
        private const int REG_NOTIFY_CHANGE_NAME = 0x1;
        private const int REG_NOTIFY_CHANGE_LAST_SET = 0x4;

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern int RegNotifyChangeKeyValue(SafeRegistryHandle hKey, bool bWatchSubtree, int dwNotifyFilter, SafeWaitHandle hEvent, bool fAsynchronous);

        private static int _started;

        /// <summary>Calls <paramref name="changed"/> (on a background thread) each time a Store app is installed or
        /// removed. Started once; never throws.</summary>
        public static void Start(Action changed)
        {
            if (Interlocked.Exchange(ref _started, 1) == 1) return;
            var thread = new Thread(() => Watch(changed)) { IsBackground = true, Name = "Roda Store-app watch", Priority = ThreadPriority.BelowNormal };
            thread.Start();
        }

        private static void Watch(Action changed)
        {
            try
            {
                using RegistryKey key = Registry.CurrentUser.OpenSubKey(PackagesKey);
                if (key == null)
                {
                    ShellLogger.Info("StoreAppWatch: no Store-app repository for this user; Store installs are not watched");
                    return;
                }
                using var signal = new AutoResetEvent(false);
                while (true)
                {
                    int result = RegNotifyChangeKeyValue(key.Handle, false, REG_NOTIFY_CHANGE_NAME | REG_NOTIFY_CHANGE_LAST_SET, signal.SafeWaitHandle, true);
                    if (result != 0)
                    {
                        ShellLogger.Warning($"StoreAppWatch: could not watch the Store-app repository (error {result})");
                        return;
                    }
                    signal.WaitOne();
                    try { changed(); } catch (Exception ex) { ShellLogger.Warning($"StoreAppWatch: {ex.Message}"); }
                }
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"StoreAppWatch: stopped: {ex.Message}");
            }
        }
    }
}
