// Roda addition (new file, 16 Dec 2026, cards 3220A-3226A). Licensed under the Apache License 2.0.
// What the Startup list window shows: Spoke-Vigil's startup check on this PC, every entry (3221A), with the entries the
// user kept marked Known (3224B). Vigil only reads; Roda keeps the list of kept entries. Never in RodaPE.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Roda.Common.Localization;
using Roda.Places;

namespace Roda.ActionCentre
{
    public enum StartupKind { Programs, ServicesAndDrivers, ScheduledTasks, Browsers, AddOns, ProxyAndHosts }

    /// <summary>One row of the Startup list window.</summary>
    public sealed class StartupListItem
    {
        public string Id { get; init; }
        public StartupKind Kind { get; init; }
        public string Mark { get; init; }
        public string Name { get; init; }
        public string Where { get; init; }
        public string Reason { get; init; }
        public bool ChangedSinceKept { get; init; }
        /// <summary>Vigil's key for switching the entry off (3222B): run-value, startup-file, service or task; null when there is none.</summary>
        public string OffKind { get; init; }
        public string OffWhere { get; init; }
        public string OffName { get; init; }

        public bool LooksFine => Mark == "LooksFine" || Mark == "Known";
        public int Rank => Mark == "Suspicious" ? 0 : Mark == "LookAtThis" ? 1 : Mark == "LooksFine" ? 2 : 3;
    }

    public sealed class StartupListResult
    {
        public List<StartupListItem> Items { get; init; } = new List<StartupListItem>();
        public List<string> Notes { get; init; } = new List<string>();
    }

    /// <summary>"Keep" (3224B): tied to the entry's id and to the file it starts (path, size, date).</summary>
    public sealed class StartupKeepStore
    {
        public sealed class Kept { public string Id { get; set; } public string Fingerprint { get; set; } }

        private readonly string _path;
        private readonly Func<string, string> _fingerprint;
        private List<Kept> _kept = new List<Kept>();
        private bool _unreadable;

        public StartupKeepStore(string path, Func<string, string> fingerprint)
        {
            _path = path;
            _fingerprint = fingerprint;
            if (File.Exists(path))
            {
                try { _kept = JsonSerializer.Deserialize<List<Kept>>(File.ReadAllText(path)) ?? new List<Kept>(); }
                catch (JsonException) { _kept = new List<Kept>(); _unreadable = true; }   // the administrator step reads this file too: reading moves nothing
            }
        }

        public static StartupKeepStore Default() =>
            new StartupKeepStore(RodaFolder.InLocalData("StartupKept.json"), FileFingerprint);

        /// <summary>The file a Vigil "Where" names after its colon ("Run, your user: C:\x\a.exe /s"), or null.</summary>
        public static string FileIn(string where)
        {
            int i = where?.IndexOf(": ", StringComparison.Ordinal) ?? -1;
            return i < 0 ? null : StartupDiff.ExtractExecutablePath(where.Substring(i + 2));
        }

        public static string FileFingerprint(string where)
        {
            string file = FileIn(where);
            if (string.IsNullOrEmpty(file) || !File.Exists(file)) return "";
            var info = new FileInfo(file);
            return file + "|" + info.Length + "|" + info.LastWriteTimeUtc.Ticks;
        }

        /// <summary>Ids that stay kept: the entry is the same and its file has not changed.</summary>
        public HashSet<string> KnownIds(IEnumerable<(string Id, string Where)> current)
        {
            var now = current.ToDictionary(c => c.Id, c => c.Where, StringComparer.OrdinalIgnoreCase);
            return _kept.Where(k => now.TryGetValue(k.Id, out var w) && _fingerprint(w) == k.Fingerprint)
                        .Select(k => k.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        }

        public bool WasKept(string id) => _kept.Any(k => string.Equals(k.Id, id, StringComparison.OrdinalIgnoreCase));

        public void Keep(string id, string where)
        {
            _kept.RemoveAll(k => string.Equals(k.Id, id, StringComparison.OrdinalIgnoreCase));
            _kept.Add(new Kept { Id = id, Fingerprint = _fingerprint(where) });
            if (_unreadable) File.Move(_path, _path + ".bad", true);   // kept aside, not overwritten
            _unreadable = false;
            Roda.Common.Helpers.AtomicFile.WriteAllText(_path, JsonSerializer.Serialize(_kept));
        }
    }

    public static class StartupList
    {
        /// <summary>Set by the Roda menu command: opens the window (also from the alerts' "Open the list" button).</summary>
        public static Action Open { get; set; }

