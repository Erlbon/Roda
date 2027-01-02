// Roda addition (13 Dec 2026, roadmap 3aq, slice 1). Licensed under the Apache License 2.0, like the rest of this tree.
// What the Machines panel shows, worked out from a reading: boxes of lines, the Tools button's lines, and the
// columns they go in (the bars at the bottom: Incoming.cs). No window code here, so it is tested without one.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using static Roda.Machines.MachinesText;

namespace Roda.Machines
{
    /// <summary>Outgoing is "Other computers" (23 Dec 2026): everything this PC connects to; the name stays for the saved choices.</summary>
    public enum PanelBoxKind { VirtualMachines, Containers, All, Outgoing, Tools }

    /// <summary>A small button on a line (2930A, 2974A): a way in that Roda can vouch for, drawn as a bordered word (2975A).</summary>
    public enum LineButton { Files, Screen, Quadrum, Show }

    /// <summary>A line of Tools that does something when clicked.</summary>
    public enum PanelTool { SwitchOnWhpx, AllowHyperV, RodaQemu, QemuManager, QemuSettings, HyperVManager, Program, StartContainerProgram, ToggleStoppedContainers, ToggleOffline }

    public sealed class PanelLine
    {
        /// <summary>A machine's line (virtual or remote); null on a tool, a caption or a Tailscale line.</summary>
        public Machine Machine { get; set; }

        /// <summary>The words of a line that is not a machine's.</summary>
        public string Text { get; set; }

        /// <summary>What a click on a tool line does; null on a note.</summary>
        public PanelTool? Tool { get; set; }

        /// <summary>A compose project of several containers (3r, 23 Dec 2026): one line with one light; a click opens its parts.</summary>
        public ContainerProject Project { get; set; }

        /// <summary>The project's parts show under it.</summary>
        public bool IsOpen { get; set; }

        /// <summary>A container under its project's line; <see cref="Text"/> is its name without the project's.</summary>
        public bool IsPart { get; set; }

        /// <summary>The quiet words at the end of a container's or a project's line: "3 of 4 running", "off for 11 days".</summary>
        public string Note { get; set; }

        /// <summary>The quiet second line of what runs or is connected: "Hyper-V, up 3 h 11 min", "Remote Desktop, 42 min". It
        /// changes with the time, so it is not in <see cref="PanelView.Signature"/>.</summary>
        public string Live { get; set; }

        /// <summary>A small caption between the lines of Other computers ("Can be reached").</summary>
        public bool IsCaption { get; set; }

        /// <summary>For <see cref="PanelTool.Program"/>: the <see cref="ClientProgram.Id"/> it starts; for
        /// <see cref="PanelTool.StartContainerProgram"/>: the container program's name.</summary>
        public string ProgramId { get; set; }

        /// <summary>A line that mends something (drawn to be noticed).</summary>
        public bool IsFix { get; set; }

        /// <summary>The small buttons after the marks (three at most; the rest sit behind "...").</summary>
        public List<LineButton> Buttons { get; set; } = new List<LineButton>();

        /// <summary>The small marks after the name: engine or protocol.</summary>
        public List<string> Marks { get; set; } = new List<string>();

        /// <summary>Whether the dot shows: a remote computer has one only while a window to it is open.</summary>
        public bool HasDot { get; set; }

        /// <summary>A computer on the tailnet that is not saved by hand.</summary>
        public TailscalePeer Peer { get; set; }

        /// <summary>For another computer: true (green) only while this PC is connected to it, false when it is offline.</summary>
        public bool? On { get; set; }

        /// <summary>For another computer: the dot is an empty ring. It can be reached (Tailscale says it is online), but this PC
        /// is not connected to it.</summary>
        public bool IsRing { get; set; }
    }

    public sealed class PanelBox
    {
        public PanelBoxKind Kind { get; set; }

        /// <summary>The heading in the chosen language.</summary>
        public string Heading { get; set; }

        public List<PanelLine> Lines { get; set; } = new List<PanelLine>();

