using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Roda.Clock
{
    /// <summary>One task of the status panel's task list (2549B-2552B, 9 Dec 2026): a checklist line of tasks.md.</summary>
    public sealed class ClockTask
    {
        public string Text { get; internal set; } = "";
        /// <summary>The day it is due; no time of day (2552B).</summary>
        public DateTime? Due { get; internal set; }
        public bool Done { get; internal set; }
        /// <summary>The day it was ticked off.</summary>
        public DateTime? DoneOn { get; internal set; }
        /// <summary>The line as the file had it; null once the task was changed here, so it is written anew.</summary>
        internal string Raw;
    }

    /// <summary>How a task stands on a given day.</summary>
    public enum TaskDue { None, Late, Today, Later, Done }

    /// <summary>The tasks of tasks.md (2550A): one Markdown checklist line per task,
    /// "- [ ] text  due:2026-12-11" or "- [x] text  done:2026-12-08". Every other line (a heading, a note, an empty
    /// line) is kept where it is and written back as it was; so is a task line nobody changed.</summary>
    public sealed class TaskList
    {
        private static readonly CultureInfo En = CultureInfo.InvariantCulture;
        private const string DayFormat = "yyyy-MM-dd";

        private static readonly Regex LineRx = new Regex(@"^\s*[-*+]\s+\[(?<c>[ xX])\]\s+(?<rest>.*)$", RegexOptions.CultureInvariant);
        private static readonly Regex DateRx = new Regex(@"(?<=^|\s)(?<k>due|done):(?<d>\d{4}-\d{2}-\d{2})(?=\s|$)", RegexOptions.CultureInvariant);

        // a line is a string (kept as it is) or a ClockTask
        private readonly List<object> _lines = new List<object>();
        private string _newline = Environment.NewLine;
        private bool _endsWithNewline = true;

        public static TaskList Parse(string text)
        {
            var list = new TaskList();
            if (string.IsNullOrEmpty(text)) return list;
            list._newline = text.Contains("\r\n") ? "\r\n" : text.Contains("\n") ? "\n" : Environment.NewLine;
            string[] lines = text.Split('\n');
            list._endsWithNewline = lines[lines.Length - 1].Length == 0;
            int count = list._endsWithNewline ? lines.Length - 1 : lines.Length;
            for (int i = 0; i < count; i++)
            {
                string line = lines[i].TrimEnd('\r');
                ClockTask task = ParseLine(line);
                list._lines.Add(task ?? (object)line);
            }
            return list;
        }

        /// <summary>A checklist line as a task, or null for any other line.</summary>
        public static ClockTask ParseLine(string line)
        {
            Match m = LineRx.Match(line ?? "");
            if (!m.Success) return null;
            var task = new ClockTask { Done = m.Groups["c"].Value != " ", Raw = line };
            // "due:" and "done:" with a real date are taken out of the text; anything else stays in it
            string rest = DateRx.Replace(m.Groups["rest"].Value, d =>
            {
                if (!DateTime.TryParseExact(d.Groups["d"].Value, DayFormat, En, DateTimeStyles.None, out DateTime day)) return d.Value;
                if (d.Groups["k"].Value == "due") task.Due = day; else task.DoneOn = day;
                return "";
            });
            task.Text = Regex.Replace(rest, @"\s+", " ").Trim();
            return task.Text.Length == 0 ? null : task;
        }

        /// <summary>The task as its line in the file.</summary>
        public static string LineOf(ClockTask task)
        {
            var sb = new StringBuilder(task.Done ? "- [x] " : "- [ ] ").Append(task.Text);
            if (task.Due != null) sb.Append("  due:").Append(task.Due.Value.ToString(DayFormat, En));
            if (task.Done && task.DoneOn != null) sb.Append("  done:").Append(task.DoneOn.Value.ToString(DayFormat, En));
            return sb.ToString();
        }

        /// <summary>The whole file again: untouched lines as they were, changed and new tasks as fresh lines.</summary>
        public string ToText()
        {
            var sb = new StringBuilder();
            for (int i = 0; i < _lines.Count; i++)
            {
                sb.Append(_lines[i] is ClockTask t ? t.Raw ?? LineOf(t) : (string)_lines[i]);
                if (i < _lines.Count - 1 || _endsWithNewline) sb.Append(_newline);
            }
            return sb.ToString();
        }

        /// <summary>The tasks in the file's order.</summary>
        public IReadOnlyList<ClockTask> Tasks => _lines.OfType<ClockTask>().ToList();

        /// <summary>The order shown (2549, 2552B): late (the longest late first), due today, dated (the nearest first),
        /// the rest, and the done ones last (the latest done first). Within a group the file's order holds.</summary>
        public IReadOnlyList<ClockTask> Ordered(DateTime today)
        {
            today = today.Date;
            return Tasks
                .Select((t, i) => (Task: t, Index: i))
                .OrderBy(x => Rank(x.Task, today))
                .ThenBy(x => x.Task.Done ? -(x.Task.DoneOn ?? DateTime.MinValue).Ticks : (x.Task.Due ?? DateTime.MaxValue).Ticks)
                .ThenBy(x => x.Index)
                .Select(x => x.Task).ToList();
        }

        private static int Rank(ClockTask t, DateTime today)
        {
            switch (ClockTasks.State(t, today))
            {
                case TaskDue.Late: return 0;
                case TaskDue.Today: return 1;
                case TaskDue.Later: return 2;
                case TaskDue.None: return 3;
                default: return 4;
            }
        }

        /// <summary>A new task: after the last open task, so the done ones stay at the end of the file.</summary>
        public ClockTask Add(string text, DateTime? due)
        {
            text = Clean(text);
            if (text.Length == 0) return null;
            var task = new ClockTask { Text = text, Due = due?.Date };
            int lastOpen = _lines.FindLastIndex(l => l is ClockTask t && !t.Done);
            int firstTask = _lines.FindIndex(l => l is ClockTask);
            if (lastOpen >= 0) _lines.Insert(lastOpen + 1, task);
            else if (firstTask >= 0) _lines.Insert(firstTask, task);   // only done tasks: before them
            else _lines.Add(task);
            return task;
        }

        /// <summary>Ticks a task off (with the day) or on again.</summary>
        public bool SetDone(ClockTask task, bool done, DateTime today)
        {
            task = Find(task);
            if (task == null || task.Done == done) return false;
            task.Done = done;
            task.DoneOn = done ? today.Date : (DateTime?)null;
            task.Raw = null;
            return true;
        }

        /// <summary>New words and a new due day for a task.</summary>
        public bool Edit(ClockTask task, string text, DateTime? due)
        {
            task = Find(task);
            text = Clean(text);
            if (task == null || text.Length == 0) return false;
            if (task.Text == text && task.Due == due?.Date) return false;
            task.Text = text;
            task.Due = due?.Date;
            task.Raw = null;
            return true;
        }

        public bool Remove(ClockTask task) => Take(task) >= 0;

        /// <summary>Takes a task out of the file and gives the line it stood on, so Undo can put it back there (10 Dec
        /// 2026); -1 when it is not there.</summary>
        public int Take(ClockTask task)
        {
            task = Find(task);
            if (task == null) return -1;
            int line = _lines.IndexOf(task);
            _lines.RemoveAt(line);
            return line;
        }

        /// <summary>Undo: a task taken out goes back on its line, written as it was. A line past the end (the file got
        /// shorter meanwhile) is the end.</summary>
        public void Restore(ClockTask task, int line)
        {
            if (task == null || _lines.Contains(task)) return;
            _lines.Insert(Math.Max(0, Math.Min(line, _lines.Count)), task);
        }

        /// <summary>The task itself, or (after the file was read again) the first one that reads the same.</summary>
        public ClockTask Find(ClockTask task)
        {
            if (task == null) return null;
            foreach (object l in _lines) if (ReferenceEquals(l, task)) return task;
            return _lines.OfType<ClockTask>().FirstOrDefault(t => t.Text == task.Text && t.Due == task.Due && t.Done == task.Done);
        }

        // a task is one line
        private static string Clean(string text) => Regex.Replace(text ?? "", @"\s+", " ").Trim();
    }

    /// <summary>The words of the task list: due labels, the due day typed at the end of a task, the day's alert.
    /// No WPF and no clock of its own, so it can be tested.</summary>
    public static class ClockTasks
    {
        private static readonly CultureInfo En = CultureInfo.InvariantCulture;

        public static TaskDue State(ClockTask task, DateTime today)
        {
            if (task.Done) return TaskDue.Done;
            if (task.Due == null) return TaskDue.None;
            int days = (task.Due.Value.Date - today.Date).Days;
            return days < 0 ? TaskDue.Late : days == 0 ? TaskDue.Today : TaskDue.Later;
        }

        /// <summary>The label at the end of a task's row: "2 days late", "today", "Fri 11 Dec"; empty with no due day
        /// and for a done task.</summary>
        public static string DueLabel(ClockTask task, DateTime today)
        {
            switch (State(task, today))
            {
                case TaskDue.Late:
                    int late = (today.Date - task.Due.Value.Date).Days;
                    return late == 1 ? "1 day late" : $"{late} days late";
                case TaskDue.Today: return "today";
                case TaskDue.Later: return DayLabel(task.Due.Value, today);
                default: return "";
            }
        }

        /// <summary>The label of a done task's row: "done Tue 8 Dec"; empty for an open task and for a done one
        /// whose line has no day.</summary>
        public static string DoneLabel(ClockTask task, DateTime today)
            => task.Done && task.DoneOn != null ? "done " + DayLabel(task.DoneOn.Value, today) : "";

        /// <summary>"Fri 11 Dec" in Roda's language; with the year when it is not this year's.</summary>
        public static string DayLabel(DateTime day, DateTime today)
            => day.ToString(day.Year == today.Year ? "ddd d MMM" : "ddd d MMM yyyy", StatusClock.Culture);

        private static readonly Dictionary<string, DayOfWeek> Weekdays = new Dictionary<string, DayOfWeek>(StringComparer.OrdinalIgnoreCase)
        {
            ["mon"] = DayOfWeek.Monday, ["monday"] = DayOfWeek.Monday,
            ["tue"] = DayOfWeek.Tuesday, ["tues"] = DayOfWeek.Tuesday, ["tuesday"] = DayOfWeek.Tuesday,
            ["wed"] = DayOfWeek.Wednesday, ["wednesday"] = DayOfWeek.Wednesday,
            ["thu"] = DayOfWeek.Thursday, ["thur"] = DayOfWeek.Thursday, ["thurs"] = DayOfWeek.Thursday, ["thursday"] = DayOfWeek.Thursday,
            ["fri"] = DayOfWeek.Friday, ["friday"] = DayOfWeek.Friday,
            ["sat"] = DayOfWeek.Saturday, ["saturday"] = DayOfWeek.Saturday,
            ["sun"] = DayOfWeek.Sunday, ["sunday"] = DayOfWeek.Sunday
        };

        private static readonly Regex DayMonthRx = new Regex(@"^(?<d>\d{1,2})[./](?<mo>\d{1,2})(?:[./](?<y>\d{2}|\d{4}))?\.?$", RegexOptions.CultureInvariant);
        private static readonly Regex IsoRx = new Regex(@"^(?:due:)?(?<y>\d{4})-(?<mo>\d{2})-(?<d>\d{2})$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

        /// <summary>A due day written as one word (2551A): "today", "tomorrow", a weekday ("fri", "friday": the next
        /// one, never today), day.month[.year] as the search box reads it ("12.12", "12.12.27": without a year, the
        /// next one ahead) or 2026-12-11.</summary>
        public static bool TryDay(string word, DateTime today, out DateTime day)
        {
            day = default;
            today = today.Date;
            string w = (word ?? "").Trim();
            if (w.Length == 0) return false;
            if (w.Equals("today", StringComparison.OrdinalIgnoreCase)) { day = today; return true; }
            if (w.Equals("tomorrow", StringComparison.OrdinalIgnoreCase)) { day = today.AddDays(1); return true; }
            if (Weekdays.TryGetValue(w, out DayOfWeek weekday))
            {
                int ahead = ((int)weekday - (int)today.DayOfWeek + 7) % 7;
                day = today.AddDays(ahead == 0 ? 7 : ahead);
                return true;
            }
            try
            {
                Match m = DayMonthRx.Match(w);
                if (m.Success)
                {
                    int d = int.Parse(m.Groups["d"].Value), mo = int.Parse(m.Groups["mo"].Value);
                    if (m.Groups["y"].Success)
                    {
                        int y = int.Parse(m.Groups["y"].Value);
                        day = new DateTime(y < 100 ? y + 2000 : y, mo, d);
                        return true;
                    }
                    day = new DateTime(today.Year, mo, d);
                    if (day < today) day = day.AddYears(1);
                    return true;
                }
                m = IsoRx.Match(w);
                if (m.Success)
                {
                    day = new DateTime(int.Parse(m.Groups["y"].Value), int.Parse(m.Groups["mo"].Value), int.Parse(m.Groups["d"].Value));
                    return true;
                }
            }
            catch (ArgumentOutOfRangeException)
            {
                // 31.2 and the like: not a day, so it stays part of the words
            }
            day = default;
            return false;
        }

        /// <summary>What was typed, split into the task's words and the due day at its end: "Renew the passport fri"
        /// is "Renew the passport", due Friday. A day alone is not split: there would be no task left.</summary>
        public static void SplitDue(string typed, DateTime today, out string text, out DateTime? due)
        {
            text = Regex.Replace(typed ?? "", @"\s+", " ").Trim();
            due = null;
            int space = text.LastIndexOf(' ');
            if (space <= 0) return;
            if (!TryDay(text.Substring(space + 1), today, out DateTime day)) return;
            text = text.Substring(0, space).TrimEnd();
            due = day;
        }

        /// <summary>A task as the line to edit: its words, then its due day in the form the line reads back.</summary>
        public static string EditText(ClockTask task)
            => task.Due == null ? task.Text : task.Text + " " + task.Due.Value.ToString("d.M.yyyy", En);

        /// <summary>The small line under the box while typing: what Enter will do with what is typed now.</summary>
        public static string TypingHint(string typed, DateTime today, bool editing)
        {
            SplitDue(typed, today, out string text, out DateTime? due);
            if (text.Length == 0) return editing ? "Enter removes it · Esc leaves" : "Type a task; end with a day (fri, 12.12, tomorrow) · Esc leaves";
            string label = due == null ? null : due.Value.Date == today.Date ? "today" : DayLabel(due.Value, today);
            if (editing) return label == null ? "Enter saves it · Esc leaves" : $"Enter saves it, due {label} · Esc leaves";
            return label == null ? "Enter adds it · Esc leaves" : $"Enter adds it, due {label} · Esc leaves";
        }

        /// <summary>The names of the open tasks due on a day (the month view's mark and its hover text).</summary>
        public static IReadOnlyList<string> DueOn(IEnumerable<ClockTask> tasks, DateTime day)
            => tasks.Where(t => !t.Done && t.Due != null && t.Due.Value.Date == day.Date).Select(t => t.Text).ToList();

        /// <summary>The one alert of the day (2552B): "1 due today, 1 late" and the tasks' names. Null when nothing is
        /// due today and nothing is late.</summary>
        public static (string Title, string Message)? DayAlert(IEnumerable<ClockTask> tasks, DateTime today)
        {
            var all = tasks.ToList();
            var due = all.Where(t => State(t, today) == TaskDue.Today).ToList();
            var late = all.Where(t => State(t, today) == TaskDue.Late).OrderBy(t => t.Due).ToList();
            if (due.Count == 0 && late.Count == 0) return null;
            string title;
            if (late.Count == 0) title = $"{due.Count} due today";
            else if (due.Count == 0) title = late.Count == 1 ? "1 task late" : $"{late.Count} tasks late";
            else title = $"{due.Count} due today, {late.Count} late";
            var names = due.Select(t => t.Text).Concat(late.Select(t => $"{t.Text} ({DueLabel(t, today)})"));
            return (title, string.Join(" · ", names));
        }

        /// <summary>The day as the setting that remembers the last alert keeps it.</summary>
        public static string DayKey(DateTime day) => day.ToString("yyyy-MM-dd", En);
    }
}
