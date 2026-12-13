// Roda addition (10 Dec 2026, 2632A-2640A). Licensed under the Apache License 2.0, like the rest of this tree.
// The QEMU command line for a machine, built from its machine.json alone, so the same machine always gets the same
// hardware (a saved state only loads into the hardware it was saved from). QEMU runs with the machine's folder as its
// working folder, so the files it makes (qmp.sock, qemu.pid, saved.state) are named without a path.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Roda.Machines
{
    /// <summary>What a start needs besides machine.json.</summary>
    public sealed class QemuRunOptions
    {
        /// <summary>Windows Hypervisor Platform (fast); false = QEMU's own emulator (slow, but runs anywhere).</summary>
        public bool Whpx { get; set; } = true;

        /// <summary>The UEFI firmware (edk2-x86_64-code.fd) for a modern machine; null when there is none.</summary>
        public string UefiCode { get; set; }

        /// <summary>"gtk" (QEMU's own window, 2633A), "sdl", or "none".</summary>
        public string Display { get; set; } = "gtk";

        /// <summary>A SPICE port on 127.0.0.1 for "Open in SPICE viewer", or 0 for none.</summary>
        public int SpicePort { get; set; }

        /// <summary>A VNC port on 127.0.0.1 (&gt;= 5900) for Spoke-Quadrum (2633A, 2910A), or 0 for none.</summary>
        public int VncPort { get; set; }

        /// <summary>2635A: start from saved.state in the folder.</summary>
        public bool Restore { get; set; }
    }

    public static class QemuCommandLine
    {
        /// <summary>The arguments after qemu-system-x86_64.exe, one per item (no quoting needed: they go to
        /// CreateProcess through <see cref="QemuProcess.Quote"/>).</summary>
        public static List<string> Build(QemuMachineConfig c, string folder, QemuRunOptions o)
        {
            if (c == null) throw new ArgumentNullException(nameof(c));
            o ??= new QemuRunOptions();
            var a = new List<string>();
            void Add(params string[] items) => a.AddRange(items);

            Add("-name", "guest=" + Esc(c.Name ?? "QEMU") + ",process=" + Esc(c.Name ?? "QEMU"));
            // kernel-irqchip=off: the setting under which saving a running machine was tested (9 Dec 2026: a 2-vCPU
            // machine with Hyper-V's own APIC hung after a move)
            string machine = c.IsModern ? "q35" : "pc";
            if (o.Whpx)
            {
                Add("-machine", machine + ",kernel-irqchip=off");
                Add("-accel", "whpx,hyperv=off");
                Add("-cpu", "host,svm=off,vmx=off");
            }
            else
            {
                Add("-machine", machine);
                Add("-accel", "tcg");
                Add("-cpu", "max");
            }
            Add("-m", c.MemoryMb.ToString());
            Add("-smp", c.Processors.ToString());
            if (c.IsWindows) Add("-rtc", "base=localtime");

            // Roda's own channel (2632A): a socket file in the folder, never a port, never a named pipe
            Add("-qmp", "unix:" + QemuMachineConfig.QmpName + ",server=on,wait=off");
            Add("-pidfile", QemuMachineConfig.PidName);

            // the screen (2633A): QEMU's own window; closing it does not pull the plug (Turn off asks first, 1933A)
            switch ((o.Display ?? "gtk").ToLowerInvariant())
            {
                case "none": Add("-display", "none"); break;
                case "sdl": Add("-display", "sdl"); break;
                default: Add("-display", "gtk,window-close=off"); break;
            }
            if (o.SpicePort > 0) Add("-spice", $"addr=127.0.0.1,port={o.SpicePort},disable-ticketing=on");
            if (o.VncPort >= 5900) Add("-vnc", $"127.0.0.1:{o.VncPort - 5900}");
            Add("-device", "qemu-xhci,id=usb");
            Add("-device", "usb-tablet,bus=usb.0");   // the pointer follows the mouse, without capturing it

            if (c.IsModern)
            {
                if (string.IsNullOrEmpty(o.UefiCode)) throw new InvalidOperationException(MachinesText.L("This QEMU has no UEFI firmware (edk2-x86_64-code.fd), which a modern machine needs."));
                Add("-drive", "if=pflash,format=raw,readonly=on,file=" + Esc(o.UefiCode));
                // qcow2, not raw: "Take a snapshot" needs every writable drive to hold snapshots
                Add("-drive", "if=pflash,format=qcow2,file=" + QemuMachineConfig.UefiVarsName);
            }

            // disk and discs: Windows on devices it knows (AHCI, 2639A), others on virtio; CDs always on AHCI (Q4).
            // q35 has AHCI built in (ide.0 to ide.5); the older pc gets an AHCI controller of its own.
            string Port(int n) => c.IsModern ? $"ide.{n}" : $"ahci.{n}";
            if (!c.IsModern) Add("-device", "ich9-ahci,id=ahci");
            string disk = c.Disk ?? QemuMachineConfig.DiskName;
            Add("-drive", $"file={Esc(disk)},if=none,id=disk0,format={DiskFormat(disk)},discard=unmap");
            if (c.IsWindows) Add("-device", $"ide-hd,drive=disk0,bus={Port(0)},bootindex=1");
            else Add("-device", "virtio-blk-pci,drive=disk0,bootindex=1");
            if (!string.IsNullOrEmpty(c.Cd))
            {
                Add("-drive", $"file={Esc(c.Cd)},if=none,id=cd0,media=cdrom,readonly=on");
                Add("-device", $"ide-cd,drive=cd0,bus={Port(1)},bootindex=2");
            }
            if (!string.IsNullOrEmpty(c.DriverCd))
            {
                Add("-drive", $"file={Esc(c.DriverCd)},if=none,id=cd1,media=cdrom,readonly=on");
                Add("-device", $"ide-cd,drive=cd1,bus={Port(2)}");
            }

            // 2640A: QEMU's built-in network, ports passed through on this PC only (127.0.0.1)
            if (c.HasNetwork)
            {
                string netdev = "user,id=net0";
                foreach (var p in c.Ports ?? new List<QemuPort>())
                {
                    string protocol = string.Equals(p.Protocol, "udp", StringComparison.OrdinalIgnoreCase) ? "udp" : "tcp";
                    netdev += $",hostfwd={protocol}:127.0.0.1:{p.HostPort}-:{p.GuestPort}";
                }
                Add("-netdev", netdev);
                Add("-device", (c.IsWindows ? "e1000e" : "virtio-net-pci") + ",netdev=net0");
            }
            else
            {
                Add("-nic", "none");
            }

            if (o.Restore) Add("-incoming", "file:" + QemuMachineConfig.SavedStateName);
            return a;
        }

        /// <summary>A comma in a value is doubled: QEMU reads a single comma as the start of the next option.</summary>
        public static string Esc(string value) => (value ?? "").Replace(",", ",,");

        /// <summary>QEMU's format name for a disk file, from its extension.</summary>
        public static string DiskFormat(string file) => Path.GetExtension(file ?? "").ToLowerInvariant() switch
        {
            ".qcow2" => "qcow2",
            ".vmdk" => "vmdk",
            ".vdi" => "vdi",
            ".vhdx" => "vhdx",
            ".vhd" => "vpc",
            _ => "raw",
        };

        /// <summary>Extensions QEMU runs (2637A: these go to QEMU in the New machine window).</summary>
        public static readonly string[] QemuDiskExtensions = { ".qcow2", ".img", ".vmdk", ".vdi", ".raw" };

        /// <summary>2637A: which engine a picked file goes to first. Returns "qemu" or "hyperv".</summary>
        public static string EngineFor(string file, bool hyperVOn, bool qemuThere)
        {
            string ext = Path.GetExtension(file ?? "").ToLowerInvariant();
            if (!hyperVOn) return "qemu";
            if (!qemuThere) return "hyperv";
            if (QemuDiskExtensions.Contains(ext)) return "qemu";
            if (ext == ".vhdx" || ext == ".vhd") return "hyperv";
            return "hyperv";   // an .iso: Hyper-V where it is on, else QEMU
        }

        /// <summary>The size of the UEFI settings store that goes with a firmware file: the firmware and its store
        /// fill a flash of a power of two (OVMF 4M: 3,653,632 + 540,672; 2M: 1,966,080 + 131,072).</summary>
        public static long UefiVarsSize(long codeSize)
        {
            long flash = 1;
            while (flash < codeSize) flash <<= 1;
            long vars = flash - codeSize;
            return vars > 0 ? vars : 540672;
        }

        /// <summary>The whole command as one line, for qemu.log and the developer tools.</summary>
        public static string Join(string exe, IEnumerable<string> args) =>
            QemuProcess.Quote(exe) + " " + string.Join(" ", args.Select(QemuProcess.Quote));
    }
}