        /// <summary>Lines that are machines (the heading's count); a note, a fix or a part of a project does not count.</summary>
        public int Count => Lines.Count(l => (l.Machine != null && !l.IsPart) || l.Project != null || l.Peer != null);

        /// <summary>Folded by the user: only the heading and the count show.</summary>
        public bool Folded { get; set; }
    }

    public sealed class PanelView
    {
        public List<PanelBox> Boxes { get; set; } = new List<PanelBox>();

        /// <summary>What the Tools button lists. With nothing at all to show they are a box instead, so the panel is not empty.</summary>
        public List<PanelLine> Tools { get; set; } = new List<PanelLine>();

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

        /// <summary>1955C: stopped containers show too.</summary>
        public bool ShowStoppedContainers { get; set; }

        /// <summary>The computers that Tailscale says are offline show too.</summary>
        public bool ShowOffline { get; set; }

        /// <summary>The <see cref="ContainerProject.Key"/>s of the projects whose parts show.</summary>
        public ISet<string> OpenProjects { get; set; } = new HashSet<string>();

        /// <summary>A SPICE viewer is on this PC (a file check, so the caller makes it).</summary>
        public bool SpiceViewerFound { get; set; }

        /// <summary>Hyper-V Manager is on this PC (a file check, so the caller makes it).</summary>
        public bool HyperVManagerPresent { get; set; }

        /// <summary>The <see cref="ClientProgram.Id"/>s of the programs found on this PC (the caller looks).</summary>
        public ISet<string> ProgramsFound { get; set; } = new HashSet<string>();

        /// <summary>The boxes on the menu, in the user's order; null: all, in the menu's own. A search or a tag finds in every box.</summary>
        public IReadOnlyList<PanelBoxKind> Boxes { get; set; }

        /// <summary>The boxes that are folded to their heading.</summary>
        public Func<PanelBoxKind, bool> IsFolded { get; set; } = _ => false;
    }

    public static class MachinesPanelModel
    {
        /// <summary>The boxes that can be moved and taken off, in the menu's own order.</summary>
        public static readonly IReadOnlyList<PanelBoxKind> Movable = new[] { PanelBoxKind.VirtualMachines, PanelBoxKind.Containers, PanelBoxKind.Outgoing };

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
                (search.Length == 0 || new[] { m.DisplayName, m.InternalName, MarkOf(m), m.Container?.Project }.Concat(m.Tags)
                    .Any(s => !string.IsNullOrEmpty(s) && s.IndexOf(search, StringComparison.CurrentCultureIgnoreCase) >= 0));

            var tailnet = snap.TailscalePeers;
            var now = DateTime.Now;
            TailscalePeer PeerOf(Machine m) => m.IsRemoteComputer && tailnet != null ? tailnet.FirstOrDefault(p => p.Matches(m.Remote?.Address)) : null;
            static List<string> Marked(string mark) => string.IsNullOrEmpty(mark) ? new List<string>() : new List<string> { mark };
            PanelLine Line(Machine m)
            {
                var line = new PanelLine { Machine = m, HasDot = !m.IsRemote || m.IsConnected, Buttons = ButtonsOf(m, q.SpiceViewerFound) };
                if (m.IsRemote)
                {
                    if (m.IsConnected)
                    {
                        line.On = true;
                        line.Live = LiveText.Connection(m, now);
                    }
                    else
                    {
                        line.Marks = Marked(MarkOf(m));
                        // 2926A: a computer saved by hand that is also on the tailnet has the peer's state
                        if (PeerOf(m) is TailscalePeer peer)
                        {
                            line.HasDot = true;
                            line.IsRing = peer.Online;
                            if (!peer.Online) line.On = false;
                            line.Marks.Add("Tailscale");
                        }
                    }
                }
                // 23 Dec 2026: the program that runs a container is in its menu, not on its line (this changes 1954A)
                else if (m.Kind != MachineKind.Container)
                {
                    if (IsUp(m) && !IsContainer(m)) line.Live = LiveText.Machine(m, now);
                    else line.Marks = Marked(MarkOf(m));
                }
                return line;
            }

