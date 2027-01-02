// Roda addition (13 Dec 2026, roadmap 3aq, slice 1). Licensed under the Apache License 2.0, like the rest of this tree.
// The "..." menu of a machine's line in the Machines panel: what the old menu's submenu and right-click menu held
// (1931A, 1933A, 1951B, 1847C, 2631A, 2633A, 2635A, 2636A), moved here when the menu became a panel. Desktop build only.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Roda.Common;
using Roda.Machines;
using static Roda.Machines.MachinesText;

namespace Roda.MenuBar
{
    internal static class MachineActions
    {
        private static MachinesService Svc => MachinesMenu.Service;

        /// <summary>The menu of one machine. <paramref name="close"/> closes the Machines panel before an action runs.</summary>
        /// <param name="screen">The screen of the bar the panel opened from (2354C).</param>
        internal static ContextMenu MenuFor(Machine m, Action close, string screen)
        {
            var menu = new ContextMenu();
            void Add(string text, Action act, bool enabled = true)
            {
                var mi = new MenuItem { Header = L(text), IsEnabled = enabled };   // each English text below is looked up
                mi.Click += (s, e) => { e.Handled = true; close(); act(); };
                menu.Items.Add(mi);
            }
            switch (m.Kind)
            {
                case MachineKind.HyperV:
                    Add("Connect", () => Svc.Connect(m, screen));
                    if (MachineDesktops.CanOpen(m)) Add("Open in a window here", () => MachineDesktops.OpenHere(m, screen));
                    if (m.State == MachineState.Starting)
                    {
                        Add("Stop", () => Svc.StopStarting(m));
                        break;
                    }
                    menu.Items.Add(new Separator());
                    if (m.State == MachineState.Off || m.State == MachineState.Saved) Add("Start", () => Svc.StartOnly(m));
                    bool up = m.State == MachineState.Running || m.State == MachineState.Paused;
                    Add("Shut down", () => Svc.ShutDown(m), m.State == MachineState.Running);
                    Add("Save", () => Svc.Save(m), up);
                    Add("Turn off...", () => ConfirmTurnOff(m), up || m.State == MachineState.Stopping || m.State == MachineState.Saving);
                    break;
                case MachineKind.Sandbox:
                    Add("Connect", () => Svc.Connect(m));
                    if (m.State == MachineState.Off) Add("Start", () => Svc.StartOnly(m));
                    else Add("Stop", () => ConfirmSandboxStop(m));
                    break;
                case MachineKind.Qemu:
                    QemuItems(menu, m, Add, close);
                    break;
                case MachineKind.QemuOutside:
                    Add("Show", () => Svc.Connect(m));
                    Add("End it...", () => ConfirmEndOutside(m));
                    break;
                case MachineKind.Wsl:
                    Add("Connect", () => Svc.Connect(m, screen));
                    if (MachineDesktops.CanOpen(m)) Add("Open in a window here", () => MachineDesktops.OpenHere(m, screen));
                    Add("Stop", () => StopDistribution(m), m.State != MachineState.Off);
                    Add("Open its files", () => MachinesMenu.Run(() => Wsl.OpenFiles(m), L("The files of {0}", m.DisplayName)));
                    break;
                case MachineKind.KiriMachine:
                    Add("Connect", () => Svc.Connect(m));
                    if (!MachinesPanelModel.IsUp(m)) Add("Start", () => Svc.StartOnly(m));
                    Add("Show the logs", () => Svc.OpenContainerLogs(m));
                    menu.Items.Add(new Separator());
                    Add("Restart", () => Svc.RestartContainer(m), m.State == MachineState.Running);
                    Add("Stop", () => Svc.ShutDown(m), MachinesPanelModel.IsUp(m));
                    break;
                case MachineKind.Ica:
                    Add("Open", () => Svc.Connect(m));
                    break;
                case MachineKind.Container:
                    // 3r: start, stop, logs and a shell; the shell and the logs in Windows Terminal (1811B). The program that
                    // runs it is said here, not on the line (23 Dec 2026)
                    menu.Items.Add(new MenuItem { Header = L("Runs in {0}", m.Engine), IsEnabled = false });
                    menu.Items.Add(new Separator());
                    bool runs = m.State == MachineState.Running;
                    if (!MachinesPanelModel.IsUp(m)) Add("Start", () => Svc.StartOnly(m));
                    if (runs && ContainerWeb.Candidates(m).Count > 0) Add("Open its web page", () => Svc.Connect(m));
                    if (runs) Add("Open a shell", () => Svc.OpenContainerShell(m));
                    Add("Show the logs", () => Svc.OpenContainerLogs(m));
                    if (MachinesPanelModel.IsUp(m))
                    {
                        menu.Items.Add(new Separator());
                        Add("Restart", () => Svc.RestartContainer(m), runs);
                        Add("Stop", () => Svc.ShutDown(m));
                    }
                    break;
                case MachineKind.Database:
                case MachineKind.FileServer:
                    Add("Open", () => Svc.Connect(m));
                    menu.Items.Add(OpenWithMenu(m, close));   // 2978A, 2981A: also with one program, so a missing one gives "Get it..."
                    break;
                default:
                    if (m.IsConnected && (m.Kind == MachineKind.Rdp || m.Kind == MachineKind.Vnc || m.Kind == MachineKind.Quadrum)) Add("Show the open connection", () => Svc.Connect(m));
                    else Add(m.Kind == MachineKind.Ssh ? "Connect with SSH"
                        : m.Kind == MachineKind.Vnc ? "Connect with VNC"
                        : m.Kind == MachineKind.Quadrum ? "Connect with Quadrum"
                        : m.Kind == MachineKind.TailRemote ? "Open with TailRemote"
                        : "Connect with Remote Desktop", () => Svc.Connect(m));
                    if (m.Kind == MachineKind.Ssh) Add("Files", () => OpenFiles(m));   // 2921A, 2572A
                    if (m.Kind == MachineKind.Rdp) Add("Help the signed-in user...", () => ShadowSessionWindow.ShowFor(m));   // 2576A
                    Add("Wake", () => Svc.Wake(m));   // 2569A
                    if (m.Kind == MachineKind.Rdp) Add("Save as .rdp file...", () => SaveAsRdpFile(m));   // 2571A
                    if (ClientPrograms.For(m.Remote.Protocol).Count() > 1) menu.Items.Add(OpenWithMenu(m, close));   // 2933A
                    break;
            }

            // 2971B: rename, tags and removing from the list are done in the panel's Edit mode; here only the entry's own details
            if (m.IsRemote)
            {
                menu.Items.Add(new Separator());
                Add("Edit...", () =>
                {
                    if (m.Kind == MachineKind.Ica) AddIcaWindow.ShowFor(Svc.Store, m.Remote);
                    else if (m.Kind == MachineKind.Database || m.Kind == MachineKind.FileServer) AddServerWindow.ShowFor(Svc.Store, m.Kind == MachineKind.Database, m.Remote);
                    else AddRemoteComputerWindow.ShowFor(Svc.Store, m.Remote);
                });
            }
            return menu;
        }

