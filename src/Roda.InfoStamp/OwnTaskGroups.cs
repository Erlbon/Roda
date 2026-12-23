// Roda addition (23 Dec 2026, 4216). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Roda.InfoStamp
{
    /// <summary>A group the person made: its programs by what they call themselves, so an update that moves a program's file
    /// does not lose it.</summary>
    public sealed record OwnTaskGroup(int Id, string Name, IReadOnlyList<string> Programs)
    {
        /// <summary>The group on a task (<see cref="RunningTask.Group"/>); a new name does not change it.</summary>
        public string Key => "own" + Id;
    }

    /// <summary>The person's groups, saved as one line each: number, name and programs with tabs between.</summary>
    public static class OwnTaskGroups
    {
        public static List<OwnTaskGroup> Read(string[] saved) =>
            saved.Select(line => line.Split('\t')).Where(p => p.Length >= 2 && int.TryParse(p[0], out _))
                .Select(p => new OwnTaskGroup(int.Parse(p[0]), p[1], p.Skip(2).ToList())).ToList();

        public static string[] ToSave(IEnumerable<OwnTaskGroup> groups) =>
            groups.Select(g => string.Join("\t", new[] { g.Id.ToString(), g.Name }.Concat(g.Programs))).ToArray();

        /// <summary>Adds an empty group with the lowest free number, which also gives it a colour no other group has.</summary>
        public static OwnTaskGroup Add(List<OwnTaskGroup> groups, string name)
        {
            var added = new OwnTaskGroup(Enumerable.Range(0, groups.Count + 1).First(i => groups.All(g => g.Id != i)), OneLine(name), new List<string>());
            groups.Add(added);
            return added;
        }

        public static List<OwnTaskGroup> Renamed(IEnumerable<OwnTaskGroup> groups, int id, string name) =>
            groups.Select(g => g.Id == id ? g with { Name = OneLine(name) } : g).ToList();

        /// <summary>Puts the program in the group with that number, out of any other; null puts it back where it belongs.</summary>
        public static List<OwnTaskGroup> Put(IEnumerable<OwnTaskGroup> groups, string program, int? id) =>
            groups.Select(g =>
            {
                var others = g.Programs.Where(p => !p.Equals(program, StringComparison.OrdinalIgnoreCase));
                return g with { Programs = (g.Id == id ? others.Append(program) : others).ToList() };
            }).ToList();

        /// <summary>Gives the tasks of the chosen programs their group, and with them what runs from the program's own folder
        /// (Steam's helpers and games), unless that program was put somewhere itself. A program of Windows brings nothing: its
        /// folder is everyone's. The tasks come with the group their file belongs to.</summary>
        public static void Assign(IReadOnlyList<RunningTask> tasks, IReadOnlyList<OwnTaskGroup> groups)
        {
            var chosen = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (OwnTaskGroup g in groups)
                foreach (string program in g.Programs) chosen[program] = g.Key;
            if (chosen.Count == 0) return;

            var folders = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var rest = new List<RunningTask>();
            foreach (RunningTask t in tasks)
            {
                if (!chosen.TryGetValue(t.Title, out string group)) { rest.Add(t); continue; }
                if (t.File != null && t.Group != TaskGroup.Windows) folders[Path.GetDirectoryName(t.File) + "\\"] = group;
                t.Group = group;
            }
            foreach (RunningTask t in rest.Where(t => t.File != null))
            {
                string folder = folders.Keys.Where(f => t.File.StartsWith(f, StringComparison.OrdinalIgnoreCase)).MaxBy(f => f.Length);
                if (folder != null) t.Group = folders[folder];
            }
        }

        private static string OneLine(string name) => name.Replace('\t', ' ').Trim();
    }
}
