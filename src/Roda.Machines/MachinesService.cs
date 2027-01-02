// Roda addition (7 Dec 2026, 1930A-1951B). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Roda.Machines
{
    /// <summary>One reading of everything the menu shows.</summary>
    public sealed class MachinesSnapshot
    {
        public HyperVAvailability HyperV { get; set; } = HyperVAvailability.NotInstalled;

        /// <summary>Added to Hyper-V Administrators, but not signed out and in since (1935A).</summary>
        public bool HyperVWaitsForSignIn { get; set; }

        public List<Machine> VirtualMachines { get; set; } = new List<Machine>();
        public List<Machine> Wsl { get; set; } = new List<Machine>();
        public Machine Sandbox { get; set; }
        public List<Machine> Remote { get; set; } = new List<Machine>();

        /// <summary>QEMU machines (10 Dec 2026): one folder each in C:\Roda\Machines or added (2631A).</summary>
        public List<Machine> QemuMachines { get; set; } = new List<Machine>();

        /// <summary>QEMU processes that something other than Roda started (18 Dec 2026): shown, never started or saved.</summary>
        public List<Machine> OutsideQemu { get; set; } = new List<Machine>();

        /// <summary>The QEMU Roda uses, or null when there is none (2630A).</summary>
        public QemuInstall Qemu { get; set; }

        /// <summary>Windows Hypervisor Platform is on (QEMU runs fast); read on full readings.</summary>
        public bool WhpxOn { get; set; }

        /// <summary>Windows' own Remote Desktop switch (read only): on, off, or null where Windows has none; its port.</summary>
        public bool? RemoteDesktopOn { get; set; }

        public int RemoteDesktopPort { get; set; } = 3389;

        /// <summary>The computers on the tailnet, or null when Tailscale is not installed, running and signed in.</summary>
        public List<TailscalePeer> TailscalePeers { get; set; }

        /// <summary>Active incoming Remote Desktop sessions on this PC (2573A).</summary>
        public List<IncomingSession> IncomingSessions { get; set; } = new List<IncomingSession>();

        /// <summary>Who is connected to this PC, by service, and what is open to others (23 Dec 2026).</summary>
        public IncomingReading Incoming { get; set; } = new IncomingReading();

        /// <summary>The names of the folders this PC shares.</summary>
        public List<string> Shares { get; set; } = new List<string>();

        /// <summary>The container programs on the PC, running or not (1953B, 1956A).</summary>
        public List<ContainerProgram> ContainerPrograms { get; set; } = new List<ContainerProgram>();

        public List<Machine> Containers { get; set; } = new List<Machine>();

        public IEnumerable<Machine> All =>
            VirtualMachines.Concat(QemuMachines).Concat(OutsideQemu).Concat(Sandbox != null ? new[] { Sandbox } : Array.Empty<Machine>()).Concat(Wsl).Concat(Containers).Concat(Remote);

        public bool IsEmpty => HyperV == HyperVAvailability.NotInstalled && VirtualMachines.Count == 0 && QemuMachines.Count == 0 && OutsideQemu.Count == 0 && Wsl.Count == 0 && Sandbox == null && Remote.Count == 0;
    }

    /// <summary>Reads the machines in the background, keeps the last reading, carries out the menu's actions and
    /// posts 1936B alerts through <see cref="Alert"/>. Reading never changes a machine.</summary>
    public sealed class MachinesService : IDisposable
    {
        private readonly MachineAlertRule _alertRule = new MachineAlertRule();
        private readonly ContainerProgramRule _programRule = new ContainerProgramRule();
        private readonly Dictionary<string, (MachineState state, DateTime until)> _pending = new Dictionary<string, (MachineState, DateTime)>();
        private readonly Dictionary<int, (string Signature, DateTime FirstSeen)> _activeIncoming = new Dictionary<int, (string, DateTime)>();
        private readonly object _lock = new object();
        private Timer _timer;
        private int _refreshing;
        private volatile bool _again;

        public MachinesService(MachinesStore store)
        {
            Store = store;
            Store.Changed += (s, e) => Refresh();
        }

        public MachinesStore Store { get; }

        public MachinesSnapshot Current { get; private set; } = new MachinesSnapshot();

        /// <summary>Raised (on a worker thread) after each new reading.</summary>
        public event EventHandler Updated;

        /// <summary>1936B alerts (on a worker thread).</summary>
        public event Action<MachineAlert> Alert;

        /// <summary>Returns Roda's active theme name so Quadrum.exe matches Metal Light or Dark (2913A).</summary>
        public Func<string> QuadrumTheme { get; set; }

        /// <summary>4392A: takes a Hyper-V or WSL machine to a desktop of its own and connects there; with the screen it was opened
        /// from (2354C).</summary>
        public Action<Machine, string> OnOwnDesktop { get; set; }

        /// <summary>UI callback for confirming and signing out an incoming RDP session (2573A).</summary>
        public Action<int, string> ConfirmSignOutIncoming { get; set; }

        /// <summary>UI callback that opens the window with the connections into this PC.</summary>
        public Action ShowIncoming { get; set; }

        private readonly NewDeviceRule _deviceRule = new NewDeviceRule();

        /// <summary>Starts the background reading: every <paramref name="period"/>, for the alerts.</summary>
        public void Start(TimeSpan period)
        {
            // the first reading is full; then only Hyper-V's states, and only where Hyper-V can be read: WSL and the
            // sandbox are read when the menu opens (no wsl.exe every few seconds)
            // QEMU machines are read too when there are any: a guest that shuts itself down ends QEMU
            // Incoming RDP sessions are checked via Win32 WTS (local microsecond call, no subprocesses, 2573A)
            _timer ??= new Timer(_ =>
            {
                if (_fullDone)
                {
                    Task.Run(CheckContainerPrograms);
                    if (Current.HyperV == HyperVAvailability.Ready || Current.QemuMachines.Count > 0)
                        Task.Run(() => RefreshNow(false));
                    else
                        Task.Run(CheckIncomingSessions);
                }
                else
                {
                    Refresh();
                }
            }, null, TimeSpan.Zero, period);
        }

        private volatile bool _fullDone;

        /// <summary>Reads everything again now, in the background. A call during a reading gives one more after it, since that
        /// one may have missed what just changed.</summary>
        public void Refresh() => Task.Run(() => RefreshNow(true));

        public void RefreshNow(bool full)
        {
            if (Interlocked.Exchange(ref _refreshing, 1) == 1)
            {
                if (full) _again = true;
                return;
            }
            try
            {
                var old = Current;
                var snap = new MachinesSnapshot();
                try
                {
                    snap.HyperV = HyperV.Availability();
                    if (snap.HyperV == HyperVAvailability.Ready) snap.VirtualMachines = HyperV.ReadMachines();
                    else if (snap.HyperV == HyperVAvailability.NoAccess) snap.HyperVWaitsForSignIn = full ? HyperV.AddedButNotSignedInAgain() : old.HyperVWaitsForSignIn;
                }
                catch
                {
                    snap.HyperV = HyperVAvailability.NoAccess;
                }
                if (full)
                {
                    try { snap.Wsl = Wsl.ReadMachines(); } catch { }
                    try { if (Sandbox.IsAvailable()) snap.Sandbox = Sandbox.Read(); } catch { }
                    try { snap.Qemu = QemuFinder.Find(Store.Data.QemuPath); } catch { }
                    snap.WhpxOn = Whpx.IsAvailable();
                    (snap.RemoteDesktopOn, snap.RemoteDesktopPort) = WindowsRemoteDesktop.Read();
                    try { snap.TailscalePeers = Tailscale.Read(); } catch { }
                    snap.Shares = Roda.Machines.Incoming.Shares();
                    try { (snap.ContainerPrograms, snap.Containers) = Containers.Read(snap.Wsl); } catch { }
                    foreach (var p in snap.ContainerPrograms.Where(p => p.Running && !p.Wslc)) NoteProgram(p.Name, true, p);
                    NoteDockerDesktop(snap.ContainerPrograms);
                    _fullDone = true;
                }
                else
                {
                    snap.Wsl = old.Wsl;
                    snap.Sandbox = old.Sandbox;
                    snap.Qemu = old.Qemu;
                    snap.WhpxOn = old.WhpxOn;
                    snap.RemoteDesktopOn = old.RemoteDesktopOn;
                    snap.RemoteDesktopPort = old.RemoteDesktopPort;
                    snap.TailscalePeers = old.TailscalePeers;
                    snap.Shares = old.Shares;
                    snap.ContainerPrograms = old.ContainerPrograms;
                    snap.Containers = old.Containers;
                }
                try
                {
                    HashSet<string> busy;
                    lock (_lock) busy = new HashSet<string>(_pending.Where(p => DateTime.Now <= p.Value.until).Select(p => p.Key));
                    snap.QemuMachines = Qemu.ReadMachines(Store.QemuFolders(), snap.Qemu, full, busy);
                    KeepFromBefore(snap.QemuMachines, old.QemuMachines, busy);
                }
                catch
                {
                }
                try { snap.OutsideQemu = QemuOutside.Read(Store.QemuFolders()); } catch { }
                snap.Remote = Store.RemoteMachines();
                try { Remote.MarkOpenConnections(snap.Remote); } catch { }
                try { QuadrumLauncher.MarkOpenConnections(snap.Remote); } catch { }
                try { Remote.MarkOpenPeers(snap.TailscalePeers, snap.Remote); } catch { }
                Remote.NoteSince(snap.Remote.Concat(snap.TailscalePeers?.Select(p => p.OpenConnection) ?? Enumerable.Empty<Machine>()));
                try { snap.IncomingSessions = IncomingSessions.ReadActive(snap.TailscalePeers); } catch { }
                Store.Apply(snap.All);
                ApplyPending(snap);

                snap.Incoming = Roda.Machines.Incoming.ReadNow(snap, snap.Shares);   // after Apply: a container has its Roda name

                Current = snap;
                SyncIncomingAlerts(snap.IncomingSessions);
                TellNewDevices(snap.Incoming);
                foreach (var alert in _alertRule.Update(snap.VirtualMachines, DateTime.Now)) Alert?.Invoke(alert);
                Updated?.Invoke(this, EventArgs.Empty);
            }
            finally
            {
                Interlocked.Exchange(ref _refreshing, 0);
                if (_again)
                {
                    _again = false;
                    Refresh();
                }
            }
        }

        /// <summary>2573A: polls local Win32 WTS sessions and updates live status-panel alerts.</summary>
        public void CheckIncomingSessions()
        {
            try
            {
                var snap = Current;
                var active = IncomingSessions.ReadActive(snap.TailscalePeers);
                bool changed = SyncIncomingAlerts(active);
                if (changed) snap.IncomingSessions = active;
                var incoming = Roda.Machines.Incoming.ReadNow(snap, snap.Shares);
                TellNewDevices(incoming);
                changed |= incoming.Signature != snap.Incoming.Signature;
                snap.Incoming = incoming;
                if (changed) Updated?.Invoke(this, EventArgs.Empty);
            }
            catch
            {
            }
        }

        /// <summary>One alert the first time a device reaches this PC's shared folders or FTP server (23 Dec 2026).</summary>
        private void TellNewDevices(IncomingReading reading)
        {
            List<(IncomingKind kind, IncomingDevice device)> tell;
            List<string> learned;
            lock (_lock)
            {
                tell = _deviceRule.Check(reading, Store.Data.KnownDevices, DateTime.Now, out learned);
                if (learned.Count > 0) Store.Update(d => d.KnownDevices.AddRange(learned), false);
            }
            foreach (var (kind, device) in tell)
            {
                Post(new MachineAlert
                {
                    Key = $"incoming-new:{kind}:{device.Shown}",
                    Title = kind == IncomingKind.Ftp ? MachinesText.L("New device on your FTP server: {0}", device.Shown) : MachinesText.L("New device in your shared folders: {0}", device.Shown),
                    Message = device.FromInternet ? MachinesText.L("It comes from the internet. You are told once a day.") : MachinesText.L("You are told once for each device."),
                    IsInfo = true,
                    ActionText = MachinesText.L("Details"),
                    Action = () => ShowIncoming?.Invoke(),
                });
            }
        }

        public void DisconnectIncoming(int sessionId) => Task.Run(() =>
        {
            IncomingSessions.Disconnect(sessionId);
            CheckIncomingSessions();
        });

        public void DisconnectIncoming(QuadrumVisitor visitor) => Task.Run(() =>
        {
            QuadrumSharing.Disconnect(visitor);
            CheckIncomingSessions();
        });

        /// <summary>4450B: opens Quadrum's sharing window, or brings it to the front. Quadrum serves, not Roda (2927A).</summary>
        public void ShareThisPc() => Task.Run(() =>
        {
            string exe = QuadrumLauncher.FindExe();
            if (exe == null)
            {
                Post(new MachineAlert
                {
                    Key = "quadrum:missing",
                    Title = MachinesText.L("Spoke-Quadrum is not installed"),
                    Message = MachinesText.L("Sharing this PC needs Spoke-Quadrum."),
                    IsFailure = false,
                    GetPart = "quadrum",
                });
                return;
            }
            QuadrumLauncher.StartSharing(exe, QuadrumTheme?.Invoke());
        });

        public void LogoffIncoming(int sessionId) => Task.Run(() =>
        {
            IncomingSessions.Logoff(sessionId);
            CheckIncomingSessions();
        });

        private bool SyncIncomingAlerts(List<IncomingSession> active)
        {
            var toPost = new List<MachineAlert>();
            bool changed = false;
            var now = DateTime.Now;
            var currentIds = new HashSet<int>(active.Select(s => s.SessionId));

            lock (_lock)
            {
                foreach (var s in active)
                {
                    DateTime firstSeen = _activeIncoming.TryGetValue(s.SessionId, out var prev) ? prev.FirstSeen : now;
                    DateTime since = s.ConnectedSince ?? firstSeen;
                    string sig = $"{s.DisplayUser}|{s.FromDisplay}|{since:HH:mm}";
                    if (!string.Equals(prev.Signature, sig, StringComparison.Ordinal))
                    {
                        _activeIncoming[s.SessionId] = (sig, firstSeen);
                        changed = true;
                        int sid = s.SessionId;
                        string user = s.DisplayUser;
                        toPost.Add(new MachineAlert
                        {
                            Key = "incoming-rdp:" + sid,
                            Title = MachinesText.L("Incoming Remote Desktop: {0}", user),
                            Message = MachinesText.L("From {0}, since {1}", s.FromDisplay, since.ToString("HH:mm")),
                            IsInfo = true,
                            IsUrgent = true,
                            ActionText = MachinesText.L("Disconnect"),
                            Action = () => DisconnectIncoming(sid),
                            SecondText = MachinesText.L("Sign out..."),
                            SecondAction = () => ConfirmSignOutIncoming?.Invoke(sid, user),
                        });
                    }
                }

                var gone = _activeIncoming.Keys.Where(id => !currentIds.Contains(id)).ToList();
                foreach (int id in gone)
                {
                    _activeIncoming.Remove(id);
                    changed = true;
                    toPost.Add(new MachineAlert { Key = "incoming-rdp:" + id, Dismiss = true });
                }
            }

            foreach (var a in toPost) Post(a);
            return changed;
        }

        // A WSL distribution or the sandbox that Roda is starting shows "Starting" until it reads as running (or
        // 2 minutes pass); Hyper-V reports its own Starting.
        private void ApplyPending(MachinesSnapshot snap)
        {
            lock (_lock)
            {
                foreach (var m in snap.All)
                {
                    if (!_pending.TryGetValue(m.Id, out var p)) continue;
                    // a QEMU machine's pending state lasts until Roda's own action on it ends (ClearPending): while
                    // Roda holds its QMP socket, a reading cannot reach it
                    bool qemuBusy = m.Kind == MachineKind.Qemu && DateTime.Now <= p.until;
                    if (!qemuBusy && (DateTime.Now > p.until || m.State == MachineState.Running || m.Kind == MachineKind.HyperV || m.Kind == MachineKind.Qemu)) { _pending.Remove(m.Id); continue; }
                    m.State = p.state;
                }
            }
        }

        private void ClearPending(Machine m)
        {
            lock (_lock) _pending.Remove(m.Id);
        }

        // the quick readings do not run qemu-img, so a machine that is off keeps the snapshot list of the last full
        // reading; a machine Roda is busy with keeps everything it had
        private static void KeepFromBefore(List<Machine> now, List<Machine> before, ISet<string> busy)
        {
            foreach (var m in now)
            {
                var b = before.FirstOrDefault(x => x.Id == m.Id);
                if (b == null) continue;
                if (m.Snapshots == null) m.Snapshots = b.Snapshots;
                if (busy.Contains(m.Id))
                {
                    m.ProcessId = b.ProcessId;
                    m.SpicePort = b.SpicePort;
                    m.VncPort = b.VncPort;
                    m.SaveBlocked = b.SaveBlocked;
                }
            }
        }

        private void MarkPending(Machine m, MachineState state, TimeSpan forHowLong)
        {
            lock (_lock) _pending[m.Id] = (state, DateTime.Now + forHowLong);
            m.State = state;
            Updated?.Invoke(this, EventArgs.Empty);
        }

        private void Post(MachineAlert alert) => Alert?.Invoke(alert);

        // ---- actions (each runs off the UI thread) ----

        /// <summary>1931A: a plain click. Connects, starting the machine first if it is off or saved; a Hyper-V or WSL machine on a
        /// desktop of its own (4392A).</summary>
        /// <param name="screen">The device name of the screen whose bar it was opened from (2354C); null when it is not known.</param>
        public void Connect(Machine m, string screen = null)
        {
            if (OnOwnDesktop != null && m.Kind is (MachineKind.HyperV or MachineKind.Wsl)) OnOwnDesktop(m, screen);
            else ConnectHere(m);
        }

        /// <summary>Connects in a window on the desktop one is on.</summary>
        /// <returns>Done when the machine's program has been started; its window comes a moment after.</returns>
        public Task ConnectHere(Machine m) => Task.Run(() =>
        {
            try
            {
                switch (m.Kind)
                {
                    case MachineKind.HyperV:
                        if (m.State == MachineState.Off || m.State == MachineState.Saved)
                        {
                            if (!StartHyperV(m)) return;
                        }
                        HyperV.Connect(m);   // VMConnect shows the start as it happens
                        break;
                    case MachineKind.Wsl:
                        if (m.State != MachineState.Running) MarkPending(m, MachineState.Starting, TimeSpan.FromSeconds(30));
                        Wsl.Connect(m);
                        break;
                    case MachineKind.Sandbox:
                        var id = Sandbox.RunningIds().FirstOrDefault();
                        if (id == null)
                        {
                            MarkPending(m, MachineState.Starting, TimeSpan.FromMinutes(2));
                            id = Sandbox.Start();
                            if (id == null) { Post(MachineAlertRule.StartFailed(m, MachinesText.L("Windows Sandbox did not start (wsb gave no sandbox id)."))); return; }
                        }
                        Sandbox.Connect(id);
                        break;
                    case MachineKind.Qemu:
                        // QEMU's own window (2633A): a running machine's comes to the front; else it starts with one
                        if (m.ProcessId > 0 && m.State != MachineState.Off && m.State != MachineState.Saved)
                        {
                            if (!QemuProcess.ShowWindowOf(m.ProcessId)) Post(new MachineAlert { Key = "machine:" + m.Id, Title = MachinesText.L("{0} has no window", m.DisplayName), Message = MachinesText.L("This QEMU shows no window of its own; use Open in SPICE viewer.") });
                        }
                        else
                        {
                            StartQemu(m);
                        }
                        break;
                    case MachineKind.QemuOutside:
                        if (!QemuProcess.ShowWindowOf(m.ProcessId)) Post(new MachineAlert { Key = "machine:" + m.Id, Title = MachinesText.L("{0} has no window", m.DisplayName), Message = MachinesText.L("This QEMU shows no window of its own.") });
                        break;
                    case MachineKind.Vnc:
                        MaybeWakeAndLearnMac(m);
                        ConnectVncInQuadrum(m);
                        break;
                    case MachineKind.Quadrum:
                        ConnectQuadrumHost(m, woken: MaybeWakeAndLearnMac(m));
                        break;
                    case MachineKind.Rdp:
                        MaybeWakeAndLearnMac(m);
                        ConnectRdp(m);
                        break;
                    case MachineKind.TailRemote:
                        MaybeWakeAndLearnMac(m);
                        ClientPrograms.OpenTailRemote(m.Remote, Current.TailscalePeers);
                        break;
                    case MachineKind.Database:
                    case MachineKind.FileServer:
                        OpenEntry(m);
                        break;
                    case MachineKind.Ica:
                        ClientPrograms.OpenIca(m.Remote);
                        break;
                    case MachineKind.Container:
                        // 23 Dec 2026: its web page, until feature desktops (2100A); a stopped one is never started by a click
                        if (m.State == MachineState.Running) OpenWebPage(m);
                        break;
                    case MachineKind.KiriMachine:
                        if (m.State == MachineState.Running || StartContainer(m)) Containers.OpenKiriMachine(m);
                        break;
                    default:
                        if (m.IsRemote) MaybeWakeAndLearnMac(m);
                        var sshGw = Store.FindGateway(m.Remote?.GatewayId);
                        if (sshGw != null && sshGw.IsSshJump) Remote.ConnectSsh(m.Remote, sshGw);
                        else if (!Remote.ShowConnection(m)) ClientPrograms.Open(m.Remote, ClientPrograms.Choose(m.Remote, Store.Data, ClientPrograms.IsOnThisPc));
                        break;
                }
            }
            catch (Exception ex)
            {
                Post(new MachineAlert { Key = "machine:" + m.Id, Title = MachinesText.L("Could not connect to {0}", m.DisplayName), Message = ex.Message, IsFailure = true });
            }
            Refresh();
        });

        /// <summary>2978A, 2981A: a database or a file server opens in the program chosen for it; with none on the PC an alert
        /// names the programs that would do.</summary>
        private void OpenEntry(Machine m)
        {
            var program = ClientPrograms.Choose(m.Remote, Store.Data, ClientPrograms.IsOnThisPc);
            if (program == null)
            {
                string names = string.Join(", ", ClientPrograms.For(m.Remote.Protocol).Select(p => p.Name));
                Post(new MachineAlert { Key = "machine:" + m.Id, Title = MachinesText.L("No program to open {0}", m.DisplayName), Message = MachinesText.L("Install one of these: {0}. \"Open with\" in the ... menu has a link to each.", names), IsFailure = true });
                return;
            }
            ClientPrograms.Open(m.Remote, program);
        }

        /// <summary>Start without connecting (the submenu's Start).</summary>
        public void StartOnly(Machine m) => Task.Run(() =>
        {
            if (m.Kind == MachineKind.HyperV) StartHyperV(m);
            else if (m.Kind == MachineKind.Qemu) StartQemu(m);
            else if (m.Kind is MachineKind.Container or MachineKind.KiriMachine) StartContainer(m);
            else if (m.Kind == MachineKind.Sandbox)
            {
                MarkPending(m, MachineState.Starting, TimeSpan.FromMinutes(2));
                if (Sandbox.Start() == null) Post(MachineAlertRule.StartFailed(m, MachinesText.L("Windows Sandbox did not start (wsb gave no sandbox id).")));
            }
            Refresh();
        });

        private bool StartHyperV(Machine m)
        {
            _alertRule.NoteRequest(m.Id, MachineState.Running, DateTime.Now);
            string refused = HyperV.RequestState(m, HyperVStates.RequestStart, reason => Post(MachineAlertRule.StartFailed(m, reason)));
            if (refused != null)
            {
                Post(MachineAlertRule.StartFailed(m, refused));
                return false;
            }
            return true;
        }

        /// <summary>1931A: stop a machine that is starting, at once (nothing to lose yet: no question asked).</summary>
        public void StopStarting(Machine m) => Task.Run(() =>
        {
            switch (m.Kind)
            {
                case MachineKind.HyperV:
                    _alertRule.NoteRequest(m.Id, MachineState.Off, DateTime.Now);
                    Report(m, "Could not stop {0}", HyperV.RequestState(m, HyperVStates.RequestTurnOff));
                    break;
                case MachineKind.Wsl:
                    lock (_lock) _pending.Remove(m.Id);
                    NoteDistributionStop(m);
                    Wsl.Stop(m);
                    break;
                case MachineKind.Sandbox:
                    lock (_lock) _pending.Remove(m.Id);
                    foreach (var id in Sandbox.RunningIds()) Sandbox.Stop(id);
                    break;
                case MachineKind.Qemu:
                    Report(m, "Could not stop {0}", Qemu.TurnOff(Reread(m)));
                    break;
                case MachineKind.Container:
                case MachineKind.KiriMachine:
                    ClearPending(m);
                    Report(m, "Could not stop {0}", Containers.Run(m, "stop"));
                    break;
            }
            Refresh();
        });

        /// <summary>1933A Shut down (Hyper-V: the guest shuts itself down; WSL: terminate; Sandbox: stop).</summary>
        public void ShutDown(Machine m) => Task.Run(() =>
        {
            switch (m.Kind)
            {
                case MachineKind.HyperV:
                    _alertRule.NoteRequest(m.Id, MachineState.Off, DateTime.Now);
                    Report(m, "Could not shut down {0}", HyperV.ShutDown(m, reason => Report(m, "Could not shut down {0}", reason)));
                    break;
                case MachineKind.Wsl:
                    NoteDistributionStop(m);
                    Wsl.Stop(m);
                    break;
                case MachineKind.Sandbox:
                    foreach (var id in Sandbox.RunningIds()) Sandbox.Stop(id);
                    break;
                case MachineKind.Qemu:
                    Report(m, "Could not shut down {0}", Qemu.ShutDown(m));
                    break;
                case MachineKind.QemuOutside:
                    Report(m, "Could not end {0}", QemuOutside.End(m));
                    break;
                case MachineKind.Container:
                case MachineKind.KiriMachine:
                    MarkPending(m, MachineState.Stopping, TimeSpan.FromMinutes(1));
                    Report(m, "Could not stop {0}", Containers.Run(m, "stop"));
                    ClearPending(m);
                    break;
            }
            Refresh();
        });

        // ---- containers (16 Dec 2026, 1953B-1957A) ----

        private bool StartContainer(Machine m)
        {
            MarkPending(m, MachineState.Starting, TimeSpan.FromMinutes(1));
            string failed = Containers.Run(m, "start");
            if (failed == null) return true;
            ClearPending(m);
            Post(MachineAlertRule.StartFailed(m, failed));
            return false;
        }

        public void RestartContainer(Machine m) => Task.Run(() =>
        {
            MarkPending(m, MachineState.Starting, TimeSpan.FromMinutes(1));
            Report(m, "Could not restart {0}", Containers.Run(m, "restart"));
            ClearPending(m);
            Refresh();
        });

        public void OpenContainerLogs(Machine m) => Task.Run(() =>
        {
            try { Containers.OpenLogs(m); }
            catch (Exception ex) { Report(m, "Could not show the logs of {0}", ex.Message); }
        });

        public void OpenContainerShell(Machine m) => Task.Run(() =>
        {
            try { Containers.OpenShell(m); }
            catch (Exception ex) { Report(m, "Could not open a shell in {0}", ex.Message); }
        });

        // the page may not answer yet just after a start, or be on a port Roda takes for something else
        private void OpenWebPage(Machine m)
        {
            string address = ContainerWeb.Find(m);
            if (address != null) ContainerWeb.Open(address);
            else Post(new MachineAlert
            {
                Key = "machine:" + m.Id,
                Title = MachinesText.L("Found no web page for {0}", m.DisplayName),
                Message = MachinesText.L("None of its ports answered as a web page. If it has just started, try again in a moment; its address can be set under Edit in the Machines menu."),
            });
        }

        // ---- the alert when a container program is gone (3r, 23 Dec 2026) ----

        private readonly Dictionary<string, ContainerProgram> _programs = new Dictionary<string, ContainerProgram>();
        private DateTime _wslChecked;

        private void NoteProgram(string name, bool running, ContainerProgram program = null)
        {
            if (program != null) lock (_programs) _programs[name] = program;
            var alert = _programRule.Note(name, running, DateTime.Now);
            if (alert == null) return;
            ContainerProgram known;
            lock (_programs) _programs.TryGetValue(name, out known);
            if (!alert.Dismiss && known?.StartExe != null)
            {
                alert.ActionText = MachinesText.L("Start {0}", name);
                alert.Action = () => StartContainerProgram(name);
            }
            Post(alert);
        }

        /// <summary>Looks whether the container programs that ran still do. Every few seconds only at the open pipes; the WSL
        /// distributions once a minute, and only when one of them has an engine (listing them starts none).</summary>
        private void CheckContainerPrograms()
        {
            try
            {
                List<ContainerProgram> known;
                lock (_programs) known = _programs.Values.ToList();
                if (known.Count == 0) return;
                var pipes = Containers.PipeNames();
                List<string> running = null;
                if (known.Any(p => p.Pipe == null && p.Distribution != null) && DateTime.Now - _wslChecked >= TimeSpan.FromMinutes(1))
                {
                    _wslChecked = DateTime.Now;
                    running = Wsl.RunningNames();
                }
                foreach (var p in known)
                    if (Containers.StillRuns(p, pipes, running) is bool runs) NoteProgram(p.Name, runs);
            }
            catch
            {
            }
        }

        // a WSL distribution Roda stops takes its container program with it: that is no surprise to tell of
        private void NoteDistributionStop(Machine m)
        {
            foreach (string name in _programRule.Known)
                if (name == "Docker (" + m.InternalName + ")" || m.InternalName.Replace('-', ' ').StartsWith(name, StringComparison.OrdinalIgnoreCase)) _programRule.NoteStop(name);
        }

        /// <summary>1956A: "Start Docker Desktop", "Start Podman", "Start Kiri".</summary>
        public void StartContainerProgram(string name) => Task.Run(() =>
        {
            var program = Current.ContainerPrograms.FirstOrDefault(p => p.Name == name);
            if (program?.StartExe == null) return;
            string failed;
            try { failed = Containers.StartProgram(program); }
            catch (Exception ex) { failed = ex.Message; }
            if (failed != null) Post(new MachineAlert { Key = "containers:" + name, Title = MachinesText.L("Could not start {0}", name), Message = failed, IsFailure = true });
            Refresh();
        });

        /// <summary>1957A: once, the first time Docker Desktop is found, that it updates parts of itself in the background
        /// and where that is turned off. Roda changes nothing in it.</summary>
        private void NoteDockerDesktop(List<ContainerProgram> programs)
        {
            var desktop = programs.FirstOrDefault(p => p.Name == "Docker Desktop");
            if (desktop == null || Store.Data.DockerDesktopNoted) return;
            Store.Update(d => d.DockerDesktopNoted = true, false);
            Post(new MachineAlert
            {
                Key = "containers:docker-desktop-updates",
                Title = MachinesText.L("Docker Desktop updates itself"),
                Message = MachinesText.L("Docker Desktop updates parts of itself in the background. To turn that off: in Docker Desktop, Settings, Software updates, switch off \"Automatically update components\"."),
                IsInfo = true,
                ActionText = desktop.StartExe != null ? MachinesText.L("Open Docker Desktop") : null,
                Action = desktop.StartExe != null ? () => StartContainerProgram(desktop.Name) : null,
            });
        }

        public void Save(Machine m) => Task.Run(() =>
        {
            if (m.Kind == MachineKind.Qemu)
            {
                SaveQemu(m);
                Refresh();
                return;
            }
            _alertRule.NoteRequest(m.Id, MachineState.Saved, DateTime.Now);
            Report(m, "Could not save {0}", HyperV.RequestState(m, HyperVStates.RequestSave, reason => Report(m, "Could not save {0}", reason)));
            Refresh();
        });

        /// <summary>Turn off: the menu asks first (1933A); this does it.</summary>
        public void TurnOff(Machine m) => Task.Run(() =>
        {
            if (m.Kind == MachineKind.Qemu)
            {
                Report(m, "Could not turn off {0}", Qemu.TurnOff(m));
                Refresh();
                return;
            }
            _alertRule.NoteRequest(m.Id, MachineState.Off, DateTime.Now);
            Report(m, "Could not turn off {0}", HyperV.RequestState(m, HyperVStates.RequestTurnOff));
            Refresh();
        });

        // ---- QEMU (10 Dec 2026, 2630A-2641A) ----

        private Machine Reread(Machine m)
        {
            // a machine still starting may have no process id in the menu's copy yet
            if (m.ProcessId == 0) m.ProcessId = Qemu.RunningPid(m.QemuFolder);
            return m;
        }

        private QemuInstall QemuOrAlert(Machine m)
        {
            var install = Current.Qemu ?? QemuFinder.Find(Store.Data.QemuPath);
            if (install == null) Post(new MachineAlert { Key = "machine:" + m.Id, Title = MachinesText.L("Could not start {0}", m.DisplayName), Message = MachinesText.L("There is no QEMU on this PC. Get Roda's QEMU, or pick a QEMU in QEMU settings, in the Machines menu."), IsFailure = true, GetPart = "qemu" });
            return install;
        }

        private void StartQemu(Machine m)
        {
            var install = QemuOrAlert(m);
            if (install == null) return;
            bool restoring = m.State == MachineState.Saved;
            MarkPending(m, MachineState.Starting, TimeSpan.FromMinutes(3));
            try
            {
                string failed = Qemu.Start(m, install, out bool restoreFailed, out bool stateUsed);
                if (failed == null) return;
                if (restoreFailed)
                {
                    // 2635A: the saved state is kept; "Start fresh" in the machine's menu starts without it (asks first). One that
                    // had already run and written to its disks is gone (27 Dec 2026): the machine starts as after a power cut
                    Post(new MachineAlert { Key = "machine:" + m.Id, Title = MachinesText.L("{0} did not come back from its saved state", m.DisplayName), Message = failed + " " + (stateUsed
                        ? MachinesText.L("It ran for a moment, so its disk may have changed and the saved state cannot be used again. Start it again: it starts as after a power cut.")
                        : MachinesText.L("The saved state is kept: Start tries it again, and Start fresh, in the machine's menu, starts without it.")), IsFailure = true });
                }
                else
                {
                    Post(MachineAlertRule.StartFailed(m, failed));
                }
            }
            catch (Exception ex)
            {
                Post(MachineAlertRule.StartFailed(m, ex.Message));
            }
            finally
            {
                ClearPending(m);
                if (restoring) Refresh();
            }
        }

        private bool SaveQemu(Machine m, TimeSpan? limit = null)
        {
            MarkPending(m, MachineState.Saving, TimeSpan.FromMinutes(15));
            try
            {
                string failed = Qemu.Save(m, limit ?? TimeSpan.FromMinutes(10));
                Report(m, "Could not save {0}", failed);
                return failed == null;
            }
            finally
            {
                ClearPending(m);
            }
        }

        /// <summary>2635A "Start fresh": throws the saved state away (the menu asks first) and starts.</summary>
        public void StartFresh(Machine m) => Task.Run(() =>
        {
            Qemu.DiscardSavedState(m);
            m.State = MachineState.Off;
            StartQemu(m);
            Refresh();
        });

        /// <summary>Runs a QEMU action that may take a while (snapshots, Make it whole), shown as <paramref name="busy"/>
        /// meanwhile; a failure is posted with <paramref name="titleFormat"/>.</summary>
        public void QemuAction(Machine m, MachineState busy, string titleFormat, Func<QemuInstall, string> act) => Task.Run(() =>
        {
            var install = Current.Qemu ?? QemuFinder.Find(Store.Data.QemuPath);
            MachineState before = m.State;
            MarkPending(m, busy, TimeSpan.FromMinutes(15));
            try
            {
                m.State = before;   // the action decides by the real state
                Report(m, titleFormat, act(install));
            }
            catch (Exception ex)
            {
                Report(m, titleFormat, ex.Message);
            }
            finally
            {
                ClearPending(m);
            }
            Refresh();
        });

        /// <summary>"Open in SPICE viewer" (2633A, 2580B).</summary>
        public void OpenSpiceViewer(Machine m) => Task.Run(() =>
        {
            string viewer = QemuFinder.FindSpiceViewer(Current.Qemu);
            if (viewer == null || m.SpicePort <= 0) { Report(m, "Could not open {0} in the SPICE viewer", MachinesText.L("No SPICE viewer, or the machine was started without SPICE.")); return; }
            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo(viewer) { UseShellExecute = false, WorkingDirectory = System.IO.Path.GetDirectoryName(viewer) };
                psi.ArgumentList.Add("--title=" + m.DisplayName);
                psi.ArgumentList.Add($"spice://127.0.0.1:{m.SpicePort}");
                System.Diagnostics.Process.Start(psi)?.Dispose();
            }
            catch (Exception ex)
            {
                Report(m, "Could not open {0} in the SPICE viewer", ex.Message);
            }
        });

        /// <summary>"Open in Quadrum" for a running QEMU machine's VNC console (2560A, 2633A, 2910A).</summary>
        public void OpenQemuInQuadrum(Machine m) => Task.Run(() =>
        {
            if (m == null || m.VncPort < 5900)
            {
                Report(m, "Could not open {0} in Quadrum", MachinesText.L("The machine was started without a VNC console."));
                return;
            }
            if (QuadrumLauncher.ShowSession(m.Id)) return;
            string exe = QuadrumLauncher.FindExe();
            if (exe == null)
            {
                Post(new MachineAlert
                {
                    Key = "quadrum:missing",
                    Title = MachinesText.L("Spoke-Quadrum is not installed"),
                    Message = MachinesText.L("Opening {0} in Roda's own window needs Spoke-Quadrum.", m.DisplayName),
                    IsFailure = false,
                    GetPart = "quadrum",
                });
                return;
            }
            string theme = QuadrumTheme?.Invoke();
            QuadrumLauncher.StartVncSession(exe, m.Id, m.DisplayName, "127.0.0.1", m.VncPort, theme, exitCode =>
            {
                var alert = QuadrumLauncher.ExitAlert(m, exitCode, () => OpenQemuInQuadrum(m));
                if (alert != null) Post(alert);
                Refresh();
            });
            Refresh();
        });

        private void ConnectVncInQuadrum(Machine m)
        {
            if (m?.Remote == null) return;
            if (QuadrumLauncher.ShowSession(m.Id)) return;
            string exe = QuadrumLauncher.FindExe();
            if (exe == null)
            {
                Post(new MachineAlert
                {
                    Key = "quadrum:missing",
                    Title = MachinesText.L("Spoke-Quadrum is not installed"),
                    Message = MachinesText.L("Connecting to {0} over VNC needs Spoke-Quadrum.", m.DisplayName),
                    IsFailure = false,
                    GetPart = "quadrum",
                });
                return;
            }
            var (host, port) = QuadrumLauncher.ParseHostPort(m.Remote.Address, m.Remote.Port, 5900);
            if (string.IsNullOrWhiteSpace(host))
            {
                Post(new MachineAlert { Key = "machine:" + m.Id, Title = MachinesText.L("Could not connect to {0}", m.DisplayName), Message = MachinesText.L("No address is set for this computer."), IsFailure = true });
                return;
            }
            var gateway = Store.FindGateway(m.Remote.GatewayId);
            SshTunnel tunnel = null;
            if (gateway != null && gateway.IsSshJump)
            {
                tunnel = SshTunnel.Open(host, port, gateway, out string tunErr);
                if (tunnel == null)
                {
                    Post(new MachineAlert { Key = "machine:" + m.Id, Title = MachinesText.L("Could not connect to {0}", m.DisplayName), Message = tunErr, IsFailure = true });
                    return;
                }
                host = "127.0.0.1";
                port = tunnel.LocalPort;
            }
            string theme = QuadrumTheme?.Invoke();
            if (!QuadrumLauncher.StartVncSession(exe, m.Id, m.DisplayName, host, port, theme, exitCode =>
            {
                tunnel?.Dispose();
                var alert = QuadrumLauncher.ExitAlert(m, exitCode, () => Connect(m));
                if (alert != null) Post(alert);
                Refresh();
            }, m.Remote.Devices))
            {
                tunnel?.Dispose();
                Post(new MachineAlert { Key = "machine:" + m.Id, Title = MachinesText.L("Could not connect to {0}", m.DisplayName), Message = MachinesText.L("Quadrum did not start."), IsFailure = true });
            }
        }

        /// <param name="plainHost">The host without its port, for a computer saved with another protocol: its port is not Remote Desktop's.</param>
        private void ConnectRdp(Machine m, string plainHost = null)
        {
            if (m?.Remote == null) return;
            // Bring an already-open Quadrum or mstsc window to the front before opening a second session
            if (QuadrumLauncher.ShowSession(m.Id) || Remote.ShowConnection(m)) return;

            var gateway = Store.FindGateway(m.Remote.GatewayId);
            var (host, port) = plainHost != null ? (plainHost, 3389) : QuadrumLauncher.ParseHostPort(m.Remote.Address, m.Remote.Port, 3389);

            // 2567A: RDP behind an SSH jump host -> open a local loopback tunnel with Windows' own ssh.exe
            SshTunnel tunnel = null;
            if (gateway != null && gateway.IsSshJump && !string.IsNullOrWhiteSpace(host))
            {
                tunnel = SshTunnel.Open(host, port, gateway, out string tunErr);
                if (tunnel == null)
                {
                    Post(new MachineAlert { Key = "machine:" + m.Id, Title = MachinesText.L("Could not connect to {0}", m.DisplayName), Message = tunErr, IsFailure = true });
                    return;
                }
                host = "127.0.0.1";
                port = tunnel.LocalPort;
            }

            bool preferMstsc = plainHost == null && (string.Equals(m.Remote.OpenWith, ClientPrograms.RemoteDesktopConnection.Id, StringComparison.OrdinalIgnoreCase)
                || (string.IsNullOrEmpty(m.Remote.OpenWith)
                    && Store.Data.DefaultPrograms.TryGetValue("rdp", out string defProg)
                    && string.Equals(defProg, ClientPrograms.RemoteDesktopConnection.Id, StringComparison.OrdinalIgnoreCase)));

            string exe = preferMstsc ? null : QuadrumLauncher.FindExe();
            if (exe != null && string.IsNullOrWhiteSpace(m.Remote.RdpFile))
            {
                if (!string.IsNullOrWhiteSpace(host))
                {
                    string theme = QuadrumTheme?.Invoke();
                    if (QuadrumLauncher.StartRdpSession(
                        exe, m.Id, m.DisplayName, host, port, m.Remote.User, m.Remote.Devices, theme,
                        exitCode =>
                        {
                            tunnel?.Dispose();
                            var alert = QuadrumLauncher.ExitAlert(m, exitCode, () => Connect(m));
                            if (alert != null) Post(alert);
                            Refresh();
                        },
                        m.Remote.Screens,
                        gateway))
                    {
                        return;
                    }
                }
            }

            // MSJW fallback: when Spoke-Quadrum is absent (or for imported .rdp files), open Windows' mstsc.exe
            Remote.ConnectRdp(m.Remote, gateway, tunnel != null ? $"127.0.0.1:{tunnel.LocalPort}" : plainHost, tunnel == null ? null : tunnel.Dispose);
        }

        private void ConnectQuadrumHost(Machine m, bool woken)
        {
            if (m?.Remote == null) return;
            if (QuadrumLauncher.ShowSession(m.Id)) return;
            string exe = QuadrumLauncher.FindExe();
            if (exe == null)
            {
                Post(new MachineAlert
                {
                    Key = "quadrum:missing",
                    Title = MachinesText.L("Spoke-Quadrum is not installed"),
                    Message = MachinesText.L("Connecting to {0} needs Spoke-Quadrum.", m.DisplayName),
                    IsFailure = false,
                    GetPart = "quadrum",
                });
                return;
            }
            var (host, port) = QuadrumLauncher.ParseHostPort(m.Remote.Address, m.Remote.Port, 39481);
            if (string.IsNullOrWhiteSpace(host))
            {
                Post(new MachineAlert { Key = "machine:" + m.Id, Title = MachinesText.L("Could not connect to {0}", m.DisplayName), Message = MachinesText.L("No address is set for this computer."), IsFailure = true });
                return;
            }
            var gateway = Store.FindGateway(m.Remote.GatewayId);
            SshTunnel tunnel = null;
            if (gateway != null && gateway.IsSshJump)
            {
                tunnel = SshTunnel.Open(host, port, gateway, out string tunErr);
                if (tunnel == null)
                {
                    Post(new MachineAlert { Key = "machine:" + m.Id, Title = MachinesText.L("Could not connect to {0}", m.DisplayName), Message = tunErr, IsFailure = true });
                    return;
                }
                if (!QuadrumLauncher.AnswersThroughTunnel(tunnel.LocalPort))
                {
                    tunnel.Dispose();
                    ConnectRdp(m, host);
                    return;
                }
                host = "127.0.0.1";
                port = tunnel.LocalPort;
            }
            else
            {
                var answered = QuadrumLauncher.WhatAnswers(host, port);
                if (woken && !answered.quadrum && !answered.rdp)
                {
                    Post(new MachineAlert { Key = "wake:" + m.Id, Title = MachinesText.L("Waking {0}", m.DisplayName), Message = MachinesText.L("Connecting as soon as it answers."), IsFailure = false });
                    for (var until = DateTime.UtcNow.AddMinutes(1); !answered.quadrum && !answered.rdp && DateTime.UtcNow < until; answered = QuadrumLauncher.WhatAnswers(host, port))
                        Thread.Sleep(1000);
                    if (QuadrumLauncher.ShowSession(m.Id)) return;   // clicked again during the wait
                }
                // behind an RD Gateway, Remote Desktop's own port cannot be tried from here
                if (!answered.quadrum && (answered.rdp || gateway?.IsRdGateway == true))
                {
                    ConnectRdp(m, host);
                    return;
                }
                if (!answered.quadrum)
                {
                    Post(new MachineAlert
                    {
                        Key = "machine:" + m.Id,
                        Title = MachinesText.L("Could not connect to {0}", m.DisplayName),
                        Message = MachinesText.L("Neither Quadrum nor Remote Desktop answered at {0}. The computer may be off or asleep, or have neither turned on.", host),
                        IsFailure = true,
                        ActionText = MachinesText.L("Reconnect"),
                        Action = () => Connect(m),
                    });
                    return;
                }
            }
            string theme = QuadrumTheme?.Invoke();
            if (!QuadrumLauncher.StartQuadrumSession(exe, m.Id, m.DisplayName, host, port, m.Remote.Devices, theme, exitCode =>
            {
                tunnel?.Dispose();
                var alert = QuadrumLauncher.ExitAlert(m, exitCode, () => Connect(m));
                if (alert != null) Post(alert);
                Refresh();
            }, m.Remote.Screens))
            {
                tunnel?.Dispose();
                Post(new MachineAlert { Key = "machine:" + m.Id, Title = MachinesText.L("Could not connect to {0}", m.DisplayName), Message = MachinesText.L("Quadrum did not start."), IsFailure = true });
            }
        }

        /// <summary>2569A: sends Wake-on-LAN (local broadcast or via saved SSH relay) and posts a status alert.</summary>
        public void Wake(Machine m) => Task.Run(() =>
        {
            if (m?.Remote == null) return;
            var relay = Store.FindGateway(m.Remote.WakeRelayGatewayId);
            if (WakeOnLan.Wake(m.Remote, relay, out string err))
            {
                Post(new MachineAlert
                {
                    Key = "wake:" + m.Id,
                    Title = MachinesText.L("Waking {0}", m.DisplayName),
                    Message = relay != null
                        ? MachinesText.L("Wake-on-LAN packet sent via {0}.", relay.DisplayName)
                        : MachinesText.L("Wake-on-LAN packet sent on the local network."),
                    IsFailure = false,
                });
            }
            else
            {
                Post(new MachineAlert
                {
                    Key = "wake:" + m.Id,
                    Title = MachinesText.L("Could not wake {0}", m.DisplayName),
                    Message = err,
                    IsFailure = true,
                });
            }
        });

        /// <summary>2576A: opens Windows' Remote Desktop shadow mode to help the signed-in user.</summary>
        public void ShadowRdp(Machine m, int sessionId, bool control) => Task.Run(() =>
        {
            if (m?.Remote == null) return;
            try
            {
                Remote.ShadowRdp(m.Remote, sessionId, control);
            }
            catch (Exception ex)
            {
                Post(new MachineAlert
                {
                    Key = "machine:" + m.Id,
                    Title = MachinesText.L("Could not connect to {0}", m.DisplayName),
                    Message = ex.Message,
                    IsFailure = true,
                });
            }
        });

        // 2569A: wake before connecting when ticked, and passively learn a LAN computer's MAC from ARP when missing
        private bool MaybeWakeAndLearnMac(Machine m)
        {
            var pc = m?.Remote;
            if (pc == null) return false;
            bool woken = false;
            if (pc.WakeBeforeConnect && WakeOnLan.TryParseMac(pc.MacAddress, out _))
            {
                var relay = Store.FindGateway(pc.WakeRelayGatewayId);
                woken = WakeOnLan.Wake(pc, relay, out _);
                if (woken) Thread.Sleep(2000);
            }
            if (string.IsNullOrWhiteSpace(pc.MacAddress) && !string.IsNullOrWhiteSpace(pc.Address))
            {
                string pcId = pc.Id;
                string addr = pc.Address;
                Task.Run(() =>
                {
                    string mac = WakeOnLan.LearnMacFromArp(addr);
                    if (!string.IsNullOrWhiteSpace(mac))
                    {
                        Store.Update(d =>
                        {
                            var saved = d.Computers.FirstOrDefault(c => c.Id == pcId);
                            if (saved != null && string.IsNullOrWhiteSpace(saved.MacAddress))
                                saved.MacAddress = mac;
                        });
                    }
                });
            }
            return woken;
        }

        /// <summary>2641A: before a sign-out or shutdown, saves every running QEMU machine (in parallel), within
        /// <paramref name="limit"/>. Blocks; returns how many were saved and the names of those that were not.</summary>
        public (int saved, List<string> notSaved) SaveRunningQemuMachines(TimeSpan limit)
        {
            List<Machine> running;
            try { running = Qemu.ReadMachines(Store.QemuFolders(), Current.Qemu, false).Where(m => m.State == MachineState.Running || m.State == MachineState.Paused).ToList(); }
            catch { return (0, new List<string>()); }
            Store.Apply(running);
            var tasks = running.Select(m => (m, task: Task.Run(() => SaveQemu(m, limit)))).ToList();
            Task.WaitAll(tasks.Select(t => (Task)t.task).ToArray(), limit + TimeSpan.FromSeconds(30));
            var failed = tasks.Where(t => !t.task.IsCompleted || !t.task.Result).Select(t => t.m.DisplayName).ToList();
            return (tasks.Count - failed.Count, failed);
        }

        // titleFormat is one whole English sentence with {0} for the machine, so each language can place the name
        private void Report(Machine m, string titleFormat, string failure)
        {
            if (failure != null) Post(new MachineAlert { Key = "machine:" + m.Id, Title = MachinesText.L(titleFormat, m.DisplayName), Message = failure, IsFailure = true });
        }

        public void Dispose()
        {
            _timer?.Dispose();
            _timer = null;
        }
    }
}
