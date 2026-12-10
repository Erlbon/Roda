// Roda addition (10 Dec 2026, 2650-2669, ROADMAP 3ad). Licensed under the Apache License 2.0, like the rest of this tree.
// The Android room's engine: our WineDroid (github.com/Erlbon/winedroid, GPL-3.0-only), an outside program by
// section 5's rules. Roda only starts winedroid.exe and reads what it prints (2656A); it never links WineDroid's code
// and never reads WineDroid's own files. Every call names Roda's prefix, C:\Roda\Android (2654B), through
// WINEDROID_PREFIX, so the apps and their data are the same from Roda, a shortcut or a terminal.
//
// What a winedroid.exe can do is read from "version --json" (its "features"). An older one, which has no such
// command, can still install, list (as text), launch and uninstall; Roda greys out the rest and says why.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;

namespace Roda.Machines
{
    /// <summary>One Android app in the prefix, as WineDroid reports it.</summary>
    public sealed class AndroidApp
    {
        public string Package { get; set; }

        /// <summary>The app's own name ("OpenCalc"); the package when this WineDroid cannot read it.</summary>
        public string Label { get; set; }

        public string VersionName { get; set; }
        public long VersionCode { get; set; }
        public string LaunchActivity { get; set; }

        /// <summary>The APK's size in bytes.</summary>
        public long SourceSize { get; set; }

        /// <summary>The app's data in bytes; -1 when this WineDroid does not say.</summary>
        public long DataSize { get; set; } = -1;

        /// <summary>The SHA-256 of the signing certificate (inspect only); null when not known.</summary>
        public string SignerSha256 { get; set; }

        public string DisplayName => string.IsNullOrWhiteSpace(Label) ? Package : Label;
    }

    /// <summary>The window size an app is started with (2661B).</summary>
    public enum AndroidSize { Phone, LargePhone, Tablet }

