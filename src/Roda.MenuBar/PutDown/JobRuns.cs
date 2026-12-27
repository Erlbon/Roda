// Roda addition (new file, 25 Dec 2026, card 4253A). Licensed under the Apache License 2.0, like the rest of this tree.
// Putting a job down and picking it up, step by step; the window (PutDownWindow) calls Step until nothing is waited for.
// The record is on disk, and read back, before any window is asked to close. It loses an item only when that item's window is
// there again, or when the person says so, so whatever goes wrong on the way, picking it up again goes on from there.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ManagedShell.Common.Logging;

namespace Roda.MenuBar.PutDown
{
    /// <summary>A line of the list. The texts are in English; <see cref="Good"/> is false where something needs a look.</summary>
    public sealed record JobLine(string Name, string ProgramName, string About, string State, string Note, bool Good);

    public sealed class PutDownRun
    {
        private const string NotAsked = "not asked yet", Asked = "asked to close", Closed = "closed", StaysOpen = "stays open", StillOpen = "still open", GoesOn = "still runs";

        private readonly IJobWindows _windows;
        private readonly JobStore _store;
        private readonly Job _job;
        private readonly List<PlannedWindow> _plan;
        private readonly Dictionary<PlannedWindow, (string State, string Note)> _states = new Dictionary<PlannedWindow, (string, string)>();

        public PutDownRun(IJobWindows windows, JobStore store, string name, DateTime now, List<PlannedWindow> plan)
        {
            _windows = windows;
            _store = store;
            _plan = plan;
            _job = new Job { Id = Guid.NewGuid(), Name = name, PutDown = now, Items = ToKeep(plan) };
        }

        /// <summary>What is written down: nothing of a window that stays open.</summary>
        public static List<JobItem> ToKeep(IEnumerable<PlannedWindow> plan) => plan.Where(p => p.StaysOpen == null).SelectMany(p => p.Items)
            .DistinctBy(i => i.Kind == JobKind.File ? $"{i.Program}|{i.Path}" : $"{i.Window}|{i.Path}").ToList();   // a file in two windows opens once

        /// <summary>The list before anything is asked to close.</summary>
        public static List<JobLine> Lines(IEnumerable<PlannedWindow> plan) => plan.SelectMany(p =>
            p.StaysOpen != null || p.Items.Count == 0
                ? new[] { new JobLine(p.Window.ProgramName, "", p.Window.Title, p.StaysOpen != null ? StaysOpen : "closes, and does not come back", p.StaysOpen, false) }
                : p.Items.Select(i => i.Kind == JobKind.Program
                    ? new JobLine(i.Name, "", p.Window.Title, "opens the program, without its file", null, false)
                    : new JobLine(i.Name, i.ProgramName, i.Path, "comes back", p.Items.Count > 1 ? "This tab comes back as a window of its own." : null, true))).ToList();

        /// <summary>Whether two readings say the same: the same windows, and the same comes back.</summary>
        public static bool Same(IEnumerable<PlannedWindow> one, IEnumerable<PlannedWindow> other)
        {
            static IEnumerable<string> Said(IEnumerable<PlannedWindow> plan) => plan.Select(p => $"{p.Window.Mark} {p.StaysOpen}|" + string.Join("|", p.Items.Select(i => $"{i.Kind} {i.Path}"))).Order();
            return Said(one).SequenceEqual(Said(other));
        }

        /// <summary>Writes the record, then asks the first window of each program. Throws, with nothing asked, when the record cannot
        /// be written.</summary>
        public void Begin()
        {
            _store.Write(_job);
            foreach (PlannedWindow p in _plan) _states[p] = p.StaysOpen != null ? (StaysOpen, p.StaysOpen) : (NotAsked, null);
            AskNext();
        }

        /// <summary>One window of a program at a time: with several asked at once, its questions could come on top of each other.</summary>
        private void AskNext()
        {
            foreach (IGrouping<string, PlannedWindow> program in Waiting.GroupBy(p => p.Window.Owner).Where(g => g.All(p => _states[p].State == NotAsked)).ToList())
                foreach (PlannedWindow p in program)
                {
                    if (!_windows.IsOpen(p.Window.Mark))
                    {
                        SetClosed(p);
                        continue;
                    }
                    _states[p] = _windows.Ask(p.Window.Mark) is string why ? (StaysOpen, why) : (Asked, null);
                    if (_states[p].State == Asked) break;
                }
        }

        private void SetClosed(PlannedWindow p)
        {
            _states[p] = (Closed, null);
            foreach (JobItem i in p.Items) i.Down = true;
        }