        /// <summary>The menu of a compose project's line: its web page, and the program that runs it. Its containers are started
        /// and stopped on their own lines (starting a project as a group is not in this step, 3r).</summary>
        internal static ContextMenu MenuFor(ContainerProject project, Action close)
        {
            var menu = new ContextMenu();
            menu.Items.Add(new MenuItem { Header = L("Runs in {0}", project.Engine), IsEnabled = false });
            if (project.Front is Machine front)
            {
                menu.Items.Add(new Separator());
                var open = new MenuItem { Header = L("Open its web page") };
                open.Click += (s, e) => { e.Handled = true; close(); Svc.Connect(front); };
                menu.Items.Add(open);
            }
            return menu;
        }

        /// <summary>Edit mode's Done (2970B): the name (empty = the engine's own), the tags and the pin of a line, kept together.</summary>
        internal static void SaveEdit(Machine m, string name, string tags, bool pinned, string web = null)
        {
            var parsed = PanelTags.Parse(tags);
            Svc.Store.Update(d =>
            {
                if (m.IsRemote)
                {
                    var c = d.Computers.FirstOrDefault(x => x.Id == m.Remote.Id);
                    if (c != null && !string.IsNullOrWhiteSpace(name)) c.Name = name.Trim();
                }
                else if (string.IsNullOrWhiteSpace(name) || name.Trim() == m.InternalName) d.RodaNames.Remove(m.Id);
                else d.RodaNames[m.Id] = name.Trim();
                d.Tags[m.Id] = parsed;
                if (m.IsRemote) return;
                if (m.Kind == MachineKind.Container)
                {
                    // empty: Roda finds the page from the ports again; words that are no address change nothing
                    if (string.IsNullOrWhiteSpace(web)) d.WebAddresses.Remove(m.Id);
                    else if (ContainerWeb.Clean(web) is string address) d.WebAddresses[m.Id] = address;
                    return;   // a container is not pinned
                }
                if (pinned && !d.Pinned.Contains(m.Id)) d.Pinned.Add(m.Id);
                else if (!pinned) d.Pinned.Remove(m.Id);
            });
        }

