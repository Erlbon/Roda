// Roda addition (18 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
// The QEMU manager window (a VirtualBox-Manager-like view of Roda's QEMU machines): what each section shows, and which
// buttons work in which state. The window in Roda.MenuBar only draws this; the rules are the ones the machine's "..."
// menu always had, kept in one place so the window and the menu cannot drift apart.
using System;
using System.Collections.Generic;
using System.Linq;
using static Roda.Machines.MachinesText;

namespace Roda.Machines
{
    public enum QemuTool { Start, Show, ShutDown, Save, StartFresh, TurnOff, Settings, Delete, TakeSnapshot }

    /// <summary>The screens a running machine can be shown in.</summary>
    public enum QemuScreen { QemuWindow, Quadrum, Spice }

    /// <summary>Whether a button works now and, when it does not, why (shown as its tooltip).</summary>
    public class QemuRule
    {
        public bool Enabled { get; set; }
        public string Why { get; set; }
    }

    public sealed class QemuToolState : QemuRule
    {
        public QemuTool Tool { get; set; }
        public string Label { get; set; }
    }

    public sealed class QemuInfoRow
    {
        public string Label { get; set; }
        public string Value { get; set; }
    }

    public sealed class QemuInfoSection
    {
        public string Title { get; set; }
        public List<QemuInfoRow> Rows { get; set; } = new List<QemuInfoRow>();
    }

    public static class QemuManagerModel
    {
        private static bool Up(Machine m) => m.State == MachineState.Running || m.State == MachineState.Paused;
        private static bool Rest(Machine m) => m.State == MachineState.Off || m.State == MachineState.Saved;

        public static string StateWord(MachineState s) => s switch
        {
            MachineState.Running => L("Running"),
            MachineState.Paused => L("Paused"),
            MachineState.Starting => L("Starting"),
            MachineState.Stopping => L("Shutting down"),
            MachineState.Saving => L("Saving"),
            MachineState.Saved => L("Saved"),
            MachineState.Off => L("Powered off"),
            _ => L("Not known"),
        };

        /// <summary>The system inside, as the list's second mark.</summary>
        public static string GuestMark(QemuMachineConfig c) => c == null ? "" : c.IsWindows ? "Windows"
            : string.Equals(c.Guest, "other", StringComparison.OrdinalIgnoreCase) ? L("Other") : "Linux";

        public static List<QemuToolState> Toolbar(Machine m) =>
            Enum.GetValues(typeof(QemuTool)).Cast<QemuTool>().Select(t => Tool(m, t)).ToList();

        public static QemuToolState Tool(Machine m, QemuTool tool)
        {
            string why = null;
            string label = null;
            bool enabled;
            switch (tool)
            {
                case QemuTool.Start:
                    label = L("Start");
                    enabled = Rest(m);
                    if (!enabled) why = Up(m) ? L("It is running.") : L("Wait until it has finished what it is doing.");
                    break;
                case QemuTool.Show:
                    label = L("Show");
                    enabled = Up(m);
                    if (!enabled) why = L("Start the machine first.");
                    break;
                case QemuTool.ShutDown:
                    // a machine that is still starting is stopped at once: nothing in it to lose yet (1931A)
                    label = m.State == MachineState.Starting ? L("Stop") : L("Shut down");
                    enabled = m.State == MachineState.Running || m.State == MachineState.Starting;
                    if (!enabled) why = m.State == MachineState.Paused ? L("It is paused.") : L("It is not running.");
                    break;
                case QemuTool.Save:
                    label = L("Save");
                    enabled = Up(m) && m.SaveBlocked == null;
                    if (!enabled) why = m.SaveBlocked != null ? L("QEMU cannot save this machine: {0}", m.SaveBlocked) : L("Only a running machine can be saved.");
                    break;
                case QemuTool.StartFresh:
                    label = L("Start fresh");
                    enabled = m.State == MachineState.Saved;
                    if (!enabled) why = L("There is no saved state to throw away.");
                    break;
                case QemuTool.TurnOff:
                    label = L("Turn off");
                    enabled = Up(m) || m.State == MachineState.Stopping || m.State == MachineState.Saving;
                    if (!enabled) why = L("It is not running.");
                    break;
                case QemuTool.Settings:
                    label = L("Settings");
                    enabled = true;
                    break;
                case QemuTool.Delete:
                    // a folder added from elsewhere is only taken off Roda's list; its folder stays (2917A)
                    label = m.AddedFolder ? L("Remove from list") : L("Delete");
                    enabled = Rest(m);
                    if (!enabled) why = L("Shut the machine down first.");
                    break;
                default:
                    var take = TakeSnapshot(m);
                    label = L("Take a snapshot");
                    enabled = take.Enabled;
                    why = take.Why;
                    break;
            }
            return new QemuToolState { Tool = tool, Label = label, Enabled = enabled, Why = why };
        }

        /// <summary>The screens Show can open, in the order the machine's menu has them: QEMU's own window, Quadrum
        /// (the machine has a VNC console), the SPICE viewer (it is on the PC and the machine has SPICE).</summary>
        public static List<QemuScreen> Screens(Machine m, bool spiceViewerFound)
        {
            var list = new List<QemuScreen>();
            if (!Up(m)) return list;
            list.Add(QemuScreen.QemuWindow);
            if (m.VncPort >= 5900) list.Add(QemuScreen.Quadrum);
            if (m.SpicePort > 0 && spiceViewerFound) list.Add(QemuScreen.Spice);
            return list;
        }

