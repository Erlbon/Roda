using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Roda.Places;

namespace Roda.ActionCentre
{
    public sealed class VigilFinding
    {
        public string Id { get; init; }
        public string Area { get; init; }
        public string Mark { get; init; }
        public string Title { get; init; }
        public string Reason { get; init; }
        public string Where { get; init; }
    }

    public sealed class VigilSummary
    {
        public int ExitCode { get; init; }
        public List<string> Notes { get; init; } = new List<string>();
        public List<VigilFinding> Findings { get; init; } = new List<VigilFinding>();
    }

    /// <summary>
    /// Talks to external Spokes (Spoke-Vigil, Spoke-Generalmajor, PEroxide) from outside via CLI / process launch
    /// (ROADMAP section 5 &amp; 2503C / 1769). Roda works without any of them installed.
    /// </summary>
    public static class VigilRunnerBridge
    {
        public static string FindVigilExe() =>
            FindSpokeFile("Vigil", "Spoke-Vigil", "vigil.exe")
            ?? FirstExisting(Path.Combine(AppContext.BaseDirectory, "vigil.exe"));

        public static string FindGeneralmajorExe() =>
            FindSpokeFile("Generalmajor", "Spoke-Generalmajor", "Generalmajor.exe");

        public static (string PythonExe, string ScriptPath)? FindPeroxide()
        {
            string spokes = RodaFolder.Spokes;
            string engPy = Path.Combine(spokes, "Peroxide", "engine", "python.exe");
            string engScript = Path.Combine(spokes, "Peroxide", "engine", "app", "peroxide.py");
            if (File.Exists(engPy) && File.Exists(engScript)) return (engPy, engScript);

            string direct = Path.Combine(spokes, "Peroxide", "peroxide.py");
            if (File.Exists(direct)) return ("python", direct);
            return null;
        }

        private static string FindSpokeFile(string newName, string oldName, string fileName)
        {
            string localPrograms = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs");
            return FirstExisting(
                Path.Combine(RodaFolder.Spokes, newName, fileName),
                Path.Combine(localPrograms, oldName, fileName));
        }

        private static string FirstExisting(params string[] paths) =>
            paths.FirstOrDefault(p => !string.IsNullOrEmpty(p) && File.Exists(p));

        /// <summary>Parses Vigil's JSON report (`vigil check --live --json -`). Null on invalid JSON.</summary>
        public static VigilSummary ParseReport(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try
            {
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;
                if (root.ValueKind != JsonValueKind.Object) return null;

                int exitCode = root.TryGetProperty("exitCode", out var ec) && ec.TryGetInt32(out int code) ? code : 0;
                var notes = new List<string>();
                if (root.TryGetProperty("notes", out var nEl) && nEl.ValueKind == JsonValueKind.Array)
                {
                    foreach (var n in nEl.EnumerateArray())
                        if (n.ValueKind == JsonValueKind.String) notes.Add(n.GetString());
                }

                var findings = new List<VigilFinding>();
                if (root.TryGetProperty("findings", out var fEl) && fEl.ValueKind == JsonValueKind.Array)
                {
                    foreach (var f in fEl.EnumerateArray())
                    {
                        if (f.ValueKind != JsonValueKind.Object) continue;
                        findings.Add(new VigilFinding
                        {
                            Id = Str(f, "id"),
                            Area = Str(f, "area"),
                            Mark = Str(f, "mark"),
                            Title = Str(f, "title"),
                            Reason = Str(f, "reason"),
                            Where = Str(f, "where"),
                        });
                    }
                }
                return new VigilSummary { ExitCode = exitCode, Notes = notes, Findings = findings };
            }
            catch (JsonException)
            {
                return null;
            }
        }

        /// <summary>Turns a parsed Vigil report into status-panel alerts (summary + up to 5 actionable items).</summary>
        public static List<Alert> ToAlerts(VigilSummary summary)
        {
            var alerts = new List<Alert>();
            if (summary == null) return alerts;

            var suspicious = summary.Findings.Where(f => IsMark(f.Mark, "suspicious")).ToList();
            var lookAt = summary.Findings.Where(f => IsMark(f.Mark, "lookAtThis")).ToList();

            if (suspicious.Count == 0 && lookAt.Count == 0)
            {
                alerts.Add(new Alert
                {
                    Key = "vigil:check",
                    Source = "Vigil",
                    Title = "This PC looks fine",
                    Message = summary.Notes.Count > 0 ? summary.Notes[0] : "No suspicious programs, certificates or low drives found.",
                    Colour = AlertColour.Green,
                    Urgency = AlertUrgency.Normal,
                });
                return alerts;
            }

            bool red = suspicious.Count > 0;
            string title = red
                ? $"Check this PC: {suspicious.Count} suspicious, {lookAt.Count} to look at"
                : lookAt.Count == 1
                    ? "Check this PC: 1 item to look at"
                    : $"Check this PC: {lookAt.Count} items to look at";
            alerts.Add(new Alert
            {
                Key = "vigil:check",
                Source = "Vigil",
                Title = title,
                Message = "Open each item below for details.",
                Colour = red ? AlertColour.Red : AlertColour.Yellow,
                Urgency = red ? AlertUrgency.Urgent : AlertUrgency.Normal,
            });

            foreach (var f in suspicious.Concat(lookAt).Take(5))
            {
                bool isSusp = IsMark(f.Mark, "suspicious");
                alerts.Add(new Alert
                {
                    Key = "vigil:finding:" + (f.Id ?? f.Title),
                    Source = string.IsNullOrEmpty(f.Area) ? "Vigil" : "Vigil · " + f.Area,
                    Title = f.Title ?? "Needs attention",
                    Message = string.IsNullOrEmpty(f.Where) ? f.Reason : $"{f.Reason} ({f.Where})",
                    Colour = isSusp ? AlertColour.Red : AlertColour.Yellow,
                    Urgency = isSusp ? AlertUrgency.Urgent : AlertUrgency.Normal,
                });
            }
            return alerts;
        }

