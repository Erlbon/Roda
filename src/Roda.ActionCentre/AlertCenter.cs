using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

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
        private string _errorFile;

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

        /// <summary>4262A: the alerts that wait for an answer, held ones too, the one that has waited longest first.</summary>
        public IReadOnlyList<Alert> Waiting => _active.Where(a => a.WaitingSince != null).OrderBy(a => a.WaitingSince).ToList();

        public int HeldCount => _active.Count(a => a.Held);

        /// <summary>Newest first.</summary>
        public IReadOnlyList<HistoryEntry> History => _history.OrderByDescending(h => h.Ended).ToList();

        public Alert Post(Alert alert)
        {
            if (alert == null) throw new ArgumentNullException(nameof(alert));

            if (alert.Created == default) alert.Created = _clock();

            // Same key: the new alert replaces the old one (it was updated, not ended, so no history entry).
            if (!string.IsNullOrEmpty(alert.Key))
                _active.RemoveAll(a => a.Key == alert.Key);

            AlertDecision decision = DndPolicy.Decide(alert, _dnd);
            alert.Held = DndPolicy.Holds(decision);
            _active.Add(alert);
            if (IsErrorAlert(alert)) SaveErrorAlerts();

            Changed?.Invoke(this, EventArgs.Empty);

            if (!alert.NeverToast && (decision == AlertDecision.Toast || decision == AlertDecision.ShowAndToast))
                ToastRequested?.Invoke(alert);

            return alert;
        }

        /// <summary>16 Dec 2026 (3270A): raised when an alert leaves the active list, dismissed or expired.</summary>
        public event Action<Alert, AlertEndReason> Ended;

        /// <summary>16 Dec 2026 (3274B): puts an alert that ended in an earlier run back into the history.</summary>
        public void RestoreHistory(Alert alert, DateTime ended)
        {
            _history.Add(new HistoryEntry { Alert = alert, Ended = ended, Reason = AlertEndReason.Dismissed });
            while (_history.Count > _historyLimit)
                _history.RemoveAt(0);
            Changed?.Invoke(this, EventArgs.Empty);
        }

        public bool Dismiss(Guid id) => End(id, AlertEndReason.Dismissed);

        /// <summary>The panel shows active alerts of one group, day and held state as a single row; dismissing the row ends them all.</summary>
        public void DismissBundle(Guid id)
        {
            Alert a = _active.FirstOrDefault(x => x.Id == id);
            if (a == null) return;
            if (string.IsNullOrEmpty(a.Group)) { End(id, AlertEndReason.Dismissed); return; }
            foreach (Alert same in _active.Where(x => x.Group == a.Group && x.Held == a.Held && x.Created.Date == a.Created.Date).ToList())
                MoveToHistory(same, AlertEndReason.Dismissed);
            Changed?.Invoke(this, EventArgs.Empty);
        }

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
        /// The active alert with this key says something else from now on. It is not news: it keeps its time and place, stays
        /// seen and as the reader folded it, and no toast comes. Nothing happens when it has been dismissed.
        /// </summary>
        public void Reword(string key, string title, string message)
        {
            Alert a = _active.FirstOrDefault(x => x.Key == key);
            if (a == null) return;
            a.Title = title;
            a.Message = message;
            Changed?.Invoke(this, EventArgs.Empty);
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
            foreach (Alert a in _active.Where(x => !x.Held && x.WaitingSince == null).ToList())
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
        public void SetFullAlert(bool on) => SetState(s => { s.Full = on; return s; });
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
            SaveErrorAlerts();
            if (before != AlertMark.None) Changed?.Invoke(this, EventArgs.Empty);
        }

        private const int MaxStoredErrors = 20;
        private const long MaxErrorFileBytes = 64 * 1024;

        private sealed class StoredError
        {
            public string Key { get; set; }
            public string Title { get; set; }
            public string Message { get; set; }
            public AlertColour Colour { get; set; }
            public AlertUrgency Urgency { get; set; }
            public DateTime Created { get; set; }
        }

        private static readonly JsonSerializerOptions ErrorJson =
            new JsonSerializerOptions { Converters = { new JsonStringEnumConverter() } };

        private static bool IsErrorAlert(Alert a) => a.Key != null && a.Key.StartsWith(ErrorReport.AlertKey + ":", StringComparison.Ordinal);

        /// <summary>
        /// 2837 (G4): Roda's own error alerts the user has not seen yet are kept in this file as they are posted, so the next
        /// copy of Roda (after a restart) tells them again. This reads the file once and puts its alerts back; they get
        /// <paramref name="showWhatHappened"/> as their button (the log folder: the details of an earlier copy's error are
        /// not kept). The file is only a note: one that is missing, too big or unreadable is ignored, never a reason to stop.
        /// </summary>
        public void PersistErrorAlerts(string file, Action showWhatHappened)
        {
            _errorFile = file;
            try
            {
                var info = new FileInfo(file);
                if (!info.Exists || info.Length > MaxErrorFileBytes) return;
                List<StoredError> stored = JsonSerializer.Deserialize<List<StoredError>>(File.ReadAllText(file), ErrorJson);
                foreach (StoredError s in (stored ?? new List<StoredError>()).Take(MaxStoredErrors))
                {
                    if (string.IsNullOrEmpty(s.Title) || string.IsNullOrEmpty(s.Key)) continue;
                    var alert = new Alert
                    {
                        Key = s.Key, Source = "Roda", Title = s.Title, Message = s.Message, Colour = s.Colour, Urgency = s.Urgency,
                        ActionText = "Show what happened", Act = showWhatHappened
                    };
                    alert.Created = s.Created;
                    alert.Held = DndPolicy.Holds(DndPolicy.Decide(alert, _dnd));
                    _active.RemoveAll(a => a.Key == alert.Key);
                    _active.Add(alert);
                }
                Changed?.Invoke(this, EventArgs.Empty);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is JsonException)
            {
                ManagedShell.Common.Logging.ShellLogger.Warning("The kept error alerts could not be read: " + ex.Message);
            }
        }

        private void SaveErrorAlerts()
        {
            if (_errorFile == null) return;
            try
            {
                List<StoredError> unseen = _active.Where(a => IsErrorAlert(a) && !_seen.Contains(a.Id))
                    .OrderBy(a => a.Created).TakeLast(MaxStoredErrors)
                    .Select(a => new StoredError
                    {
                        Key = ErrorReport.HideAccount(a.Key), Title = ErrorReport.HideAccount(a.Title), Message = ErrorReport.HideAccount(a.Message),
                        Colour = a.Colour, Urgency = a.Urgency, Created = a.Created
                    }).ToList();
                if (unseen.Count == 0)
                {
                    File.Delete(_errorFile);
                    return;
                }
                Directory.CreateDirectory(Path.GetDirectoryName(_errorFile));
                File.WriteAllText(_errorFile, JsonSerializer.Serialize(unseen, ErrorJson));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // Posting an error alert is itself the error path: a file that cannot be written must not fail it.
                ManagedShell.Common.Logging.ShellLogger.Warning("The error alerts could not be kept for a restart: " + ex.Message);
            }
        }

        private void SetState(Func<DndState, DndState> change)
        {
            DndState next = change(_dnd);
            if (next.Manual == _dnd.Manual && next.Fullscreen == _dnd.Fullscreen && next.Presenting == _dnd.Presenting && next.Full == _dnd.Full)
                return;
            _dnd = next;

            // Re-decide: alerts held back come out when do not disturb ends; a new rule may hold others.
            // No toast here: a toast is only for an alert that arrives while the rule is on.
            foreach (Alert a in _active)
                a.Held = DndPolicy.Holds(DndPolicy.Decide(a, _dnd));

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
            HistoryEntry same = string.IsNullOrEmpty(a.Group) ? null : _history.LastOrDefault(h => h.Alert.Group == a.Group && h.Alert.Created.Date == a.Created.Date);
            if (same != null)
            {
                _history.Remove(same);
                _history.Add(new HistoryEntry { Alert = a, Ended = _clock(), Reason = reason, Count = same.Count + 1 });
            }
            else
                _history.Add(new HistoryEntry { Alert = a, Ended = _clock(), Reason = reason });
            if (IsErrorAlert(a)) SaveErrorAlerts();
            while (_history.Count > _historyLimit)
                _history.RemoveAt(0);
            Ended?.Invoke(a, reason);
        }
    }
}