        private const string Suffix = " starts by itself";
        private const string SwitchedOffSuffix = " is switched off";

        // Vigil's categories for code that other programs and Windows itself load; none of them can be turned off from here
        private static readonly string[] AddOnIds =
        {
            "startup:active setup (runs once for each user at sign-in):", "startup:office add-ins:",
            "startup:deep hooks (code loaded into windows itself):", "startup:explorer add-ons:", "startup:codecs:",
            "startup:network add-ins (winsock):", "startup:wmi event subscriptions:",
        };

        public static StartupKind KindOf(string id)
        {
            if (id.StartsWith("startup:services and drivers:", StringComparison.Ordinal)) return StartupKind.ServicesAndDrivers;
            if (id.StartsWith("startup:scheduled tasks:", StringComparison.Ordinal)) return StartupKind.ScheduledTasks;
            if (id.StartsWith("startup:browsers (add-ons and settings):", StringComparison.Ordinal)) return StartupKind.Browsers;
            if (id.StartsWith("startup:proxy and hosts:", StringComparison.Ordinal)) return StartupKind.ProxyAndHosts;
            if (AddOnIds.Any(p => id.StartsWith(p, StringComparison.Ordinal))) return StartupKind.AddOns;
            return StartupKind.Programs;
        }

        /// <summary>3225B: Vigil's verdict on each new entry the watcher found, by the key Vigil gives the entry; null for one it cannot match.</summary>
        public static Dictionary<string, StartupJudgement> Judge(IReadOnlyCollection<StartupEntry> entries)
        {
            var items = Read(null, newIsNotAPoint: true).Items;
            var judged = new Dictionary<string, StartupJudgement>();
            foreach (var e in entries)
            {
                var item = Match(e, items);
                if (item != null) judged[e.Key] = new StartupJudgement { Mark = item.Mark, Reason = item.Reason };
            }
            return judged;
        }

        public static StartupListItem Match(StartupEntry entry, IEnumerable<StartupListItem> items) =>
            items.FirstOrDefault(i => entry.IsRegistry
                ? i.OffKind == "run-value" && i.OffName == entry.RegistryValueName
                    && i.OffWhere != null && i.OffWhere.StartsWith(entry.IsMachine ? "HKLM\\" : "HKCU\\", StringComparison.Ordinal)
                    && i.OffWhere.EndsWith("CurrentVersion\\Run", StringComparison.OrdinalIgnoreCase)
                : i.OffKind == "startup-file" && string.Equals(i.OffWhere, entry.FilePath, StringComparison.OrdinalIgnoreCase));

        /// <summary>The row's name from Vigil's title; only a suspicious entry is still listed when it is switched off.</summary>
        public static string NameOf(string title) =>
            title.EndsWith(Suffix, StringComparison.Ordinal) ? title.Substring(0, title.Length - Suffix.Length)
            : title.EndsWith(SwitchedOffSuffix, StringComparison.Ordinal)
                ? title.Substring(0, title.Length - SwitchedOffSuffix.Length) + " (" + AutoTranslate.Text("switched off") + ")"
                : title;

        public static StartupListResult Read(StartupKeepStore keep, bool newIsNotAPoint = false)
        {
            var first = VigilProgram.Startup(newIsNotAPoint);
            var known = keep?.KnownIds(first.Findings.Select(f => (f.Id, f.Where))) ?? new HashSet<string>();
            var items = first.Findings.Select(f =>
            {
                bool kept = known.Contains(f.Id);
                bool changed = !kept && keep != null && keep.WasKept(f.Id);
                return new StartupListItem
                {
                    Id = f.Id,
                    Kind = KindOf(f.Id),
                    Mark = kept ? "Known" : changed && f.Mark == Mark.LooksFine ? nameof(Mark.LookAtThis) : f.Mark.ToString(),
                    Name = NameOf(f.Title),
                    Where = f.Where ?? "",
                    Reason = changed ? AutoTranslate.Text("Changed since you kept it.") + " " + f.Reason : f.Reason,
                    ChangedSinceKept = changed,
                    OffKind = f.Off?.Kind,
                    OffWhere = f.Off?.Where,
                    OffName = f.Off?.Name,
                };
            }).OrderBy(i => i.Rank).ThenBy(i => i.Name, StringComparer.OrdinalIgnoreCase).ToList();
            return new StartupListResult { Items = items, Notes = first.Notes.ToList() };
        }
    }
}
#endif
