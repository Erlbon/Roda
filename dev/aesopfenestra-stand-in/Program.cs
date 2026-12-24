// Roda addition (23 Dec 2026, 2669A). Licensed under the Apache License 2.0, like the rest of this tree.
// A stand-in for aesopfenestra.exe: it answers as docs/android-room-handover.md says Aesop Fenestra shall, from made-up apps, and
// never uses the network. What it "installs" is a line in its own file in the prefix. To use it: build it, then pick its
// aesopfenestra.exe with "Use one I have...". The apps below are chosen so that every case the page has can be seen:
//   - an old version, to see an update: aesopfenestra fdroid get org.example.notes --version-code 1
//   - a failed fetch of the list: write Aesop Fenestra's word for it ("offline") in <prefix>\fail.txt
//   - an app that is open: "launch" shows nothing and ends by itself after 30 seconds
//   - an app that cannot start: "launch --error-file <file> org.example.crash" writes why to the file and ends
//   - an older search that answers after a newer one: search for "slow", then for something else
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Roda.AesopFenestraStandIn
{
    internal sealed record App(string Package, string Label, string Summary, int Code, long Size, string[] AntiFeatures = null,
        string Block = null, bool Native = false, bool Google = false, string Error = null);

    internal sealed class State
    {
        public long ListMade { get; set; }
        public Dictionary<string, int> Installed { get; set; } = new Dictionary<string, int>();
    }

    internal sealed class Failure : Exception
    {
        public Failure(string code, string message) : base(message) => Code = code;
        public string Code { get; }
    }

    internal static class Program
    {
        private static readonly App[] Apps = new[]
        {
            new App("org.example.calc", "OpenCalc", "A calculator that keeps what you worked out", 42, 4_200_000),
            new App("org.example.notes", "Paper Notes", "Write short notes and find them again", 7, 9_800_000),
            new App("org.example.weather", "Small Weather", "The weather where you are, from an open service", 31, 6_100_000, new[] { "NonFreeNet" }),
            new App("org.example.tube", "Tube Watcher", "Watch videos from a big video site without its app, with a summary far too long for one line", 120, 38_000_000, new[] { "NonFreeNet", "Tracking", "Ads" }),
            new App("org.example.maps", "Walking Maps", "Maps for walks, also without a connection", 88, 96_000_000, Native: true),
            new App("org.example.push", "Messages with push", "Chat with people who use the same app", 12, 22_000_000, new[] { "NonFreeDep" }, Native: true, Google: true),
            new App("org.example.new", "Only for the newest", "Needs a newer Android than there is here", 3, 5_000_000, Block: "min_sdk"),
            new App("org.example.old", "Old player", "Not kept up to date for some years", 9, 3_000_000, new[] { "KnownVuln", "SomethingNew" }),
            new App("org.example.broken", "Broken download", "What comes is not what was signed", 1, 2_000_000, Error: "hash_mismatch"),
            new App("org.example.signer", "Another signer", "Signed by someone else than the installed one", 5, 2_000_000, Error: "signer_mismatch"),
            new App("org.example.full", "Too big for the disk", "There is never room for this one", 2, 900_000_000, Error: "disk"),
            new App("org.example.stuck", "Never comes", "The download starts and then nothing more comes", 1, 7_000_000, Error: "stuck"),
        }.Concat(Enumerable.Range(1, 110).Select(i => new App($"org.example.more{i}", $"Example app {i}", $"Number {i} of the many", i, i * 250_000L))).ToArray();

        private static string _prefix;

        private static int Main(string[] arguments)
        {
            Console.OutputEncoding = new UTF8Encoding(false);
            var args = arguments.ToList();
            _prefix = Take(args, "--prefix") ?? Environment.GetEnvironmentVariable("AESOP_FENESTRA_PREFIX") ?? "stand-in-prefix";
            try
            {
                Answer(Run(args));
                if (args[0] == "fdroid") Console.WriteLine("missing: 3 methods of Android are not there yet");   // as Aesop Fenestra may print after its answer
                return 0;
            }
            catch (Failure f)
            {
                Answer(new { error = new { code = f.Code, message = f.Message } });
                Console.Error.WriteLine("error: " + f.Message);
                return 1;
            }
        }

        private static void Answer(object o) { if (o != null) Console.WriteLine(JsonSerializer.Serialize(o)); }

        private static object Run(List<string> args)
        {
            string command = args.FirstOrDefault();
            if (command == "fdroid") return FDroid(args.Skip(1).ToList());
            string size = Take(args, "--size");
            string errorFile = Take(args, "--error-file");
            string package = args.Skip(1).FirstOrDefault(a => !a.StartsWith('-'));
            State state = Read();
            switch (command)
            {
                case "version": return new { version = "0.0.0-stand-in", features = new[] { "prefix", "list-json", "icon", "keep-data", "size", "clear-data", "clear-cache", "fdroid", "error-file" } };
                case "list":
                    return state.Installed.Select(i => (App: Find(i.Key), Code: i.Value))
                        .Select(i => new { package = i.App.Package, label = i.App.Label, version_name = Version(i.Code), version_code = i.Code, source_size = i.App.Size, data_size = 120_000 });
                case "icon": Draw(Find(package), args[2], int.Parse(size)); return null;
                case "uninstall": state.Installed.Remove(package); Write(state); return null;
                case "launch":
                    if (package == "org.example.crash")
                    {
                        const string why = "the app stopped: a method of Android is not there yet";
                        if (errorFile != null) File.WriteAllText(errorFile, why + "\nmore lines after the first\n");
                        throw new Failure("crash", why);
                    }
                    Thread.Sleep(30000);
                    return null;
                case "clear-data" or "clear-cache": return null;
                default: throw new Failure("usage", "the stand-in does not know \"" + command + "\"");
            }
        }

        private static object FDroid(List<string> args)
        {
            Take(args, "--locale");
            int limit = int.Parse(Take(args, "--limit") ?? "50");
            string code = Take(args, "--version-code");
            string command = args.FirstOrDefault();
            if (args.Any(a => a.StartsWith('-'))) throw new Failure("usage", "unknown switch in: " + string.Join(" ", args));
            State state = Read();
            if (command == "refresh") return Refresh(state);
            if (state.ListMade == 0) throw new Failure("no_index", "the list has not been fetched");
            var index = new { timestamp = state.ListMade, stale = false };
            switch (command)
            {
                case "search":
                    string words = args.ElementAtOrDefault(1) ?? "";
                    Thread.Sleep(words == "slow" ? 4000 : 400);
                    List<App> found = Apps.Where(a => words == "slow" || (a.Label + " " + a.Summary).Contains(words, StringComparison.CurrentCultureIgnoreCase)).ToList();
                    return new { index, total = found.Count, apps = found.Take(limit).Select(a => Json(a, state, null)) };
                case "info":
                    Thread.Sleep(600);
                    App app = Find(args[1]);
                    return Json(app, state, $"<b>{app.Label}</b> &amp; what it does.<br>{app.Summary}.<ul><li>Free to use</li><li>No account</li></ul>Made up for the stand-in. <a href=\"https://example.org\">A link</a>.");
                case "updates":
                    return new
                    {
                        index,
                        updates = state.Installed.Where(i => i.Value < Find(i.Key).Code).Select(i => (App: Find(i.Key), Code: i.Value)).Select(i => new
                        {
                            package = i.App.Package, label = i.App.Label, installed_version_name = Version(i.Code), installed_version_code = i.Code,
                            version_name = Version(i.App.Code), version_code = i.App.Code, download_size = i.App.Size,
                        }),
                    };
                case "images": return Images(args.Skip(1).ToList());
                case "get": return Get(Find(args[1]), code, state);
                default: throw new Failure("usage", "unknown fdroid command");
            }
        }

        private static object Refresh(State state)
        {
            using FileStream one = Lock();
            string fail = Path.Combine(_prefix, "fail.txt");
            bool first = state.ListMade == 0;
            Download(first ? 78_000_000 : 6_300_000, first ? 40 : 15, File.Exists(fail) ? File.ReadAllText(fail).Trim() : null);
            Progress("check", 0, 0);
            Thread.Sleep(1500);
            Progress("store", 0, 0);
            Thread.Sleep(1500);
            state.ListMade = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            Write(state);
            return new { timestamp = state.ListMade, packages = Apps.Length, changed = true };
        }

        private static object Get(App app, string code, State state)
        {
            using FileStream one = Lock();
            if (app.Block != null) throw new Failure("incompatible", "it needs another Android");
            Download(app.Size, 25, app.Error);
            Progress("check", 0, 0);
            Thread.Sleep(700);
            Progress("install", 0, 0);
            Thread.Sleep(1500);
            int version = code == null ? app.Code : int.Parse(code);
            state.Installed[app.Package] = version;
            Write(state);
            return new { package = app.Package, label = app.Label, version_name = Version(version), version_code = version, changed = true };
        }

        private static object Images(List<string> packages)
        {
            using FileStream one = Lock();
            Thread.Sleep(800);
            string folder = Directory.CreateDirectory(Path.Combine(_prefix, "stand-in-pictures")).FullName;
            // every fourth app has no picture, so the lettered circle is seen too
            var with = packages.Select(Find).Where(a => Array.IndexOf(Apps, a) % 4 != 3).ToList();
            foreach (App a in with) Draw(a, Path.Combine(folder, a.Package + ".png"), 96);
            return new
            {
                images = with.Select(a => new { package = a.Package, kind = "icon", id = a.Package, path = Path.Combine(folder, a.Package + ".png") }),
                failed = Array.Empty<string>(),
            };
        }

        private static void Download(long total, int steps, string error)
        {
            for (int i = 0; i <= steps; i++)
            {
                Progress("download", total * i / steps, total);
                Thread.Sleep(150);
                if (error == null || i < steps / 2) continue;
                if (error == "stuck") Thread.Sleep(Timeout.Infinite);
                throw new Failure(error, "the stand-in was told to fail with " + error);
            }
        }

        private static void Progress(string step, long done, long total) =>
            Console.Error.WriteLine(JsonSerializer.Serialize(new { progress = step, done, total }));

        private static object Json(App a, State state, string description)
        {
            string picture = Path.Combine(_prefix, "stand-in-pictures", a.Package + ".png");
            bool installed = state.Installed.TryGetValue(a.Package, out int code);
            string[] warnings = a.AntiFeatures ?? Array.Empty<string>();
            return new
            {
                package = a.Package, label = a.Label, summary = a.Summary, icon = File.Exists(picture) ? picture : null,
                version_name = Version(a.Code), version_code = a.Code, download_size = a.Size, license = "GPL-3.0-or-later",
                anti_features = description == null ? (object)warnings : warnings.Select(w => new { id = w, name = w + " (F-Droid's name)", reason = "Why the stand-in says so." }),
                blocks = a.Block == null ? Array.Empty<string>() : new[] { a.Block },
                warnings = a.Native ? new[] { "native_code" } : Array.Empty<string>(),
                google_services = a.Google ? "possible" : "none_found",
                installed_version_code = installed ? code : (int?)null,
                update = installed && code < a.Code,
                description,
            };
        }

        private static App Find(string package) => Apps.FirstOrDefault(a => a.Package == package) ?? throw new Failure("not_found", "there is no " + package);

        private static string Version(int code) => $"{1 + code / 10}.{code % 10}";

        private static string Take(List<string> args, string name)
        {
            int i = args.IndexOf(name);
            if (i < 0) return null;
            string value = args[i + 1];
            args.RemoveRange(i, 2);
            return value;
        }

        // ---- The prefix ----

        private static string StateFile => Path.Combine(_prefix, "stand-in.json");

        private static State Read() => File.Exists(StateFile) ? JsonSerializer.Deserialize<State>(File.ReadAllText(StateFile)) : new State();

        private static void Write(State state)
        {
            Directory.CreateDirectory(_prefix);
            File.WriteAllText(StateFile, JsonSerializer.Serialize(state));
        }

        private static FileStream Lock()
        {
            Directory.CreateDirectory(_prefix);
            try { return new FileStream(Path.Combine(_prefix, "stand-in.lock"), FileMode.Create, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose); }
            catch (IOException) { throw new Failure("busy", "another run is changing the prefix"); }
        }

        /// <summary>A round picture in a colour of the app's own.</summary>
        private static void Draw(App app, string file, int side)
        {
            byte hue = (byte)(app.Package.Sum(c => c) * 37);
            var pixels = new byte[side * side * 4];
            for (int y = 0; y < side; y++)
                for (int x = 0; x < side; x++)
                {
                    double dx = x - side / 2.0, dy = y - side / 2.0;
                    if (dx * dx + dy * dy > side * side / 4.0) continue;
                    int i = (y * side + x) * 4;
                    pixels[i] = (byte)(255 - hue);
                    pixels[i + 1] = (byte)(90 + 120 * y / side);
                    pixels[i + 2] = hue;
                    pixels[i + 3] = 255;
                }
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(BitmapSource.Create(side, side, 96, 96, PixelFormats.Bgra32, null, pixels, side * 4)));
            using FileStream f = File.Create(file);
            png.Save(f);
        }
    }
}
