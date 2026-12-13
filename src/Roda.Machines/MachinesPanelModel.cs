// Roda addition (13 Dec 2026, roadmap 3aq, slice 1). Licensed under the Apache License 2.0, like the rest of this tree.
// What the Machines panel shows, worked out from a reading: boxes of lines, the band of running machines, and the
// columns they go in. No window code here, so it is tested without one.
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Win32;
using static Roda.Machines.MachinesText;

namespace Roda.Machines
{
    public enum PanelBoxKind { VirtualMachines, Containers, All, Outgoing, Tailscale, Incoming, Tools }

    /// <summary>A line of Tools that does something when clicked.</summary>
    public enum PanelTool { SwitchOnWhpx, AllowHyperV, RodaQemu, QemuSettings, HyperVManager, RemoteDesktopSetup, Program }

    public sealed class PanelLine
    {
        /// <summary>A machine's line (virtual or remote); null on a tool or an Incoming line.</summary>
        public Machine Machine { get; set; }

        /// <summary>The words of a line that is not a machine's.</summary>
        public string Text { get; set; }

        /// <summary>What a click on a tool line does; null on a note; on the Incoming Remote Desktop line it opens the setup window.</summary>
        public PanelTool? Tool { get; set; }

        /// <summary>For <see cref="PanelTool.Program"/>: the <see cref="ClientProgram.Id"/> it starts.</summary>
        public string ProgramId { get; set; }

        /// <summary>A line that mends something (drawn to be noticed).</summary>
        public bool IsFix { get; set; }

        /// <summary>The small marks after the name: engine or protocol, and for an Incoming line what it is.</summary>
        public List<string> Marks { get; set; } = new List<string>();

        /// <summary>Whether the dot shows: a remote computer has one only while a window to it is open.</summary>
        public bool HasDot { get; set; }

        /// <summary>A line of the Incoming box.</summary>
        public bool Incoming { get; set; }

        /// <summary>A line of the Tailscale box: a computer on the tailnet that is not saved by hand.</summary>
        public TailscalePeer Peer { get; set; }

        /// <summary>For an Incoming or Tailscale line, or a saved computer that is a peer (2926A): lit (on) or not.</summary>
        public bool? On { get; set; }
    }

    public sealed class PanelBox
    {
        public PanelBoxKind Kind { get; set; }

        /// <summary>The heading in the chosen language.</summary>
        public string Heading { get; set; }

        public List<PanelLine> Lines { get; set; } = new List<PanelLine>();

        /// <summary>Lines that are machines (the heading's count); a note or a fix does not count.</summary>
        public int Count => Lines.Count(l => l.Machine != null || l.Incoming || l.Peer != null);

        /// <summary>Folded by the user: only the heading and the count show.</summary>
        public bool Folded { get; set; }
    }

    public sealed class PanelView
    {
        public List<PanelBox> Boxes { get; set; } = new List<PanelBox>();

        /// <summary>The running machines, on top with their buttons (2924C).</summary>
        public List<Machine> Band { get; set; } = new List<Machine>();

        /// <summary>WSL distributions of other programs that are left out (1949A).</summary>
        public int HiddenCount { get; set; }

        /// <summary>Every tag in use, for the tag row.</summary>
        public List<string> AllTags { get; set; } = new List<string>();

        /// <summary>True when a search or a tag is narrowing the panel.</summary>
        public bool Narrowed { get; set; }

        /// <summary>What changed since the last view, for deciding whether to draw again (the list does not jump, 2925B).</summary>
        public string Signature { get; set; }
    }


    public sealed class PanelQuery
    {
        public string Search { get; set; }
        public string Tag { get; set; }

        /// <summary>One list A to Z in place of the boxes by kind.</summary>
        public bool AtoZ { get; set; }

        public bool ShowHidden { get; set; }

        /// <summary>Hyper-V Manager is on this PC (a file check, so the caller makes it).</summary>
        public bool HyperVManagerPresent { get; set; }

        /// <summary>The <see cref="ClientProgram.Id"/>s of the programs found on this PC (the caller looks).</summary>
        public ISet<string> ProgramsFound { get; set; } = new HashSet<string>();
    }

