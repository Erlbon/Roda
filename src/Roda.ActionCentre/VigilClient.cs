// Roda addition (22 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
// Roda's side of Spoke-Vigil, the PC's watchman: starting vigil.exe and reading its answer. Roda loads none of Vigil's
// code, so a new Vigil needs no new Roda. The JSON is the one Vigil's docs/DEVELOPING.md names; fields are only added. Never in RodaPE.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Roda.Common.Localization;

namespace Roda.ActionCentre
{
    public enum Mark { Known, LooksFine, LookAtThis, Suspicious }

    public sealed record Finding(string Id, string Area, Mark Mark, string Title, string Reason, string Where, TurnOffKey Off = null);

    /// <summary>Where a startup entry lives, for switching it off (see <see cref="StartupTurnOff"/>).</summary>
    public sealed record TurnOffKey(string Kind, string Where, string Name = null);

    public sealed record VigilReport(IReadOnlyList<string> Notes, IReadOnlyList<Finding> Findings);

    public static class VigilProgram
    {
        /// <summary>The folder Vigil runs from: beside Roda.exe, where Roda's setup puts its starting copy, until Roda's
        /// start-up names the Spoke Manager, which knows a newer one. The administrator copy of Roda never gets that far,
        /// so it runs only what is beside it.</summary>
        public static Func<string> Folder { get; set; } = () => AppContext.BaseDirectory;

        private static readonly JsonSerializerOptions Json = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            Converters = { new JsonStringEnumConverter() },
        };

        public static VigilReport Check() => Run("check", "--live");

        /// <summary>Every startup entry. <paramref name="asNew"/>: the caller asks because the entry is new, so that costs it no points.</summary>
        public static VigilReport Startup(bool asNew) =>
            asNew ? Run("startup", "--live", "--no-boot", "--new") : Run("startup", "--live", "--no-boot");

        public static VigilReport Parse(string json)
        {
            var answer = JsonSerializer.Deserialize<Answer>(json, Json);
            return new VigilReport(answer.Notes, answer.Findings
                .Select(f => new Finding(f.Id, f.Area, f.Mark, f.Title, InUsersLanguage(f), f.Where, f.Off)).ToList());
        }

        /// <summary>The joined reason is in no translation table; its parts are. A Vigil before 0.1.0.2 gives no parts.</summary>
        private static string InUsersLanguage(AnswerFinding f) =>
            f.Reasons?.Count > 0 ? string.Join(" ", f.Reasons.Select(AutoTranslate.Text)) : f.Reason;

        private sealed record Answer(IReadOnlyList<string> Notes, IReadOnlyList<AnswerFinding> Findings);

        private sealed record AnswerFinding(string Id, string Area, Mark Mark, string Title, string Reason, string Where,
            TurnOffKey Off = null, IReadOnlyList<string> Reasons = null);

        private static VigilReport Run(params string[] args)
        {
            var start = new ProcessStartInfo(Path.Combine(Folder(), "vigil.exe"))
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
            };
            start.Environment.Remove("DOTNET_STARTUP_HOOKS");   // the administrator step starts it too: only Vigil's own code runs in it
            foreach (string a in args) start.ArgumentList.Add(a);
            using var p = Process.Start(start);
            var error = p.StandardError.ReadToEndAsync();
            string json = p.StandardOutput.ReadToEnd();
            p.WaitForExit();
            if (p.ExitCode is 0 or 1 or 2) return Parse(json);   // nothing to look at, some to look at, some suspicious
            string why = error.Result.Trim();
            throw new InvalidOperationException(why.Length > 0 ? why : $"vigil.exe ended with code {p.ExitCode}");
        }
    }
}
#endif