    /// <summary>What a winedroid.exe can do (the words of "version --json"'s features list).</summary>
    public static class WineDroidFeature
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
    }

    /// <summary>The answer of one winedroid.exe run.</summary>
    public sealed class WineDroidResult
    {
        public int ExitCode { get; set; }
        public string Output { get; set; } = "";
        public string Error { get; set; } = "";
        public bool Ok => ExitCode == 0;

        /// <summary>What to tell the user when it failed: WineDroid's own last line on stderr, else the exit code.</summary>
        public string Message
        {
            get
            {
                string last = (Error ?? "").Split('\n').Select(l => l.Trim()).LastOrDefault(l => l.Length > 0);
                return last ?? MachinesText.L("WineDroid stopped with code {0}.", ExitCode);
            }
        }
    }

    /// <summary>Reads WineDroid's answers. Pure: no process, no files (the tests use it directly).</summary>
    public static class WineDroidOutput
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

        /// <summary>The text "list" of a WineDroid without --json:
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

        /// <summary>"version --json"'s features. Empty when the text is not WineDroid's answer (an older WineDroid,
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

        /// <summary>"version --json"'s version; null when not given.</summary>
        public static string ParseVersion(string text)
        {
            try { return JsonNode.Parse(text ?? "") is JsonObject o && o["version"] is JsonValue v ? v.ToString() : null; }
            catch { return null; }
        }
    }

    /// <summary>The command lines Roda gives winedroid.exe. Pure (the tests read them).</summary>
    public static class WineDroidArgs
    {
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

        /// <summary>Starts an installed app; the size only when this WineDroid takes one (2661B).</summary>
        public static List<string> Launch(string package, AndroidSize? size)
        {
            var args = new List<string> { "launch" };
            if (size != null) { args.Add("--size"); args.Add(SizeWord(size.Value)); }
            args.Add(package);
            return args;
        }

        public static List<string> Icon(string package, string pngPath, int pixels) =>
            new List<string> { "icon", package, pngPath, "--size", pixels.ToString(System.Globalization.CultureInfo.InvariantCulture) };

        public static List<string> ClearData(string package) => new List<string> { "clear-data", package };

        public static List<string> ClearCache(string package) => new List<string> { "clear-cache", package };

        /// <summary>The arguments of a Start menu shortcut (2651A): the prefix on the command line, since a shortcut
        /// cannot set WINEDROID_PREFIX.</summary>
        public static string ShortcutArguments(string prefix, string package) =>
            "--prefix " + Quote(prefix) + " launch " + Quote(package);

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

    /// <summary>Finds winedroid.exe: the one picked in Settings ("Use one I have...", 2657A), then C:\Roda\WineDroid,
    /// then PATH. Pure apart from the file checks it is given.</summary>
    public static class WineDroidFinder
    {
        public const string ExeName = "winedroid.exe";

        /// <summary>The windowless twin for shortcuts (no console window beside the app).</summary>
        public const string WindowlessExeName = "winedroidw.exe";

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
            return Candidates(chosen, RodaDrive.WineDroid, Environment.GetEnvironmentVariable("PATH")).FirstOrDefault(exists);
        }

        /// <summary>The program a shortcut runs: winedroidw.exe beside winedroid.exe when there, else winedroid.exe.</summary>
        public static string ForShortcut(string exe, Func<string, bool> exists = null)
        {
            exists ??= File.Exists;
            string dir = Path.GetDirectoryName(exe);
            string w = string.IsNullOrEmpty(dir) ? null : Path.Combine(dir, WindowlessExeName);
            return w != null && exists(w) ? w : exe;
        }
    }

    /// <summary>One winedroid.exe and Roda's prefix: runs it and reads its answers (2656A).</summary>
    public sealed class WineDroid
    {
        public string Exe { get; }
        public string Prefix { get; }

        private HashSet<string> _features;
        private string _version;

        public WineDroid(string exe, string prefix)
        {
            Exe = exe;
            Prefix = prefix;
        }

        /// <summary>The features of this winedroid.exe (asked once).</summary>
        public IReadOnlyCollection<string> Features
        {
            get
            {
                if (_features == null)
                {
                    WineDroidResult r = Run(new List<string> { "version", "--json" }, 10000);
                    _features = r.Ok ? WineDroidOutput.ParseFeatures(r.Output) : new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    _version = r.Ok ? WineDroidOutput.ParseVersion(r.Output) : null;
                }
                return _features;
            }
        }

        /// <summary>The version this winedroid.exe gives; null for one too old to say.</summary>
        public string Version { get { _ = Features; return _version; } }

        public bool Can(string feature) => Features.Contains(feature);

        /// <summary>The installed apps. Throws with WineDroid's message when it fails.</summary>
        public List<AndroidApp> List()
        {
            bool json = Can(WineDroidFeature.ListJson);
            WineDroidResult r = Run(WineDroidArgs.List(json), 30000);
            if (!r.Ok) throw new InvalidOperationException(r.Message);
            return (json ? WineDroidOutput.ParseListJson(r.Output) : null) ?? WineDroidOutput.ParseListText(r.Output);
        }

        /// <summary>An APK's name, version and signer before it is added; null when this WineDroid cannot say.</summary>
        public AndroidApp Inspect(string apk)
        {
            if (!Can(WineDroidFeature.InspectJson)) return null;
            WineDroidResult r = Run(WineDroidArgs.Inspect(apk), 30000);
            return r.Ok ? WineDroidOutput.ParseInspectJson(r.Output) : null;
        }

        public WineDroidResult Install(string apk) => Run(WineDroidArgs.Install(apk), 120000);

        /// <summary>2660B: keepData asks WineDroid to leave the app's data, which only a WineDroid with keep-data can.</summary>
        public WineDroidResult Uninstall(string package, bool keepData) =>
            Run(WineDroidArgs.Uninstall(package, keepData && Can(WineDroidFeature.KeepData)), 60000);

        public WineDroidResult ClearData(string package) => Run(WineDroidArgs.ClearData(package), 60000);

        public WineDroidResult ClearCache(string package) => Run(WineDroidArgs.ClearCache(package), 60000);

        /// <summary>Writes the app's icon as a PNG; false when this WineDroid cannot.</summary>
        public bool ExportIcon(string package, string pngPath, int pixels)
        {
            if (!Can(WineDroidFeature.Icon)) return false;
            WineDroidResult r = Run(WineDroidArgs.Icon(package, pngPath, pixels), 30000);
            return r.Ok && File.Exists(pngPath);
        }

        /// <summary>Starts an app in its own window and returns at once.</summary>
        public Process Launch(string package, AndroidSize size)
        {
            var psi = Start(WineDroidArgs.Launch(package, Can(WineDroidFeature.Size) ? size : (AndroidSize?)null));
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
            psi.Environment["WINEDROID_PREFIX"] = Prefix;
            return psi;
        }

        /// <summary>Runs winedroid.exe hidden and waits; a run that takes longer than the timeout is ended.</summary>
        public WineDroidResult Run(IEnumerable<string> args, int timeoutMs)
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
                    return new WineDroidResult { ExitCode = -1, Error = MachinesText.L("WineDroid did not answer in time.") };
                }
                p.WaitForExit();
                return new WineDroidResult { ExitCode = p.ExitCode, Output = output.Result, Error = error.Result };
            }
            catch (Exception ex)
            {
                return new WineDroidResult { ExitCode = -1, Error = ex.Message };
            }
        }
    }
}
