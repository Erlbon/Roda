// Roda addition (10 Dec 2026, 2650-2669, ROADMAP 3ad). Licensed under the Apache License 2.0, like the rest of this tree.
// The Android room's engine: our Aesop Fenestra (github.com/Erlbon/aesop-fenestra, GPL-3.0-only), an outside program by
// section 5's rules. Roda only starts aesopfenestra.exe and reads what it prints (2656A); it never links Aesop Fenestra's code
// and never reads Aesop Fenestra's own files. Every call names Roda's prefix, C:\Roda\Android (2654B), through
// AESOP_FENESTRA_PREFIX, so the apps and their data are the same from Roda, a shortcut or a terminal.
//
// What an aesopfenestra.exe can do is read from "version --json" (its "features"). An older one, which has no such
// command, can still install, list (as text), launch and uninstall; Roda greys out the rest and says why.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading;

namespace Roda.Machines
{
    /// <summary>One Android app in the prefix, as Aesop Fenestra reports it.</summary>
    public sealed class AndroidApp
    {
        public string Package { get; set; }

        /// <summary>The app's own name ("OpenCalc"); the package when this Aesop Fenestra cannot read it.</summary>
        public string Label { get; set; }

        public string VersionName { get; set; }
        public long VersionCode { get; set; }
        public string LaunchActivity { get; set; }

        /// <summary>The APK's size in bytes.</summary>
        public long SourceSize { get; set; }

        /// <summary>The app's data in bytes; -1 when this Aesop Fenestra does not say.</summary>
        public long DataSize { get; set; } = -1;

        /// <summary>The SHA-256 of the signing certificate (inspect only); null when not known.</summary>
        public string SignerSha256 { get; set; }

        public string DisplayName => string.IsNullOrWhiteSpace(Label) ? Package : Label;
    }

    /// <summary>One app in F-Droid's list, as "fdroid search", "fdroid info" and "fdroid updates" give it (2669A).</summary>
    public sealed class FDroidApp
    {
        public string Package { get; init; }
        public string Label { get; init; }
        public string Summary { get; init; }

        /// <summary>The app's picture on this PC; null when Aesop Fenestra has not fetched it.</summary>
        public string Icon { get; init; }

        public string VersionName { get; init; }

        /// <summary>The download in bytes; -1 when Aesop Fenestra does not say.</summary>
        public long DownloadSize { get; init; }

        public string License { get; init; }
        public IReadOnlyList<FDroidWarning> AntiFeatures { get; init; }

        /// <summary>Why the app cannot run here ("min_sdk"); empty when it can.</summary>
        public IReadOnlyList<string> Blocks { get; init; }

        /// <summary>What may go wrong here ("native_code").</summary>
        public IReadOnlyList<string> Warnings { get; init; }

        /// <summary>"none_found" or "possible"; null when Aesop Fenestra does not say.</summary>
        public string GoogleServices { get; init; }

        public string InstalledVersionName { get; init; }
        public bool Update { get; init; }

        /// <summary>Plain text; "fdroid info" only.</summary>
        public string Description { get; init; }

        public string DisplayName => string.IsNullOrWhiteSpace(Label) ? Package : Label;
    }

    /// <summary>One of F-Droid's warnings about an app ("Ads"), with F-Droid's own name and reason when it gives them.</summary>
    public sealed record FDroidWarning(string Id, string Name, string Reason);

    /// <summary>A part of F-Droid's list ("fdroid search").</summary>
    public sealed class FDroidList
    {
        public IReadOnlyList<FDroidApp> Apps { get; init; }

        /// <summary>How many apps match in all.</summary>
        public int Total { get; init; }

        /// <summary>When F-Droid made the list; null when Aesop Fenestra does not say.</summary>
        public DateTime? Made { get; init; }

        /// <summary>Too old for Aesop Fenestra to fetch an app from it.</summary>
        public bool Stale { get; init; }
    }

    /// <summary>How far an "fdroid" run is: "download", "check", "store" or "install", and how much of it is done.</summary>
    public sealed record FDroidProgress(string Step, long Done, long Total);