            // 2926A: the computers on the tailnet that are not saved by hand
            var peerLines = new List<PanelLine>();
            if (tailnet != null && tag == null)
            {
                foreach (var p in tailnet.Where(p => !snap.Remote.Any(r => r.IsRemoteComputer && p.Matches(r.Remote?.Address))))
                {
                    if (search.Length > 0 && !new[] { p.HostName, p.DnsName, p.Os }.Any(s => !string.IsNullOrEmpty(s) && s.IndexOf(search, StringComparison.CurrentCultureIgnoreCase) >= 0)) continue;
                    var open = p.OpenConnection;
                    peerLines.Add(new PanelLine
                    {
                        Peer = p, Text = p.HostName, HasDot = true, IsRing = open == null && p.Online, On = open != null ? true : p.Online ? null : false,
                        Live = open == null ? null : LiveText.Connection(open, now), Marks = open == null ? Marked("Tailscale") : new List<string>(),
                        Buttons = open?.Kind == MachineKind.Rdp ? new List<LineButton> { LineButton.Show } : new List<LineButton>(),
                    });
                }
            }

            // 2972B as changed on 23 Dec 2026: a pinned machine is the first in its box, for there is no band on top any more
            var vms = shown.Where(m => !m.IsRemote && !IsContainer(m) && Matches(m)).OrderBy(m => data.Pinned.Contains(m.Id) ? 0 : 1).ToList();
            var (containers, stopped) = ContainerLines(shown.Where(IsContainer).ToList(), Matches, Line, q, narrowed);
            var outgoing = shown.Where(m => m.IsRemote && Matches(m)).ToList();

            // 16 Dec 2026 (his word: "merge them"): saved computers that are the same Tailscale computer with the same
            // protocol (a name and an address for it, whatever the user) read as one line, the one with the name;
            // "Show hidden" lists them all again
            if (!q.ShowHidden)
                outgoing = outgoing.GroupBy(m => PeerOf(m) is TailscalePeer p ? (object)(m.Remote.Protocol?.ToLowerInvariant(), p) : m)
                    .Select(g => g.OrderBy(m => m.IsConnected ? 0 : 1).ThenBy(m => System.Net.IPAddress.TryParse(m.Remote?.Address, out _) ? 1 : 0).First()).ToList();

            var others = outgoing.Select(Line).Concat(peerLines).ToList();
            int offline = narrowed ? 0 : others.Count(IsOffline);   // a search finds these too
            if (offline > 0 && !q.ShowOffline) others.RemoveAll(IsOffline);
            var offlineToggle = offline == 0 ? new List<PanelLine>()
                : new List<PanelLine> { new PanelLine { Text = q.ShowOffline ? L("Hide offline ones") : L("Show offline ones ({0})", offline), Tool = PanelTool.ToggleOffline } };

            if (q.AtoZ)
            {
                var every = vms.Select(Line).Concat(others).Concat(containers.Where(l => !l.IsPart))
                    .OrderBy(l => l.Text ?? l.Machine?.DisplayName, StringComparer.CurrentCultureIgnoreCase)
                    .SelectMany(l => l.IsOpen ? new[] { l }.Concat(containers.Where(c => c.IsPart && c.Project == null && l.Project.Containers.Contains(c.Machine))) : new[] { l }).Concat(offlineToggle).ToList();
                if (every.Count > 0) view.Boxes.Add(new PanelBox { Kind = PanelBoxKind.All, Heading = L("A to Z"), Lines = every });
            }
            else
            {
                if (vms.Count > 0) view.Boxes.Add(new PanelBox { Kind = PanelBoxKind.VirtualMachines, Heading = HeadingOf(PanelBoxKind.VirtualMachines), Lines = vms.Select(Line).ToList() });
                var containerLines = containers.Concat(narrowed ? new List<PanelLine>() : ContainerFoot(snap.ContainerPrograms, stopped, q.ShowStoppedContainers)).ToList();
                if (containerLines.Count > 0) view.Boxes.Add(new PanelBox { Kind = PanelBoxKind.Containers, Heading = HeadingOf(PanelBoxKind.Containers), Lines = containerLines });
                var otherLines = Grouped(others).Concat(offlineToggle).ToList();
                if (otherLines.Count > 0) view.Boxes.Add(new PanelBox { Kind = PanelBoxKind.Outgoing, Heading = HeadingOf(PanelBoxKind.Outgoing), Lines = otherLines });
            }

