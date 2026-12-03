// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// 1198A (Erlend, 4 Dec 2026): when RodaPE sees no Wi-Fi adapter on a real laptop, the adapter is usually there without
// a driver. The PC's own Windows on its disk almost always has the right one. This finds the devices that have no
// driver, looks for network drivers (Class=Net) that name one of their hardware IDs in that Windows' driver store,
// and loads them with drvload (the PE's own driver loader). Nothing is copied or installed into the PC's Windows.

using ManagedShell.Common.Logging;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace CairoDesktop.MenuBarExtensions
{
    public static class DriverFinder
    {
        public sealed class Outcome
        {
            public bool Loaded;
            public List<string> Lines = new List<string>();
            public string Text => string.Join("\n", Lines);
        }

        /// <summary>Runs the whole search and load. Slow (seconds): call it off the UI thread.</summary>
        public static Outcome FindAndLoad()
        {
            Outcome o = new Outcome();
            List<string[]> devices;
            try { devices = DriverlessDevices(); }
            catch (Exception ex)
            {
                o.Lines.Add("Could not list the devices: " + ex.Message);
                return o;
            }
            if (devices.Count == 0)
            {
                o.Lines.Add("Every device on this PC has a driver, so the Wi-Fi adapter is not hidden by a missing driver.");
                o.Lines.Add("Wi-Fi may be turned off in the PC's firmware (BIOS/UEFI) settings, or the PC has no Wi-Fi.");
                return o;
            }
            o.Lines.Add(devices.Count + " device(s) have no driver.");

            List<string> stores = FindDriverStores();
            if (stores.Count == 0)
            {
                o.Lines.Add("No installed Windows found on this PC's disks to borrow a driver from.");
                o.Lines.Add("A disk locked with BitLocker cannot be read until it is unlocked.");
                return o;
            }

            List<string> hardwareIds = devices.SelectMany(d => d).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            List<string> found = new List<string>();
            foreach (string store in stores)
            {
                int scanned = 0;
                foreach (string inf in SafeInfs(store))
                {
                    scanned++;
                    string text;
                    try { text = File.ReadAllText(inf); } // detects a UTF-16 byte-order mark
                    catch { continue; }
                    if (NetworkLogic.InfServes(text, hardwareIds)) found.Add(inf);
                }
                o.Lines.Add("Searched " + scanned + " drivers in " + store.Substring(0, 3) + "Windows.");
                if (found.Count > 0) break; // the first Windows that has one is enough
            }
            if (found.Count == 0)
            {
                o.Lines.Add("No network driver for these devices in this PC's Windows. Ianitor's Driver installer can load one from a stick.");
                return o;
            }

            string drvload = Path.Combine(Environment.SystemDirectory, "drvload.exe");
            if (!File.Exists(drvload))
            {
                o.Lines.Add("Found " + found.Count + " driver(s), but drvload.exe is not on this system (it is part of Windows PE).");
                return o;
            }
            foreach (string inf in found)
            {
                try
                {
                    using (Process p = Process.Start(new ProcessStartInfo(drvload, "\"" + inf + "\"")
                    {
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true
                    }))
                    {
                        p.StandardOutput.ReadToEnd();
                        p.WaitForExit(120000);
                        bool ok = p.HasExited && p.ExitCode == 0;
                        o.Loaded |= ok;
                        o.Lines.Add((ok ? "Loaded " : "Could not load ") + Path.GetFileName(inf) + (ok ? "." : " (code " + (p.HasExited ? p.ExitCode.ToString() : "timeout") + ")."));
                        ShellLogger.Info($"Network: drvload {inf}: {(p.HasExited ? p.ExitCode.ToString() : "timeout")}");
                    }
                }
                catch (Exception ex) { o.Lines.Add("Could not load " + Path.GetFileName(inf) + ": " + ex.Message); }
            }
            return o;
        }

        /// <summary>X:\Windows\System32\DriverStore\FileRepository of each installed Windows, not the PE's own.</summary>
        private static List<string> FindDriverStores()
        {
            List<string> stores = new List<string>();
            string own = Path.GetPathRoot(Environment.SystemDirectory) ?? "X:\\";
            foreach (DriveInfo d in DriveInfo.GetDrives())
            {
                try
                {
                    if (d.DriveType != DriveType.Fixed && d.DriveType != DriveType.Removable) continue;
                    if (string.Equals(d.Name, own, StringComparison.OrdinalIgnoreCase)) continue;
                    if (!d.IsReady) continue;
                    string repo = Path.Combine(d.Name, "Windows", "System32", "DriverStore", "FileRepository");
                    if (Directory.Exists(repo)) stores.Add(repo);
                }
                catch { }
            }
            return stores;
        }

        private static IEnumerable<string> SafeInfs(string repo)
        {
            string[] dirs;
            try { dirs = Directory.GetDirectories(repo); }
            catch { yield break; }
            foreach (string dir in dirs)
            {
                string[] infs;
                try { infs = Directory.GetFiles(dir, "*.inf"); }
                catch { continue; }
                foreach (string f in infs) yield return f;
            }
        }

        /// <summary>Hardware and compatible IDs of each present device with a driver problem (not configured, no driver).</summary>
        private static List<string[]> DriverlessDevices()
        {
            List<string[]> result = new List<string[]>();
            IntPtr set = SetupNative.SetupDiGetClassDevsW(IntPtr.Zero, null, IntPtr.Zero, SetupNative.DIGCF_ALLCLASSES | SetupNative.DIGCF_PRESENT);
            if (set == new IntPtr(-1)) throw new InvalidOperationException("SetupDiGetClassDevs failed (" + Marshal.GetLastWin32Error() + ")");
            try
            {
                SetupNative.SP_DEVINFO_DATA data = new SetupNative.SP_DEVINFO_DATA { cbSize = (uint)Marshal.SizeOf<SetupNative.SP_DEVINFO_DATA>() };
                for (uint i = 0; SetupNative.SetupDiEnumDeviceInfo(set, i, ref data); i++)
                {
                    if (SetupNative.CM_Get_DevNode_Status(out uint status, out uint problem, data.DevInst, 0) != 0) continue;
                    if ((status & SetupNative.DN_HAS_PROBLEM) == 0) continue;
                    if (problem != 1 && problem != 18 && problem != 28) continue; // not configured, reinstall, no driver installed
                    List<string> ids = new List<string>();
                    ids.AddRange(MultiSz(set, ref data, SetupNative.SPDRP_HARDWAREID));
                    ids.AddRange(MultiSz(set, ref data, SetupNative.SPDRP_COMPATIBLEIDS));
                    if (ids.Count > 0) result.Add(ids.ToArray());
                }
            }
            finally { SetupNative.SetupDiDestroyDeviceInfoList(set); }
            return result;
        }

        private static IEnumerable<string> MultiSz(IntPtr set, ref SetupNative.SP_DEVINFO_DATA data, uint property)
        {
            byte[] buf = new byte[4096];
            if (!SetupNative.SetupDiGetDeviceRegistryPropertyW(set, ref data, property, out uint _, buf, (uint)buf.Length, out uint needed))
                return Enumerable.Empty<string>();
            string s = Encoding.Unicode.GetString(buf, 0, (int)Math.Min(needed, (uint)buf.Length));
            return s.Split(new[] { '\0' }, StringSplitOptions.RemoveEmptyEntries);
        }

        private static class SetupNative
        {
            public const uint DIGCF_PRESENT = 0x2, DIGCF_ALLCLASSES = 0x4;
            public const uint SPDRP_HARDWAREID = 1, SPDRP_COMPATIBLEIDS = 2;
            public const uint DN_HAS_PROBLEM = 0x400;

            [StructLayout(LayoutKind.Sequential)]
            public struct SP_DEVINFO_DATA
            {
                public uint cbSize;
                public Guid ClassGuid;
                public uint DevInst;
                public IntPtr Reserved;
            }

            [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
            public static extern IntPtr SetupDiGetClassDevsW(IntPtr classGuid, string enumerator, IntPtr hwndParent, uint flags);

            [DllImport("setupapi.dll", SetLastError = true)]
            [return: MarshalAs(UnmanagedType.Bool)]
            public static extern bool SetupDiEnumDeviceInfo(IntPtr deviceInfoSet, uint memberIndex, ref SP_DEVINFO_DATA deviceInfoData);

            [DllImport("setupapi.dll", SetLastError = true)]
            [return: MarshalAs(UnmanagedType.Bool)]
            public static extern bool SetupDiGetDeviceRegistryPropertyW(IntPtr deviceInfoSet, ref SP_DEVINFO_DATA deviceInfoData, uint property,
                out uint propertyRegDataType, byte[] propertyBuffer, uint propertyBufferSize, out uint requiredSize);

            [DllImport("setupapi.dll", SetLastError = true)]
            [return: MarshalAs(UnmanagedType.Bool)]
            public static extern bool SetupDiDestroyDeviceInfoList(IntPtr deviceInfoSet);

            [DllImport("cfgmgr32.dll")]
            public static extern uint CM_Get_DevNode_Status(out uint status, out uint problemNumber, uint devInst, uint flags);
        }
    }
}