    /// <summary>How an "fdroid" run ended: with its answer, or why not.</summary>
    public sealed class FDroidResult
    {
        /// <summary>Roda ended the run because it was asked to.</summary>
        public const string Stopped = "stopped";

        /// <summary>Roda ended the run because nothing came from it.</summary>
        public const string Silent = "silent";

        /// <summary>Null when the run failed.</summary>
        public JsonObject Answer { get; init; }

        /// <summary>Aesop Fenestra's word for the reason ("offline"), or one of the two above; null when there is none.</summary>
        public string Code { get; init; }

        public string Message { get; init; }
        public bool Ok => Answer != null;
    }

    /// <summary>The window size an app is started with (2661B).</summary>
    public enum AndroidSize { Phone, LargePhone, Tablet }

    /// <summary>What an aesopfenestra.exe can do (the words of "version --json"'s features list).</summary>
    public static class AesopFenestraFeature
    {
        public const string Prefix = "prefix";
        public const string ListJson = "list-json";
        public const string InspectJson = "inspect-json";
        public const string Icon = "icon";
        public const string KeepData = "keep-data";
        public const string Size = "size";
        public const string AppIdentity = "app-identity";
        public const string SignerCheck = "signer-check";
        public const string ClearData = "clear-data";
        public const string ClearCache = "clear-cache";
        public const string Docked = "docked";
        public const string FDroid = "fdroid";
        public const string ErrorFile = "error-file";
    }

    /// <summary>The answer of one aesopfenestra.exe run.</summary>
    public sealed class AesopFenestraResult
    {
        public int ExitCode { get; set; }
        public string Output { get; set; } = "";
        public string Error { get; set; } = "";
        public bool Ok => ExitCode == 0;

        /// <summary>What to tell the user when it failed: Aesop Fenestra's own last line on stderr, else the exit code.</summary>
        public string Message
        {
            get
            {
                string last = (Error ?? "").Split('\n').Select(l => l.Trim()).LastOrDefault(l => l.Length > 0);
                return last ?? MachinesText.L("Aesop Fenestra stopped with code {0}.", ExitCode);
            }
        }
    }

    /// <summary>Reads Aesop Fenestra's answers. Pure: no process, no files (the tests use it directly).</summary>
    public static class AesopFenestraOutput
    {
        /// <summary>"list --json": an array of apps. Null when the text is not such an array.</summary>
        public static List<AndroidApp> ParseListJson(string text)
        {
            JsonNode node;
            try { node = JsonNode.Parse(text ?? ""); }
            catch { return null; }
            if (node is not JsonArray array) return null;
            var apps = new List<AndroidApp>();
            foreach (JsonNode item in array)
            {
                AndroidApp app = ParseApp(item);
                if (app != null) apps.Add(app);
            }
            return apps;
        }

        /// <summary>"inspect --json": one app. Null when the text is not such an object.</summary>
        public static AndroidApp ParseInspectJson(string text)
        {
            try { return ParseApp(JsonNode.Parse(text ?? "")); }
            catch { return null; }
        }

        private static AndroidApp ParseApp(JsonNode item)
        {
            if (item is not JsonObject o) return null;
            string package = Str(o, "package");
            if (string.IsNullOrWhiteSpace(package)) return null;
            return new AndroidApp
            {
                Package = package,
                Label = Str(o, "label"),
                VersionName = Str(o, "version_name"),
                VersionCode = Num(o, "version_code", 0),
                LaunchActivity = Str(o, "launch_activity"),
                SourceSize = Num(o, "source_size", 0),
                DataSize = Num(o, "data_size", -1),
                SignerSha256 = Str(o, "signer_sha256"),
            };
        }

        private static string Str(JsonObject o, string key)
        {
            try { return o[key] is JsonValue v ? v.ToString() : null; }
            catch { return null; }
        }

        private static long Num(JsonObject o, string key, long fallback)
        {
            try { return o[key] is JsonValue v && long.TryParse(v.ToString(), out long n) ? n : fallback; }
            catch { return fallback; }
        }