        public static string ScreenName(QemuScreen s) => s switch
        {
            QemuScreen.Quadrum => L("In Quadrum"),
            QemuScreen.Spice => L("In the SPICE viewer"),
            _ => L("In QEMU's window"),
        };

        // ---- snapshots (2636A) ----

        public static QemuRule TakeSnapshot(Machine m)
        {
            if (m.State == MachineState.Saved) return new QemuRule { Why = L("Start the machine first: it is saved.") };
            if (Up(m) && m.SaveBlocked != null) return new QemuRule { Why = L("QEMU cannot save this machine: {0}", m.SaveBlocked) };
            bool ok = Up(m) || m.State == MachineState.Off;
            return new QemuRule { Enabled = ok, Why = ok ? null : L("Wait until it has finished what it is doing.") };
        }

        /// <summary>A snapshot taken while the machine was off keeps no running state: going back to it needs the
        /// machine off.</summary>
        public static QemuRule GoBack(Machine m, QemuSnapshot s)
        {
            if (m.State == MachineState.Saved) return new QemuRule { Why = L("Start the machine first: it is saved.") };
            bool ok = s.HasRunningState || m.State == MachineState.Off;
            return new QemuRule { Enabled = ok, Why = ok ? null : L("Taken while the machine was off: going back to it needs the machine off.") };
        }

        public static QemuRule DeleteSnapshot(Machine m) =>
            m.State == MachineState.Saved ? new QemuRule { Why = L("Start the machine first: it is saved.") } : new QemuRule { Enabled = true };

        /// <summary>Why there is no list of snapshots: still being read, or a machine that is off cannot be read
        /// without qemu-img (Roda's QEMU).</summary>
        public static string SnapshotsUnread(Machine m, bool imgFound) =>
            !Up(m) && !imgFound ? L("Roda's QEMU is needed to read them.") : L("Reading the snapshots...");

        // ---- the sections of a machine's details ----

        public static List<QemuInfoSection> Sections(Machine m, DateTime now, bool spiceViewerFound, bool imgFound)
        {
            var c = m.Qemu;
            var sections = new List<QemuInfoSection>();
            QemuInfoSection Section(string title, params (string label, string value)[] rows)
            {
                var s = new QemuInfoSection { Title = title, Rows = rows.Where(r => r.value != null).Select(r => new QemuInfoRow { Label = r.label, Value = r.value }).ToList() };
                sections.Add(s);
                return s;
            }

            string running = RunningText.Of(m, now);
            Section(L("General"),
                (L("Name"), m.DisplayName),
                (L("State"), running.Length > 0 ? $"{StateWord(m.State)}, {running}" : StateWord(m.State)),
                (L("System inside"), c == null ? null : GuestMark(c)),
                (L("Made"), c?.Created.ToString("d MMM yyyy")),
                (L("Folder"), m.AddedFolder ? L("{0} (added from elsewhere)", m.QemuFolder) : m.QemuFolder));

            if (c == null) return sections;

            Section(L("System"),
                (L("Memory"), c.MemoryMb >= 1024 && c.MemoryMb % 1024 == 0 ? L("{0} GB", c.MemoryMb / 1024) : L("{0} MB", c.MemoryMb)),
                (L("Processors"), c.Processors.ToString()),
                (L("Firmware"), c.IsModern ? L("Modern (UEFI)") : L("Older systems (BIOS)")));

            string none = Up(m) ? L("Not available") : L("Shown when it runs");
            Section(L("Display"),
                (L("QEMU's window"), Up(m) ? L("Open") : L("Shown when it runs")),
                (L("Quadrum"), Up(m) && m.VncPort >= 5900 ? L("Console on this PC, port {0}", m.VncPort) : none),
                (L("SPICE"), Up(m) && m.SpicePort > 0 ? (spiceViewerFound ? L("On this PC, port {0}", m.SpicePort) : L("On this PC, port {0}; no SPICE viewer is on this PC", m.SpicePort)) : none));

            Section(L("Storage"),
                (L("Disk"), c.Disk),
                (L("Reads from"), string.IsNullOrEmpty(c.BaseDisk) ? null : c.BaseDisk),
                (L("CD"), string.IsNullOrEmpty(c.Cd) ? L("Empty") : c.Cd),
                (L("Driver CD"), string.IsNullOrEmpty(c.DriverCd) ? null : c.DriverCd));

            Section(L("Network"),
                (L("Network"), c.HasNetwork ? L("QEMU's built-in network") : L("No network")),
                (L("Ports passed through"), c.Ports.Count == 0 ? L("None") : QemuMachineConfig.PortsText(c.Ports)));

            var snaps = m.Snapshots;
            Section(L("Snapshots"),
                (L("Taken"), snaps == null ? SnapshotsUnread(m, imgFound) : snaps.Count == 0 ? L("None") : snaps.Count == 1 ? L("1 snapshot") : L("{0} snapshots", snaps.Count)),
                (L("Newest"), snaps != null && snaps.Count > 0 ? L("{0}, {1}", snaps[0].Name, snaps[0].Taken.ToString("d MMM HH:mm")) : null));
            return sections;
        }
    }
}