        private static bool IsMark(string value, string expected) =>
            !string.IsNullOrEmpty(value) && value.Equals(expected, StringComparison.OrdinalIgnoreCase);

        private static string Str(JsonElement obj, string prop) =>
            obj.TryGetProperty(prop, out var el) && el.ValueKind == JsonValueKind.String ? el.GetString() : null;

        /// <summary>Runs "Check this PC" (2503C) in the background and posts the results to the status panel.</summary>
        public static void RunCheckThisPc(AlertCenter center, Action openSpokes = null)
        {
            if (center == null) return;
            string exe = FindVigilExe();
            if (exe == null)
            {
                var missing = new Alert
                {
                    Key = "vigil:check",
                    Source = "Vigil",
                    Title = "Spoke-Vigil is not installed",
                    Message = "Install Spoke-Vigil from Settings > Spokes to run Check this PC.",
                    Colour = AlertColour.Neutral,
                    ActionText = openSpokes != null ? "Open Spokes..." : null,
                    Act = openSpokes,
                };
                center.Post(missing);
                return;
            }

            center.Post(new Alert
            {
                Key = "vigil:check",
                Source = "Vigil",
                Title = "Checking this PC...",
                Message = "Running Vigil checks in the background.",
                Colour = AlertColour.Blue,
            });

            Task.Run(() =>
            {
                try
                {
                    var psi = new ProcessStartInfo(exe, "check --live --json -")
                    {
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        CreateNoWindow = true,
                    };
                    using var p = Process.Start(psi);
                    if (p == null) return (null, "Could not start vigil.exe.");
                    string stdout = p.StandardOutput.ReadToEnd();
                    string stderr = p.StandardError.ReadToEnd();
                    p.WaitForExit(60_000);
                    var parsed = ParseReport(stdout);
                    if (parsed == null)
                        return (null, string.IsNullOrWhiteSpace(stderr) ? "Vigil returned an unreadable report." : stderr.Trim());
                    return (parsed, (string)null);
                }
                catch (Exception ex)
                {
                    return ((VigilSummary)null, ex.Message);
                }
            }).ContinueWith(t =>
            {
                var disp = System.Windows.Application.Current?.Dispatcher;
                Action finish = () =>
                {
                    var (summary, err) = t.Result;
                    if (summary == null)
                    {
                        center.Post(new Alert
                        {
                            Key = "vigil:check",
                            Source = "Vigil",
                            Title = "Check this PC could not finish",
                            Message = err ?? "Unknown error.",
                            Colour = AlertColour.Yellow,
                        });
                        return;
                    }
                    foreach (var a in ToAlerts(summary))
                        center.Post(a);
                };
                if (disp != null) disp.BeginInvoke(finish);
                else finish();
            });
        }

        /// <summary>Launches PEroxide (--live preview) if installed, else Windows Storage Cleanup.</summary>
        public static void LaunchCleanup(string driveRoot)
        {
            var px = FindPeroxide();
            if (px != null)
            {
                try
                {
                    string work = Path.Combine(RodaFolder.LocalData, "PeroxideLive");
                    Directory.CreateDirectory(work);
                    string outJson = Path.Combine(work, "preview.json");
                    string target = string.IsNullOrWhiteSpace(driveRoot) ? "" : $" --target \"{driveRoot}\"";
                    string args = $"-I \"{px.Value.ScriptPath}\" run --live{target} --mode preview --opts system.tmp,system.logs,peroxide.shader_cache --work \"{work}\" --out \"{outJson}\"";
                    Process.Start(new ProcessStartInfo(px.Value.PythonExe, args) { UseShellExecute = false, CreateNoWindow = true });
                    return;
                }
                catch { }
            }

            try
            {
                if (!ManagedShell.Common.Helpers.EnvironmentHelper.IsAppRunningAsShell)
                    Process.Start(new ProcessStartInfo("ms-settings:storagesense") { UseShellExecute = true });
                else
                    Process.Start(new ProcessStartInfo("cleanmgr.exe") { UseShellExecute = true });
            }
            catch { }
        }

        /// <summary>Launches Spoke-Generalmajor's disk map if installed, else opens the drive in Explorer.</summary>
        public static void LaunchDiskMap(string driveRoot)
        {
            string gm = FindGeneralmajorExe();
            if (gm != null)
            {
                try
                {
                    Process.Start(new ProcessStartInfo(gm) { UseShellExecute = true });
                    return;
                }
                catch { }
            }
            if (!string.IsNullOrWhiteSpace(driveRoot) && Directory.Exists(driveRoot))
            {
                try { Process.Start(new ProcessStartInfo("explorer.exe", $"\"{driveRoot}\"") { UseShellExecute = true }); }
                catch { }
            }
        }
    }
}