    public static class MachinesPanelModel
    {
        public static PanelView Build(MachinesSnapshot snap, MachinesData data, PanelQuery q)
        {
            q ??= new PanelQuery();
            string search = (q.Search ?? "").Trim();
            string tag = string.IsNullOrWhiteSpace(q.Tag) ? null : q.Tag.Trim();
            bool narrowed = search.Length > 0 || tag != null;
            var view = new PanelView { Narrowed = narrowed };

            var all = snap.All.ToList();
            view.HiddenCount = all.Count(m => m.Hidden);
            view.AllTags = all.SelectMany(m => m.Tags).Distinct(StringComparer.CurrentCultureIgnoreCase)
                              .OrderBy(t => t, StringComparer.CurrentCultureIgnoreCase).ToList();
            var shown = all.Where(m => q.ShowHidden || !m.Hidden).ToList();

            bool Matches(Machine m) =>
                (tag == null || m.Tags.Any(t => t.Equals(tag, StringComparison.CurrentCultureIgnoreCase))) &&
                (search.Length == 0 || new[] { m.DisplayName, m.InternalName, MarkOf(m) }.Concat(m.Tags)
                    .Any(s => !string.IsNullOrEmpty(s) && s.IndexOf(search, StringComparison.CurrentCultureIgnoreCase) >= 0));

            var tailnet = snap.TailscalePeers;
            PanelLine Line(Machine m)
            {
                var line = new PanelLine
                {
                    Machine = m,
                    Marks = MarkOf(m) is string mark ? new List<string> { mark } : new List<string>(),
                    HasDot = !m.IsRemote || m.IsConnected,
                };
                // 2926A: a computer saved by hand that is also on the tailnet takes the peer's online dot
                var peer = m.IsRemote && tailnet != null ? tailnet.FirstOrDefault(p => p.Matches(m.Remote?.Address)) : null;
                if (peer != null)
                {
                    line.HasDot = true;
                    line.On = m.IsConnected || peer.Online;
                    line.Marks.Add("Tailscale");
                }
                return line;
            }

            // 2926A: the Tailscale box lists only the peers that are not saved by hand
            var peerLines = new List<PanelLine>();
            if (tailnet != null && tag == null)
            {
                foreach (var p in tailnet.Where(p => !snap.Remote.Any(r => p.Matches(r.Remote?.Address))))
                {
                    if (search.Length > 0 && !new[] { p.HostName, p.DnsName, p.Os }.Any(s => !string.IsNullOrEmpty(s) && s.IndexOf(search, StringComparison.CurrentCultureIgnoreCase) >= 0)) continue;
                    peerLines.Add(new PanelLine { Peer = p, Text = p.HostName, On = p.Online, HasDot = true, Marks = string.IsNullOrEmpty(p.Os) ? new List<string>() : new List<string> { p.Os } });
                }
            }

            var vms = shown.Where(m => !m.IsRemote && !IsContainer(m) && Matches(m)).ToList();
            var containers = shown.Where(m => IsContainer(m) && Matches(m)).ToList();
            var outgoing = shown.Where(m => m.IsRemote && Matches(m)).ToList();

            if (q.AtoZ)
            {
                var every = vms.Concat(containers).Concat(outgoing).Select(Line).Concat(peerLines)
                    .OrderBy(l => l.Machine?.DisplayName ?? l.Text, StringComparer.CurrentCultureIgnoreCase).ToList();
                if (every.Count > 0) view.Boxes.Add(new PanelBox { Kind = PanelBoxKind.All, Heading = L("A to Z"), Lines = every });
            }
            else
            {
                if (vms.Count > 0) view.Boxes.Add(new PanelBox { Kind = PanelBoxKind.VirtualMachines, Heading = L("Virtual machines"), Lines = vms.Select(Line).ToList() });
                if (containers.Count > 0) view.Boxes.Add(new PanelBox { Kind = PanelBoxKind.Containers, Heading = L("Containers"), Lines = containers.Select(Line).ToList() });
                if (outgoing.Count > 0) view.Boxes.Add(new PanelBox { Kind = PanelBoxKind.Outgoing, Heading = L("Outgoing connections"), Lines = outgoing.Select(Line).ToList() });
                if (peerLines.Count > 0) view.Boxes.Add(new PanelBox { Kind = PanelBoxKind.Tailscale, Heading = L("Tailscale"), Lines = peerLines });
                if (!narrowed)
                {
                    var incoming = IncomingLines(snap);
                    if (incoming.Count > 0) view.Boxes.Add(new PanelBox { Kind = PanelBoxKind.Incoming, Heading = L("Incoming connections"), Lines = incoming });
                }
            }

            if (!narrowed)
            {
                view.Band = shown.Where(m => !m.IsRemote && m.State != MachineState.Off && m.State != MachineState.Saved && m.State != MachineState.Unknown).ToList();
                var tools = ToolLines(snap, q.HyperVManagerPresent, q.ProgramsFound);
                if (tools.Count > 0) view.Boxes.Add(new PanelBox { Kind = PanelBoxKind.Tools, Heading = L("Tools"), Lines = tools });
            }

            foreach (var box in view.Boxes) box.Folded = data.FoldedBoxes.Contains(box.Kind.ToString());

            view.Signature = string.Join("|", view.Boxes.SelectMany(b => b.Lines).Select(l =>
                l.Machine != null ? $"{l.Machine.Id}/{l.Machine.DisplayName}/{l.Machine.State}/{l.Machine.IsConnected}/{l.On}/{string.Join(",", l.Machine.Tags)}"
                                  : $"{l.Text}/{l.On}")) + "|" + string.Join(",", view.Boxes.Where(b => b.Folded).Select(b => b.Kind)) +
                $"||{string.Join(",", view.Band.Select(m => m.Id + m.State))}||{view.HiddenCount}/{q.ShowHidden}";
            return view;
        }

