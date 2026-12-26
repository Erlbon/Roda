// Roda addition (21 Dec 2026, cards 3961A, 3962A). Licensed under the Apache License 2.0, like the rest of this tree.
// The task manager's list: tasks and the tasks they started as a tree (folded by default) or as a flat list, sorted by a
// column, filtered by a search. A parent row shows the totals of itself and everything under it.

using System;
using System.Collections.Generic;
using System.Linq;

namespace Roda.InfoStamp
{
    public enum TaskColumn { Name, Pid, Cpu, Memory, Disk, RunningFor, Started, Path, User, Publisher }

    public sealed class TaskRow
    {
        public RunningTask Task;
        public int Depth;
        /// <summary>The tasks under this one, all levels; 0 for a task that started none.</summary>
        public int Below;
        public bool Expanded;
        public double Cpu;
        public ulong Memory;
        public double Disk;
    }

    public static class TaskTree
    {
        /// <summary>Identifies a task for as long as it runs: a number Windows reuses is told apart by the start time.</summary>
        public static string KeyOf(RunningTask t) => t.Pid + "@" + (t.Started?.Ticks ?? 0);

        public static List<TaskRow> Build(IReadOnlyList<RunningTask> tasks, bool tree, TaskColumn sort, bool descending,
            string filter, ISet<string> expanded)
        {
            if (!string.IsNullOrWhiteSpace(filter))
            {
                string f = filter.Trim();
                var found = tasks.Where(t => t.Name.Contains(f, StringComparison.OrdinalIgnoreCase)
                                             || t.Title.Contains(f, StringComparison.OrdinalIgnoreCase)
                                             || t.Pid.ToString().Contains(f, StringComparison.Ordinal));
                return Order(found.Select(Own), sort, descending).ToList();
            }
            if (!tree) return Order(tasks.Select(Own), sort, descending).ToList();

            var byPid = tasks.ToDictionary(t => t.Pid);
            var children = new Dictionary<int, List<RunningTask>>();
            var roots = new List<RunningTask>();
            foreach (RunningTask t in tasks)
            {
                if (IsParent(byPid, t)) (children.TryGetValue(t.ParentPid, out var list) ? list : children[t.ParentPid] = new List<RunningTask>()).Add(t);
                else roots.Add(t);
            }
            var totals = new Dictionary<int, TaskRow>();
            TaskRow Total(RunningTask t)
            {
                var row = Own(t);
                if (children.TryGetValue(t.Pid, out var kids))
                {
                    foreach (RunningTask k in kids)
                    {
                        var sub = Total(k);
                        row.Cpu += sub.Cpu;
                        row.Memory += sub.Memory;
                        row.Disk += sub.Disk;
                        row.Below += 1 + sub.Below;
                    }
                }
                totals[t.Pid] = row;
                return row;
            }
            var rootRows = roots.Select(Total).ToList();

            var result = new List<TaskRow>();
            void Add(TaskRow row, int depth)
            {
                row.Depth = depth;
                row.Expanded = row.Below > 0 && expanded != null && expanded.Contains(KeyOf(row.Task));
                result.Add(row);
                if (!row.Expanded) return;
                foreach (TaskRow kid in Order(children[row.Task.Pid].Select(k => totals[k.Pid]), sort, descending)) Add(kid, depth + 1);
            }
            foreach (TaskRow root in Order(rootRows, sort, descending)) Add(root, 0);
            return result;
        }

        /// <summary>The programs that use the most of one thing, the busiest first: tasks of one program (many Chrome tasks) count together.</summary>
        public static List<TaskRow> Busiest(IReadOnlyList<RunningTask> tasks, TaskColumn by, int count) =>
            Order(tasks.GroupBy(t => t.Title, StringComparer.OrdinalIgnoreCase).Select(g => new TaskRow
            {
                Task = g.First(),
                Cpu = g.Sum(t => t.CpuShare),
                Memory = (ulong)g.Sum(t => (long)t.PrivateBytes),
                Disk = g.Sum(t => t.DiskBytesPerSecond),
            }), by, true).Take(count).ToList();

        /// <summary>A number is a task's parent only when that task is running and started first; Windows reuses numbers.</summary>
        private static bool IsParent(Dictionary<int, RunningTask> byPid, RunningTask child)
        {
            if (child.ParentPid == child.Pid || !byPid.TryGetValue(child.ParentPid, out RunningTask parent)) return false;
            return !(parent.Started.HasValue && child.Started.HasValue && parent.Started > child.Started);
        }

        private static TaskRow Own(RunningTask t) => new TaskRow { Task = t, Cpu = t.CpuShare, Memory = t.PrivateBytes, Disk = t.DiskBytesPerSecond };

        private static IEnumerable<TaskRow> Order(IEnumerable<TaskRow> rows, TaskColumn sort, bool descending)
        {
            static IComparable Text(string text) => (text == null, text?.ToLowerInvariant());   // from A to Z, the empty ones last
            Func<TaskRow, IComparable> key = sort switch
            {
                TaskColumn.Name => r => r.Task.Title.ToLowerInvariant(),
                TaskColumn.Pid => r => r.Task.Pid,
                TaskColumn.Cpu => r => r.Cpu,
                TaskColumn.Memory => r => r.Memory,
                TaskColumn.Disk => r => r.Disk,
                TaskColumn.Path => r => Text(r.Task.File),
                TaskColumn.User => r => Text(r.Task.User),
                TaskColumn.Publisher => r => Text(r.Task.Publisher),
                // a task without a start time sorts as the newest; "running for" is the opposite order of "started"
                TaskColumn.RunningFor => r => -(r.Task.Started ?? DateTime.MaxValue).Ticks,
                _ => r => (r.Task.Started ?? DateTime.MaxValue).Ticks,
            };
            return descending ? rows.OrderByDescending(key).ThenBy(r => r.Task.Pid) : rows.OrderBy(key).ThenBy(r => r.Task.Pid);
        }

        /// <summary>The task and every task under it, the deepest first, so ending them in this order never leaves one without its parent's guard.</summary>
        public static List<RunningTask> WithDescendants(IReadOnlyList<RunningTask> tasks, RunningTask root)
        {
            var byPid = tasks.ToDictionary(t => t.Pid);
            var result = new List<RunningTask>();
            void Walk(RunningTask t)
            {
                foreach (RunningTask k in tasks.Where(x => x.ParentPid == t.Pid && x.Pid != t.Pid && IsParent(byPid, x))) Walk(k);
                result.Add(t);
            }
            Walk(root);
            return result;
        }
    }
}