            view.Tools = ToolLines(snap, q.HyperVManagerPresent, q.ProgramsFound);
            if (view.Boxes.Count == 0 && !narrowed) view.Boxes.Add(new PanelBox { Kind = PanelBoxKind.Tools, Heading = HeadingOf(PanelBoxKind.Tools), Lines = view.Tools });

            if (q.Boxes != null && !q.AtoZ)
            {
                var order = q.Boxes.ToList();
                view.Boxes = view.Boxes.Where(b => narrowed || b.Kind == PanelBoxKind.Tools || order.Contains(b.Kind))
                    .OrderBy(b => order.Contains(b.Kind) ? order.IndexOf(b.Kind) : order.Count).ToList();
            }
            foreach (var box in view.Boxes) box.Folded = !narrowed && q.IsFolded(box.Kind);   // what a search finds shows

            view.Signature = string.Join("|", view.Boxes.SelectMany(b => b.Lines).Select(l =>
                l.Machine != null ? $"{l.Machine.Id}/{l.Machine.DisplayName}/{l.Machine.State}/{l.Machine.IsConnected}/{l.On}/{l.IsRing}/{l.Text}/{l.Note}/{string.Join(",", l.Machine.Tags)}"
                                  : $"{l.Text}/{l.On}/{l.IsRing}/{l.Note}/{l.IsOpen}/{l.Project?.Light}")) + "|" + string.Join(",", view.Boxes.Where(b => b.Folded).Select(b => b.Kind)) +
                $"||{string.Join(",", view.Tools.Select(l => l.Text))}||{view.HiddenCount}/{q.ShowHidden}";
            return view;
        }

        /// <summary>The line Enter takes: the one whose name fits the typed text best, of equals the first; null when nothing is typed.</summary>
        public static PanelLine BestMatch(PanelView view, string search)
        {
            search = (search ?? "").Trim();
            if (search.Length == 0) return null;
            int Rank(string name) =>
                name.Equals(search, StringComparison.CurrentCultureIgnoreCase) ? 0
                : name.StartsWith(search, StringComparison.CurrentCultureIgnoreCase) ? 1
                : Regex.IsMatch(name, @"\b" + Regex.Escape(search), RegexOptions.IgnoreCase) ? 2
                : name.Contains(search, StringComparison.CurrentCultureIgnoreCase) ? 3
                : 4;   // found by a tag, an engine or a project
            return view.Boxes.SelectMany(b => b.Lines).Where(l => l.Machine != null || l.Peer != null)
                .OrderBy(l => new[] { l.Text, l.Machine?.DisplayName }.Where(n => n != null).Min(Rank)).FirstOrDefault();
        }

        private static bool IsOffline(PanelLine l) => l.On == false;

        /// <summary>Other computers in the order that matters: those this PC is connected to, those that can be reached, the
        /// saved ones Roda knows nothing about, then the offline ones when they are asked for. A caption is over each, except
        /// when every line is just a saved one.</summary>
        private static List<PanelLine> Grouped(List<PanelLine> others)
        {
            var groups = new[]
            {
                (L("You are connected to"), others.Where(l => l.On == true).ToList()),
                (L("Can be reached"), others.Where(l => l.IsRing).ToList()),
                (L("Saved"), others.Where(l => l.On == null && !l.IsRing).ToList()),
                (L("Offline"), others.Where(IsOffline).ToList()),
            };
            if (groups[2].Item2.Count == others.Count) return others;
            return groups.Where(g => g.Item2.Count > 0).SelectMany(g => g.Item2.Prepend(new PanelLine { Text = g.Item1, IsCaption = true })).ToList();
        }