        private IEnumerable<PlannedWindow> Waiting => _plan.Where(p => _states[p].State is NotAsked or Asked);

        /// <summary>Looks which windows are gone, and asks the next ones; true when none is waited for any more.</summary>
        public bool Step()
        {
            if (SetGone()) Record.Keep(() => _store.Write(_job));
            AskNext();
            if (Waiting.Any()) return false;
            Finish();
            return true;
        }

        private bool SetGone()
        {
            List<PlannedWindow> gone = Waiting.Where(p => !_windows.IsOpen(p.Window.Mark)).ToList();
            foreach (PlannedWindow p in gone) SetClosed(p);
            return gone.Count > 0;
        }

        /// <summary>The person waits no longer: no other window is asked. What was asked stays in the record as not closed: it can still close, a moment later or
        /// when its question is answered, and is then not lost. Picking up leaves it alone while it is open.</summary>
        public void LeaveRest()
        {
            SetGone();
            foreach (PlannedWindow p in Waiting.ToList())
                _states[p] = _states[p].State == Asked ? (StillOpen, "If it closes later, the job brings it back all the same.") : (StaysOpen, "It was not asked to close.");
            Finish();
        }

        private void Finish()
        {
            foreach (PlannedWindow p in _plan.Where(p => _states[p].State == Closed && _windows.IsHidden(p.Window.Mark)))
                _states[p] = (GoesOn, "Its window is gone, but the program goes on. Picking up starts it again, and most such programs then show their window.");
            var notAsked = _plan.Where(p => _states[p].State == StaysOpen).Select(p => p.Window.Mark).ToHashSet();
            _job.Items.RemoveAll(i => notAsked.Contains(i.Window));
            Record.Keep(() => { if (_job.Items.Count == 0) _store.Delete(_job); else _store.Write(_job); });
        }

        /// <summary>What came of it, in English.</summary>
        public string Outcome => !_job.Items.Any(i => i.Down) ? "Nothing is put down yet."
            : Now.All(l => l.Good) ? "The job is put down." : "The job is put down, but not all of it. The list says what is still open or runs.";

        public List<JobLine> Now => _plan.SelectMany(p => Lines(new[] { p }).Select(l => l with { State = _states[p].State, Note = _states[p].Note, Good = _states[p].State is NotAsked or Asked or Closed })).ToList();
    }

    public sealed class PickUpRun
    {
        private const string Opening = "opening", Back = "back", WasOpen = "was open already", NotBack = "did not come back";

        private readonly IJobWindows _windows;
        private readonly JobStore _store;
        private readonly Job _job;
        private readonly List<JobItem> _items;
        // by place in _items: two windows with the same folder are two items that look the same
        private readonly (string State, string Note)[] _states;
        private readonly HashSet<string> _taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private Dictionary<WindowMark, JobWindow> _before;
        private HashSet<string> _seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public PickUpRun(IJobWindows windows, JobStore store, Job job)
        {
            _windows = windows;
            _store = store;
            _job = job;
            _items = job.Items.OrderBy(i => i.Kind == JobKind.Program).ToList();   // a program alone takes only a window no file has claimed
            _states = new (string, string)[_items.Count];
        }

        /// <summary>Looks what is open already, and starts the rest.</summary>
        public void Begin()
        {
            List<JobWindow> open = _windows.Open();
            _before = open.ToDictionary(w => w.Mark);
            List<PlannedWindow> known = _windows.Plan(open.Where(w => _items.Any(i => WindowRules.SameProgram(w, i))));
            for (int n = 0; n < _items.Count; n++)
            {
                JobItem item = _items[n];
                // it was asked to close and did not
                JobWindow there = (item.Down ? null : open.FirstOrDefault(w => w.Mark == item.Window && WindowRules.Shows(w, item) && IsFree(w, item)))
                    ?? known.FirstOrDefault(p => (item.Kind == JobKind.Program || p.Items.Any(i => i.Kind == item.Kind && string.Equals(i.Path, item.Path, StringComparison.OrdinalIgnoreCase)))
                        && WindowRules.SameProgram(p.Window, item) && IsFree(p.Window, item))?.Window;
                if (there == null) continue;
                // without a file nothing tells the job's window from one the person opened
                bool ours = item.Path != null && item.OpenBefore?.Contains(there.Mark) == false;
                if (ours) _windows.Place(there.Mark, item.Place);
                Settle(n, there.Mark, ours ? Back : WasOpen);
            }
            if (_job.Items.Count == 0) return;
            foreach (JobItem item in _job.Items) item.OpenBefore = open.Where(w => WindowRules.SameProgram(w, item)).Select(w => w.Mark).ToList();
            Record.Keep(() => _store.Write(_job));
            for (int n = 0; n < _items.Count; n++)
                if (_states[n].State == null) _states[n] = _windows.Start(_items[n]) is string why ? (NotBack, why) : (Opening, null);
        }

