// Roda addition (23 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
// Roda's side of Spoke-Capio, the programs engine: what capio.exe is asked and what it answers. Roda loads none of Capio's
// code, so a new Capio needs no new Roda. The JSON is the one Capio's README names ("For Roda"); fields are only added.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace Roda.Programs
{
    public enum MatchConfidence { Unchecked, Confirmed, NameOnly }

    public enum OperationKind { Install, Update, Uninstall }

    public enum OperationOutcome { Done, NothingToDo, Refused, Failed }

    public sealed record PackageKey(string Source, string Id)
    {
        public override string ToString() => Source + "/" + Id;
    }

    /// <summary>What keeps an update back, in words ("paused until 2027-01-31").</summary>
    public sealed record Hold(string Text);

    /// <summary>A program on this PC that a catalogue knows; from a check for updates also the version waiting and its hold.</summary>
    public sealed record Package
    {
        public string Source { get; init; }
        public string Id { get; init; }
        public string Name { get; init; }
        public string InstalledVersion { get; init; }
        public string AvailableVersion { get; init; }
        public string LocalId { get; init; }
        public MatchConfidence Match { get; init; }
        public Hold Hold { get; init; }

        [JsonIgnore] public PackageKey Key => new PackageKey(Source, Id);
        [JsonIgnore] public bool IsChocolatey => Source.Equals(CapioProgram.Chocolatey, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>A program left out of the list because another package manager installed it.</summary>
    public sealed record HiddenProgram(string Source, string Id, string ClaimedBySource, string ClaimedById);

    public sealed record OperationResult
    {
        public OperationKind Kind { get; init; }
        public string Source { get; init; }
        public string Id { get; init; }
        public string Name { get; init; }
        public OperationOutcome Outcome { get; init; }
        public bool RebootRequired { get; init; }
        public bool NeedsAdministrator { get; init; }
        public string Message { get; init; }
        public IReadOnlyList<string> Log { get; init; } = Array.Empty<string>();

        [JsonIgnore] public bool Succeeded => Outcome is OperationOutcome.Done or OperationOutcome.NothingToDo;
    }

    public sealed record CapioAnswer
    {
        public IReadOnlyList<Package> Items { get; init; } = Array.Empty<Package>();
        public IReadOnlyList<HiddenProgram> Hidden { get; init; } = Array.Empty<HiddenProgram>();
        public IReadOnlyList<OperationResult> Operations { get; init; } = Array.Empty<OperationResult>();
        public IReadOnlyList<string> Warnings { get; init; } = Array.Empty<string>();
        public string Error { get; init; }
    }

    public static class CapioClient
    {
        /// <summary>The folder Capio runs from: beside Roda.exe, where Roda's setup puts its starting copy, until Roda's
        /// start-up names the Spoke Manager, which knows a newer one.</summary>
        public static Func<string> Folder { get; set; } = () => AppContext.BaseDirectory;

        internal static readonly JsonSerializerOptions Json = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            Converters = { new JsonStringEnumConverter() },
        };

        public static Task<CapioAnswer> UpdatesAsync() => AskAsync("updates", "--include-held");

        public static Task<CapioAnswer> ListAsync() => AskAsync("list");

        /// <summary>Holds a program back: one version, until a date, or (neither given) until it is unheld.</summary>
        public static Task HoldAsync(PackageKey key, string skipVersion = null, DateOnly? until = null)
        {
            var args = new List<string> { "hold", key.Id, "--source", key.Source };
            if (skipVersion != null) args.AddRange(new[] { "--skip", skipVersion });
            if (until is DateOnly day) args.AddRange(new[] { "--until", day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) });
            return AskAsync(args.ToArray());
        }

        public static Task UnholdAsync(PackageKey key) => AskAsync("unhold", key.Id, "--source", key.Source);

        /// <summary>The person says a program linked to its package by its name only really is that program.</summary>
        public static Task ConfirmAsync(PackageKey key) => AskAsync("confirm", key.Id, "--source", key.Source);

        internal static async Task<OperationResult> RunAsync(ProgramOperation op)
        {
            List<string> args = CapioProgram.Arguments(op.Kind.ToString().ToLowerInvariant(), op.Source, op.Id, op.Fallback,
                accept: op.Kind == OperationKind.Install);
            return (await AskAsync(args.ToArray()).ConfigureAwait(false)).Operations.Single();
        }

        internal static CapioAnswer Parse(string json)
        {
            var answer = JsonSerializer.Deserialize<CapioAnswer>(json, Json);
            return answer.Error == null ? answer : throw new InvalidOperationException(answer.Error);
        }

        private static async Task<CapioAnswer> AskAsync(params string[] args) =>
            Parse(await CapioProgram.RunAsync(Folder(), args).ConfigureAwait(false));
    }
}
