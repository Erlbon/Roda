using System;
using System.Collections.Generic;
using System.Linq;

namespace Roda.ActionCentre
{
    /// <summary>
    /// The alert store: active alerts (they stay until dismissed, 1762), the history, expiry, and do not disturb.
    /// No WPF in here; the clock is injectable so the tests need no waiting. Call it from one thread (the UI thread).
    /// </summary>
    public sealed class AlertCenter
    {
        private readonly Func<DateTime> _clock;
        private readonly int _historyLimit;
        private readonly List<Alert> _active = new List<Alert>();
        private readonly List<HistoryEntry> _history = new List<HistoryEntry>();
        private readonly HashSet<Guid> _seen = new HashSet<Guid>();
        private DndState _dnd;

        public AlertCenter(): this(null, 500) { }

        public AlertCenter(Func<DateTime> clock, int historyLimit)
        {
            _clock = clock ?? (() => DateTime.Now);
            _historyLimit = historyLimit;
        }

        /// <summary>Raised whenever the active list, the history or the do-not-disturb state changed.</summary>
        public event EventHandler Changed;

        /// <summary>Raised when an urgent alert should show as a small toast over a fullscreen app (1774).</summary>
        public event Action<Alert> ToastRequested;

        public DndState Dnd => _dnd;

        /// <summary>Newest first.</summary>
        public IReadOnlyList<Alert> Active => _active.OrderByDescending(a => a.Created).ToList();

        /// <summary>Alerts that are shown (not held back by do not disturb), newest first.</summary>
        public IReadOnlyList<Alert> Visible => Active.Where(a => !a.Held).ToList();

        public int HeldCount => _active.Count(a => a.Held);

        /// <summary>Newest first.</summary>
        public IReadOnlyList<HistoryEntry> History => _history.OrderByDescending(h => h.Ended).ToList();

        public Alert Post(Alert alert)
        {
            if (alert == null) throw new ArgumentNullException(nameof(alert));

            alert.Created = _clock();

            // Same key: the new alert replaces the old one (it was updated, not ended, so no history entry).
            if (!string.IsNullOrEmpty(alert.Key))
                _active.RemoveAll(a => a.Key == alert.Key);

            AlertDecision decision = DndPolicy.Decide(alert, _dnd);
            alert.Held = decision != AlertDecision.Show;
            _active.Add(alert);

            Changed?.Invoke(this, EventArgs.Empty);

            if (decision == AlertDecision.Toast)
                ToastRequested?.Invoke(alert);

            return alert;
        }

        public bool Dismiss(Guid id) => End(id, AlertEndReason.Dismissed);

        /// <summary>
        /// 8 Dec 2026: the active alert with this key ends because what it warned about is over (the clock is right again).
        /// False when there is none. It goes to the history like a dismissed one.
        /// </summary>
        public bool DismissKey(string key)
        {
            if (string.IsNullOrEmpty(key)) return false;
            Alert a = _active.FirstOrDefault(x => x.Key == key);
            return a != null && End(a.Id, AlertEndReason.Dismissed);
        }

        /// <summary>
        /// 6 Dec 2026 (1877B): the alert's own button. The alert is dismissed, then its action runs. False when the
        /// alert is gone or has no action.
        /// </summary>
        public bool RunAction(Guid id)
        {
            Alert alert = _active.FirstOrDefault(a => a.Id == id);
            if (alert?.Act == null) return false;
            End(id, AlertEndReason.Dismissed);
            alert.Act();
            return true;
        }

        /// <summary>11 Dec 2026 (2744A): the alert's second button ("Not now"), as RunAction.</summary>
        public bool RunSecond(Guid id)
        {
            Alert alert = _active.FirstOrDefault(a => a.Id == id);
            if (alert?.SecondAct == null) return false;
            End(id, AlertEndReason.Dismissed);
            alert.SecondAct();
            return true;
        }

        public void DismissAllVisible()
        {
            foreach (Alert a in _active.Where(x => !x.Held).ToList())
                MoveToHistory(a, AlertEndReason.Dismissed);
            Changed?.Invoke(this, EventArgs.Empty);
        }

        public void ClearHistory()
        {
            _history.Clear();
            Changed?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Moves alerts whose expiry time has passed to the history. Call it now and then (a timer).</summary>
        public int ExpireOld()
        {
            DateTime now = _clock();
            List<Alert> due = _active.Where(a => a.ExpiresAt.HasValue && a.ExpiresAt.Value <= now).ToList();
            foreach (Alert a in due)
                MoveToHistory(a, AlertEndReason.Expired);
            if (due.Count > 0)
                Changed?.Invoke(this, EventArgs.Empty);
            return due.Count;
        }

        public void SetManualDnd(bool on) => SetState(s => { s.Manual = on; return s; });
        public void SetFullscreen(bool on) => SetState(s => { s.Fullscreen = on; return s; });
        public void SetPresenting(bool on) => SetState(s => { s.Presenting = on; return s; });

        /// <summary>
        /// 3054A (14 Dec 2026): the mark for the arrow of the status panel's button. Alerts that came since the panel was
        /// last opened or closed, held ones too; red when one of them is urgent, blue otherwise.
        /// </summary>
        public AlertMark Mark
        {
            get
            {
                List<Alert> unseen = _active.Where(a => !_seen.Contains(a.Id)).ToList();
                if (unseen.Count == 0) return AlertMark.None;
                return unseen.Any(a => a.Urgency == AlertUrgency.Urgent) ? AlertMark.Urgent : AlertMark.Waiting;
            }
        }

        /// <summary>The panel was opened or closed: what is active now has been seen, and the mark goes away.</summary>
        public void MarkSeen()
        {
            AlertMark before = Mark;
            _seen.Clear();
            _seen.UnionWith(_active.Select(a => a.Id));
            if (before != AlertMark.None) Changed?.Invoke(this, EventArgs.Empty);
        }

        private void SetState(Func<DndState, DndState> change)
        {
            DndState next = change(_dnd);
            if (next.Manual == _dnd.Manual && next.Fullscreen == _dnd.Fullscreen && next.Presenting == _dnd.Presenting)
                return;
            _dnd = next;

            // Re-decide: alerts held back come out when do not disturb ends; a new rule may hold others.
            // No toast here: a toast is only for an alert that arrives while the rule is on.
            foreach (Alert a in _active)
                a.Held = DndPolicy.Decide(a, _dnd) != AlertDecision.Show;

            Changed?.Invoke(this, EventArgs.Empty);
        }

        private bool End(Guid id, AlertEndReason reason)
        {
            Alert a = _active.FirstOrDefault(x => x.Id == id);
            if (a == null) return false;
            MoveToHistory(a, reason);
            Changed?.Invoke(this, EventArgs.Empty);
            return true;
        }

        private void MoveToHistory(Alert a, AlertEndReason reason)
        {
            _active.Remove(a);
            _history.Add(new HistoryEntry { Alert = a, Ended = _clock(), Reason = reason });
            while (_history.Count > _historyLimit)
                _history.RemoveAt(0);
        }
    }
}