        /// <summary>The text "list" of an Aesop Fenestra without --json:
        /// <code>
        /// org.example.app
        ///   launch activity: org.example.app.Main
        ///   source: C:\...\source.apk
        ///   size: 12345 bytes
        /// </code>
        /// or "no packages installed". The label is not known then: the package stands in for it.</summary>
        public static List<AndroidApp> ParseListText(string text)
        {
            var apps = new List<AndroidApp>();
            AndroidApp current = null;
            foreach (string raw in (text ?? "").Replace("\r", "").Split('\n'))
            {
                if (raw.Trim().Length == 0) continue;
                if (raw.Trim() == "no packages installed") continue;
                bool indented = raw.StartsWith(" ") || raw.StartsWith("\t");
                string line = raw.Trim();
                if (!indented)
                {
                    current = new AndroidApp { Package = line };
                    apps.Add(current);
                    continue;
                }
                if (current == null) continue;
                if (line.StartsWith("launch activity:", StringComparison.Ordinal))
                    current.LaunchActivity = line.Substring("launch activity:".Length).Trim();
                else if (line.StartsWith("size:", StringComparison.Ordinal))
                {
                    string n = line.Substring("size:".Length).Trim();
                    if (n.EndsWith(" bytes", StringComparison.Ordinal)) n = n.Substring(0, n.Length - " bytes".Length);
                    if (long.TryParse(n, out long size)) current.SourceSize = size;
                }
            }
            return apps;
        }

