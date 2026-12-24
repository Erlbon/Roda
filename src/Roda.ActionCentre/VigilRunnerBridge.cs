using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Roda.Common.Localization;
using Roda.Places;

namespace Roda.ActionCentre
{
    /// <summary>
    /// "Check this PC" (2503C) with Spoke-Vigil (<see cref="VigilProgram"/>), and the low-disk hand-off (1769) to
    /// Spoke-Generalmajor and PEroxide, started from outside (ROADMAP section 5): Roda works without either installed.
    /// </summary>
    public static class VigilRunnerBridge
    {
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

#if !RODAPE
        /// <summary>Turns a Vigil report into status-panel alerts (summary + up to 5 actionable items).</summary>
        public static List<Alert> ToAlerts(VigilReport report)
        {
            var alerts = new List<Alert>();
            var suspicious = report.Findings.Where(f => f.Mark == Mark.Suspicious).ToList();
            // 3223B: the startup check is one line with a button to the list; a suspicious startup item still stands alone
            var startupLook = report.Findings.Where(f => f.Area == "Startup" && f.Mark == Mark.LookAtThis).ToList();
            var lookAt = report.Findings.Where(f => f.Mark == Mark.LookAtThis && f.Area != "Startup").ToList();

            if (suspicious.Count == 0 && lookAt.Count == 0 && startupLook.Count == 0)
            {
                alerts.Add(new Alert
                {
                    Key = "vigil:check",
                    Source = "Vigil",
                    Title = "This PC looks fine",
                    Message = string.Join(" ", report.Notes.Prepend("No suspicious programs, certificates or low drives found.").Take(3).Select(AutoTranslate.Text)),
                    Colour = AlertColour.Green,
                    Urgency = AlertUrgency.Normal,
                });
                return alerts;
            }

            bool red = suspicious.Count > 0;
            string title = red
                ? $"Check this PC: {suspicious.Count} suspicious, {lookAt.Count} to look at"
                : lookAt.Count == 0
                    ? "Check this PC: only startup items to look at"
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

            // boot findings are one line, so they do not use up the places of the other checks
            var boot = lookAt.Where(f => f.Area == "Boot time").ToList();
            foreach (var f in suspicious.Concat(lookAt.Except(boot)).Take(5))
            {
                bool isSusp = f.Mark == Mark.Suspicious;
                alerts.Add(new Alert
                {
                    // Vigil's id names the check, not the thing: two added certificates share it
                    Key = "vigil:finding:" + f.Id + ":" + (f.Where ?? f.Title),
                    Source = "Vigil · " + f.Area,
                    Title = f.Title,
                    Message = string.IsNullOrEmpty(f.Where) ? f.Reason : $"{f.Reason} ({f.Where})",
                    Colour = isSusp ? AlertColour.Red : AlertColour.Yellow,
                    Urgency = isSusp ? AlertUrgency.Urgent : AlertUrgency.Normal,
                });
            }
            if (boot.Count > 0)
            {
                alerts.Add(new Alert
                {
                    Key = "vigil:boot",
                    Source = "Vigil · Boot time",
                    Title = $"Boot time: {boot.Count} to look at",
                    Message = string.Join(". ", boot.Select(f => AutoTranslate.Text(f.Title))) + ".",
                    Colour = AlertColour.Yellow,
                    Urgency = AlertUrgency.Normal,
                });
            }
            if (startupLook.Count > 0)
            {
                alerts.Add(new Alert
                {
                    Key = "vigil:startup",
                    Source = "Vigil · Startup",
                    Title = $"Startup: {startupLook.Count} to look at",
                    Message = "Programs, services, tasks and browser settings that start by themselves.",
                    Colour = AlertColour.Yellow,
                    Urgency = AlertUrgency.Normal,
                    ActionText = "Open the list",
                    Act = () => StartupList.Open?.Invoke(),
                });
            }
            return alerts;
        }

        /// <summary>Runs "Check this PC" (2503C) in the background and posts the results to the status panel.</summary>
        public static void RunCheckThisPc(AlertCenter center)
        {
            if (center == null) return;
            center.Post(new Alert
            {
                Key = "vigil:check",
                Source = "Vigil",
                Title = "Checking this PC...",
                Message = "Running Vigil checks in the background.",
                Colour = AlertColour.Blue,
            });

            Task.Run(() => VigilProgram.Check()).ContinueWith(t =>
            {
                var disp = System.Windows.Application.Current?.Dispatcher;
                Action finish = () =>
                {
                    if (t.IsFaulted)
                    {
                        center.Post(new Alert
                        {
                            Key = "vigil:check",
                            Source = "Vigil",
                            Title = "Check this PC could not finish",
                            Message = t.Exception.GetBaseException().Message,
                            Colour = AlertColour.Yellow,
                        });
                        return;
                    }
                    // the panel shows the newest first: posted backwards, the summary is above its "items below"
                    foreach (var a in Enumerable.Reverse(ToAlerts(t.Result)))
                        center.Post(a);
                };
                if (disp != null) disp.BeginInvoke(finish);
                else finish();
            });
        }
#endif

        /// <summary>Launches PEroxide (--live preview) if installed, else Windows Storage Cleanup. Looking is true when the
        /// PEroxide preview started; Error is why nothing started (null when Windows' own cleanup opened).</summary>
        public static (bool Looking, string Error) LaunchCleanup(string driveRoot)
        {
            string error = null;
            var px = FindPeroxide();
            if (px != null)
            {
                try
                {
                    string work = Path.Combine(RodaFolder.LocalData, "PeroxideLive");
                    Directory.CreateDirectory(work);
                    string outJson = Path.Combine(work, "preview.json");
                    string args = FreeSpaceRules.PeroxideArgs(px.Value.ScriptPath, "preview", new[] { "system.tmp", "system.logs", "peroxide.shader_cache" }, driveRoot, work, outJson);
                    Process.Start(new ProcessStartInfo(px.Value.PythonExe, args) { UseShellExecute = false, CreateNoWindow = true });
                    return (true, null);
                }
                catch (Exception ex) { error = ex.Message; }
            }

            try
            {
                if (Roda.Common.WindowsAppsHost.SettingsCanOpen)
                    Process.Start(new ProcessStartInfo("ms-settings:storagesense") { UseShellExecute = true });
                else
                    Process.Start(new ProcessStartInfo("cleanmgr.exe") { UseShellExecute = true });
                return (false, null);
            }
            catch (Exception ex) { return (false, error ?? ex.Message); }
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