        /// <summary>Whether Edit mode can take a line off Roda's list: a saved computer, database or file server, and a QEMU
        /// machine added from another folder (its folder stays).</summary>
        internal static bool CanRemoveFromList(Machine m) => m.IsRemote || (m.Kind == MachineKind.Qemu && m.AddedFolder);

        internal static void RemoveFromList(Machine m) =>
            RodaMessage.ShowOkCancel(m.IsRemote
                    ? L("Remove {0} from Roda's list? The computer itself is not changed.", m.DisplayName)
                    : L("Remove {0} from Roda's list? Its folder and the machine in it stay as they are.", m.DisplayName),
                L("Remove from the list"), RodaMessageImage.Warning, L("Remove"), null, result =>
                {
                    if (result != true) return;
                    if (m.IsRemote) Remote.ForgetRdpFile(m.Remote);
                    Svc.Store.Update(d =>
                    {
                        if (m.IsRemote) d.Computers.RemoveAll(c => c.Id == m.Remote.Id);
                        else d.QemuFolders.RemoveAll(f => string.Equals(f, m.QemuFolder, StringComparison.OrdinalIgnoreCase));
                        d.Tags.Remove(m.Id);
                        d.RodaNames.Remove(m.Id);
                        d.Pinned.Remove(m.Id);
                    });
                });

        internal static string EngineWord(Machine m) => m.Kind switch
        {
            MachineKind.HyperV => "Hyper-V",
            MachineKind.Wsl => "WSL",
            MachineKind.Sandbox => L("Windows Sandbox"),
            MachineKind.Ssh => "SSH",
            MachineKind.Qemu or MachineKind.QemuOutside => "QEMU",
            MachineKind.Vnc => "VNC",
            MachineKind.Quadrum => "Quadrum",
            MachineKind.TailRemote => "TailRemote",
            MachineKind.Container or MachineKind.KiriMachine => m.Engine,
            MachineKind.Database or MachineKind.FileServer or MachineKind.Ica => ServerProtocols.Mark(m.Remote?.Protocol),
            _ => L("Remote Desktop"),
        };

        // A QEMU machine (10 Dec 2026): QEMU's own window (2633A), Shut down, Save, Turn off (1933A, 2635A), its
        // snapshots (2636A), Settings, and its folder (2631A).
        private static void QemuItems(ContextMenu menu, Machine m, Action<string, Action, bool> add, Action close)
        {
            bool up = m.State == MachineState.Running || m.State == MachineState.Paused;
            bool off = m.State == MachineState.Off || m.State == MachineState.Saved;
            add(up ? "Show its window" : "Connect", () => Svc.Connect(m), true);
            if (m.State == MachineState.Starting)
            {
                add("Stop", () => Svc.StopStarting(m), true);
                return;
            }
            bool spice = up && m.SpicePort > 0 && QemuFinder.FindSpiceViewer(Svc.Current.Qemu) != null;
            if (spice) add("Open in SPICE viewer", () => Svc.OpenSpiceViewer(m), true);
            if (up && m.VncPort >= 5900) add("Open in Quadrum", () => Svc.OpenQemuInQuadrum(m), true);
            menu.Items.Add(new Separator());
            if (off) add("Start", () => Svc.StartOnly(m), true);
            if (m.State == MachineState.Saved) add("Start fresh...", () => ConfirmStartFresh(m), true);
            add("Shut down", () => Svc.ShutDown(m), m.State == MachineState.Running);
            var save = new MenuItem { Header = L("Save"), IsEnabled = up && m.SaveBlocked == null };
            if (m.SaveBlocked != null) { save.ToolTip = L("QEMU cannot save this machine: {0}", m.SaveBlocked); ToolTipService.SetShowOnDisabled(save, true); }
            save.Click += (s, e) => { e.Handled = true; close(); Svc.Save(m); };
            menu.Items.Add(save);
            add("Turn off...", () => ConfirmTurnOff(m), up || m.State == MachineState.Stopping || m.State == MachineState.Saving);
            menu.Items.Add(new Separator());
            menu.Items.Add(SnapshotsMenu(m, close));
            add("Settings...", () => QemuMachineSettingsWindow.ShowFor(m), true);
            add("In the QEMU manager", () => QemuManagerWindow.ShowFor(m.Id), true);
            add("Open its folder", () => MachinesMenu.Run(() => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(m.QemuFolder) { UseShellExecute = true })?.Dispose(), L("The folder of {0}", m.DisplayName)), true);
            // 2917A: only a machine Roda made, and only while it is not running
            if (!m.AddedFolder)
            {
                menu.Items.Add(new Separator());
                add("Delete...", () => ConfirmDelete(m), off);
            }
        }

