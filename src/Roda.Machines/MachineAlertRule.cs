// Roda addition (7 Dec 2026, 1936B). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;

namespace Roda.Machines
{
    /// <summary>What an alert about a machine says. The host turns it into an action-centre alert.</summary>
    public sealed class MachineAlert
    {
        public string Key { get; set; }
        public string Title { get; set; }
        public string Message { get; set; }
        public bool IsFailure { get; set; }
        /// <summary>2628A (11 Dec 2026): a part the alert says is missing ("qemu", "quadrum"); the alert then carries
        /// "Get it...", which opens Roda's Spokes page at it. Null for none.</summary>
        public string GetPart { get; set; }

        /// <summary>Optional action button text for the status-panel alert (e.g. "Reconnect" on a dropped Quadrum
        /// session, 2560A / 1936B).</summary>
        public string ActionText { get; set; }

        /// <summary>Callback invoked when the user presses <see cref="ActionText"/>.</summary>
        public Action Action { get; set; }

        /// <summary>Optional second button text (e.g. "Sign out..." on an incoming RDP session, 2573A).</summary>
        public string SecondText { get; set; }

        /// <summary>Callback invoked when the user presses <see cref="SecondText"/>.</summary>
        public Action SecondAction { get; set; }

        /// <summary>When true, dismisses any active alert with <see cref="Key"/> instead of posting a new one.</summary>
        public bool Dismiss { get; set; }

        /// <summary>Informational live-status alert (blue in Action Centre rather than yellow/red).</summary>
        public bool IsInfo { get; set; }

        /// <summary>Urgent alert (breaks through manual DND and may toast over fullscreen, 2573A).</summary>
        public bool IsUrgent { get; set; }
    }

    /// <summary>1936B: alerts only for what was not done from Roda. A virtual machine that stopped or was saved while
    /// Roda had not asked for it gets an alert; one Roda stopped or saved gets none. WSL distributions stop by
    /// themselves seconds after their last terminal closes, so they never alert.</summary>
    public sealed class MachineAlertRule
    {
        /// <summary>How long a request from Roda explains a change.</summary>
        public static readonly TimeSpan RequestWindow = TimeSpan.FromMinutes(5);

        private readonly Dictionary<string, (MachineState target, DateTime at)> _requests = new Dictionary<string, (MachineState, DateTime)>();
        private readonly Dictionary<string, MachineState> _last = new Dictionary<string, MachineState>();

        /// <summary>Roda asked for this (Start = Running, Shut down and Turn off = Off, Save = Saved).</summary>
        public void NoteRequest(string machineId, MachineState target, DateTime now)
        {
            lock (_requests) _requests[machineId] = (target, now);
        }

        /// <summary>Compares a new reading with the last; returns the alerts to post. The first reading of a machine
        /// never alerts.</summary>
        public List<MachineAlert> Update(IEnumerable<Machine> machines, DateTime now)
        {
            var alerts = new List<MachineAlert>();
            lock (_requests)
                foreach (var m in machines)
                {
                    if (m.Kind != MachineKind.HyperV) continue;
                    bool known = _last.TryGetValue(m.Id, out var before);
                    _last[m.Id] = m.State;
                    if (!known || before == m.State) continue;

                    bool asked = _requests.TryGetValue(m.Id, out var req) && now - req.at <= RequestWindow;
                    bool wasUp = before == MachineState.Running || before == MachineState.Paused || before == MachineState.Stopping || before == MachineState.Saving;

                    if (m.State == MachineState.Off && before == MachineState.Starting && !asked)
                    {
                        alerts.Add(new MachineAlert { Key = "machine:" + m.Id, Title = MachinesText.L("{0} did not start", m.DisplayName), Message = MachinesText.L("It went from starting to off without a request from Roda."), IsFailure = true });
                    }
                    else if (m.State == MachineState.Off && wasUp && !asked)
                    {
                        alerts.Add(new MachineAlert { Key = "machine:" + m.Id, Title = MachinesText.L("{0} stopped", m.DisplayName), Message = MachinesText.L("It stopped without a request from Roda (shut down inside, or by another program).") });
                    }
                    else if (m.State == MachineState.Saved && wasUp && !asked)
                    {
                        alerts.Add(new MachineAlert { Key = "machine:" + m.Id, Title = MachinesText.L("{0} was saved", m.DisplayName), Message = MachinesText.L("It was saved without a request from Roda (Windows or another program saved it).") });
                    }

                    // Live test, 7 Dec 2026: a Save from Roda gave "saved without a request", because a reading of Off on
                    // the way dropped the request. A request now ends only when its own target is reached (or its window
                    // runs out), so a passing state never loses it.
                    if (asked && m.State == req.target) _requests.Remove(m.Id);
                }
            return alerts;
        }

        /// <summary>A start Roda asked for failed; the reason is Hyper-V's own text.</summary>
        public static MachineAlert StartFailed(Machine m, string reason) => new MachineAlert
        {
            Key = "machine:" + m.Id,
            Title = MachinesText.L("{0} did not start", m.DisplayName),
            Message = string.IsNullOrWhiteSpace(reason) ? MachinesText.L("Hyper-V gave no reason.") : reason,
            IsFailure = true,
        };
    }
}
