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

        public IEnumerable<Machine> All =>
            VirtualMachines.Concat(Sandbox != null ? new[] { Sandbox } : Array.Empty<Machine>()).Concat(Wsl).Concat(Remote);

        public bool IsEmpty => HyperV == HyperVAvailability.NotInstalled && VirtualMachines.Count == 0 && Wsl.Count == 0 && Sandbox == null && Remote.Count == 0;
    }

    /// <summary>Reads the machines in the background, keeps the last reading, carries out the menu's actions and
    /// posts 1936B alerts through <see cref="Alert"/>. Reading never changes a machine.</summary>
    public sealed class MachinesService : IDisposable
    {
        private readonly MachineAlertRule _alertRule = new MachineAlertRule();
        private readonly Dictionary<string, (MachineState state, DateTime until)> _pending = new Dictionary<string, (MachineState, DateTime)>();
        private readonly object _lock = new object();
        private Timer _timer;
        private int _refreshing;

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

        /// <summary>Starts the background reading: every <paramref name="period"/>, for the alerts.</summary>
        public void Start(TimeSpan period)
        {
            // the first reading is full; then only Hyper-V's states, and only where Hyper-V can be read: WSL and the
            // sandbox are read when the menu opens (no wsl.exe every few seconds)
            _timer ??= new Timer(_ => { if (_fullDone) { if (Current.HyperV == HyperVAvailability.Ready) Task.Run(() => RefreshNow(false)); } else Refresh(); }, null, TimeSpan.Zero, period);
        }

        private volatile bool _fullDone;

        /// <summary>Reads everything again now, in the background. Overlapping calls are dropped.</summary>
        public void Refresh() => Task.Run(() => RefreshNow(true));

        public void RefreshNow(bool full)
        {
            if (Interlocked.Exchange(ref _refreshing, 1) == 1) return;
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
                    _fullDone = true;
                }
                else
                {
                    snap.Wsl = old.Wsl;
                    snap.Sandbox = old.Sandbox;
                }
                snap.Remote = Store.RemoteMachines();
                try { Remote.MarkOpenConnections(snap.Remote); } catch { }
                Store.Apply(snap.All);
                ApplyPending(snap);

                Current = snap;
                foreach (var alert in _alertRule.Update(snap.VirtualMachines, DateTime.Now)) Alert?.Invoke(alert);
                Updated?.Invoke(this, EventArgs.Empty);
            }
            finally
            {
                Interlocked.Exchange(ref _refreshing, 0);
            }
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
                    if (DateTime.Now > p.until || m.State == MachineState.Running || m.Kind == MachineKind.HyperV) { _pending.Remove(m.Id); continue; }
                    m.State = p.state;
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

        /// <summary>1931A: a plain click. Connects, starting the machine first if it is off or saved.</summary>
        public void Connect(Machine m) => Task.Run(() =>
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
                    default:
                        // a Remote Desktop window that is open already comes to the front: a second mstsc to the
                        // same computer would take over the session and close the first window
                        if (!Remote.ShowConnection(m)) Remote.Connect(m.Remote);
                        break;
                }
            }
            catch (Exception ex)
            {
                Post(new MachineAlert { Key = "machine:" + m.Id, Title = MachinesText.L("Could not connect to {0}", m.DisplayName), Message = ex.Message, IsFailure = true });
            }
            Refresh();
        });

        /// <summary>Start without connecting (the submenu's Start).</summary>
        public void StartOnly(Machine m) => Task.Run(() =>
        {
            if (m.Kind == MachineKind.HyperV) StartHyperV(m);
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
                    Wsl.Stop(m);
                    break;
                case MachineKind.Sandbox:
                    lock (_lock) _pending.Remove(m.Id);
                    foreach (var id in Sandbox.RunningIds()) Sandbox.Stop(id);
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
                    Wsl.Stop(m);
                    break;
                case MachineKind.Sandbox:
                    foreach (var id in Sandbox.RunningIds()) Sandbox.Stop(id);
                    break;
            }
            Refresh();
        });

        public void Save(Machine m) => Task.Run(() =>
        {
            _alertRule.NoteRequest(m.Id, MachineState.Saved, DateTime.Now);
            Report(m, "Could not save {0}", HyperV.RequestState(m, HyperVStates.RequestSave, reason => Report(m, "Could not save {0}", reason)));
            Refresh();
        });

        /// <summary>Turn off: the menu asks first (1933A); this does it.</summary>
        public void TurnOff(Machine m) => Task.Run(() =>
        {
            _alertRule.NoteRequest(m.Id, MachineState.Off, DateTime.Now);
            Report(m, "Could not turn off {0}", HyperV.RequestState(m, HyperVStates.RequestTurnOff));
            Refresh();
        });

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