        /// <summary>The Containers box (3r, 23 Dec 2026): one line for each compose project of several containers, its parts
        /// under it when it is open; a project of one container, a container on its own and a WSL 1 distribution are a line
        /// each. What is all off is left out until "Show stopped ones", and counted. A search or a tag opens the projects it
        /// finds something in and shows only that.</summary>
        private static (List<PanelLine> lines, int stopped) ContainerLines(List<Machine> all, Func<Machine, bool> matches, Func<Machine, PanelLine> line, PanelQuery q, bool narrowed)
        {
            int stopped = 0;
            var groups = new List<(string name, List<PanelLine> lines)>();
            PanelLine ContainerLine(Machine m)
            {
                var l = line(m);
                if (m.Kind == MachineKind.Container && m.State == MachineState.Off) l.Note = OffTime.Text(m.Container.Status);
                return l;
            }

            foreach (var g in all.GroupBy(m => m.Container?.Project is string p ? m.Engine + "\n" + p : m.Id))
            {
                var members = g.OrderBy(m => m.DisplayName, StringComparer.CurrentCultureIgnoreCase).ToList();
                var found = members.Where(matches).ToList();
                if (found.Count == 0) continue;
                if (members[0].Kind == MachineKind.Container && !members.Any(IsUp))
                {
                    stopped++;
                    if (!q.ShowStoppedContainers) continue;
                }
                if (members.Count == 1)
                {
                    groups.Add((members[0].DisplayName, new List<PanelLine> { ContainerLine(members[0]) }));
                    continue;
                }
                var project = new ContainerProject { Key = g.Key, Name = members[0].Container.Project, Containers = members };
                var head = new PanelLine { Project = project, Text = project.Name, Note = project.Note, HasDot = true, IsOpen = narrowed || q.OpenProjects.Contains(g.Key) };
                var lines = new List<PanelLine> { head };
                if (head.IsOpen)
                {
                    foreach (var m in found)
                    {
                        var part = ContainerLine(m);
                        part.IsPart = true;
                        part.Text = project.PartName(m);
                        lines.Add(part);
                    }
                    var parts = lines.Skip(1).OrderBy(l => l.Text, StringComparer.CurrentCultureIgnoreCase).ToList();
                    lines = parts.Prepend(head).ToList();
                }
                groups.Add((project.Name, lines));
            }
            // two container programs can each have one of the same name: then the program is said
            foreach (var same in groups.GroupBy(g => g.name, StringComparer.CurrentCultureIgnoreCase).Where(s => s.Count() > 1))
                foreach (var (name, lines) in same)
                    lines[0].Text = $"{name} ({lines[0].Project?.Engine ?? lines[0].Machine.Engine ?? MarkOf(lines[0].Machine)})";
            return (groups.OrderBy(g => g.name, StringComparer.CurrentCultureIgnoreCase).SelectMany(g => g.lines).ToList(), stopped);
        }

