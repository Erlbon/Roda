// Roda addition (17 Dec 2026, ROADMAP 3ba: 3660B 3661B 3664A 3665A 3666B). Licensed under the Apache License 2.0, like
// the rest of this tree. The info screen: an old Android phone that shows Roda's alerts through PhoneBox's own agent
// (ersinkoc/phonebox, MIT, a program of its own that Roda fetches as a part and never links to). Roda only sends; nothing
// on the phone makes Roda act (G15, read-only first). From this PC the agent takes pushes without a key (its guide,
// "Webhooks"), and refuses any Host other than 127.0.0.1 or localhost.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Roda.Common.Localization;

namespace Roda.ActionCentre
{
    /// <summary>PhoneBox's settings file (config.json), as Roda starts the agent with it.</summary>
    public static class InfoScreenSettings
    {
        public const string PageId = "roda";

        private static readonly JsonSerializerOptions Indented = new JsonSerializerOptions { WriteIndented = true };

        /// <summary>
        /// 3664A: the settings with adbPath set to scrcpy's adb, so one adb serves the Phone room and the info screen.
        /// With no file yet only adbPath is written; the agent fills in its own defaults (its pages among them) and
        /// writes the file back on its first start. Null when the file already says so.
        /// </summary>
        public static string Prepare(string existing, string adbPath)
        {
            JsonObject config = existing == null ? new JsonObject() : JsonNode.Parse(existing, documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }).AsObject();
            if (existing != null && (string)config["adbPath"] == adbPath) return null;
            config["adbPath"] = adbPath;
            return config.ToJsonString(Indented);
        }

        /// <summary>
        /// 3666B: the settings with Roda's page first: the alerts, do not disturb and updates waiting, beside PhoneBox's
        /// own clock and CPU. Null when there is a Roda page already, or before the agent has written its pages (a list
        /// of pages Roda wrote first would keep the agent's own defaults out).
        /// </summary>
        public static string WithRodaPage(string existing)
        {
            JsonObject config = JsonNode.Parse(existing).AsObject();
            if (config["pages"] is not JsonArray pages || pages.Count == 0) return null;
            if (pages.Any(p => (string)p?["id"] == PageId)) return null;
            pages.Insert(0, new JsonObject
            {
                ["id"] = PageId,
                ["title"] = "Roda",
                ["widgets"] = new JsonArray
                {
                    Widget("push", 0, 0, 7, 6, new JsonObject { ["key"] = InfoScreenFeed.AlertsKey, ["title"] = DisplayString.Translate("Roda alerts"), ["style"] = "list" }),
                    Widget("clock", 7, 0, 5, 2, new JsonObject { ["weather"] = false }),
                    Widget("stat", 7, 2, 5, 2, new JsonObject { ["metric"] = "cpu" }),
                    Widget("push", 7, 4, 2, 2, new JsonObject { ["key"] = InfoScreenFeed.DndKey, ["title"] = DisplayString.Translate("Do not disturb") }),
                    Widget("push", 9, 4, 3, 2, new JsonObject { ["key"] = InfoScreenFeed.UpdatesKey, ["title"] = DisplayString.Translate("Updates waiting") }),
                },
            });
            return config.ToJsonString(Indented);
        }

