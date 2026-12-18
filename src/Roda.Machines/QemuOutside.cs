// Roda addition (18 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
// A QEMU that something else started (a script, another program): Roda has no folder or qemu.pid for it, so it is found
// among the PC's processes and shown read only, with Show and "End it..." and nothing else.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.Text.RegularExpressions;

namespace Roda.Machines
{
    public static class QemuOutside
    {
        public const string IdPrefix = "qemu-outside:";
        private const string ProcessPrefix = "qemu-system";

        /// <summary>The running QEMU processes that are not one of Roda's own machines.</summary>
        public static List<Machine> Read(IEnumerable<string> addedFolders)
        {
            var own = new HashSet<int>(Qemu.Folders(addedFolders).Select(f => QemuProcess.ReadPid(Path.Combine(f.folder, QemuMachineConfig.PidName))));
            var list = new List<Machine>();
            foreach (var p in Process.GetProcesses())
            {
                using (p)
                {
                    try
                    {
                        if (!p.ProcessName.StartsWith(ProcessPrefix, StringComparison.OrdinalIgnoreCase) || p.HasExited || own.Contains(p.Id)) continue;
                        list.Add(FromCommandLine(p.Id, CommandLineOf(p.Id), p.StartTime, p.WorkingSet64));
                    }
                    catch
                    {
                        // ended while it was read, or another account's process we may not read
                    }
                }
            }
            return list;
        }

        /// <summary>The line for a QEMU with this command line (null when it could not be read): its name, and the ports of its screens.</summary>
        public static Machine FromCommandLine(int pid, string commandLine, DateTime started, long memoryBytes)
        {
            string name = FirstValue(commandLine, "-name");
            if (name != null)
            {
                name = name.Split(',')[0];
                if (name.StartsWith("guest=", StringComparison.OrdinalIgnoreCase)) name = name.Substring(6);
            }
            return new Machine
            {
                Id = IdPrefix + pid,
                Kind = MachineKind.QemuOutside,
                InternalName = string.IsNullOrWhiteSpace(name) ? MachinesText.L("QEMU (process {0})", pid) : name,
                Engine = "QEMU",
                State = MachineState.Running,
                ProcessId = pid,
                Started = started,
                MemoryBytes = memoryBytes,
                VncPort = VncPortOf(FirstValue(commandLine, "-vnc")),
                SpicePort = SpicePortOf(FirstValue(commandLine, "-spice")),
            };
        }

        /// <summary>5900 plus the display number of "-vnc 127.0.0.1:1"; 0 for a socket, "none" or no -vnc.</summary>
        public static int VncPortOf(string value)
        {
            if (string.IsNullOrEmpty(value) || value.StartsWith("unix:", StringComparison.OrdinalIgnoreCase)) return 0;
            string address = value.Split(',')[0];
            int colon = address.LastIndexOf(':');
            return colon >= 0 && int.TryParse(address.Substring(colon + 1), NumberStyles.None, CultureInfo.InvariantCulture, out int display) ? 5900 + display : 0;
        }

        public static int SpicePortOf(string value)
        {
            var m = value == null ? null : Regex.Match(value, @"(?:^|,)port=(\d+)");
            return m != null && m.Success && int.TryParse(m.Groups[1].Value, out int port) ? port : 0;
        }

        private static string FirstValue(string commandLine, string option)
        {
            if (string.IsNullOrEmpty(commandLine)) return null;
            var m = Regex.Match(commandLine, @"\s" + Regex.Escape(option) + @"\s+(?:""([^""]*)""|(\S+))");
            return m.Success ? (m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value) : null;
        }

        private static string CommandLineOf(int pid)
        {
            try
            {
                using var searcher = new ManagementObjectSearcher("SELECT CommandLine FROM Win32_Process WHERE ProcessId = " + pid);
                foreach (ManagementBaseObject o in searcher.Get())
                {
                    using (o) return o["CommandLine"] as string;
                }
            }
            catch
            {
            }
            return null;
        }

        /// <summary>Ends the process and returns null, or why it could not. A process id that is no longer a QEMU (given to
        /// another program since) is left alone.</summary>
        public static string End(Machine m)
        {
            if (!QemuProcess.IsRunning(m.ProcessId, ProcessPrefix)) return null;
            try
            {
                using var p = Process.GetProcessById(m.ProcessId);
                p.Kill();
                return null;
            }
            catch (Exception ex)
            {
                return ex.Message;
            }
        }
    }
}
