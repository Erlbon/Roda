// Roda addition (23 Dec 2026, 4214, 4215). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Roda.InfoStamp
{
    /// <summary>What every running task and every group used over the last readings, for the Tasks window's graphs. A task is kept
    /// alone (the flat list), with every task under it (the tree), and with those of them in its own group (the tree of one group),
    /// so a graph always tells the same as the row it belongs to.</summary>
    public sealed class TaskHistory
    {
        public sealed class Use
        {
            public readonly List<double> Cpu = new List<double>(), Memory = new List<double>(), Disk = new List<double>();

            internal void Add(double cpu, double memory, double disk, int capacity)
            {
                foreach (var (list, value) in new[] { (Cpu, cpu), (Memory, memory), (Disk, disk) })
                {
                    if (list.Count == capacity) list.RemoveAt(0);
                    list.Add(value);
                }
            }
        }

        private sealed class TaskUse
        {
            public readonly Use Alone = new Use(), Tree = new Use(), TreeInGroup = new Use();
        }

        private static readonly TaskGroup[] Groups = (TaskGroup[])Enum.GetValues(typeof(TaskGroup));

        private readonly object _gate = new object();   // read in the background, shown by the window
        private readonly int _capacity;
        private readonly Dictionary<string, TaskUse> _tasks = new Dictionary<string, TaskUse>();
        private readonly Dictionary<TaskGroup, Use> _groups = Groups.ToDictionary(g => g, _ => new Use());
        private readonly Use _all = new Use();

        public TaskHistory(int capacity) => _capacity = capacity;

        /// <summary>Adds one reading; a task that has ended is forgotten.</summary>
        public void Add(IReadOnlyList<RunningTask> tasks)
        {
            lock (_gate)
            {
                var running = tasks.Select(TaskTree.KeyOf).ToHashSet();
                foreach (string gone in _tasks.Keys.Where(k => !running.Contains(k)).ToList()) _tasks.Remove(gone);
                foreach (string key in running) _tasks.TryAdd(key, new TaskUse());

                void AddRows(IReadOnlyList<RunningTask> of, Func<TaskUse, Use> to)
                {
                    foreach (TaskRow r in TaskTree.Build(of, true, TaskColumn.Pid, false, null, running))
                        to(_tasks[TaskTree.KeyOf(r.Task)]).Add(r.Cpu, r.Memory, r.Disk, _capacity);
                }
                foreach (RunningTask t in tasks) _tasks[TaskTree.KeyOf(t)].Alone.Add(t.CpuShare, t.PrivateBytes, t.DiskBytesPerSecond, _capacity);
                AddRows(tasks, u => u.Tree);
                Sum(_all, tasks);
                foreach (TaskGroup g in Groups)
                {
                    var own = tasks.Where(t => t.Group == g).ToList();
                    AddRows(own, u => u.TreeInGroup);
                    Sum(_groups[g], own);
                }
            }
        }

        private void Sum(Use to, IReadOnlyList<RunningTask> tasks) =>
            to.Add(tasks.Sum(t => t.CpuShare), tasks.Sum(t => (double)t.PrivateBytes), tasks.Sum(t => t.DiskBytesPerSecond), _capacity);

        /// <summary>The task's use, with every task under it when <paramref name="tree"/> (only those of its own group when
        /// <paramref name="inGroup"/>); null before its first reading.</summary>
        public Use OfTask(RunningTask task, bool tree, bool inGroup)
        {
            lock (_gate)
                return !_tasks.TryGetValue(TaskTree.KeyOf(task), out TaskUse use) ? null : !tree ? use.Alone : inGroup ? use.TreeInGroup : use.Tree;
        }

        /// <summary>The use of a whole group, or of every task when null.</summary>
        public Use OfGroup(TaskGroup? group) => group == null ? _all : _groups[group.Value];
    }
}
