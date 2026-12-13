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
        internal static ContextMenu MenuFor(Machine m, Action close)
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
                    Add("Connect", () => Svc.Connect(m));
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
                case MachineKind.Wsl:
                    Add("Connect", () => Svc.Connect(m));
                    Add("Stop", () => Svc.ShutDown(m), m.State != MachineState.Off);
                    Add("Open its files", () => MachinesMenu.Run(() => Wsl.OpenFiles(m), L("The files of {0}", m.DisplayName)));
                    break;
                default:
                    if (m.IsConnected && (m.Kind == MachineKind.Rdp || m.Kind == MachineKind.Vnc || m.Kind == MachineKind.Quadrum)) Add("Show the open connection", () => Svc.Connect(m));
                    else Add(m.Kind == MachineKind.Ssh ? "Connect with SSH"
                        : m.Kind == MachineKind.Vnc ? "Connect with VNC"
                        : m.Kind == MachineKind.Quadrum ? "Connect with Quadrum"
                        : "Connect with Remote Desktop", () => Svc.Connect(m));
                    if (m.Kind == MachineKind.Ssh) Add("Files", () => OpenFiles(m));   // 2921A, 2572A
                    if (ClientPrograms.For(m.Remote.Protocol).Count() > 1) menu.Items.Add(OpenWithMenu(m, close));   // 2933A
                    break;
            }

            menu.Items.Add(new Separator());
            Add("Rename...", () => Rename(m));
            Add("Tags...", () => EditTags(m));
            if (m.IsRemote)
            {
                Add("Edit...", () => AddRemoteComputerWindow.ShowFor(Svc.Store, m.Remote));
                Add("Remove from the list", () =>
                {
                    Remote.ForgetRdpFile(m.Remote);
                    Svc.Store.Update(d => { d.Computers.RemoveAll(c => c.Id == m.Remote.Id); d.Tags.Remove(m.Id); });
                });
            }
            if (m.Kind == MachineKind.Qemu && m.AddedFolder)
            {
                // only Roda's list changes: the folder and its machine stay as they are
                Add("Remove from the list (the folder stays)", () =>
                    Svc.Store.Update(d => { d.QemuFolders.RemoveAll(f => string.Equals(f, m.QemuFolder, StringComparison.OrdinalIgnoreCase)); d.Tags.Remove(m.Id); }));
            }
            return menu;
        }

        internal static string EngineWord(Machine m) => m.Kind switch
        {
            MachineKind.HyperV => "Hyper-V",
            MachineKind.Wsl => "WSL",
            MachineKind.Sandbox => L("Windows Sandbox"),
            MachineKind.Ssh => "SSH",
            MachineKind.Qemu => "QEMU",
            MachineKind.Vnc => "VNC",
            MachineKind.Quadrum => "Quadrum",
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
            add("Open its folder", () => MachinesMenu.Run(() => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(m.QemuFolder) { UseShellExecute = true })?.Dispose(), L("The folder of {0}", m.DisplayName)), true);
            // 2917A: only a machine Roda made, and only while it is not running
            if (!m.AddedFolder)
            {
                menu.Items.Add(new Separator());
                add("Delete...", () => ConfirmDelete(m), off);
            }
        }

        // 2917A: asks first, with the folder and its size; a disk the machine only ran in place is never deleted
        private static void ConfirmDelete(Machine m)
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
                else Add(L("Get {0}...", program.Name), () => OpenUrl(program.DownloadUrl));
            }
            menu.Items.Add(new Separator());
            Add(L("Use {0} for every {1} computer", chosen.Name, EngineWord(m)), () => Svc.Store.Update(d => d.DefaultPrograms[m.Remote.Protocol.ToLowerInvariant()] = chosen.Id));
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
                var item = new MenuItem { Header = L("{0}  ({1})", s.Name.Replace("_", "__"), when) };
                if (!s.HasRunningState) item.ToolTip = L("Taken while the machine was off: going back to it needs the machine off.");
                Add(item, L("Go back to this one..."), () => ConfirmGoBack(m, s), m.State != MachineState.Saved && (s.HasRunningState || m.State == MachineState.Off));
                Add(item, L("Rename..."), () =>
                {
                    string name = TextPrompt.Ask(L("Rename snapshot"), L("Name of the snapshot:"), s.Name);
                    if (name != null) { Qemu.RenameSnapshot(m, s, name); Svc.Refresh(); }
                });
                Add(item, L("Delete..."), () => ConfirmDeleteSnapshot(m, s), m.State != MachineState.Saved);
                menu.Items.Add(item);
            }
            if (m.Snapshots == null) menu.Items.Add(new MenuItem { Header = new TextBlock { Text = L("Reading the snapshots..."), FontStyle = FontStyles.Italic, Opacity = 0.75 }, IsEnabled = false });
            return menu;
        }

        private static void Rename(Machine m)
        {
            if (m.IsRemote)
            {
                string name = TextPrompt.Ask(L("Rename"), L("Name in Roda for {0}:", m.InternalName), m.DisplayName);
                if (name == null) return;
                Svc.Store.Update(d => { var c = d.Computers.FirstOrDefault(x => x.Id == m.Remote.Id); if (c != null) c.Name = name.Trim(); });
                return;
            }
            string rodaName = TextPrompt.Ask(L("Rename"), L("Name in Roda for {0} ({1} keeps its own name; empty = use it):", m.InternalName, EngineWord(m)), m.RodaName ?? "");
            if (rodaName == null) return;
            Svc.Store.Update(d =>
            {
                if (string.IsNullOrWhiteSpace(rodaName)) d.RodaNames.Remove(m.Id);
                else d.RodaNames[m.Id] = rodaName.Trim();
            });
        }

        // 2932A: his own labels, one or more, separated by commas; empty takes them all off
        private static void EditTags(Machine m)
        {
            string typed = TextPrompt.Ask(L("Tags"), L("Tags for {0}, separated by commas (for example Work, Home lab):", m.DisplayName), string.Join(", ", m.Tags));
            if (typed == null) return;
            var tags = PanelTags.Parse(typed);
            Svc.Store.Update(d => d.Tags[m.Id] = tags);
        }

        private static void TakeSnapshot(Machine m)
        {
            string name = TextPrompt.Ask(L("Take a snapshot"), L("Name of the snapshot of {0}:", m.DisplayName), L("Snapshot {0}", DateTime.Now.ToString("d MMM HH:mm")));
            if (name == null) return;
            Svc.QemuAction(m, MachineState.Saving, "Could not take a snapshot of {0}", install => Qemu.TakeSnapshot(m, install, name));
        }

        private static void ConfirmGoBack(Machine m, QemuSnapshot s) =>
            RodaMessage.ShowOkCancel(L("Go back to \"{0}\"? {1} becomes as it was then; anything done since is lost, unless you take a snapshot of it first.", s.Name, m.DisplayName),
                L("Snapshots"), RodaMessageImage.Warning, L("Go back"), null,
                result => { if (result == true) Svc.QemuAction(m, MachineState.Starting, "Could not go back to a snapshot of {0}", install => Qemu.GoBack(m, install, s)); });

        private static void ConfirmDeleteSnapshot(Machine m, QemuSnapshot s) =>
            RodaMessage.ShowOkCancel(L("Delete the snapshot \"{0}\" of {1}? The machine as it is now is not changed.", s.Name, m.DisplayName),
                L("Snapshots"), RodaMessageImage.Warning, L("Delete"), null,
                result => { if (result == true) Svc.QemuAction(m, m.State, "Could not delete a snapshot of {0}", install => Qemu.DeleteSnapshot(m, install, s)); });

        // 2635A: a saved state that does not come back is kept until he says to start without it
        private static void ConfirmStartFresh(Machine m) =>
            RodaMessage.ShowOkCancel(L("Start {0} fresh? Its saved state is thrown away: it starts as after a power cut, and anything not saved inside it is lost.", m.DisplayName),
                L("Start fresh"), RodaMessageImage.Warning, L("Start fresh"), null, result => { if (result == true) Svc.StartFresh(m); });

        // 1933A: Turn off asks first (unsaved work inside is lost)
        internal static void ConfirmTurnOff(Machine m) =>
            RodaMessage.ShowOkCancel(L("Turn off {0}? This is like pulling the plug: anything not saved inside the machine is lost. Shut down lets it close properly.", m.DisplayName),
                L("Turn off"), RodaMessageImage.Warning, L("Turn off"), null, result => { if (result == true) Svc.TurnOff(m); });

        // the sandbox forgets everything when it stops, so this asks too
        internal static void ConfirmSandboxStop(Machine m) =>
            RodaMessage.ShowOkCancel(L("Stop Windows Sandbox? Everything inside it is deleted when it stops."),
                L("Windows Sandbox"), RodaMessageImage.Warning, L("Stop"), null, result => { if (result == true) Svc.ShutDown(m); });
    }
}
#endif