        // 2917A: asks first, with the folder and its size; a disk the machine only ran in place is never deleted
        internal static void ConfirmDelete(Machine m)
        {
            var deletion = Qemu.DeletionOf(m);
            if (deletion == null) return;
            string size = DiskImage.SizeText(deletion.Bytes);
            string question = deletion.DiskKeptAt == null
                ? L("Delete {0}? Its folder {1} ({2}) is deleted, with everything in it. This cannot be undone.", m.DisplayName, deletion.Folder, size)
                : L("Delete {0}? Its folder {1} ({2}) is deleted, with everything in it. The disk it ran, {3}, was only run in place and is not deleted. This cannot be undone.", m.DisplayName, deletion.Folder, size, deletion.DiskKeptAt);
            RodaMessage.ShowOkCancel(question, L("Delete"), RodaMessageImage.Warning, L("Delete"), null, result =>
            {
                if (result != true) return;
                System.Threading.Tasks.Task.Run(() =>
                {
                    string failure = null;
                    try { Qemu.Delete(deletion); }
                    catch (Exception ex) when (ex is System.IO.IOException || ex is UnauthorizedAccessException) { failure = ex.Message; }
                    System.Windows.Application.Current?.Dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (failure != null) RodaMessage.Show(L("{0} could not be deleted: {1}", m.DisplayName, failure), L("Machines"), RodaMessageImage.Error);
                        else Svc.Store.Update(d => { d.Tags.Remove(m.Id); d.RodaNames.Remove(m.Id); });
                        Svc.Refresh();
                    }));
                });
            });
        }

        // 2921A, 2572A: the computer's files in the file program found on this PC; Roda moves no files itself
        internal static void OpenFiles(Machine m)
        {
            if (m.Kind == MachineKind.Wsl)
            {
                MachinesMenu.Run(() => Wsl.OpenFiles(m), L("The files of {0}", m.DisplayName));
                return;
            }
            var program = ClientPrograms.FileProgram(ClientPrograms.IsOnThisPc);
            if (program != null)
            {
                MachinesMenu.Run(() => ClientPrograms.OpenFiles(m.Remote, program), L("The files of {0}", m.DisplayName));
                return;
            }
            var get = ClientPrograms.FileProgramsOrder[0];
            RodaMessage.ShowOkCancel(L("No file program is on this PC. Roda moves no files itself: it opens the computer in a program such as WinSCP or FileZilla."),
                L("Files"), RodaMessageImage.Default, L("Get {0}...", get.Name), null, result => { if (result == true) OpenUrl(get.DownloadUrl); });
        }

        internal static void OpenUrl(string url) =>
            MachinesMenu.Run(() => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true })?.Dispose(), url);

        // 2571A: export a remote desktop entry to an .rdp file without ever writing a password
        internal static void SaveAsRdpFile(Machine m)
        {
            if (m?.Remote == null) return;
            var dlg = new Microsoft.Win32.SaveFileDialog
            {
                Title = L("Save as .rdp file"),
                FileName = RemoteParse.RdpFileName(m.Remote),
                Filter = L("Remote Desktop files") + " (*.rdp)|*.rdp",
                DefaultExt = ".rdp",
            };
            if (dlg.ShowDialog() != true) return;
            var gw = Svc.Store.FindGateway(m.Remote.GatewayId);
            string text = RemoteParse.RdpFileText(null, m.Remote.Address, m.Remote.User, m.Remote.Devices, m.Remote.Screens, gw, Svc.Store.Data.RdpDefaults);
            MachinesMenu.Run(() => System.IO.File.WriteAllText(dlg.FileName, text, System.Text.Encoding.Unicode), dlg.FileName);
        }

        // 2571A: import an .rdp file dropped onto the Machines panel directly into Roda's list (never reads passwords)
        internal static bool ImportRdpFileIntoStore(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !System.IO.File.Exists(filePath)) return false;
            try
            {
                string name = System.IO.Path.GetFileNameWithoutExtension(filePath);
                var pc = RemoteParse.RdpFileWithGateway(System.IO.File.ReadAllText(filePath), name, out string gwHost);
                if (pc == null) return false;
                Svc.Store.Update(d =>
                {
                    if (!string.IsNullOrWhiteSpace(gwHost))
                    {
                        var existingGw = d.Gateways.FirstOrDefault(g => g.IsRdGateway && string.Equals(g.Host, gwHost, StringComparison.OrdinalIgnoreCase));
                        if (existingGw == null)
                        {
                            existingGw = new RemoteGateway { Kind = "rdg", Name = gwHost, Host = gwHost };
                            d.Gateways.Add(existingGw);
                        }
                        pc.GatewayId = existingGw.Id;
                    }
                    d.Computers.Add(pc);
                });
                return true;
            }
            catch
            {
                return false;
            }
        }

        // 2933A: the programs for this computer's protocol; a missing one gives "Get it..."
        private static MenuItem OpenWithMenu(Machine m, Action close)
        {
            var menu = new MenuItem { Header = L("Open with") };
            var chosen = ClientPrograms.Choose(m.Remote, Svc.Store.Data, ClientPrograms.IsOnThisPc);
            void Add(string text, Action act, bool check = false)
            {
                var mi = new MenuItem { Header = text, IsCheckable = false, IsChecked = check };
                mi.Click += (s, e) => { e.Handled = true; close(); act(); };
                menu.Items.Add(mi);
            }
            foreach (var p in ClientPrograms.For(m.Remote.Protocol))
            {
                var program = p;
                if (ClientPrograms.IsOnThisPc(program)) Add(program.Name, () => Svc.Store.Update(d => { var c = d.Computers.FirstOrDefault(x => x.Id == m.Remote.Id); if (c != null) c.OpenWith = program.Id; }), program == chosen);
                else if (program.PartId != null) Add(L("Get {0}...", program.Name), () => Spokes.SpokeManager.AddPart?.Invoke(program.PartId));
                else Add(L("Get {0}...", program.Name), () => OpenUrl(program.DownloadUrl));
            }
            if (chosen == null) return menu;
            menu.Items.Add(new Separator());
            string every = m.Kind == MachineKind.Database || m.Kind == MachineKind.FileServer
                ? L("Use {0} for every {1} entry", chosen.Name, EngineWord(m))
                : L("Use {0} for every {1} computer", chosen.Name, EngineWord(m));
            Add(every, () => Svc.Store.Update(d => d.DefaultPrograms[m.Remote.Protocol.ToLowerInvariant()] = chosen.Id));
            return menu;
        }

        // 2636A: "Take a snapshot..." at the top, then the snapshots newest first, each with "Go back to this one..."
        // (asks first), Rename and "Delete...".
        private static MenuItem SnapshotsMenu(Machine m, Action close)
        {
            var menu = new MenuItem { Header = L("Snapshots") };
            bool up = m.State == MachineState.Running || m.State == MachineState.Paused;
            void Add(MenuItem parent, string text, Action act, bool enabled = true, string tip = null)
            {
                var mi = new MenuItem { Header = text, IsEnabled = enabled };
                if (tip != null) { mi.ToolTip = tip; ToolTipService.SetShowOnDisabled(mi, true); }
                mi.Click += (s, e) => { e.Handled = true; close(); act(); };
                parent.Items.Add(mi);
            }
            string takeTip = m.State == MachineState.Saved ? L("Start the machine first: it is saved.")
                : up && m.SaveBlocked != null ? L("QEMU cannot save this machine: {0}", m.SaveBlocked) : null;
            Add(menu, L("Take a snapshot..."), () => TakeSnapshot(m), takeTip == null && (up || m.State == MachineState.Off), takeTip);
            var list = m.Snapshots ?? new List<QemuSnapshot>();
            if (list.Count > 0) menu.Items.Add(new Separator());
            foreach (var snapshot in list)
            {
                var s = snapshot;
                string when = s.Taken.ToString("d MMM HH:mm");
                var item = new MenuItem { Header = L("{0}  ({1})", s.Name, when) };
                if (!s.HasRunningState) item.ToolTip = L("Taken while the machine was off: going back to it needs the machine off.");
                Add(item, L("Go back to this one..."), () => ConfirmGoBack(m, s), m.State != MachineState.Saved && (s.HasRunningState || m.State == MachineState.Off));
                Add(item, L("Rename..."), () => RenameSnapshot(m, s));
                Add(item, L("Delete..."), () => ConfirmDeleteSnapshot(m, s), m.State != MachineState.Saved);
                menu.Items.Add(item);
            }
            if (m.Snapshots == null) menu.Items.Add(new MenuItem { Header = new TextBlock { Text = L("Reading the snapshots..."), FontStyle = FontStyles.Italic, Opacity = 0.75 }, IsEnabled = false });
            return menu;
        }

        internal static void RenameSnapshot(Machine m, QemuSnapshot s)
        {
            string name = TextPrompt.Ask(L("Rename snapshot"), L("Name of the snapshot:"), s.Name);
            if (name != null) { Qemu.RenameSnapshot(m, s, name); Svc.Refresh(); }
        }

        internal static void TakeSnapshot(Machine m)
        {
            string name = TextPrompt.Ask(L("Take a snapshot"), L("Name of the snapshot of {0}:", m.DisplayName), L("Snapshot {0}", DateTime.Now.ToString("d MMM HH:mm")));
            if (name == null) return;
            Svc.QemuAction(m, MachineState.Saving, "Could not take a snapshot of {0}", install => Qemu.TakeSnapshot(m, install, name));
        }

        internal static void ConfirmGoBack(Machine m, QemuSnapshot s) =>
            RodaMessage.ShowOkCancel(L("Go back to \"{0}\"? {1} becomes as it was then; anything done since is lost, unless you take a snapshot of it first.", s.Name, m.DisplayName),
                L("Snapshots"), RodaMessageImage.Warning, L("Go back"), null,
                result => { if (result == true) Svc.QemuAction(m, MachineState.Starting, "Could not go back to a snapshot of {0}", install => Qemu.GoBack(m, install, s)); });

        internal static void ConfirmDeleteSnapshot(Machine m, QemuSnapshot s) =>
            RodaMessage.ShowOkCancel(L("Delete the snapshot \"{0}\" of {1}? The machine as it is now is not changed. This cannot be undone.", s.Name, m.DisplayName),
                L("Snapshots"), RodaMessageImage.Warning, L("Delete"), null,
                result => { if (result == true) Svc.QemuAction(m, m.State, "Could not delete a snapshot of {0}", install => Qemu.DeleteSnapshot(m, install, s)); });

        // 2635A: a saved state that does not come back is kept until he says to start without it
        internal static void ConfirmStartFresh(Machine m) =>
            RodaMessage.ShowOkCancel(L("Start {0} fresh? Roda deletes its saved state, and anything not saved inside it is lost. This cannot be undone.", m.DisplayName),
                L("Start fresh"), RodaMessageImage.Warning, L("Start fresh"), null, result => { if (result == true) Svc.StartFresh(m); });

        // 1933A: Turn off asks first (unsaved work inside is lost)
        internal static void ConfirmTurnOff(Machine m) =>
            RodaMessage.ShowOkCancel(L("Turn off {0}? Anything not saved inside the machine is lost. Shut down lets it close properly.", m.DisplayName),
                L("Turn off"), RodaMessageImage.Warning, L("Turn off"), null, result => { if (result == true) Svc.TurnOff(m); });

        // a QEMU that Roda did not start cannot be closed properly from here, so this asks too
        internal static void ConfirmEndOutside(Machine m) =>
            RodaMessage.ShowOkCancel(L("End {0}? Roda did not start it and cannot close it properly: anything not saved inside the machine is lost, and the program that started it may stop with it.", m.DisplayName),
                L("End it"), RodaMessageImage.Warning, L("End it"), null, result => { if (result == true) Svc.ShutDown(m); });

        // the sandbox forgets everything when it stops, so this asks too
        /// <summary>A WSL distribution with containers in it takes them down with it, so that is asked first (23 Dec 2026).</summary>
        private static void StopDistribution(Machine m)
        {
            int containers = Containers.RunningIn(m, Svc.Current.Containers).Count;
            if (containers == 0) { Svc.ShutDown(m); return; }
            RodaMessage.ShowOkCancel(L("Stop {0}? The containers that run in it stop too. Running now: {1}.", m.DisplayName, containers),
                m.DisplayName, RodaMessageImage.Warning, L("Stop"), null, result => { if (result == true) Svc.ShutDown(m); });
        }

        internal static void ConfirmSandboxStop(Machine m) =>
            RodaMessage.ShowOkCancel(L("Stop Windows Sandbox? Everything inside it is deleted when it stops."),
                L("Windows Sandbox"), RodaMessageImage.Warning, L("Stop"), null, result => { if (result == true) Svc.ShutDown(m); });
    }
}
#endif