        /// <summary>Under the containers: a program that is not running, with Start (1956A), and "Show stopped ones" last (1955C).</summary>
        private static List<PanelLine> ContainerFoot(List<ContainerProgram> programs, int stopped, bool showStopped)
        {
            var lines = new List<PanelLine>();
            foreach (var p in programs.Where(p => !p.Running && p.StartExe != null))
            {
                lines.Add(new PanelLine { Text = L("{0}: stopped", p.Name) });
                lines.Add(new PanelLine { Text = L("Start {0}", p.Name), Tool = PanelTool.StartContainerProgram, ProgramId = p.Name });
            }
            if (stopped > 0) lines.Add(new PanelLine { Text = showStopped ? L("Hide stopped ones") : L("Show stopped ones ({0})", stopped), Tool = PanelTool.ToggleStoppedContainers });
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
                        lines.Add(new PanelLine { Text = L("Your account is not allowed to use Hyper-V"), IsFix = true });
                        lines.Add(new PanelLine { Text = L("Allow my account to use Hyper-V..."), Tool = PanelTool.AllowHyperV, IsFix = true });
                    }
                }
                lines.Add(new PanelLine { Text = L("Roda's QEMU"), Tool = PanelTool.RodaQemu });
                if (qemuCan) lines.Add(new PanelLine { Text = L("QEMU machines..."), Tool = PanelTool.QemuManager });
                if (qemuCan) lines.Add(new PanelLine { Text = L("QEMU settings..."), Tool = PanelTool.QemuSettings });
            }
            if (snap.HyperV != HyperVAvailability.NotInstalled && hyperVManagerPresent)
            {
                lines.Add(new PanelLine { Text = L("Hyper-V Manager"), Tool = PanelTool.HyperVManager });
            }
            // Remote Desktop's setup and the connections into this PC are behind "Details" at the bottom (23 Dec 2026)
            // 2933A: programs that handle several protocols themselves are lines here, when they are on the PC
            foreach (var p in ClientPrograms.Several.Where(p => programsFound.Contains(p.Id)))
            {
                lines.Add(new PanelLine { Text = p.Name, Tool = PanelTool.Program, ProgramId = p.Id });
            }
            return lines;
        }

        /// <summary>A container, and WSL 1, which is not a virtual machine: it sits with the containers (2928A).
        /// A Kiri machine is the exception: a container that sits with the virtual machines (4470A).</summary>
        public static bool IsContainer(Machine m) => m.Kind == MachineKind.Container || (m.Kind == MachineKind.Wsl && m.WslVersion == 1);

        /// <summary>The small mark after a machine's name: its engine or protocol. Windows Sandbox is named by its line.</summary>
        public static string MarkOf(Machine m) => m.Kind switch
        {
            MachineKind.HyperV => "Hyper-V",
            MachineKind.Wsl => m.WslVersion > 0 ? "WSL " + m.WslVersion : "WSL",
            MachineKind.Qemu or MachineKind.QemuOutside => "QEMU",
            MachineKind.Ssh => "SSH",
            MachineKind.Rdp => "RDP",
            MachineKind.Vnc => "VNC",
            MachineKind.Quadrum => "Quadrum",
            MachineKind.TailRemote => "TailRemote",
            MachineKind.Container or MachineKind.KiriMachine => m.Engine,
            MachineKind.Database or MachineKind.FileServer or MachineKind.Ica => ServerProtocols.Mark(m.Remote?.Protocol),
            _ => null,
        };

        /// <summary>The machine runs (or is starting, stopping, saving, paused).</summary>
        public static bool IsUp(Machine m) => m.State != MachineState.Off && m.State != MachineState.Saved && m.State != MachineState.Unknown;

        /// <summary>The small buttons of a line: the ways in that Roda can see are there (2974A): a distribution's or an SSH
        /// computer's files, and a running QEMU machine's screen and Quadrum (each only while its port is there, and for the
        /// screen a SPICE viewer is on the PC).</summary>
        private static List<LineButton> ButtonsOf(Machine m, bool spiceViewerFound)
        {
            var buttons = new List<LineButton>();
            // 2924C as changed on 23 Dec 2026: Show is on the line, there is no card on top. An SSH session sits in a tab of
            // Windows Terminal, which Roda cannot bring forward
            if (m.IsRemote ? m.IsConnected && m.Kind != MachineKind.Ssh : IsUp(m) && m.Kind != MachineKind.Container) buttons.Add(LineButton.Show);
            if (m.Kind == MachineKind.Ssh || m.Kind == MachineKind.Wsl) buttons.Add(LineButton.Files);
            if (m.Kind == MachineKind.Qemu && (m.State == MachineState.Running || m.State == MachineState.Paused))
            {
                if (m.SpicePort > 0 && spiceViewerFound) buttons.Add(LineButton.Screen);
                if (m.VncPort >= 5900) buttons.Add(LineButton.Quadrum);
            }
            return buttons;
        }

        /// <summary>A box's heading in the chosen language (the settings page lists the boxes by it too).</summary>
        public static string HeadingOf(PanelBoxKind kind) => kind switch
        {
            PanelBoxKind.VirtualMachines => L("Virtual machines"),
            PanelBoxKind.Containers => L("Containers"),
            PanelBoxKind.Outgoing => L("Other computers"),
            PanelBoxKind.Tools => L("Tools"),
            _ => L("A to Z"),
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

    /// <summary>One colour of <see cref="BoxColourSet"/>: a box's ground, its line and its heading's text, as hex, for the light
    /// and the dark theme. A dark ground is a tint (alpha first) laid over the theme's own.</summary>
    public sealed record BoxColour(string Id, string English, (string back, string line, string text) Light, (string back, string line, string text) Dark)
    {
        public string Name => L(English);
    }

    /// <summary>2980A: the fixed set of colours a box can be given in the settings window (2979B: the Machines panel's boxes,
    /// and one choice for the Programs menu's). Every pair of text and ground holds a contrast
    /// of 4.5 or more in both themes, so the heading is readable on any of them.</summary>
    public static class BoxColourSet
    {
        /// <summary>The choice that gives a box its own default colour.</summary>
        public const string Default = "default";

        public static readonly IReadOnlyList<BoxColour> All = new[]
        {
            new BoxColour("green", "Green", ("#E9F4EC", "#6FAE82", "#2F7A48"), ("#386FAE82", "#6FAE82", "#8FD1A5")),
            new BoxColour("purple", "Purple", ("#F1ECF8", "#9B84C4", "#6A4FA0"), ("#389B84C4", "#9B84C4", "#C3B1E6")),
            new BoxColour("blue", "Blue", ("#E6F1FB", "#6D9FD1", "#185FA5"), ("#386D9FD1", "#6D9FD1", "#9CC4EB")),
            new BoxColour("amber", "Amber", ("#FAEEDA", "#D0A24F", "#854F0B"), ("#38D0A24F", "#D0A24F", "#F0C36A")),
            new BoxColour("rose", "Rose", ("#F8E8EA", "#C98A93", "#8A3A47"), ("#38C98A93", "#C98A93", "#E8B4BB")),
            new BoxColour("teal", "Teal", ("#E3F2F1", "#6FB0AB", "#25706B"), ("#386FB0AB", "#6FB0AB", "#9ED6D1")),
            new BoxColour("neutral", "Neutral", ("#F3F1EA", "#A9A28C", "#6B6450"), ("#38A9A28C", "#A9A28C", "#CFC7AA")),
        };

        /// <summary>The colour of a box: the one chosen for it, or null for the theme's own ground. No box has a colour of its own any
        /// more (23 Dec 2026: "the purple colour is also quite wrong"): a colour that says nothing reads as one that does.</summary>
        public static BoxColour Of(MachinesData data, PanelBoxKind kind) => Named(data, kind.ToString(), null);

        /// <summary>The key the Programs menu's boxes are kept under: one colour for all of its category boxes (2979B).</summary>
        public const string ProgramsBox = "Programs";

        /// <summary>The key the Settings menu's boxes are kept under: one colour for all of them (3086A).</summary>
        public const string SettingsBox = "SettingsMenu";

        /// <summary>The colour kept under a box's name, else <paramref name="defaultId"/> (null: the theme's own ground).</summary>
        public static BoxColour Named(MachinesData data, string box, string defaultId)
        {
            data.BoxColours.TryGetValue(box, out string chosen);
            string id = string.IsNullOrEmpty(chosen) || chosen == Default ? defaultId : chosen;
            return All.FirstOrDefault(c => c.Id == id) ?? All.FirstOrDefault(c => c.Id == defaultId);
        }
    }

    /// <summary>2924C: what a running machine's line says about it: how long it has run, and the memory it holds where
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

    /// <summary>The quiet second line of what runs or is connected.</summary>
    public static class LiveText
    {
        public static string Machine(Machine m, DateTime now) =>
            string.Join(", ", new[] { MachinesPanelModel.MarkOf(m), m.Container?.Linux, RunningText.Of(m, now) }.Where(s => !string.IsNullOrEmpty(s)));

        /// <summary>"Remote Desktop, 42 min"; without the time where Windows does not tell when the window was opened.</summary>
        public static string Connection(Machine m, DateTime now)
        {
            string how = m.Kind == MachineKind.Rdp ? L("Remote Desktop") : MachinesPanelModel.MarkOf(m);
            return m.ConnectedSince is DateTime since && now > since ? how + ", " + RunningText.Span(now - since) : how;
        }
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
