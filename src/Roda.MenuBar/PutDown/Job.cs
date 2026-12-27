// Roda addition (new file, 25 Dec 2026, card 4253A). Licensed under the Apache License 2.0, like the rest of this tree.
// A job that is put down: its name and what was open. One file for each job in Roda's own data folder on this PC. It holds
// the program and the file or folder of each window, never a window's title or a command line, and nothing of it is logged.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using ManagedShell.Common.Logging;
using Roda.Common;
using Roda.Common.Helpers;
using Roda.Common.Localization;

namespace Roda.MenuBar.PutDown
{
    public enum JobKind { Folder, File, Program }

    public enum JobShown { Normal, Maximised, Minimised }

    /// <summary>Where a window stood, in the pixels of the whole desktop.</summary>
    public sealed record JobPlace(int X, int Y, int Width, int Height, JobShown Shown);

    /// <summary>A window, known again as long as it is open: Windows can give its number to another one afterwards.</summary>
    public sealed record WindowMark(long Handle, int Process, long Started);

    public sealed record JobItem
    {
        public JobKind Kind { get; init; }
        /// <summary>The program's file.</summary>
        public string Program { get; init; }
        /// <summary>What Windows starts a Store app by; null for other programs.</summary>
        public string AppId { get; init; }
        public string ProgramName { get; init; }
        /// <summary>The file or folder; null for a program alone.</summary>
        public string Path { get; init; }
        public JobPlace Place { get; init; }
        public WindowMark Window { get; init; }
        /// <summary>Its window is gone. False when Roda ended before that was seen.</summary>
        public bool Down { get; set; }
        /// <summary>The windows of its program that were open when the job last started it; null when it has not. Any other one has
        /// come since, and gets its place at the next pick-up when this one ended before it was seen.</summary>
        public List<WindowMark> OpenBefore { get; set; }

        [JsonIgnore]
        public string Name => Path == null ? ProgramName : PathNames.LastPart(Path);
    }

    public sealed record Job
    {
        public Guid Id { get; init; }
        public string Name { get; init; }
        public DateTime PutDown { get; init; }
        public List<JobItem> Items { get; init; }
    }

    /// <summary>A record on disk; <see cref="Job"/> is null when it cannot be read.</summary>
    public sealed record StoredJob(string File, DateTime Written, Job Job);

    public static class JobText
    {
        /// <summary>When a job was put down, in words of Roda's language: the day's name within the last week, else the date.</summary>
        public static string When(StoredJob stored, DateTime now)
        {
            DateTime day = stored.Job?.PutDown ?? stored.Written;
            string time = day.ToString("HH:mm", CultureInfo.InvariantCulture);
            var culture = CultureInfo.GetCultureInfo(AutoTranslate.LanguageShown.Replace('_', '-'));
            string on = day.ToString(day > now.AddDays(-6) ? "dddd" : culture.DateTimeFormat.MonthDayPattern + (day.Year == now.Year ? "" : " yyyy"), culture);
            if (stored.Job?.Items.Any(i => i.Down) == false) return AutoTranslate.Text($"not seen closed, {on} {time}");
            if (day.Date == now.Date) return AutoTranslate.Text($"put down today, {time}");
            if (day.Date == now.Date.AddDays(-1)) return AutoTranslate.Text($"put down yesterday, {time}");
            return AutoTranslate.Text($"put down on {on}, {time}");
        }
    }

    public sealed class JobStore
    {
        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

        private readonly string _folder;

        public JobStore(string folder) => _folder = folder;

        public static JobStore Rodas => new JobStore(Path.Combine(RodaPaths.DataFolder, "PutDown"));

        /// <summary>The newest first, those that cannot be read too. When the power goes in the middle of a write, only the version
        /// before can be there.</summary>
        public List<StoredJob> All()
        {
            if (!Directory.Exists(_folder)) return new List<StoredJob>();
            var folder = new DirectoryInfo(_folder);
            return folder.EnumerateFiles("*.json").Concat(folder.EnumerateFiles(Before("*.json")).Where(f => !File.Exists(Path.ChangeExtension(f.FullName, null))))
                .Select(f =>
                {
                    string record = f.Extension == ".json" ? f.FullName : Path.ChangeExtension(f.FullName, null);
                    return new StoredJob(f.FullName, f.LastWriteTime, Read(record, record) ?? Read(record, Before(record)));
                })
                .OrderByDescending(j => j.Job?.PutDown ?? j.Written).ToList();
        }

        /// <summary>AtomicFile's copy of the version before. It holds what the record holds, or more.</summary>
        private static string Before(string file) => file + ".bak";

        /// <param name="file">The record, whose name must fit the job.</param>
        /// <param name="from">What is read: the record or the version before.</param>
        private static Job Read(string file, string from)
        {
            if (!File.Exists(from)) return null;
            try
            {
                Job job = JsonSerializer.Deserialize<Job>(File.ReadAllText(from), Options);
                return !string.IsNullOrWhiteSpace(job?.Name) && job.Items?.Count > 0 && FileOf(Path.GetDirectoryName(file), job.Id) == file && job.Items.All(IsWhole) ? job : null;
            }
            catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
            {
                ShellLogger.Warning("Put down: a record could not be read: " + ex.GetType().Name);
                return null;
            }
        }

        private static bool IsWhole(JobItem i) =>
            i is { Place: not null, Window: not null } && WindowRules.IsOnThisPc(i.Program) && !string.IsNullOrEmpty(i.ProgramName)
            && (i.Kind == JobKind.Program ? i.Path == null : Path.IsPathFullyQualified(i.Path ?? ""));

        /// <summary>Writes the job and reads it back; throws when what is on disk is not the job.</summary>
        public void Write(Job job)
        {
            string file = FileOf(_folder, job.Id), text = JsonSerializer.Serialize(job, Options);
            AtomicFile.WriteAllText(file, text);
            if (File.ReadAllText(file) != text || Read(file, file) == null) throw new IOException("the record did not read back as it was written");
        }

        public void Delete(Job job)
        {
            string file = FileOf(_folder, job.Id);
            File.Delete(Before(file));   // first: alone it would bring the job back
            File.Delete(file);
        }

        private static string FileOf(string folder, Guid id) => Path.Combine(folder, id.ToString("N") + ".json");
    }
}
