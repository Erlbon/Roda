// Roda addition (10 Dec 2026, 2630A-2641A). Licensed under the Apache License 2.0, like the rest of this tree.
// QEMU machines: reading them from their folders, starting, shutting down, turning off, saving to saved.state and
// bringing it back, snapshots, and making a machine. QEMU (GPL-2.0) stays a program of its own: Roda starts it and
// talks to it through QMP over the machine's qmp.sock, and runs qemu-img for disks; no QEMU code is in Roda.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace Roda.Machines
{
    /// <summary>What "New machine" asks for a QEMU machine (2634C, 2637A-2640A).</summary>
    public sealed class QemuNewMachine
    {
        public string Name { get; set; }

        /// <summary>An .iso to start from (with a new empty disk), an existing disk, or null for an empty machine.</summary>
        public string File { get; set; }

        /// <summary>2919A, 2920A: the file is copied into the machine's folder; otherwise a disk is run where it lies and an
        /// .iso is read from where it lies.</summary>
        public bool CopyIn { get; set; }

        public bool Modern { get; set; } = true;
        public string Guest { get; set; } = "linux";
        public int MemoryGb { get; set; } = 4;
        public int Processors { get; set; } = 2;
        public int NewDiskGb { get; set; } = 64;
        public bool Network { get; set; } = true;
    }

    /// <summary>What deleting a machine removes (2917A).</summary>
    public sealed class QemuDeletion
    {
        public string Folder { get; init; }
        public long Bytes { get; init; }

        /// <summary>The disk the machine ran in place, which stays where it is; null when the disk is in the folder.</summary>
        public string DiskKeptAt { get; init; }
    }

    public static class Qemu
    {
        public const string IdPrefix = "qemu:";

        // ---- reading ----

        /// <summary>The folders with a machine.json: each folder in C:\Roda\Machines, then the added ones.</summary>
        public static List<(string folder, bool added)> Folders(IEnumerable<string> added)
        {
            var list = new List<(string, bool)>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (Directory.Exists(RodaDrive.Machines))
                {
                    foreach (var d in Directory.GetDirectories(RodaDrive.Machines).OrderBy(d => d, StringComparer.CurrentCultureIgnoreCase))
                    {
                        if (File.Exists(Path.Combine(d, QemuMachineConfig.FileName)) && seen.Add(Path.GetFullPath(d))) list.Add((d, false));
                    }
                }
            }
            catch
            {
                // another account's folder we may not read, or no C:\Roda yet
            }
            foreach (var d in added ?? Enumerable.Empty<string>())
            {
                try
                {
                    if (File.Exists(Path.Combine(d, QemuMachineConfig.FileName)) && seen.Add(Path.GetFullPath(d))) list.Add((d, true));
                }
                catch
                {
                }
            }
            return list;
        }

        /// <summary>Reads every QEMU machine and its state. <paramref name="withSnapshots"/>: also the snapshot lists
        /// of machines that are off (one qemu-img run each; done when the menu opens).</summary>
        public static List<Machine> ReadMachines(IEnumerable<string> addedFolders, QemuInstall install, bool withSnapshots, ISet<string> busy = null)
        {
            var list = new List<Machine>();
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var (folder, added) in Folders(addedFolders))
            {
                QemuMachineConfig c;
                try { c = QemuMachineConfig.Load(folder); } catch { c = null; }
                if (c == null) continue;
                string id = IdPrefix + c.Id;
                if (!ids.Add(id)) { id += ":" + Path.GetFileName(folder); ids.Add(id); }   // a copied folder keeps its twin's id
                var m = new Machine
                {
                    Id = id,
                    Kind = MachineKind.Qemu,
                    InternalName = c.Name,
                    Engine = "QEMU",
                    QemuFolder = folder,
                    Qemu = c,
                    AddedFolder = added,
                };
                // a machine Roda is busy with (saving, a snapshot) is not asked: Roda holds its QMP socket, and its
                // state comes from the action (MachinesService's pending states)
                if (busy != null && busy.Contains(id)) m.State = MachineState.Unknown;
                else try { ReadState(m, install, withSnapshots); } catch { m.State = MachineState.Unknown; }
                list.Add(m);
            }
            return list;
        }

        /// <summary>Running or paused when QEMU answers on qmp.sock; Starting when its process runs but does not
        /// answer yet; Saved when saved.state is there; else Off.</summary>
        public static void ReadState(Machine m, QemuInstall install, bool withSnapshots)
        {
            string folder = m.QemuFolder;
            int pid = RunningPid(folder);
            bool alive = pid != 0;
            m.ProcessId = pid;
            m.SpicePort = 0;
            m.VncPort = 0;
            m.SaveBlocked = null;
            if (alive)
            {
                var run = ReadRunInfo(folder);
                m.SpicePort = run?.SpicePort ?? 0;
                m.VncPort = run?.VncPort ?? 0;
                m.Started = run?.Started;
                m.MemoryBytes = QemuProcess.WorkingSet(pid);
                try
                {
                    using var qmp = QmpClient.Connect(Path.Combine(folder, QemuMachineConfig.QmpName), TimeSpan.FromSeconds(2));
                    m.State = QmpStates.FromStatus((string)qmp.Execute("query-status")?["status"]);
                    if (m.State == MachineState.Unknown) m.State = MachineState.Running;
                    if (m.State == MachineState.Running || m.State == MachineState.Paused)
                    {
                        // QEMU says itself whether it can save this machine now (2630A: grey out what it cannot do)
                        var reasons = qmp.Execute("query-migrate")?["blocked-reasons"] as JsonArray;
                        if (reasons != null && reasons.Count > 0) m.SaveBlocked = string.Join(" ", reasons.Select(r => (string)r));
                        var (disk, others) = QemuSnapshots.ImagesFromQueryBlock(qmp.Execute("query-block"));
                        m.Snapshots = QemuSnapshots.FromImages(disk, others, m.Qemu.SnapshotNames);
                    }
                }
                catch
                {
                    // starting (no socket yet), or busy with another client: QEMU takes one at a time
                    m.State = MachineState.Starting;
                }
                return;
            }
            CleanUsedState(folder);
            m.State = File.Exists(Path.Combine(folder, QemuMachineConfig.SavedStateName)) && !File.Exists(Path.Combine(folder, UsedMarkName))
                ? MachineState.Saved : MachineState.Off;
            if (withSnapshots && install?.Img != null) m.Snapshots = ReadSnapshotsOffline(install, m);
        }

        private static List<QemuSnapshot> ReadSnapshotsOffline(QemuInstall install, Machine m)
        {
            string disk = m.Qemu.DiskPath(m.QemuFolder);
            if (!File.Exists(disk) || QemuCommandLine.DiskFormat(disk) != "qcow2") return new List<QemuSnapshot>();
            string json = RunImg(install, m.QemuFolder, out _, "info", "-U", "--output=json", disk);
            if (json == null) return null;
            var others = new List<JsonNode>();
            string vars = Path.Combine(m.QemuFolder, QemuMachineConfig.UefiVarsName);
            if (File.Exists(vars))
            {
                string varsJson = RunImg(install, m.QemuFolder, out _, "info", "-U", "--output=json", vars);
                try { if (varsJson != null) others.Add(JsonNode.Parse(varsJson)); } catch { }
            }
            try { return QemuSnapshots.FromImages(JsonNode.Parse(json), others, m.Qemu.SnapshotNames); }
            catch { return null; }
        }

        // ---- running.json: what Roda chose at the start (the SPICE port) ----

        public sealed class RunInfo
        {
            public int ProcessId { get; set; }
            public int SpicePort { get; set; }
            public int VncPort { get; set; }
            public DateTime Started { get; set; }
        }

        private static RunInfo ReadRunInfo(string folder)
        {
            try
            {
                string f = Path.Combine(folder, QemuMachineConfig.RunName);
                return File.Exists(f) ? JsonSerializer.Deserialize<RunInfo>(File.ReadAllText(f)) : null;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>The process id of the machine's QEMU while it runs, else 0. A number left in qemu.pid by a machine that ended
        /// may by now be another machine's QEMU: that one started at another time than running.json says.</summary>
        public static int RunningPid(string folder)
        {
            int pid = QemuProcess.ReadPid(Path.Combine(folder, QemuMachineConfig.PidName));
            var run = ReadRunInfo(folder);
            return QemuProcess.IsRunning(pid, startedAt: run?.ProcessId == pid ? run.Started : null) ? pid : 0;
        }

        // ---- starting ----

        /// <summary>Starts the machine; restores saved.state when it is there (2635A). Returns null when it runs, or
        /// what went wrong. A failed restore says so (<paramref name="restoreFailed"/>) and keeps saved.state, unless the
        /// machine had already run and may have written to its disks (<paramref name="stateUsed"/>): the old memory with the
        /// newer disk would damage the guest's files.</summary>
        public static string Start(Machine m, QemuInstall install, out bool restoreFailed, out bool stateUsed)
        {
            restoreFailed = false;
            stateUsed = false;
            bool ran = false;
            if (install == null) return MachinesText.L("There is no QEMU on this PC.");
            string folder = m.QemuFolder;
            if (RunningPid(folder) != 0) return null;

            CleanUsedState(folder);
            if (File.Exists(Path.Combine(folder, UsedMarkName))) return MachinesText.L("The used saved state could not be deleted; see the machine's folder.");
            bool restore = File.Exists(Path.Combine(folder, QemuMachineConfig.SavedStateName));
            var config = QemuMachineConfig.Load(folder) ?? m.Qemu;
            if (restore)
            {
                // the hardware it was saved with, even if Settings changed since
                string saved = Path.Combine(folder, QemuMachineConfig.SavedConfigName);
                if (File.Exists(saved)) config = QemuMachineConfig.FromJson(File.ReadAllText(saved)) ?? config;
            }
            bool whpx = install.HasWhpx && Whpx.IsAvailable();
            string viewer = QemuFinder.FindSpiceViewer(install);
            bool hasQuadrum = QuadrumLauncher.FindExe() != null;
            var options = new QemuRunOptions
            {
                Whpx = whpx,
                UefiCode = install.UefiCode,
                Display = install.HasGtk ? "gtk" : install.HasSdl ? "sdl" : "none",
                SpicePort = viewer != null ? FreePort() : 0,
                VncPort = hasQuadrum ? FreePort() : 0,
                Restore = restore,
            };
            if (config.IsModern)
            {
                string vars = EnsureUefiVars(install, folder);
                if (vars != null) return vars;
            }
            List<string> args;
            try { args = QemuCommandLine.Build(config, folder, options); }
            catch (InvalidOperationException ex) { return ex.Message; }

            string log = Path.Combine(folder, QemuMachineConfig.LogName);
            TrimLog(log);
            File.AppendAllText(log, $"{Environment.NewLine}---- {DateTime.Now:yyyy-MM-dd HH:mm:ss} Roda starts {(restore ? "(restoring saved.state) " : "")}{(whpx ? "" : "(no Windows Hypervisor Platform: QEMU's own emulator) ")}----{Environment.NewLine}" +
                QemuCommandLine.Join(install.Exe, args) + Environment.NewLine);
            TryDelete(Path.Combine(folder, QemuMachineConfig.PidName));
            int pid = QemuProcess.StartDetached(install.Exe, args, folder, log);
            File.WriteAllText(Path.Combine(folder, QemuMachineConfig.RunName), JsonSerializer.Serialize(new RunInfo { ProcessId = pid, SpicePort = options.SpicePort, VncPort = options.VncPort, Started = DateTime.Now }));

            // wait for QMP: a start that fails at once (a wrong option, a locked disk) ends within a second or two
            var until = DateTime.Now + TimeSpan.FromSeconds(restore ? 120 : 30);
            string qmpFile = Path.Combine(folder, QemuMachineConfig.QmpName);
            Task send = null;
            while (DateTime.Now < until)
            {
                if (!QemuProcess.IsRunning(pid, null))
                {
                    restoreFailed = restore;
                    stateUsed = LetUsedStateGo(folder, ran);
                    return LastLogError(log) ?? MachinesText.L("QEMU ended at once; see qemu.log in the machine's folder.");
                }
                try
                {
                    using var qmp = QmpClient.Connect(qmpFile, TimeSpan.FromSeconds(2));
                    if (!restore) return null;
                    if (send == null)
                    {
                        // QEMU waits with -incoming defer; its own file: source fails on Windows, so Roda sends saved.state through a socket
                        qmp.Execute("migrate-incoming", new JsonObject { ["uri"] = "unix:" + QemuMachineConfig.MigrationName });
                        string socketFile = Path.Combine(folder, QemuMachineConfig.MigrationName);
                        string stateFile = Path.Combine(folder, QemuMachineConfig.SavedStateName);
                        send = Task.Run(() => SendState(socketFile, stateFile));
                    }
                    if (send.IsFaulted)
                    {
                        restoreFailed = true;
                        EndAfterFailedRestore(qmp, pid);
                        return send.Exception.GetBaseException().Message;
                    }
                    string status = (string)qmp.Execute("query-status")?["status"];
                    if (status == "inmigrate") { Thread.Sleep(300); continue; }
                    bool waits = !ran && (status == "paused" || status == "postmigrate" || status == "prelaunch");
                    ran = true;
                    if (waits)
                    {
                        try { qmp.Execute("cont"); }
                        catch (QmpException) { ran = false; throw; }   // refused: the guest has not run
                    }
                    // WHPX can refuse a restored processor a moment after it runs again ("Unexpected VP exit code 5",
                    // about 1 start in 10 with 2 processors, 9 and 10 Dec 2026): the machine is watched for a few seconds
                    string stopped = WatchRunning(qmp, pid, TimeSpan.FromSeconds(6));
                    if (stopped != null)
                    {
                        restoreFailed = true;
                        ran = !WroteNothing(qmp);   // what WHPX refuses mostly stops before it writes: the state is then as good as before
                        EndAfterFailedRestore(qmp, pid);
                        stateUsed = LetUsedStateGo(folder, ran);
                        return LastLogError(log) ?? stopped;
                    }
                    // restored: the state is used once (2635A)
                    ForgetSavedState(folder);
                    return null;
                }
                catch (QmpException ex)
                {
                    restoreFailed = restore;
                    if (restore) EndAfterFailedRestore(null, pid);
                    stateUsed = LetUsedStateGo(folder, ran);
                    return ex.Message;
                }
                catch
                {
                    Thread.Sleep(300);
                }
            }
            if (!restore) return null;
            restoreFailed = true;
            EndAfterFailedRestore(null, pid);
            stateUsed = LetUsedStateGo(folder, ran);
            return MachinesText.L("The saved machine did not come back within 2 minutes.");
        }

        /// <summary>After cont: null when the machine stays running for the whole time, else why it did not.</summary>
        private static string WatchRunning(QmpClient qmp, int pid, TimeSpan time)
        {
            var until = DateTime.Now + time;
            while (DateTime.Now < until)
            {
                Thread.Sleep(500);
                if (!QemuProcess.IsRunning(pid, null)) return MachinesText.L("QEMU ended right after the machine came back.");
                string status;
                try { status = (string)qmp.Execute("query-status")?["status"]; }
                catch (QmpException) { continue; }
                catch { return MachinesText.L("QEMU ended right after the machine came back."); }
                if (status != "running") return MachinesText.L("The machine stopped right after it came back ({0}).", status);
            }
            return null;
        }

        private static bool WroteNothing(QmpClient qmp)
        {
            try { return WroteNothing(qmp.Execute("query-blockstats")); }
            catch { return false; }   // no answer: it may have written
        }

        /// <summary>True when the answer to query-blockstats says that the guest has changed none of its disks since QEMU started.</summary>
        public static bool WroteNothing(JsonNode blockStats) =>
            blockStats is JsonArray { Count: > 0 } disks && disks.All(d => new[] { "wr_operations", "failed_wr_operations", "unmap_operations", "failed_unmap_operations" }
                .All(count => (long?)d["stats"]?[count] == 0));

        private static bool LetUsedStateGo(string folder, bool ran)
        {
            if (ran) ForgetSavedState(folder);
            return ran;
        }

        /// <summary>A restore that failed: QEMU is ended (it holds the saved state open).</summary>
        private static void EndAfterFailedRestore(QmpClient qmp, int pid)
        {
            try { qmp?.Execute("quit"); } catch { }
            WaitForExit(pid, TimeSpan.FromSeconds(10));
            if (QemuProcess.IsRunning(pid))
            {
                try { using var p = Process.GetProcessById(pid); p.Kill(); } catch { }
            }
        }

        public const string UsedMarkName = "saved.state.used";

        /// <summary>A saved state that came back is deleted. QEMU may still hold the file open for a moment, so this
        /// tries for a while, and if the file stays, leaves saved.state.used beside it: a used state must never be
        /// loaded a second time (the disk has moved on since).</summary>
        private static void ForgetSavedState(string folder)
        {
            string state = Path.Combine(folder, QemuMachineConfig.SavedStateName);
            for (int i = 0; i < 20 && File.Exists(state); i++)
            {
                TryDelete(state);
                if (File.Exists(state)) Thread.Sleep(500);
            }
            if (File.Exists(state)) { try { File.WriteAllText(Path.Combine(folder, UsedMarkName), DateTime.Now.ToString("s")); } catch { } }
            TryDelete(Path.Combine(folder, QemuMachineConfig.SavedConfigName));
        }

        /// <summary>When QEMU is not running: a saved.state marked as used is deleted now. True when it was.</summary>
        public static bool CleanUsedState(string folder)
        {
            string mark = Path.Combine(folder, UsedMarkName);
            if (!File.Exists(mark)) return false;
            TryDelete(Path.Combine(folder, QemuMachineConfig.SavedStateName));
            TryDelete(Path.Combine(folder, QemuMachineConfig.SavedConfigName));
            if (!File.Exists(Path.Combine(folder, QemuMachineConfig.SavedStateName))) TryDelete(mark);
            return true;
        }

        /// <summary>The UEFI settings store (uefi-vars.qcow2), made when missing. Null when it is there.</summary>
        public static string EnsureUefiVars(QemuInstall install, string folder)
        {
            string vars = Path.Combine(folder, QemuMachineConfig.UefiVarsName);
            if (File.Exists(vars)) return null;
            if (install.UefiCode == null) return MachinesText.L("This QEMU has no UEFI firmware (edk2-x86_64-code.fd), which a modern machine needs.");
            if (install.Img == null) return MachinesText.L("qemu-img is not beside QEMU.");
            long size = QemuCommandLine.UefiVarsSize(new FileInfo(install.UefiCode).Length);
            // an empty store: the firmware writes a fresh one on its first start
            return RunImg(install, folder, out string error, "create", "-q", "-f", "qcow2", vars, size.ToString()) == null ? error : null;
        }

        private static int FreePort()
        {
            var l = new TcpListener(IPAddress.Loopback, 0);
            l.Start();
            int port = ((IPEndPoint)l.LocalEndpoint).Port;
            l.Stop();
            return port;
        }

        // ---- stopping and saving ----

        /// <summary>Asks the guest to shut down (the power button). Null when asked.</summary>
        public static string ShutDown(Machine m) => Qmp(m, q => q.Execute("system_powerdown"));

        /// <summary>Pulls the plug: QEMU ends at once.</summary>
        public static string TurnOff(Machine m)
        {
            string failed = Qmp(m, q => q.Execute("quit"));
            // no answer on QMP: end the process itself, only when that process id is still this machine's QEMU (an old qemu.pid
            // may name a process that is now something else; other QEMUs on the PC are never touched)
            if (failed != null && RunningPid(m.QemuFolder) is int pid && pid != 0)
            {
                try { using var p = Process.GetProcessById(pid); p.Kill(); return null; } catch { }
            }
            return failed;
        }

        public static Socket ListenOn(string socketFile)
        {
            TryDelete(socketFile);
            var listener = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            try
            {
                listener.Bind(new UnixDomainSocketEndPoint(socketFile));
                listener.Listen(1);
                return listener;
            }
            catch
            {
                listener.Dispose();
                throw;
            }
        }

        /// <summary>Takes the one connection QEMU makes and writes everything it sends to <paramref name="file"/>
        /// until QEMU closes its end, then closes <paramref name="listener"/>. Returns the bytes written;
        /// <paramref name="written"/> follows it as it goes.</summary>
        public static long ReceiveState(Socket listener, string file, StrongBox<long> written = null)
        {
            using var owned = listener;
            using var connection = listener.Accept();
            using var output = new FileStream(file, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20);
            var buffer = new byte[1 << 20];
            long total = 0;
            while (true)
            {
                int n;
                // on Windows QEMU's exit resets the connection instead of closing it; Save has seen "completed" by then
                try { n = connection.Receive(buffer); }
                catch (SocketException ex) when (ex.SocketErrorCode == SocketError.ConnectionReset) { break; }
                if (n == 0) break;
                output.Write(buffer, 0, n);
                total += n;
                if (written != null) Volatile.Write(ref written.Value, total);
            }
            return total;
        }

        /// <summary>Connects to the socket QEMU listens on and sends <paramref name="file"/> through it.</summary>
        public static void SendState(string socketFile, string file)
        {
            using var connection = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            connection.Connect(new UnixDomainSocketEndPoint(socketFile));
            using var input = File.OpenRead(file);
            var buffer = new byte[1 << 20];
            int n;
            while ((n = input.Read(buffer, 0, buffer.Length)) > 0) connection.Send(buffer, 0, n, SocketFlags.None);
            connection.Shutdown(SocketShutdown.Send);
        }

        /// <summary>2635A: writes the running state to saved.state and ends QEMU. Null when saved.</summary>
        public static string Save(Machine m, TimeSpan limit)
        {
            string folder = m.QemuFolder;
            string part = Path.Combine(folder, QemuMachineConfig.SavedStateName + ".part");
            string savedConfig = Path.Combine(folder, QemuMachineConfig.SavedConfigName);
            int pid = QemuProcess.ReadPid(Path.Combine(folder, QemuMachineConfig.PidName));
            string migrationSocket = Path.Combine(folder, QemuMachineConfig.MigrationName);
            QmpClient qmp = null;
            Socket listener = null;
            Task<long> receive = null;
            string before = null;
            bool quitSent = false;
            try
            {
                qmp = QmpClient.Connect(Path.Combine(folder, QemuMachineConfig.QmpName), TimeSpan.FromSeconds(5));
                // with no dirty-page tracking under WHPX the copy never ends unless the pause may be long (9 Dec 2026)
                qmp.Execute("migrate-set-parameters", new JsonObject { ["downtime-limit"] = 60000 });
                File.Copy(Path.Combine(folder, QemuMachineConfig.FileName), savedConfig, true);
                TryDelete(part);
                before = (string)qmp.Execute("query-status")?["status"];
                qmp.Execute("stop");
                // QEMU's own file: target fails on Windows ("Failed to set FD nonblocking"), so Roda listens on a socket and writes what QEMU sends
                listener = ListenOn(migrationSocket);
                var toFile = listener;
                var written = new StrongBox<long>();
                receive = Task.Run(() => ReceiveState(toFile, part, written));
                qmp.Execute("migrate", new JsonObject { ["uri"] = "unix:" + QemuMachineConfig.MigrationName });
                var until = DateTime.Now + limit;
                string status = null, error = null;
                while (DateTime.Now < until)
                {
                    if (receive.IsFaulted) { status = "failed"; error = receive.Exception.GetBaseException().Message; break; }
                    var info = qmp.Execute("query-migrate");
                    status = (string)info?["status"];
                    if (status == "completed" || status == "failed" || status == "cancelled") { error = (string)info?["error-desc"]; break; }
                    Thread.Sleep(250);
                }
                if (status != "completed")
                {
                    if (status != "failed" && status != "cancelled") { try { qmp.Execute("migrate_cancel"); } catch { } }
                    if (before == "running") { try { qmp.Execute("cont"); } catch { } }
                    TryDelete(part);
                    TryDelete(savedConfig);
                    return error ?? MachinesText.L("Saving did not finish in time; the machine runs on.");
                }
                // QEMU says "completed" when it has handed everything to the socket, not when it has been read, and its
                // quit can drop what Roda had not read yet, so Roda reads on until it goes quiet
                long last = -1;
                for (int quiet = 0; quiet < 4 && !receive.IsFaulted && DateTime.Now < until; Thread.Sleep(250))
                {
                    long now = Volatile.Read(ref written.Value);
                    quiet = now == last && now > 0 ? quiet + 1 : 0;
                    last = now;
                }
                quitSent = true;
                qmp.Execute("quit");
            }
            catch (Exception ex) when (!quitSent)
            {
                // refused or timed out after the pause (a QMP error, a timeout, a broken socket): the machine runs on as it was (card 3430)
                if (before == "running") { try { qmp?.Execute("cont"); } catch { } }
                TryDelete(part);
                TryDelete(savedConfig);
                return ex.Message;
            }
            catch (Exception)
            {
                // QEMU closes the socket as it quits, so an error here is expected: the state is complete
            }
            finally
            {
                qmp?.Dispose();
                // a closed listener resets the connection it accepted, so after a good copy it is the receiver that closes it
                if (!quitSent) listener?.Dispose();
                TryDelete(migrationSocket);
            }
            // the copy ends when QEMU closes its end as it quits; then the state becomes saved.state
            WaitForExit(pid, TimeSpan.FromSeconds(30));
            string copyFailed = null;
            try { if (!receive.Wait(TimeSpan.FromMinutes(2))) copyFailed = MachinesText.L("Saving did not finish in time; the machine runs on."); }
            catch (AggregateException ex) { copyFailed = ex.GetBaseException().Message; }
            if (copyFailed != null)
            {
                TryDelete(part);
                TryDelete(savedConfig);
                return copyFailed;
            }
            var giveUp = DateTime.Now + TimeSpan.FromMinutes(2);
            while (true)
            {
                try
                {
                    File.Move(part, Path.Combine(folder, QemuMachineConfig.SavedStateName), true);
                    return null;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    if (DateTime.Now > giveUp) return ex.Message;
                    Thread.Sleep(1000);
                }
            }
        }

        /// <summary>"Start fresh": the saved state is thrown away (the menu asks first, 2635A).</summary>
        public static void DiscardSavedState(Machine m)
        {
            TryDelete(Path.Combine(m.QemuFolder, QemuMachineConfig.SavedStateName));
            TryDelete(Path.Combine(m.QemuFolder, QemuMachineConfig.SavedConfigName));
            if (!File.Exists(Path.Combine(m.QemuFolder, QemuMachineConfig.SavedStateName))) TryDelete(Path.Combine(m.QemuFolder, UsedMarkName));
        }

        private static void WaitForExit(int pid, TimeSpan limit)
        {
            if (pid <= 0) return;
            try
            {
                using var p = Process.GetProcessById(pid);
                p.WaitForExit((int)limit.TotalMilliseconds);
            }
            catch
            {
            }
        }

        // ---- snapshots (2636A) ----

        /// <summary>Takes a snapshot named <paramref name="name"/>: with the running state when the machine runs, of
        /// the disk alone when it is off. Null when taken.</summary>
        public static string TakeSnapshot(Machine m, QemuInstall install, string name)
        {
            if (m.State == MachineState.Saved) return MachinesText.L("Start the machine first: it is saved, and a snapshot now would not hold the saved state.");
            var c = QemuMachineConfig.Load(m.QemuFolder) ?? m.Qemu;
            string tag = QemuSnapshots.NewTag(DateTime.Now, (m.Snapshots ?? new List<QemuSnapshot>()).Select(s => s.Tag));
            string failed = Running(m)
                ? Qmp(m, q =>
                {
                    bool ran = (string)q.Execute("query-status")?["status"] == "running";
                    Hmp(q, "savevm " + tag, TimeSpan.FromMinutes(10));
                    // WHPX can refuse the processor it has just saved: the machine stops at once and cannot be woken, and
                    // the snapshot would stop it the same way (about 1 in 20 to 30, 24 Dec 2026)
                    if (!ran || WatchRunning(q, QemuProcess.ReadPid(Path.Combine(m.QemuFolder, QemuMachineConfig.PidName)), TimeSpan.FromSeconds(2)) == null) return;
                    Hmp(q, "delvm " + tag, TimeSpan.FromMinutes(5));
                    throw new QmpException("Stopped", MachinesText.L("The machine stopped while the snapshot was taken. The snapshot could not be used and was deleted. Turn the machine off and start it again, or go back to an earlier snapshot; what was not saved in it is lost."));
                })
                : SnapshotOffline(m, install, "-c", tag);
            if (failed != null) return failed;
            if (!string.IsNullOrWhiteSpace(name)) c.SnapshotNames[tag] = name.Trim();
            c.Save(m.QemuFolder);
            return null;
        }

        private static bool IsSafeSnapshotTag(string tag) =>
            !string.IsNullOrWhiteSpace(tag)
            && tag.Length <= 128
            && !tag.Any(c => char.IsWhiteSpace(c) || char.IsControl(c) || c == '"' || c == '\'' || c == ';');

        /// <summary>Goes back to a snapshot (the menu asks first). Null when done.</summary>
        public static string GoBack(Machine m, QemuInstall install, QemuSnapshot s)
        {
            if (s == null || !IsSafeSnapshotTag(s.Tag)) return MachinesText.L("Invalid snapshot name.");
            if (m.State == MachineState.Saved) return MachinesText.L("Start the machine first, or throw its saved state away with Start fresh.");
            if (Running(m))
            {
                if (!s.HasRunningState) return MachinesText.L("This snapshot was taken while the machine was off. Shut the machine down, then go back to it.");
                return Qmp(m, q =>
                {
                    Hmp(q, "loadvm " + s.Tag, TimeSpan.FromMinutes(10));
                    // QEMU leaves a machine paused that stopped before; WHPX can stop it a moment after it runs again, as
                    // after a saved state (see Start), and loadvm says nothing about it
                    q.Execute("cont");
                    string stopped = WatchRunning(q, QemuProcess.ReadPid(Path.Combine(m.QemuFolder, QemuMachineConfig.PidName)), TimeSpan.FromSeconds(6));
                    if (stopped != null) throw new QmpException("Stopped", stopped);
                });
            }
            return SnapshotOffline(m, install, "-a", s.Tag);
        }

        public static string DeleteSnapshot(Machine m, QemuInstall install, QemuSnapshot s)
        {
            if (s == null || !IsSafeSnapshotTag(s.Tag)) return MachinesText.L("Invalid snapshot name.");
            string failed = Running(m)
                ? Qmp(m, q => Hmp(q, "delvm " + s.Tag, TimeSpan.FromMinutes(5)))
                : SnapshotOffline(m, install, "-d", s.Tag);
            if (failed != null) return failed;
            var c = QemuMachineConfig.Load(m.QemuFolder) ?? m.Qemu;
            c.SnapshotNames.Remove(s.Tag);
            c.Save(m.QemuFolder);
            return null;
        }

        public static void RenameSnapshot(Machine m, QemuSnapshot s, string name)
        {
            var c = QemuMachineConfig.Load(m.QemuFolder) ?? m.Qemu;
            if (string.IsNullOrWhiteSpace(name)) c.SnapshotNames.Remove(s.Tag);
            else c.SnapshotNames[s.Tag] = name.Trim();
            c.Save(m.QemuFolder);
        }

        // a machine that is off: qemu-img on the disk, and on the UEFI settings store too, as savevm does for a running
        // one, so going back also brings back the firmware's settings of that moment. A snapshot the store does not
        // have (one from before it existed) is no failure there.
        private static string SnapshotOffline(Machine m, QemuInstall install, string op, string tag)
        {
            if (RunningNow(m.QemuFolder)) return StillRunning;
            string failed = Img(m, install, "snapshot", op, tag, m.Qemu.DiskPath(m.QemuFolder));
            if (failed != null) return failed;
            string vars = Path.Combine(m.QemuFolder, QemuMachineConfig.UefiVarsName);
            if (File.Exists(vars))
            {
                string varsFailed = Img(m, install, "snapshot", op, tag, vars);
                if (varsFailed != null && op == "-c") return varsFailed;
            }
            return null;
        }

        private static bool Running(Machine m) => m.State == MachineState.Running || m.State == MachineState.Paused;

        // The state the menu was built with can be old: a question that waited while the machine was started must not end
        // with qemu-img or a delete on the disk of a running machine (our QEMU opens its disks shared, so Windows would allow it)
        private static bool RunningNow(string folder) => RunningPid(folder) != 0;

        private static string StillRunning => MachinesText.L("The machine is running now. Shut it down first.");

        private static void Hmp(QmpClient q, string command, TimeSpan timeout)
        {
            string failure = QemuSnapshots.HmpFailure(q.Hmp(command, timeout));
            if (failure != null) throw new QmpException("HmpFailure", failure);
        }

        // ---- making a machine ----

        /// <summary>Makes the machine's folder in C:\Roda\Machines with its disk and machine.json. Returns the
        /// folder; throws with QEMU's own message.</summary>
        public static string Create(QemuNewMachine r, QemuInstall install)
        {
            if (install?.Img == null) throw new InvalidOperationException(MachinesText.L("qemu-img is not beside QEMU."));
            if (r.Modern && install.UefiCode == null) throw new InvalidOperationException(MachinesText.L("This QEMU has no UEFI firmware (edk2-x86_64-code.fd), which a modern machine needs."));
            string parent = RodaDrive.EnsureMachines();
            string folder = RodaDrive.MakeMachineFolder(parent, FolderName(r.Name, parent));
            try
            {
                var c = new QemuMachineConfig
                {
                    Name = r.Name,
                    Firmware = r.Modern ? "modern" : "older",
                    Guest = r.Guest ?? "linux",
                    MemoryMb = r.MemoryGb * 1024,
                    Processors = r.Processors,
                    Network = r.Network ? "user" : "none",
                };
                string disk = Path.Combine(folder, QemuMachineConfig.DiskName);
                string file = string.IsNullOrEmpty(r.File) ? null : Path.GetFullPath(r.File);
                if (file != null && r.CopyIn)
                {
                    string copy = Path.Combine(folder, Path.GetFileName(file));
                    System.IO.File.Copy(file, copy);
                    file = copy;
                }
                if (file == null || NewMachine.IsIso(file))
                {
                    c.Cd = file;
                    if (RunImg(install, folder, out string error, "create", "-q", "-f", "qcow2", disk, r.NewDiskGb + "G") == null) throw new InvalidOperationException(error);
                }
                else
                {
                    // 2919A: the machine runs the image itself, in its own folder when it was copied, else where it lies
                    c.Disk = r.CopyIn ? Path.GetFileName(file) : file;
                }
                if (c.IsModern)
                {
                    string vars = EnsureUefiVars(install, folder);
                    if (vars != null) throw new InvalidOperationException(vars);
                }
                c.Save(folder);
                return folder;
            }
            catch
            {
                try { Directory.Delete(folder, true); } catch { }
                throw;
            }
        }

        /// <summary>2917A: what "Delete..." would remove, for the question it asks first; null when the machine cannot be
        /// deleted: not a QEMU machine, running, or in a folder Roda did not make (that one is only taken off the list).</summary>
        public static QemuDeletion DeletionOf(Machine m)
        {
            if (m?.Kind != MachineKind.Qemu || string.IsNullOrEmpty(m.QemuFolder) || m.State != MachineState.Off && m.State != MachineState.Saved) return null;
            string folder = Path.GetFullPath(m.QemuFolder).TrimEnd('\\', '/');
            string parent = Path.GetFullPath(RodaDrive.Machines).TrimEnd('\\', '/');
            if (!string.Equals(Path.GetDirectoryName(folder), parent, StringComparison.OrdinalIgnoreCase) || !Directory.Exists(folder)) return null;
            string disk = m.Qemu?.DiskPath(folder);
            bool outside = disk != null && !Path.GetFullPath(disk).StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
            long bytes = new DirectoryInfo(folder).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length);
            return new QemuDeletion { Folder = folder, Bytes = bytes, DiskKeptAt = outside ? disk : null };
        }

        /// <summary>Deletes the machine's folder. A disk the machine only ran in place lies outside it and stays.</summary>
        public static void Delete(QemuDeletion deletion)
        {
            if (RunningNow(deletion.Folder)) throw new IOException(StillRunning);
            Directory.Delete(deletion.Folder, true);
        }

        /// <summary>A folder name from the machine's name: characters Windows does not allow become "-", and a
        /// taken name gets " (2)".</summary>
        public static string FolderName(string name, string parent)
        {
            var bad = Path.GetInvalidFileNameChars();
            string stem = new string((name ?? "").Trim().Select(ch => bad.Contains(ch) ? '-' : ch).ToArray()).Trim(' ', '.');
            if (stem.Length == 0) stem = "Machine";
            if (stem.Length > 60) stem = stem.Substring(0, 60).Trim();
            string candidate = stem;
            for (int i = 2; parent != null && Directory.Exists(Path.Combine(parent, candidate)); i++) candidate = $"{stem} ({i})";
            return candidate;
        }

        /// <summary>2638C "Make it whole": copies what the overlay reads from the original disk into it, so the
        /// machine no longer needs the original. Only when off, and only with no snapshots (their unchanged parts would
        /// still point at the original).</summary>
        public static string MakeWhole(Machine m, QemuInstall install)
        {
            if (m.State != MachineState.Off || RunningNow(m.QemuFolder)) return MachinesText.L("Shut the machine down first.");
            if (m.Snapshots != null && m.Snapshots.Count > 0) return MachinesText.L("Delete the snapshots first: they would still need the original disk.");
            string failed = Img(m, install, "rebase", "-b", "", m.Qemu.DiskPath(m.QemuFolder));
            if (failed != null) return failed;
            var c = QemuMachineConfig.Load(m.QemuFolder) ?? m.Qemu;
            c.BaseDisk = null;
            c.Save(m.QemuFolder);
            return null;
        }

        // ---- helpers ----

        private static string Qmp(Machine m, Action<QmpClient> act)
        {
            try
            {
                using var q = QmpClient.Connect(Path.Combine(m.QemuFolder, QemuMachineConfig.QmpName), TimeSpan.FromSeconds(5));
                act(q);
                return null;
            }
            catch (Exception ex)
            {
                return ex.Message;
            }
        }

        private static string Img(Machine m, QemuInstall install, params string[] args)
        {
            if (install?.Img == null) return MachinesText.L("qemu-img is not beside QEMU.");
            return RunImg(install, m.QemuFolder, out string error, args) == null ? error : null;
        }

        /// <summary>Runs qemu-img; returns what it printed, or null with its error.</summary>
        public static string RunImg(QemuInstall install, string folder, out string error, params string[] args)
        {
            error = null;
            try
            {
                var psi = new ProcessStartInfo(install.Img)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8,
                    WorkingDirectory = folder,
                };
                psi.Environment["PATH"] = install.Folder + ";" + Environment.GetEnvironmentVariable("PATH");
                foreach (var a in args) psi.ArgumentList.Add(a);
                using var p = Process.Start(psi);
                if (p == null) { error = MachinesText.L("qemu-img failed to start."); return null; }
                var outTask = p.StandardOutput.ReadToEndAsync();
                var errTask = p.StandardError.ReadToEndAsync();
                if (!p.WaitForExit(30 * 60 * 1000)) { try { p.Kill(); } catch { } error = MachinesText.L("qemu-img did not finish."); return null; }
                string output = outTask.GetAwaiter().GetResult();
                string errText = errTask.GetAwaiter().GetResult().Trim();
                if (p.ExitCode != 0)
                {
                    error = "qemu-img: " + (errText.Length > 0 ? errText : "exit " + p.ExitCode);
                    return null;
                }
                return output;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return null;
            }
        }

        /// <summary>The last line of qemu.log that reads as QEMU's own error ("qemu-system-x86_64.exe: ...").</summary>
        public static string LastLogError(string log)
        {
            try
            {
                string text;
                using (var fs = new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var r = new StreamReader(fs)) text = r.ReadToEnd();
                int start = text.LastIndexOf("---- ", StringComparison.Ordinal);
                if (start >= 0) text = text.Substring(start);
                var lines = text.Split('\n').Select(l => l.Trim()).Skip(2).ToList();   // past the header and the command line
                // QEMU's own last word ("...qemu-system-x86_64.exe: failed to ...") before any other error line
                string line = lines.LastOrDefault(l => l.Contains("qemu-system", StringComparison.OrdinalIgnoreCase) && l.Contains(".exe: ", StringComparison.OrdinalIgnoreCase)
                        && !l.Contains(".exe: warning:", StringComparison.OrdinalIgnoreCase))
                    ?? lines.LastOrDefault(l => l.StartsWith("qemu: ", StringComparison.OrdinalIgnoreCase))
                    ?? lines.LastOrDefault(l => l.Contains("rror"));
                if (line != null && line.StartsWith("qemu: ", StringComparison.OrdinalIgnoreCase)) return line.Substring(6);
                if (line == null) return null;
                int colon = line.IndexOf(".exe: ", StringComparison.OrdinalIgnoreCase);
                return colon >= 0 ? line.Substring(colon + 6) : line;
            }
            catch
            {
                return null;
            }
        }

        private static void TrimLog(string log)
        {
            try
            {
                var info = new FileInfo(log);
                if (info.Exists && info.Length > 1024 * 1024) File.Move(log, log + ".old", true);
            }
            catch
            {
            }
        }

        private static void TryDelete(string file)
        {
            try { if (File.Exists(file)) File.Delete(file); } catch { }
        }
    }
}