        /// <summary>Windows' Remote Desktop and what Roda itself serves, read only in this slice.</summary>
        private static List<PanelLine> IncomingLines(MachinesSnapshot snap)
        {
            var lines = new List<PanelLine>();
            if (snap.RemoteDesktopOn is bool on)
            {
                lines.Add(new PanelLine
                {
                    Incoming = true,
                    Text = L("Remote Desktop"),
                    Tool = PanelTool.RemoteDesktopSetup,
                    On = on,
                    HasDot = true,
                    Marks = new List<string> { "RDP", on ? L("on, port {0}", snap.RemoteDesktopPort) : L("off") },
                });
            }
            foreach (var m in snap.QemuMachines.Where(m => m.SpicePort > 0 && m.State == MachineState.Running))
            {
                lines.Add(new PanelLine
                {
                    Incoming = true,
                    Text = L("{0} screen", m.DisplayName),
                    On = true,
                    HasDot = true,
                    Marks = new List<string> { "SPICE", L("this PC only") },
                });
            }
            return lines;
        }

        private static List<PanelLine> ToolLines(MachinesSnapshot snap, bool hyperVManagerPresent, ISet<string> programsFound)
        {
            var lines = new List<PanelLine>();
            bool qemuCan = snap.Qemu != null || snap.WhpxOn || snap.QemuMachines.Count > 0;
            bool noEngine = snap.Qemu == null && snap.QemuMachines.Count == 0 && snap.HyperV == HyperVAvailability.NotInstalled;

            if (noEngine)
            {
                // 2676B: with neither QEMU nor Hyper-V one line says what machines need, and Roda's QEMU opens the Spokes page
                lines.Add(new PanelLine { Text = L("Machines need Roda's QEMU or Hyper-V") });
                lines.Add(new PanelLine { Text = L("Get Roda's QEMU..."), Tool = PanelTool.RodaQemu, IsFix = true });
            }
            else
            {
                if (qemuCan && !snap.WhpxOn)
                {
                    // 1935A: say so, and offer to switch it on (administrator rights once; then a restart)
                    lines.Add(new PanelLine { Text = L("Windows Hypervisor Platform is off: QEMU machines run slowly"), IsFix = true });
                    lines.Add(new PanelLine { Text = L("Switch on Windows Hypervisor Platform..."), Tool = PanelTool.SwitchOnWhpx, IsFix = true });
                }
                if (snap.HyperV == HyperVAvailability.NoAccess)
                {
                    if (snap.HyperVWaitsForSignIn)
                    {
                        lines.Add(new PanelLine { Text = L("Hyper-V: sign out and in again to use it"), IsFix = true });
                    }
                    else
                    {
                        lines.Add(new PanelLine { Text = L("Your account may not use Hyper-V"), IsFix = true });
                        lines.Add(new PanelLine { Text = L("Allow my account to use Hyper-V..."), Tool = PanelTool.AllowHyperV, IsFix = true });
                    }
                }
                lines.Add(new PanelLine { Text = L("Roda's QEMU"), Tool = PanelTool.RodaQemu });
                if (qemuCan) lines.Add(new PanelLine { Text = L("QEMU settings..."), Tool = PanelTool.QemuSettings });
            }
            if (snap.HyperV != HyperVAvailability.NotInstalled && hyperVManagerPresent)
            {
                lines.Add(new PanelLine { Text = L("Hyper-V Manager"), Tool = PanelTool.HyperVManager });
            }
            lines.Add(new PanelLine { Text = L("Remote Desktop setup..."), Tool = PanelTool.RemoteDesktopSetup });
            // 2933A: programs that handle several protocols themselves are lines here, when they are on the PC
            foreach (var p in ClientPrograms.Several.Where(p => programsFound.Contains(p.Id)))
            {
                lines.Add(new PanelLine { Text = p.Name, Tool = PanelTool.Program, ProgramId = p.Id });
            }
            return lines;
        }