        /// <summary>"version --json"'s features. Empty when the text is not Aesop Fenestra's answer (an older Aesop Fenestra,
        /// which takes "version" for an APK and fails).</summary>
        public static HashSet<string> ParseFeatures(string text)
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (JsonNode.Parse(text ?? "") is JsonObject o && o["features"] is JsonArray a)
                    foreach (JsonNode f in a)
                        if (f is JsonValue v && v.ToString() is string s && s.Length > 0) set.Add(s);
            }
            catch { }
            return set;
        }

        /// <summary>What an error file says to the user: its first line. Null when it holds nothing.</summary>
        public static string LaunchError(string text) =>
            (text ?? "").Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0);

        /// <summary>"version --json"'s version; null when not given.</summary>
        public static string ParseVersion(string text)
        {
            try { return JsonNode.Parse(text ?? "") is JsonObject o && o["version"] is JsonValue v ? v.ToString() : null; }
            catch { return null; }
        }
    }

    /// <summary>Reads the answers of Aesop Fenestra's "fdroid" commands (item 9 of the contract in
    /// docs/android-room-handover.md): the first line on stdout is the whole answer, and stderr carries the progress.
    /// Pure, as <see cref="AesopFenestraOutput"/>.</summary>
    public static class FDroidOutput
    {
        /// <summary>One line of stderr as progress; null for any other line.</summary>
        public static FDroidProgress Progress(string line)
        {
            JsonObject o = Object(line);
            string step = Str(o, "progress");
            return step == null ? null : new FDroidProgress(step, Num(o, "done", 0), Num(o, "total", 0));
        }

        /// <summary>How a run ended, from its exit code, its first line on stdout and the other lines on stderr.</summary>
        public static FDroidResult Result(int exitCode, string firstLine, string errors)
        {
            JsonObject answer = Object(firstLine);
            var error = answer?["error"] as JsonObject;
            if (exitCode == 0 && answer != null && error == null) return new FDroidResult { Answer = answer };
            return new FDroidResult
            {
                Code = Str(error, "code"),
                Message = Str(error, "message") ?? (exitCode == 0
                    ? MachinesText.L("Aesop Fenestra gave an answer Roda cannot read.")
                    : new AesopFenestraResult { ExitCode = exitCode, Error = errors }.Message),
            };
        }

        public static FDroidList List(JsonObject answer) => new FDroidList
        {
            Apps = Apps(answer, "apps"),
            Total = (int)Num(answer, "total", 0),
            Made = Time(answer["index"] as JsonObject, "timestamp"),
            Stale = Flag(answer["index"] as JsonObject, "stale"),
        };

        public static IReadOnlyList<FDroidApp> Updates(JsonObject answer) => Apps(answer, "updates");

        /// <summary>The pictures of "fdroid images": each package's file on this PC.</summary>
        public static Dictionary<string, string> Pictures(JsonObject answer)
        {
            var files = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (JsonObject o in Objects(answer, "images"))
                if (Str(o, "kind") == "icon" && Str(o, "package") is string package && Str(o, "path") is string path) files[package] = path;
            return files;
        }

        /// <summary>The packages whose picture did not come for a cause that may pass (no line, a cut one, F-Droid's own
        /// fault). "fdroid images" ends with exit 0 even when every picture failed, so a package missing from
        /// <see cref="Pictures"/> has none, unless it is among these.</summary>
        public static HashSet<string> PicturesToTryAgain(JsonObject answer)
        {
            var again = new HashSet<string>(StringComparer.Ordinal);
            foreach (JsonObject o in Objects(answer, "failed"))
                if (Str(o, "package") is string package && Str(o["error"] as JsonObject, "code") is "offline" or "truncated" or "server") again.Add(package);
            return again;
        }

        /// <summary>One app; null when it has no package name.</summary>
        public static FDroidApp App(JsonObject o)
        {
            string package = Str(o, "package");
            if (string.IsNullOrWhiteSpace(package)) return null;
            return new FDroidApp
            {
                Package = package,
                Label = Str(o, "label"),
                Summary = Str(o, "summary"),
                Icon = Str(o, "icon"),
                VersionName = Str(o, "version_name"),
                DownloadSize = Num(o, "download_size", -1),
                License = Str(o, "license"),
                // "search" gives the ids alone, "info" each with F-Droid's name and reason
                AntiFeatures = Items(o, "anti_features").Select(n => n is JsonObject w
                    ? new FDroidWarning(Str(w, "id"), Str(w, "name"), Str(w, "reason"))
                    : new FDroidWarning(n.ToString(), null, null)).ToList(),
                Blocks = Items(o, "blocks").Select(n => n.ToString()).ToList(),
                Warnings = Items(o, "warnings").Select(n => n.ToString()).ToList(),
                GoogleServices = Str(o, "google_services"),
                InstalledVersionName = Str(o, "installed_version_name"),
                Update = Flag(o, "update"),
                Description = PlainText(Str(o, "description")),
            };
        }

        /// <summary>A description as plain text: F-Droid's may hold HTML tags, which Roda never interprets.</summary>
        public static string PlainText(string text)
        {
            if (text == null) return null;
            text = Regex.Replace(text, @"<\s*li\b[^>]*>", "\n\u2013 ", RegexOptions.IgnoreCase);
            text = Regex.Replace(text, @"<\s*(br|/p|/ul|/ol|/h\d)\b[^>]*>", "\n", RegexOptions.IgnoreCase);
            text = Regex.Replace(text, @"</?[a-zA-Z][^>]*>", "");
            return Regex.Replace(WebUtility.HtmlDecode(text).Replace("\r", ""), @"\n{3,}", "\n\n").Trim();
        }

        private static IReadOnlyList<FDroidApp> Apps(JsonObject answer, string key) =>
            Objects(answer, key).Select(App).Where(a => a != null).ToList();

        private static JsonObject Object(string line)
        {
            try { return JsonNode.Parse(line ?? "") as JsonObject; }
            catch (JsonException) { return null; }
        }

        private static IEnumerable<JsonNode> Items(JsonObject o, string key) =>
            (o[key] as JsonArray ?? new JsonArray()).Where(n => n != null);

        private static IEnumerable<JsonObject> Objects(JsonObject o, string key) => Items(o, key).OfType<JsonObject>();

        private static string Str(JsonObject o, string key) => (o?[key] as JsonValue)?.ToString();

        private static long Num(JsonObject o, string key, long fallback) => long.TryParse(Str(o, key), out long n) ? n : fallback;

        private static bool Flag(JsonObject o, string key) => Str(o, key) == "true";

        /// <summary>F-Droid's times are milliseconds since 1970.</summary>
        private static DateTime? Time(JsonObject o, string key)
        {
            long ms = Num(o, key, 0);
            return ms > 0 && ms <= DateTimeOffset.MaxValue.ToUnixTimeMilliseconds() ? DateTimeOffset.FromUnixTimeMilliseconds(ms).LocalDateTime : null;
        }
    }

    /// <summary>The command lines Roda gives aesopfenestra.exe. Pure (the tests read them).</summary>
    public static class AesopFenestraArgs
    {
        /// <summary>The window message that gives a docked app's window its title bar back (2664C): posted to the window, registered by name.</summary>
        public const string UndockMessage = "AesopFenestra.Undock";

        public static string SizeWord(AndroidSize size) => size switch
        {
            AndroidSize.LargePhone => "large",
            AndroidSize.Tablet => "tablet",
            _ => "phone",
        };

        public static List<string> List(bool json) => json ? new List<string> { "list", "--json" } : new List<string> { "list" };

        public static List<string> Inspect(string apk) => new List<string> { "inspect", "--json", apk };

        public static List<string> Install(string apk) => new List<string> { "install", apk };

        public static List<string> Uninstall(string package, bool keepData) =>
            keepData ? new List<string> { "uninstall", "--keep-data", package } : new List<string> { "uninstall", package };

        /// <summary>Starts an installed app; the size only when this Aesop Fenestra takes one (2661B), and the file for the
        /// reason when the app cannot start only when it can write one. With <paramref name="docked"/> (device pixels) the
        /// window has no title bar and no taskbar button and opens at that place, for a program that keeps it over a spot
        /// of its own (2664C); only when this Aesop Fenestra has the word "docked".</summary>
        public static List<string> Launch(string package, AndroidSize? size, string errorFile = null, (int X, int Y, int Width, int Height)? docked = null)
        {
            var args = new List<string> { "launch" };
            if (size != null) { args.Add("--size"); args.Add(SizeWord(size.Value)); }
            if (errorFile != null) { args.Add("--error-file"); args.Add(errorFile); }
            if (docked is { } d) { args.Add("--docked"); args.Add(string.Join(",", new[] { d.X, d.Y, d.Width, d.Height }.Select(n => n.ToString(System.Globalization.CultureInfo.InvariantCulture)))); }
            args.Add(package);
            return args;
        }

        public static List<string> Icon(string package, string pngPath, int pixels) =>
            new List<string> { "icon", package, pngPath, "--size", pixels.ToString(System.Globalization.CultureInfo.InvariantCulture) };

        public static List<string> ClearData(string package) => new List<string> { "clear-data", package };

        public static List<string> ClearCache(string package) => new List<string> { "clear-cache", package };

        public static List<string> FDroidRefresh() => new List<string> { "fdroid", "refresh" };

        /// <summary>No words = the most recently updated apps (4232A). The words are one argument, without the dashes
        /// they may start with: Aesop Fenestra would take those for a switch.</summary>
        public static List<string> FDroidSearch(string words, string locale, int limit)
        {
            var args = new List<string> { "fdroid", "search" };
            words = (words ?? "").Trim().TrimStart('-', ' ');
            if (words.Length > 0) args.Add(words);
            args.AddRange(new[] { "--locale", locale, "--limit", limit.ToString(System.Globalization.CultureInfo.InvariantCulture) });
            return args;
        }

        public static List<string> FDroidInfo(string package, string locale) => new List<string> { "fdroid", "info", package, "--locale", locale };

        public static List<string> FDroidUpdates(string locale) => new List<string> { "fdroid", "updates", "--locale", locale };

        public static List<string> FDroidGet(string package) => new List<string> { "fdroid", "get", package };

        public static List<string> FDroidImages(IEnumerable<string> packages, string locale) =>
            new List<string> { "fdroid", "images" }.Concat(packages).Concat(new[] { "--locale", locale }).ToList();

        /// <summary>True when this is the command line of an Aesop Fenestra that runs the app.</summary>
        public static bool Launches(string commandLine, string package) =>
            commandLine != null && commandLine.Contains(" launch ") && commandLine.TrimEnd().EndsWith(" " + package, StringComparison.Ordinal);

        /// <summary>The arguments of a Start menu shortcut (2651A): the prefix on the command line, since a shortcut
        /// cannot set AESOP_FENESTRA_PREFIX, then the same launch as Roda's own Open.</summary>
        public static string ShortcutArguments(string prefix, string package, AndroidSize? size) =>
            "--prefix " + Quote(prefix) + " " + string.Join(" ", Launch(package, size).Select(Quote));

        /// <summary>One argument quoted for Windows' command line (CommandLineToArgvW's rules).</summary>
        public static string Quote(string arg)
        {
            if (string.IsNullOrEmpty(arg)) return "\"\"";
            if (arg.IndexOfAny(new[] { ' ', '\t', '"' }) < 0) return arg;
            var sb = new StringBuilder("\"");
            int slashes = 0;
            foreach (char c in arg)
            {
                if (c == '\\') { slashes++; continue; }
                if (c == '"') { sb.Append('\\', slashes * 2 + 1); sb.Append('"'); slashes = 0; continue; }
                sb.Append('\\', slashes);
                slashes = 0;
                sb.Append(c);
            }
            sb.Append('\\', slashes * 2);
            sb.Append('"');
            return sb.ToString();
        }
    }

    /// <summary>Finds aesopfenestra.exe: the one picked in Settings ("Use one I have...", 2657A), then C:\Roda\AesopFenestra,
    /// then PATH. Pure apart from the file checks it is given.</summary>
    public static class AesopFenestraFinder
    {
        public const string ExeName = "aesopfenestra.exe";

        /// <summary>The windowless twin for shortcuts (no console window beside the app).</summary>
        public const string WindowlessExeName = "aesopfenestraw.exe";

        public static IEnumerable<string> Candidates(string chosen, string rodaFolder, string pathVariable)
        {
            if (!string.IsNullOrWhiteSpace(chosen)) yield return chosen;
            if (!string.IsNullOrWhiteSpace(rodaFolder)) yield return Path.Combine(rodaFolder, ExeName);
            foreach (string dir in (pathVariable ?? "").Split(';'))
            {
                string d = dir.Trim().Trim('"');
                if (d.Length == 0) continue;
                string p;
                try { p = Path.Combine(d, ExeName); }
                catch (ArgumentException) { continue; }
                yield return p;
            }
        }

        public static string Find(string chosen, Func<string, bool> exists = null)
        {
            exists ??= File.Exists;
            return Candidates(chosen, RodaDrive.AesopFenestra, Environment.GetEnvironmentVariable("PATH")).FirstOrDefault(exists);
        }

        /// <summary>The program a shortcut runs: aesopfenestraw.exe beside aesopfenestra.exe when there, else aesopfenestra.exe.</summary>
        public static string ForShortcut(string exe, Func<string, bool> exists = null)
        {
            exists ??= File.Exists;
            string dir = Path.GetDirectoryName(exe);
            string w = string.IsNullOrEmpty(dir) ? null : Path.Combine(dir, WindowlessExeName);
            return w != null && exists(w) ? w : exe;
        }
    }

    /// <summary>One aesopfenestra.exe and Roda's prefix: runs it and reads its answers (2656A).</summary>
    public sealed class AesopFenestra
    {
        public string Exe { get; }
        public string Prefix { get; }

        private HashSet<string> _features;
        private string _version;
        private DateTime? _failedAt;
        private readonly TimeSpan _retryAfter;

        public AesopFenestra(string exe, string prefix, TimeSpan? retryFeaturesAfter = null)
        {
            Exe = exe;
            Prefix = prefix;
            _retryAfter = retryFeaturesAfter ?? TimeSpan.FromSeconds(30);
        }

        /// <summary>The features of this aesopfenestra.exe (asked until it has answered once; an answer that failed or came
        /// late, as while Defender looks at a new program, is not kept, and is asked again after half a minute).</summary>
        public IReadOnlyCollection<string> Features
        {
            get
            {
                if (_features != null) return _features;
                if (_failedAt != null && DateTime.UtcNow - _failedAt < _retryAfter) return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                AesopFenestraResult r = Run(new List<string> { "version", "--json" }, 10000);
                if (!r.Ok)
                {
                    _failedAt = DateTime.UtcNow;
                    return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                }
                _features = AesopFenestraOutput.ParseFeatures(r.Output);
                _version = AesopFenestraOutput.ParseVersion(r.Output);
                return _features;
            }
        }

        /// <summary>The version this aesopfenestra.exe gives; null for one too old to say.</summary>
        public string Version { get { _ = Features; return _version; } }

        public bool Can(string feature) => Features.Contains(feature);

        /// <summary>The installed apps. Throws with Aesop Fenestra's message when it fails.</summary>
        public List<AndroidApp> List()
        {
            bool json = Can(AesopFenestraFeature.ListJson);
            AesopFenestraResult r = Run(AesopFenestraArgs.List(json), 30000);
            if (!r.Ok) throw new InvalidOperationException(r.Message);
            return (json ? AesopFenestraOutput.ParseListJson(r.Output) : null) ?? AesopFenestraOutput.ParseListText(r.Output);
        }

        /// <summary>An APK's name, version and signer before it is added; null when this Aesop Fenestra cannot say.</summary>
        public AndroidApp Inspect(string apk)
        {
            if (!Can(AesopFenestraFeature.InspectJson)) return null;
            AesopFenestraResult r = Run(AesopFenestraArgs.Inspect(apk), 30000);
            return r.Ok ? AesopFenestraOutput.ParseInspectJson(r.Output) : null;
        }

        // no time limit on installing and removing: ending Aesop Fenestra in the middle could leave half an app
        public AesopFenestraResult Install(string apk) => Run(AesopFenestraArgs.Install(apk), Timeout.Infinite);

        /// <summary>2660B: keepData asks Aesop Fenestra to leave the app's data, which only an Aesop Fenestra with keep-data can.</summary>
        public AesopFenestraResult Uninstall(string package, bool keepData) =>
            Run(AesopFenestraArgs.Uninstall(package, keepData && Can(AesopFenestraFeature.KeepData)), Timeout.Infinite);

        public AesopFenestraResult ClearData(string package) => Run(AesopFenestraArgs.ClearData(package), 60000);

        public AesopFenestraResult ClearCache(string package) => Run(AesopFenestraArgs.ClearCache(package), 60000);

        /// <summary>Writes the app's icon as a PNG; false when this Aesop Fenestra cannot.</summary>
        public bool ExportIcon(string package, string pngPath, int pixels)
        {
            if (!Can(AesopFenestraFeature.Icon)) return false;
            AesopFenestraResult r = Run(AesopFenestraArgs.Icon(package, pngPath, pixels), 30000);
            return r.Ok && File.Exists(pngPath);
        }

        /// <summary>Starts an app in its own window and returns at once. With an error file, an Aesop Fenestra that can writes
        /// the reason there when the app cannot start or stops on an error (a file, since a pipe whose reader has gone
        /// stops the program writing to it).</summary>
        public Process Launch(string package, AndroidSize size, string errorFile = null, (int X, int Y, int Width, int Height)? docked = null)
        {
            var psi = Start(AesopFenestraArgs.Launch(package, Can(AesopFenestraFeature.Size) ? size : (AndroidSize?)null,
                errorFile != null && Can(AesopFenestraFeature.ErrorFile) ? errorFile : null,
                docked != null && Can(AesopFenestraFeature.Docked) ? docked : null));
            psi.RedirectStandardOutput = false;
            psi.RedirectStandardError = false;
            return Process.Start(psi);
        }

        private ProcessStartInfo Start(IEnumerable<string> args)
        {
            var psi = new ProcessStartInfo(Exe)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = Path.GetDirectoryName(Exe) ?? "",
            };
            foreach (string a in args) psi.ArgumentList.Add(a);
            psi.Environment["AESOP_FENESTRA_PREFIX"] = Prefix;
            return psi;
        }

        /// <summary>How long an install must be silent before Stop ends it (and before the page shows Stop).</summary>
        public const int InstallSilentMs = 30 * 60 * 1000;

        /// <summary>Runs one "fdroid" command hidden and waits for it; its progress is handed over as it comes, on another
        /// thread. The run is ended when <paramref name="stop"/> asks for it, or when nothing has come from it for
        /// <paramref name="silentMs"/>. While it installs, which could leave half an app if ended, only Stop ends it, and only
        /// after <see cref="InstallSilentMs"/> without a word.</summary>
        public FDroidResult RunFDroid(IEnumerable<string> args, Action<FDroidProgress> progress = null, CancellationToken stop = default, int silentMs = 60000, int installSilentMs = InstallSilentMs)
        {
            ProcessStartInfo psi = Start(args);
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.StandardOutputEncoding = Encoding.UTF8;
            psi.StandardErrorEncoding = Encoding.UTF8;
            string answer = null;
            var errors = new StringBuilder();
            string step = null;
            long heard = Environment.TickCount64;
            try
            {
                using var p = new Process { StartInfo = psi };
                p.OutputDataReceived += (s, e) => answer ??= e.Data;   // what Aesop Fenestra prints after its answer is not for Roda
                p.ErrorDataReceived += (s, e) =>
                {
                    if (e.Data == null) return;
                    Volatile.Write(ref heard, Environment.TickCount64);
                    FDroidProgress line = FDroidOutput.Progress(e.Data);
                    if (line == null) { errors.Append(e.Data).Append('\n'); return; }
                    Volatile.Write(ref step, line.Step);
                    progress?.Invoke(line);
                };
                p.Start();
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                while (!p.WaitForExit(200))
                {
                    string now = Volatile.Read(ref step);
                    if (now == "install")
                    {
                        // silence never ends an install, which could leave half an app; only Stop does, and only after a long silence
                        if (!stop.IsCancellationRequested || Environment.TickCount64 - Volatile.Read(ref heard) < installSilentMs) continue;
                        try { p.Kill(true); } catch { }
                        return new FDroidResult { Code = FDroidResult.Stopped };
                    }
                    // checking and storing the whole list takes long on a slow PC, and Aesop Fenestra promises no lines then
                    int limit = now == "check" || now == "store" ? Math.Max(silentMs, 600000) : silentMs;
                    bool silent = Environment.TickCount64 - Volatile.Read(ref heard) > limit;
                    if (!silent && !stop.IsCancellationRequested) continue;
                    try { p.Kill(true); } catch { }
                    return silent
                        ? new FDroidResult { Code = FDroidResult.Silent, Message = MachinesText.L("Aesop Fenestra did not answer in time.") }
                        : new FDroidResult { Code = FDroidResult.Stopped };
                }
                p.WaitForExit();   // the last lines
                return FDroidOutput.Result(p.ExitCode, answer, errors.ToString());
            }
            catch (Exception ex)
            {
                return new FDroidResult { Message = ex.Message };
            }
        }

        /// <summary>Runs aesopfenestra.exe hidden and waits; a run that takes longer than the timeout is ended.</summary>
        public AesopFenestraResult Run(IEnumerable<string> args, int timeoutMs)
        {
            ProcessStartInfo psi = Start(args);
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.StandardOutputEncoding = Encoding.UTF8;
            psi.StandardErrorEncoding = Encoding.UTF8;
            try
            {
                using Process p = Process.Start(psi);
                var output = p.StandardOutput.ReadToEndAsync();
                var error = p.StandardError.ReadToEndAsync();
                if (!p.WaitForExit(timeoutMs))
                {
                    try { p.Kill(true); } catch { }
                    return new AesopFenestraResult { ExitCode = -1, Error = MachinesText.L("Aesop Fenestra did not answer in time.") };
                }
                p.WaitForExit();
                return new AesopFenestraResult { ExitCode = p.ExitCode, Output = output.Result, Error = error.Result };
            }
            catch (Exception ex)
            {
                return new AesopFenestraResult { ExitCode = -1, Error = ex.Message };
            }
        }
    }
}