        private static string Key(WindowMark w, JobItem item) => $"{w.Handle}|{item.Path}";

        /// <summary>A window counts for one item; an Explorer window for each folder it shows in a tab.</summary>
        private bool IsFree(JobWindow w, JobItem item) =>
            w.IsExplorer ? !_taken.Contains(Key(w.Mark, item)) : !_taken.Any(t => t.StartsWith($"{w.Mark.Handle}|", StringComparison.Ordinal));

        private void Settle(int n, WindowMark window, string state)
        {
            _states[n] = (state, null);
            _taken.Add(Key(window, _items[n]));
            _job.Items.Remove(_items[n]);
            Record.Keep(() => { if (_job.Items.Count == 0) _store.Delete(_job); else _store.Write(_job); });
        }

        /// <summary>Looks for the windows of what was started; true when none is waited for any more. A window counts when it is
        /// seen twice, since a program can show a first picture of itself and take it away.</summary>
        public bool Step()
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<JobWindow> open = _windows.Open();
            for (int n = 0; n < _items.Count; n++)
            {
                if (_states[n].State != Opening) continue;
                JobItem item = _items[n];
                if (item.Kind == JobKind.Program && IsOpeningAFileWith(item)) continue;
                List<JobWindow> windows = open.Where(w => Appeared(w, item) && IsFree(w, item)).ToList();
                // a title does not say which of two files of one name it is: they count together, or not at all
                if (windows.Count == 0 || item.Kind == JobKind.File && windows.Count < OpeningLike(item)) continue;
                JobWindow window = windows[0];
                seen.Add(Key(window.Mark, item));
                if (!_seen.Contains(Key(window.Mark, item))) continue;
                if (!_before.ContainsKey(window.Mark)) _windows.Place(window.Mark, item.Place);
                Settle(n, window.Mark, Back);
            }
            _seen = seen;
            return !IsWaiting;
        }

        private bool IsWaiting => _states.Any(s => s.State == Opening);

        private int OpeningLike(JobItem item) => _items.Where((other, n) => _states[n].State == Opening && other.Kind == JobKind.File
            && other.Name.Equals(item.Name, StringComparison.OrdinalIgnoreCase) && Path.GetFileName(other.Program).Equals(Path.GetFileName(item.Program), StringComparison.OrdinalIgnoreCase)).Count();

        // its window can have only the program's name at first
        private bool IsOpeningAFileWith(JobItem item) =>
            _items.Where((other, n) => _states[n].State == Opening && other.Kind != JobKind.Program && Path.GetFileName(other.Program) == Path.GetFileName(item.Program)).Any();

        /// <summary>A new window with the item, or one that was there and shows it now, in a tab.</summary>
        private bool Appeared(JobWindow w, JobItem item)
        {
            if (_before.TryGetValue(w.Mark, out JobWindow old)) return item.Kind != JobKind.Program && WindowRules.Shows(w, item) && !WindowRules.Shows(old, item);
            // which folder a new Dossier window is in is not always known
            return WindowRules.Shows(w, item) || item.Kind == JobKind.Folder && WindowRules.SameProgram(w, item) && w.IsFolderWindow && !w.IsExplorer && w.Folders.Count == 0;
        }

        /// <summary>The person waits no longer.</summary>
        public void Stop()
        {
            for (int n = 0; n < _states.Length; n++)
                if (_states[n].State == Opening) _states[n] = (NotBack, "Its window was not seen.");
        }

        /// <summary>The person gives up what did not come back.</summary>
        public void Remove() => Record.Keep(() => _store.Delete(_job));

        /// <summary>How many things are still in the job.</summary>
        public int Left => _job.Items.Count;

        public List<JobLine> Now => _items.Select((i, n) => new JobLine(i.Name, i.Path == null ? "" : i.ProgramName, i.Path ?? "", _states[n].State ?? Opening, _states[n].Note, _states[n].State != NotBack)).ToList();
    }

    internal static class Record
    {
        /// <summary>A write that fails leaves the record as it was, which holds more than it should and never less: what is open
        /// already is not opened again.</summary>
        public static void Keep(Action write)
        {
            try { write(); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { ShellLogger.Warning("Put down: the record could not be brought up to date: " + ex.GetType().Name); }
        }
    }
}