        /// <summary>WSL 1 is not a virtual machine: it sits with the containers (2928A).</summary>
        public static bool IsContainer(Machine m) => m.Kind == MachineKind.Wsl && m.WslVersion == 1;

        /// <summary>The small mark after a machine's name: its engine or protocol. Windows Sandbox is named by its line.</summary>
        public static string MarkOf(Machine m) => m.Kind switch
        {
            MachineKind.HyperV => "Hyper-V",
            MachineKind.Wsl => m.WslVersion > 0 ? "WSL " + m.WslVersion : "WSL",
            MachineKind.Qemu => "QEMU",
            MachineKind.Ssh => "SSH",
            MachineKind.Rdp => "RDP",
            MachineKind.Vnc => "VNC",
            MachineKind.Quadrum => "Quadrum",
            _ => null,
        };

        /// <summary>Spreads the boxes over at most <paramref name="max"/> columns, in order, each next box under the
        /// shortest column so far (a line counts one, a heading two).</summary>
        public static List<List<PanelBox>> Columns(IReadOnlyList<PanelBox> boxes, int max = 3)
        {
            int count = Math.Max(1, Math.Min(max, boxes.Count));
            var columns = Enumerable.Range(0, count).Select(_ => new List<PanelBox>()).ToList();
            var height = new int[count];
            foreach (var box in boxes)
            {
                int at = Array.IndexOf(height, height.Min());
                columns[at].Add(box);
                height[at] += (box.Folded ? 0 : box.Lines.Count) + 2;
            }
            return columns.Where(c => c.Count > 0).ToList();
        }
    }

    /// <summary>2924C: what a running machine's card says about it: how long it has run, and the memory it holds where
    /// the engine tells.</summary>
    public static class RunningText
    {
        public static string Of(Machine m, DateTime now)
        {
            var parts = new List<string>();
            if (m.Started is DateTime started && now > started) parts.Add(L("up {0}", Span(now - started)));
            if (m.MemoryBytes > 0) parts.Add(DiskImage.SizeText(m.MemoryBytes));
            return string.Join(", ", parts);
        }

        public static string Span(TimeSpan t) =>
            t.TotalDays >= 1 ? L("{0} d {1} h", (int)t.TotalDays, t.Hours)
            : t.TotalHours >= 1 ? L("{0} h {1} min", (int)t.TotalHours, t.Minutes)
            : L("{0} min", Math.Max(1, (int)t.TotalMinutes));
    }

    /// <summary>His own tags: one or more labels on a machine or connection (2932A).</summary>
    public static class PanelTags
    {
        /// <summary>"Work, home lab" to its labels: trimmed, no empty ones, none twice (case ignored).</summary>
        public static List<string> Parse(string typed)
        {
            var tags = new List<string>();
            foreach (var part in (typed ?? "").Split(','))
            {
                string t = part.Trim();
                if (t.Length > 0 && !tags.Contains(t, StringComparer.CurrentCultureIgnoreCase)) tags.Add(t);
            }
            return tags;
        }

        public static List<string> Add(List<string> tags, string tag) => Parse(string.Join(",", (tags ?? new List<string>()).Append(tag)));
    }

    /// <summary>Windows' Remote Desktop switch, read only (nothing here writes it).</summary>
    public static class WindowsRemoteDesktop
    {
        public static (bool? on, int port) Read()
        {
            try
            {
                object deny = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Terminal Server", "fDenyTSConnections", null);
                object port = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Terminal Server\WinStations\RDP-Tcp", "PortNumber", 3389);
                return (deny is int d ? d == 0 : (bool?)null, port is int p ? p : 3389);
            }
            catch
            {
                return (null, 3389);   // no such key (WinPE): no line
            }
        }
    }
}