        private static JsonObject Widget(string type, int x, int y, int w, int h, JsonObject options) =>
            new JsonObject { ["type"] = type, ["x"] = x, ["y"] = y, ["w"] = w, ["h"] = h, ["options"] = options };
    }

    /// <summary>
    /// 3660B 3661B: keeps the agent's pushed values in step with Roda: the status panel's alerts as one list (held ones
    /// wait, as in the panel), whether do not disturb is on, and how many updates wait; a new urgent alert also pops up
    /// on the phone. Only what changed since the agent last took it is sent, so a missed push is sent again next time.
    /// </summary>
    public sealed class InfoScreenFeed
    {
        public const string AlertsKey = "roda-alerts";
        public const string DndKey = "roda-dnd";
        public const string UpdatesKey = "roda-updates";

        private readonly AlertCenter _center;
        private readonly Func<string, string, Task<bool>> _post;
        private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);
        private readonly Dictionary<string, string> _sent = new Dictionary<string, string>();
        private readonly HashSet<Guid> _popped = new HashSet<Guid>();
        private int _updates;

        /// <param name="post">Sends a JSON body to a path of the agent's; true when the agent took it.</param>
        public InfoScreenFeed(AlertCenter center, Func<string, string, Task<bool>> post)
        {
            _center = center;
            _post = post;
            _center.Changed += (s, e) => _ = SyncAsync();
        }

        public void SetUpdatesWaiting(int count)
        {
            _updates = count;
            _ = SyncAsync();
        }

        /// <summary>For an agent started again: one that was ended may not have kept the last values (it saves them
        /// after a moment), so every value is sent again. Alerts that already popped up do not pop up twice.</summary>
        public Task ResendAsync()
        {
            _sent.Clear();
            return SyncAsync();
        }

        /// <summary>Call on the alert store's thread (the UI thread).</summary>
        public async Task SyncAsync()
        {
            await _gate.WaitAsync();
            try
            {
                IReadOnlyList<Alert> visible = _center.Visible;
                var values = new Dictionary<string, string>
                {
                    [AlertsKey] = AlertsJson(visible),
                    [DndKey] = new JsonObject { ["value"] = DisplayString.Translate(_center.Dnd.Any ? "On" : "Off") }.ToJsonString(),
                    [UpdatesKey] = new JsonObject { ["value"] = _updates, ["level"] = _updates > 0 ? "warn" : "ok" }.ToJsonString(),
                };
                foreach (var (key, body) in values)
                    if (!(_sent.TryGetValue(key, out string last) && last == body) && await _post("/api/push/" + key, body)) _sent[key] = body;

                _popped.IntersectWith(visible.Select(a => a.Id));
                foreach (Alert alert in visible.Where(a => a.Urgency == AlertUrgency.Urgent && !_popped.Contains(a.Id)).ToList())
                    if (await _post("/api/notify", NotifyJson(alert))) _popped.Add(alert.Id);
            }
            finally
            {
                _gate.Release();
            }
        }

        public static string AlertsJson(IEnumerable<Alert> alerts)
        {
            var items = new JsonArray();
            foreach (Alert a in alerts)
                items.Add(new JsonObject { ["label"] = DisplayString.Translate(a.Title ?? a.Source ?? ""), ["value"] = DisplayString.Translate(a.Message ?? ""), ["level"] = Level(a) });
            return new JsonObject { ["title"] = DisplayString.Translate("Roda alerts"), ["items"] = items }.ToJsonString();
        }

        public static string NotifyJson(Alert a) => new JsonObject
        {
            ["title"] = DisplayString.Translate(a.Title ?? a.Source ?? "Roda"),
            ["text"] = DisplayString.Translate(a.Message ?? a.Source ?? ""),
            ["level"] = Level(a),
            ["wake"] = true,
        }.ToJsonString();

        /// <summary>The colour the panel gives the alert, in PhoneBox's words; an urgent alert with no colour is an error.</summary>
        public static string Level(Alert a) => a.Colour switch
        {
            AlertColour.Red => "error",
            AlertColour.Yellow => "warn",
            AlertColour.Green => "ok",
            _ => a.Urgency == AlertUrgency.Urgent ? "error" : "info",
        };
    }

    /// <summary>What the "Put PhoneBox on the phone" button can do now, from the agent's /api/info.</summary>
    public enum AppInstall { NoAgent, NoPhone, NeedsAllow, AlreadyThere, Install }

    /// <summary>
    /// 3668C: PhoneBox's app goes onto the phone only when the person presses the button (never offered by Roda: next
    /// to screen mirroring an offer is too easy to misunderstand). The agent installs it itself; Roda reads what the
    /// agent sees and says what to do on the phone.
    /// </summary>
    public static class InfoScreenPhone
    {
        public static AppInstall Plan(string infoJson)
        {
            if (infoJson == null) return AppInstall.NoAgent;
            using var doc = JsonDocument.Parse(infoJson);
            bool Any(string name) => doc.RootElement.TryGetProperty(name, out var list) && list.ValueKind == JsonValueKind.Array && list.GetArrayLength() > 0;
            if (Any("appMissing")) return AppInstall.Install;
            if (Any("unauthorized")) return AppInstall.NeedsAllow;
            return Any("devices") ? AppInstall.AlreadyThere : AppInstall.NoPhone;
        }

        /// <summary>The words for what cannot be done yet; null when the install can go ahead.</summary>
        public static string Say(AppInstall plan) => plan switch
        {
            AppInstall.NoAgent => DisplayString.Translate("PhoneBox is not running yet. Wait a moment and try again."),
            AppInstall.NoPhone => DisplayString.Translate("No phone is plugged in. On the phone, turn on USB debugging in Developer options, then plug it in with a USB cable and press the button again."),
            AppInstall.NeedsAllow => DisplayString.Translate("A question is waiting on the phone's screen. Tick Always allow from this computer, tap Allow, then press the button again."),
            AppInstall.AlreadyThere => DisplayString.Translate("The PhoneBox app is already on the phone."),
            _ => null,
        };
    }

    public enum AgentStart { NoAnswer, AlreadyRunning, Started }

    /// <summary>3665A: PhoneBox's agent, started by Roda and left running when Roda closes or restarts.</summary>
    public static class InfoScreenAgent
    {
        private const string Address = "http://127.0.0.1:8765";
        private const string PageMarker = "roda-page-added";
        private static readonly HttpClient Http = new HttpClient { BaseAddress = new Uri(Address), Timeout = TimeSpan.FromSeconds(5) };

        /// <summary>The agent's answer is the only test of whether it runs: it may be stopped from its tray icon at any time.</summary>
        public static async Task<bool> PostAsync(string path, string json)
        {
            try
            {
                using var answer = await Http.PostAsync(path, new StringContent(json, Encoding.UTF8, "application/json"));
                return answer.IsSuccessStatusCode;
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException)
            {
                return false;
            }
        }

        /// <summary>
        /// Ends the agent that runs from the part's folder before an update or a removal replaces its files (a running
        /// exe cannot be deleted, and the update would leave the folder half emptied). PhoneBox has no stop command: its
        /// /api/restart starts it again from the same files. An agent run from anywhere else is left alone.
        /// Also for Spoke-Ego's daemon, which has no stop command either.
        /// </summary>
        public static async Task StopAsync(string partFolder, string program = "PhoneBoxAgent")
        {
            foreach (Process agent in Process.GetProcessesByName(program))
            {
                using (agent)
                {
                    string exe;
                    try { exe = agent.MainModule?.FileName; }
                    catch (Exception ex) when (ex is System.ComponentModel.Win32Exception || ex is InvalidOperationException) { continue; }
                    if (!RunsFrom(exe, partFolder)) continue;
                    try { agent.Kill(); }
                    catch (InvalidOperationException) { continue; }   // it ended by itself meanwhile
                    using var wait = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                    try { await agent.WaitForExitAsync(wait.Token); }
                    catch (OperationCanceledException) { }
                }
            }
        }

        /// <summary>True when the exe is inside the folder; C:\Roda\PhoneBox does not hold C:\Roda\PhoneBox settings.</summary>
        public static bool RunsFrom(string exe, string folder)
        {
            if (string.IsNullOrEmpty(exe) || string.IsNullOrEmpty(folder)) return false;
            string root = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            return Path.GetFullPath(exe).StartsWith(root, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// 3668C: asks the agent to put its app on the phone, when its /api/info says one lacks it. The agent downloads
        /// the APK, checks it against the release's SHA256SUMS and installs it with adb (minutes on a slow line).
        /// Returns what to tell the person.
        /// </summary>
        public static async Task<string> PutAppOnPhoneAsync()
        {
            string info;
            try { info = await Http.GetStringAsync("/api/info"); }
            catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException) { info = null; }
            AppInstall plan = InfoScreenPhone.Plan(info);
            if (plan != AppInstall.Install) return InfoScreenPhone.Say(plan);
            try
            {
                using var slow = new HttpClient { BaseAddress = new Uri(Address), Timeout = TimeSpan.FromMinutes(5) };
                using var answer = await slow.PostAsync("/api/phone/install", new StringContent("", Encoding.UTF8, "application/json"));
                if (answer.IsSuccessStatusCode) return DisplayString.Translate("The PhoneBox app is on the phone. Open it there to connect.");
                using var doc = JsonDocument.Parse(await answer.Content.ReadAsStringAsync());
                string why = doc.RootElement.TryGetProperty("error", out var e) ? e.GetString() : null;
                return DisplayString.Translate("PhoneBox could not put its app on the phone: ") + why;
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException || ex is JsonException)
            {
                return DisplayString.Translate("PhoneBox could not put its app on the phone: ") + ex.Message;
            }
        }

        /// <summary>The settings file the running agent uses (its /api/info); null when no agent answers.</summary>
        private static async Task<string> RunningConfigAsync()
        {
            try
            {
                using var doc = JsonDocument.Parse(await Http.GetStringAsync("/api/info"));
                return doc.RootElement.TryGetProperty("configPath", out var p) ? p.GetString() ?? "" : "";
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException)
            {
                return null;
            }
        }

        /// <summary>
        /// Starts the agent with Roda's settings file, unless an agent answers already (PhoneBox allows one, and a second
        /// start only opens its settings page). Roda's page is added once, after the agent's first start has written its
        /// own pages.
        /// </summary>
        public static async Task<AgentStart> StartAsync(string exe, string settingsFolder, string adbPath)
        {
            var result = AgentStart.AlreadyRunning;
            string config = Path.Combine(settingsFolder, "config.json");
            Directory.CreateDirectory(settingsFolder);
            string prepared = InfoScreenSettings.Prepare(File.Exists(config) ? File.ReadAllText(config) : null, adbPath);
            if (prepared != null) File.WriteAllText(config, prepared);

            string running = await RunningConfigAsync();
            if (running == null)
            {
                Process.Start(new ProcessStartInfo(exe) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(exe), ArgumentList = { "--config", config } })?.Dispose();
                for (int i = 0; i < 30 && running == null; i++)
                {
                    await Task.Delay(1000);
                    running = await RunningConfigAsync();
                }
                if (running == null) return AgentStart.NoAnswer;
                result = AgentStart.Started;
            }

            // an agent the person started with settings of their own keeps its pages
            string marker = Path.Combine(settingsFolder, PageMarker);
            if (!File.Exists(marker) && running.Length > 0 && string.Equals(Path.GetFullPath(running), Path.GetFullPath(config), StringComparison.OrdinalIgnoreCase)
                && InfoScreenSettings.WithRodaPage(File.ReadAllText(config)) is string withPage)
            {
                File.WriteAllText(config, withPage);
                File.WriteAllText(marker, "");
            }
            return result;
        }
    }
}
