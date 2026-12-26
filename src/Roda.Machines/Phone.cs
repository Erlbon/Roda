// Roda addition (11 Dec 2026, Milestone A "Your phone in Roda", steps A1 and A2; cards 2740A-2746A). Licensed under the
// Apache License 2.0, like the rest of this tree.
//
// The person's own phone on the PC: Roda finds it with adb and shows it with scrcpy (github.com/Genymobile/scrcpy,
// Apache-2.0), both outside programs by section 5's rules. scrcpy's Windows release carries adb.exe (from Google's
// Android platform tools), so one part, "scrcpy" on the Spokes page, brings both; Roda never ships either. Roda only
// starts adb.exe and scrcpy.exe and reads what they print.
//
// Wireless pairing by QR code (2743A) works as Android's own "Pair device with QR code" expects: Roda makes a name and
// a password and shows them as "WIFI:T:ADB;S:<name>;P:<password>;;"; the phone, having scanned it, announces a pairing
// service of that name on the network (mDNS); Roda finds it with "adb mdns services" and runs "adb pair". After that
// the phone is known, and adb connects to it by itself whenever both are on the same network.
//
// Nothing here runs by itself: each call follows something the person did (card 411).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Roda.Machines
{
    /// <summary>What adb says about a phone.</summary>
    public enum PhoneState
    {
        /// <summary>Connected and allowed: it can be shown.</summary>
        Ready,

        /// <summary>Connected, but "Allow USB debugging?" has not been answered on the phone yet.</summary>
        Unauthorized,

        /// <summary>Known, but not answering (asleep, out of range, or still connecting).</summary>
        Offline,

        /// <summary>Anything else adb says (recovery, sideload, bootloader...).</summary>
        Other,
    }

    /// <summary>One phone, as "adb devices -l" lists it.</summary>
    public sealed class Phone
    {
        /// <summary>adb's name for the connection: "R58M123ABC" by cable, "192.168.1.23:37123" or
        /// "adb-1A2B3C4D-XyZ12a._adb-tls-connect._tcp" over the network.</summary>
        public string Serial { get; init; }

        public PhoneState State { get; init; }

        /// <summary>The model, with adb's underscores as spaces ("Pixel 8 Pro"); null when adb does not say.</summary>
        public string Model { get; init; }

        public string Product { get; init; }
        public string Device { get; init; }

        /// <summary>True when the phone is connected over the network rather than a cable.</summary>
        public bool Wireless { get; init; }

        /// <summary>The name to show: the phone's own name when Roda has read it, else the model, else the serial.</summary>
        public string Name { get; set; }

        public string DisplayName => !string.IsNullOrWhiteSpace(Name) ? Name : !string.IsNullOrWhiteSpace(Model) ? Model : Serial;
    }

    /// <summary>A service a phone announces on the network ("adb mdns services").</summary>
    public sealed class PhoneService
    {
        public string Instance { get; init; }

        /// <summary>True for "_adb-tls-pairing._tcp" (waiting to be paired), false for "_adb-tls-connect._tcp".</summary>
        public bool Pairing { get; init; }

        /// <summary>"192.168.1.23:41234".</summary>
        public string Address { get; init; }
    }

    /// <summary>One app on the phone, as "scrcpy --list-apps" prints it.</summary>
    public sealed class PhoneApp
    {
        public string Name { get; init; }
        public string Package { get; init; }

        /// <summary>True for an app that came with the phone.</summary>
        public bool System { get; init; }
    }

    /// <summary>Reading what adb and scrcpy print. Kept apart from running them, so it can be tested.</summary>
    public static class PhoneParse
    {
        /// <summary>"adb devices -l".</summary>
        public static IReadOnlyList<Phone> Devices(string output)
        {
            var list = new List<Phone>();
            foreach (string raw in Lines(output))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("List of devices", StringComparison.OrdinalIgnoreCase) || line.StartsWith("*")) continue;
                var parts = line.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 2) continue;
                string serial = parts[0];
                var fields = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (string p in parts.Skip(2))
                {
                    int colon = p.IndexOf(':');
                    if (colon > 0) fields[p.Substring(0, colon)] = p.Substring(colon + 1);
                }
                fields.TryGetValue("model", out string model);
                fields.TryGetValue("product", out string product);
                fields.TryGetValue("device", out string device);
                list.Add(new Phone
                {
                    Serial = serial,
                    State = StateOf(parts[1]),
                    Model = model?.Replace('_', ' '),
                    Product = product,
                    Device = device,
                    Wireless = IsWireless(serial),
                });
            }
            return list;
        }

        public static PhoneState StateOf(string word) => word switch
        {
            "device" => PhoneState.Ready,
            "unauthorized" => PhoneState.Unauthorized,
            "offline" or "connecting" or "authorizing" => PhoneState.Offline,
            _ => PhoneState.Other,
        };

        /// <summary>True for a network connection: "host:port", or a name adb found on the network.</summary>
        public static bool IsWireless(string serial) =>
            !string.IsNullOrEmpty(serial) && (serial.Contains("._adb-tls-connect.", StringComparison.Ordinal) || System.Net.IPEndPoint.TryParse(serial, out var ep) && ep.Port > 0);

        /// <summary>
        /// The port adb on the phone also listens on ("adb tcpip"), until the phone restarts. A sleeping phone stops
        /// announcing itself but still answers there (tested 14 Dec 2026, two hours locked). Only to find the phone:
        /// what Roda shows goes over wireless debugging's encrypted port, read there (the owner, 14 Dec 2026: "A: find
        /// encrypted port").
        /// </summary>
        public const int FixedPort = 5555;

        /// <summary>True for a connection on the fixed port, which Roda uses only to find the phone.</summary>
        public static bool IsFixedPort(string serial) =>
            System.Net.IPEndPoint.TryParse(serial ?? "", out var ep) && ep.Port == FixedPort;

        /// <summary>The phone's own address on Wi-Fi from "adb shell ip route": the "src" of the wlan route
        /// ("192.168.1.0/24 dev wlan0 ... src 192.168.1.177"), not mobile data's. Null when there is none.</summary>
        public static string WifiAddress(string output)
        {
            foreach (string raw in Lines(output))
            {
                var parts = raw.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                int dev = Array.IndexOf(parts, "dev"), src = Array.IndexOf(parts, "src");
                if (dev < 0 || src < 0 || dev + 1 >= parts.Length || src + 1 >= parts.Length) continue;
                if (parts[dev + 1].StartsWith("wlan", StringComparison.Ordinal) && System.Net.IPAddress.TryParse(parts[src + 1], out _))
                    return parts[src + 1];
            }
            return null;
        }

        /// <summary>"ss -ltn" (or "netstat -ltn") on the phone: the ports open to the network, not only to the phone
        /// itself, the fixed port left out. Wireless debugging's encrypted port is one of them.</summary>
        public static IReadOnlyList<int> OpenPorts(string output)
        {
            var ports = new List<int>();
            foreach (string raw in Lines(output))
            {
                var parts = raw.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 4 || !parts.Contains("LISTEN")) continue;
                string local = parts[3];
                int colon = local.LastIndexOf(':');
                if (colon <= 0 || !int.TryParse(local.Substring(colon + 1), out int port)) continue;
                string host = local.Substring(0, colon);
                bool everywhere = host == "*" || host == "0.0.0.0" || host == "[::]" || host == "::";
                if (everywhere && port != FixedPort && !ports.Contains(port)) ports.Add(port);
            }
            return ports;
        }

        /// <summary>"adb mdns services": instance, type and address, separated by tabs (newer adb ends the type with a dot).</summary>
        public static IReadOnlyList<PhoneService> Services(string output)
        {
            var list = new List<PhoneService>();
            foreach (string raw in Lines(output))
            {
                var parts = raw.Split('\t', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                if (parts.Length < 3) continue;
                string type = parts[1].TrimEnd('.');
                bool pairing = type == "_adb-tls-pairing._tcp";
                if (!pairing && type != "_adb-tls-connect._tcp") continue;
                list.Add(new PhoneService { Instance = parts[0], Pairing = pairing, Address = parts[2] });
            }
            return list;
        }

        /// <summary>"scrcpy --list-apps": after "List of apps:", one app a line, "* " for the phone's own apps and "- "
        /// for the others; the name is padded to 30 characters, then the package. A longer name puts the package on
        /// the next line.</summary>
        /// <summary>
        /// The phone's screen in pixels from "adb shell wm size": "Physical size: 1080x2400", and "Override size: ..."
        /// when the owner changed it, which wins. Null when it cannot be read.
        /// </summary>
        public static (int Width, int Height)? ScreenSize(string output)
        {
            (int, int)? physical = null, over = null;
            foreach (string line in (output ?? "").Split('\n'))
            {
                int colon = line.IndexOf(':');
                if (colon < 0) continue;
                string[] wh = line.Substring(colon + 1).Trim().Split('x');
                if (wh.Length != 2 || !int.TryParse(wh[0], out int w) || !int.TryParse(wh[1], out int h) || w <= 0 || h <= 0) continue;
                if (line.StartsWith("Override", StringComparison.OrdinalIgnoreCase)) over = (w, h);
                else if (line.StartsWith("Physical", StringComparison.OrdinalIgnoreCase)) physical = (w, h);
            }
            return over ?? physical;
        }

        public static IReadOnlyList<PhoneApp> Apps(string output)
        {
            var list = new List<PhoneApp>();
            bool inList = false;
            string pendingName = null;
            bool pendingSystem = false;
            foreach (string raw in Lines(output))
            {
                if (raw.Contains("List of apps:", StringComparison.Ordinal)) { inList = true; continue; }
                if (!inList) continue;
                string line = raw.Trim();
                if (line.Length == 0) continue;
                if (pendingName != null)
                {
                    if (LooksLikePackage(line)) list.Add(new PhoneApp { Name = pendingName, Package = line, System = pendingSystem });
                    pendingName = null;
                    continue;
                }
                if (!(line.StartsWith("* ") || line.StartsWith("- "))) { if (line.StartsWith("[")) inList = false; continue; }
                bool system = line[0] == '*';
                string rest = line.Substring(2).TrimEnd();
                int space = rest.LastIndexOf(' ');
                string last = space < 0 ? rest : rest.Substring(space + 1);
                if (space > 0 && LooksLikePackage(last))
                    list.Add(new PhoneApp { Name = rest.Substring(0, space).Trim(), Package = last, System = system });
                else { pendingName = rest; pendingSystem = system; }
            }
            return list;
        }

        /// <summary>"pm list packages -f": "package:/data/app/~~x==/org.example-y==/base.apk=org.example" a line; each
        /// app's package and where its APK is on the phone.</summary>
        public static IReadOnlyDictionary<string, string> PackagePaths(string output)
        {
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string raw in Lines(output))
            {
                string line = raw.Trim();
                if (!line.StartsWith("package:", StringComparison.Ordinal)) continue;
                int cut = line.LastIndexOf('=');
                if (cut <= 8 || cut == line.Length - 1) continue;
                string path = line.Substring(8, cut - 8), package = line.Substring(cut + 1);
                if (path.EndsWith(".apk", StringComparison.OrdinalIgnoreCase) && LooksLikePackage(package)) map[package] = path;
            }
            return map;
        }

        private static bool LooksLikePackage(string s) =>
            !string.IsNullOrEmpty(s) && s.Contains('.') && !s.Contains(' ') && char.IsLetter(s[0]) && s.All(c => char.IsLetterOrDigit(c) || c == '.' || c == '_');

        private static IEnumerable<string> Lines(string text) =>
            (text ?? "").Replace("\r\n", "\n").Split('\n');
    }

    /// <summary>A wireless pairing by QR code (2743A): the name and password Roda shows, and the text of the QR code.</summary>
    public sealed class PhonePairing
    {
        private const string Letters = "abcdefghijkmnpqrstuvwxyz23456789";

        public string Name { get; init; }
        public string Password { get; init; }

        /// <summary>What the QR code holds, in the form Android's "Pair device with QR code" reads.</summary>
        public string QrText => $"WIFI:T:ADB;S:{Name};P:{Password};;";

        /// <summary>
        /// The QR code the phone scans, as dark (true) and light modules, row by row, with the four-module light border a
        /// scanner needs. Made by QRCoder (MIT), at error correction level M.
        /// </summary>
        public bool[,] QrModules() => Modules(QrText);

        /// <summary>The same for any text; SoMe draws WhatsApp's linking code with it.</summary>
        public static bool[,] Modules(string text)
        {
            using var generator = new QRCoder.QRCodeGenerator();
            using QRCoder.QRCodeData data = generator.CreateQrCode(text, QRCoder.QRCodeGenerator.ECCLevel.M);
            int n = data.ModuleMatrix.Count;
            var modules = new bool[n, n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    modules[y, x] = data.ModuleMatrix[y][x];
            return modules;
        }

        /// <summary>A new pairing: "roda-" and six letters, and a password of ten.</summary>
        public static PhonePairing New() => new PhonePairing { Name = "roda-" + Random(6), Password = Random(10) };

        /// <summary>The phone's pairing service, once it has scanned the code: the one with this pairing's name.</summary>
        public PhoneService FindIn(IEnumerable<PhoneService> services) =>
            services?.FirstOrDefault(s => s.Pairing && string.Equals(s.Instance, Name, StringComparison.Ordinal));

        private static string Random(int n)
        {
            var chars = new char[n];
            for (int i = 0; i < n; i++) chars[i] = Letters[RandomNumberGenerator.GetInt32(Letters.Length)];
            return new string(chars);
        }
    }

    /// <summary>How the phone is shown (2742A, 2746A).</summary>
    public sealed class PhoneView
    {
        public string Serial { get; init; }

        /// <summary>The window's title: the phone's name, or the app's.</summary>
        public string Title { get; init; }

        /// <summary>An app on its own (2742A, "Apps"): its package, started on a display of its own. Null: the whole phone.</summary>
        public string App { get; init; }

        /// <summary>2746A: the phone's sound plays on the PC (scrcpy's default, Android 11 or newer); false keeps it on the phone.</summary>
        public bool SoundOnPc { get; init; } = true;

        /// <summary>Where the window goes and how big, in pixels; null leaves it to scrcpy.</summary>
        public int? X { get; init; }
        public int? Y { get; init; }
        public int? Width { get; init; }
        public int? Height { get; init; }

        /// <summary>No title bar or frame: for the phone docked in the Phone room (2740A).</summary>
        public bool Borderless { get; init; }

        /// <summary>Kept above other windows: the Phone room's docked screen sits over the topmost program panel.</summary>
        public bool AlwaysOnTop { get; init; }
    }

    /// <summary>scrcpy's command line for a <see cref="PhoneView"/>. Kept apart from starting it, so it can be tested.</summary>
    public static class ScrcpyCommand
    {
        /// <summary>How much sound scrcpy keeps in hand for a phone on Wi-Fi, in milliseconds (its own default is 50).</summary>
        public const int WirelessSoundBufferMs = 200;

        public static IReadOnlyList<string> Arguments(PhoneView v)
        {
            if (v == null || string.IsNullOrWhiteSpace(v.Serial)) throw new ArgumentException("a phone is needed");
            var a = new List<string> { "--serial=" + v.Serial };
            if (!string.IsNullOrWhiteSpace(v.Title)) a.Add("--window-title=" + v.Title);
            if (!string.IsNullOrWhiteSpace(v.App))
            {
                if (!IsPackage(v.App)) throw new ArgumentException("not an app's package name: " + v.App);
                a.Add("--new-display");
                a.Add("--start-app=" + v.App);
            }
            if (!v.SoundOnPc) a.Add("--no-audio");
            // Over Wi-Fi the sound arrives unevenly, and scrcpy's own 50 ms of buffer runs dry, heard as cut-outs: keep
            // more in hand there. A cable is steady, so it keeps scrcpy's short delay.
            else if (PhoneParse.IsWireless(v.Serial)) a.Add("--audio-buffer=" + WirelessSoundBufferMs);
            if (v.X != null) a.Add("--window-x=" + v.X.Value);
            if (v.Y != null) a.Add("--window-y=" + v.Y.Value);
            if (v.Width != null) a.Add("--window-width=" + v.Width.Value);
            if (v.Height != null) a.Add("--window-height=" + v.Height.Value);
            if (v.Borderless) a.Add("--window-borderless");
            if (v.AlwaysOnTop) a.Add("--always-on-top");
            return a;
        }

        /// <summary>"org.mozilla.firefox": letters, digits, underscores and dots, starting with a letter. Never scrcpy's
        /// "?" or "+" prefixes, which would search for an app or stop it first.</summary>
        public static bool IsPackage(string s) =>
            !string.IsNullOrEmpty(s) && s.Contains('.') && char.IsLetter(s[0]) && s.All(c => char.IsLetterOrDigit(c) || c == '.' || c == '_');
    }

    /// <summary>Where adb.exe and scrcpy.exe are: the scrcpy part's folder (C:\Roda\scrcpy) first, then PATH.</summary>
    public static class PhoneTools
    {
        public const string ScrcpyExe = "scrcpy.exe";
        public const string AdbExe = "adb.exe";

        public static IEnumerable<string> Candidates(string exe, string partFolder, string pathVariable)
        {
            if (!string.IsNullOrWhiteSpace(partFolder)) yield return Path.Combine(partFolder, exe);
            foreach (string dir in (pathVariable ?? "").Split(';'))
            {
                string f = null;
                try { if (!string.IsNullOrWhiteSpace(dir)) f = Path.Combine(dir.Trim(), exe); } catch (ArgumentException) { }
                if (f != null) yield return f;
            }
        }

        public static string Find(string exe, Func<string, bool> exists = null) =>
            Candidates(exe, RodaDrive.Scrcpy, Environment.GetEnvironmentVariable("PATH")).FirstOrDefault(exists ?? File.Exists);
    }

    /// <summary>Talks to phones through adb.exe. Every method runs adb once and reads what it prints.</summary>
    public sealed class Adb
    {
        public string Exe { get; }

        private readonly Func<IEnumerable<string>, int, CancellationToken, Task<(bool ok, string output)>> _run;

        /// <param name="run">Runs adb with these arguments; the tests give their own.</param>
        public Adb(string exe, Func<IEnumerable<string>, int, CancellationToken, Task<(bool ok, string output)>> run = null)
        {
            Exe = exe;
            _run = run ?? ((args, timeoutMs, cancel) => Terminal.RunAsync(exe, args, timeoutMs, cancel));
        }

        /// <summary>adb from the scrcpy part, or on PATH; null when there is none (the part is not added yet).</summary>
        public static Adb Find()
        {
            string exe = PhoneTools.Find(PhoneTools.AdbExe);
            return exe == null ? null : new Adb(exe);
        }

        /// <summary>The phones adb knows, each with its own name when it is ready (Settings → About phone → Device name).</summary>
        public async Task<IReadOnlyList<Phone>> PhonesAsync(CancellationToken cancel = default)
        {
            var (ok, output) = await RunAsync(new[] { "devices", "-l" }, 15000, cancel).ConfigureAwait(false);
            if (!ok) return Array.Empty<Phone>();
            var phones = PhoneParse.Devices(output);
            foreach (var p in phones.Where(p => p.State == PhoneState.Ready))
            {
                var (named, name) = await RunAsync(new[] { "-s", p.Serial, "shell", "settings", "get", "global", "device_name" }, 8000, cancel).ConfigureAwait(false);
                name = name?.Trim();
                if (named && !string.IsNullOrEmpty(name) && name != "null") p.Name = name;
            }
            return phones;
        }

        public async Task<IReadOnlyList<PhoneService>> ServicesAsync(CancellationToken cancel = default)
        {
            var (ok, output) = await RunAsync(new[] { "mdns", "services" }, 10000, cancel).ConfigureAwait(false);
            return ok ? PhoneParse.Services(output) : Array.Empty<PhoneService>();
        }

        /// <summary>
        /// Waits for the phone to scan <paramref name="pairing"/>'s QR code, then pairs with it. Looks every two seconds
        /// until <paramref name="timeout"/>. Null when paired, else why not.
        /// </summary>
        public async Task<string> PairAsync(PhonePairing pairing, TimeSpan timeout, CancellationToken cancel = default)
        {
            var until = DateTime.UtcNow + timeout;
            while (DateTime.UtcNow < until)
            {
                var service = pairing.FindIn(await ServicesAsync(cancel).ConfigureAwait(false));
                if (service != null)
                {
                    var (ok, output) = await RunAsync(new[] { "pair", service.Address, pairing.Password }, 30000, cancel).ConfigureAwait(false);
                    if (ok && output.Contains("Successfully paired", StringComparison.OrdinalIgnoreCase)) return null;
                    return "the phone did not accept the pairing";
                }
                await Task.Delay(2000, cancel).ConfigureAwait(false);
            }
            return "the phone did not scan the code in time";
        }

        /// <summary>Asks adb to connect to a phone it has paired with ("host:port" from its connect service).</summary>
        public async Task<bool> ConnectAsync(string address, CancellationToken cancel = default)
        {
            var (ok, output) = await RunAsync(new[] { "connect", address }, 20000, cancel).ConfigureAwait(false);
            return ok && (output.Contains("connected to", StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Presses back, home or recent apps on the phone (2741A).</summary>
        public async Task<bool> PressAsync(string serial, PhoneKey key, CancellationToken cancel = default)
        {
            var (ok, _) = await RunAsync(new[] { "-s", serial, "shell", "input", "keyevent", ((int)key).ToString(System.Globalization.CultureInfo.InvariantCulture) }, 8000, cancel).ConfigureAwait(false);
            return ok;
        }

        /// <summary>
        /// Connects to every paired phone that announces itself on the network (2745A: Roda reconnects by itself).
        /// adb only connects to a phone it has paired with, so a stranger's phone on the same Wi-Fi is never used.
        /// True when one was connected.
        /// </summary>
        public async Task<bool> ReconnectAsync(CancellationToken cancel = default)
        {
            bool any = false;
            foreach (var service in (await ServicesAsync(cancel).ConfigureAwait(false)).Where(s => !s.Pairing && !string.IsNullOrEmpty(s.Address)))
                any |= await ConnectAsync(service.Address, cancel).ConfigureAwait(false);
            return any;
        }

        /// <summary>The phone's own address on Wi-Fi (PhoneParse.WifiAddress); null when it cannot be read.</summary>
        public async Task<string> WifiAddressAsync(string serial, CancellationToken cancel = default)
        {
            var (ok, output) = await RunAsync(new[] { "-s", serial, "shell", "ip", "route" }, 8000, cancel).ConfigureAwait(false);
            return ok ? PhoneParse.WifiAddress(output) : null;
        }

        /// <summary>
        /// Has adb on the phone also listen on the fixed port (PhoneParse.FixedPort), until the phone restarts. True when
        /// adb on the phone restarted to do so, which drops its connections for a moment; false when it listened there
        /// already, or would not.
        /// </summary>
        public async Task<bool> ListenOnFixedPortAsync(string serial, CancellationToken cancel = default)
        {
            string port = PhoneParse.FixedPort.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var (read, now) = await RunAsync(new[] { "-s", serial, "shell", "getprop", "service.adb.tcp.port" }, 8000, cancel).ConfigureAwait(false);
            if (!read || now?.Trim() == port) return false;
            var (ok, output) = await RunAsync(new[] { "-s", serial, "tcpip", port }, 10000, cancel).ConfigureAwait(false);
            return ok && output.Contains("restarting", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Finds a phone that has stopped announcing itself (asleep): reaches it on the fixed port at
        /// <paramref name="host"/>, reads which ports it has open, and connects to the one adb accepts, wireless
        /// debugging's encrypted port. The fixed-port connection is let go again. True when connected.
        /// </summary>
        public async Task<bool> FindByFixedPortAsync(string host, CancellationToken cancel = default)
        {
            string fixedAddress = host + ":" + PhoneParse.FixedPort.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (!await ConnectAsync(fixedAddress, cancel).ConfigureAwait(false)) return false;
            try
            {
                var (ok, output) = await RunAsync(new[] { "-s", fixedAddress, "shell", "ss", "-ltn" }, 8000, cancel).ConfigureAwait(false);
                if (!ok) return false;
                foreach (int port in PhoneParse.OpenPorts(output))
                {
                    string address = host + ":" + port.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    if (!await ConnectAsync(address, cancel).ConfigureAwait(false)) continue;
                    var (stated, state) = await RunAsync(new[] { "-s", address, "get-state" }, 8000, cancel).ConfigureAwait(false);
                    if (stated && state?.Trim() == "device") return true;
                    await DisconnectAsync(address, cancel).ConfigureAwait(false);
                }
                return false;
            }
            finally
            {
                await DisconnectAsync(fixedAddress, cancel).ConfigureAwait(false);
            }
        }

        /// <summary>The phone's screen in pixels, upright (portrait as a phone holds it); null when it cannot be read.</summary>
        public async Task<(int Width, int Height)?> ScreenSizeAsync(string serial, CancellationToken cancel = default)
        {
            var (ok, output) = await RunAsync(new[] { "-s", serial, "shell", "wm", "size" }, 8000, cancel).ConfigureAwait(false);
            return ok ? PhoneParse.ScreenSize(output) : null;
        }

        /// <summary>Lets go of a phone on Wi-Fi ("Stop using this phone"); its pairing stays on the phone.</summary>
        public async Task DisconnectAsync(string serial, CancellationToken cancel = default) =>
            await RunAsync(new[] { "disconnect", serial }, 10000, cancel).ConfigureAwait(false);

        /// <summary>The phone's Android version as its API level (30 is Android 11); 0 when it cannot be read.</summary>
        public async Task<int> ApiLevelAsync(string serial, CancellationToken cancel = default)
        {
            var (ok, output) = await RunAsync(new[] { "-s", serial, "shell", "getprop", "ro.build.version.sdk" }, 8000, cancel).ConfigureAwait(false);
            return ok && int.TryParse(output?.Trim(), out int level) ? level : 0;
        }

        /// <summary>Where each app's APK is on the phone; empty when the phone does not say.</summary>
        public async Task<IReadOnlyDictionary<string, string>> PackagePathsAsync(string serial, CancellationToken cancel = default)
        {
            var (ok, output) = await RunAsync(new[] { "-s", serial, "shell", "pm", "list", "packages", "-f" }, 30000, cancel).ConfigureAwait(false);
            return ok ? PhoneParse.PackagePaths(output) : new Dictionary<string, string>();
        }

        /// <summary>
        /// Entries of an APK on the phone, read there with the phone's own unzip (Android 11 and newer) and sent as
        /// they are, one after the other; the APK is not copied. Null when it cannot be read, a name is not a plain
        /// path, or it is larger than <paramref name="limit"/> bytes.
        /// </summary>
        public async Task<byte[]> ReadFromApkAsync(string serial, string apk, IReadOnlyList<string> entries, int limit = 64 << 20, CancellationToken cancel = default)
        {
            if (!ApkIcon.IsPlainPath(apk) || entries == null || entries.Count == 0 || !entries.All(ApkIcon.IsPlainPath)) return null;
            string command = "unzip -p '" + apk + "' " + string.Join(" ", entries.Select(e => "'" + e + "'"));
            return await ExecOutAsync(serial, command, limit, 60000, cancel).ConfigureAwait(false);
        }

        /// <summary>Sends Roda's helper (PhoneHelper) to the phone's temporary folder. True when it is there.</summary>
        public async Task<bool> SendHelperAsync(string serial, CancellationToken cancel = default)
        {
            string local = PhoneHelper.LocalFile();
            if (local == null) return false;
            var (ok, _) = await RunAsync(new[] { "-s", serial, "push", local, PhoneHelper.OnPhone }, 30000, cancel).ConfigureAwait(false);
            return ok;
        }

        /// <summary>
        /// The icons of these apps as Android itself draws them, through Roda's helper on the phone (send it first):
        /// a PNG per package, none for a package Android has no icon for. Null when the helper did not run to its end.
        /// </summary>
        public async Task<IReadOnlyDictionary<string, byte[]>> HelperIconsAsync(string serial, IReadOnlyList<string> packages, CancellationToken cancel = default)
        {
            if (packages == null || packages.Count == 0 || !packages.All(ScrcpyCommand.IsPackage)) return null;
            byte[] output = await ExecOutAsync(serial, PhoneHelper.Command(packages), 32 << 20, 90000, cancel).ConfigureAwait(false);
            return PhoneHelper.Parse(output);
        }

        private const string Downloads = "/sdcard/Download/";

        /// <summary>
        /// Copies a file or a folder to the phone's Downloads (4258A). "adb push" deletes a file that has the name already, so
        /// the phone is asked for a free name first: "Letter (2).pdf". The name it got there, or why it was not sent.
        /// </summary>
        public async Task<(string name, string error)> SendToDownloadsAsync(string serial, string path, CancellationToken cancel = default)
        {
            string stem = Directory.Exists(path) ? Path.GetFileName(path) : Path.GetFileNameWithoutExtension(path);
            string extension = Path.GetFileName(path).Substring(stem.Length);
            string name = stem + extension;
            for (int number = 2; ; number++)
            {
                var (asked, answer) = await RunAsync(new[] { "-s", serial, "shell", IsTakenCommand(name) }, 15000, cancel).ConfigureAwait(false);
                string first = (answer ?? "").Split('\n')[0].Trim();
                if (asked && first == "free") break;
                if (!asked || first != "taken") return (null, Terminal.LastLine(answer));
                name = $"{stem} ({number}){extension}";
            }
            var (ok, output) = await RunAsync(new[] { "-s", serial, "push", path, Downloads + name }, Timeout.Infinite, cancel).ConfigureAwait(false);
            // a folder with no files in it: adb makes nothing and says that all went well
            return ok && !output.Contains(": 0 files pushed", StringComparison.Ordinal) ? (name, null) : (null, Terminal.LastLine(output));
        }

        /// <summary>The phone's shell reads the name, so it stands in single quotes, and a single quote in it outside them.</summary>
        private static string IsTakenCommand(string name) =>
            "[ -e '" + (Downloads + name).Replace("'", @"'\''") + "' ] && echo taken || echo free";

        /// <summary>Runs a shell command on the phone and returns its text output (3870A-3877A phone backups).</summary>
        public async Task<(bool ok, string output)> ShellOutputAsync(string serial, string shellCommand, int timeoutMs = 60000, CancellationToken cancel = default) =>
            await RunAsync(new[] { "-s", serial, "shell", shellCommand }, timeoutMs, cancel).ConfigureAwait(false);

        /// <summary>Copies one file from the phone to a local path ("adb pull", 3875A).</summary>
        public async Task<bool> PullFileAsync(string serial, string remotePath, string localPath, int timeoutMs = 300000, CancellationToken cancel = default)
        {
            if (string.IsNullOrWhiteSpace(serial) || string.IsNullOrWhiteSpace(remotePath) || string.IsNullOrWhiteSpace(localPath))
                return false;
            var (ok, _) = await RunAsync(new[] { "-s", serial, "pull", remotePath, localPath }, timeoutMs, cancel).ConfigureAwait(false);
            return ok && File.Exists(localPath);
        }

        /// <summary>Runs a command on the phone and returns what it prints, as bytes ("adb exec-out"); null when it
        /// fails, prints nothing, or prints more than <paramref name="limit"/> bytes.</summary>
        private async Task<byte[]> ExecOutAsync(string serial, string command, int limit, int timeoutMs, CancellationToken cancel)
        {
            try
            {
                var psi = new ProcessStartInfo(Exe)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    WorkingDirectory = Path.GetDirectoryName(Exe),
                };
                foreach (string a in new[] { "-s", serial, "exec-out", command }) psi.ArgumentList.Add(a);
                using var p = Process.Start(psi);
                if (p == null) return null;
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel);
                timeout.CancelAfter(timeoutMs);
                var error = p.StandardError.ReadToEndAsync(timeout.Token);
                var memory = new MemoryStream();
                var buffer = new byte[81920];
                try
                {
                    int n;
                    while ((n = await p.StandardOutput.BaseStream.ReadAsync(buffer, timeout.Token).ConfigureAwait(false)) > 0)
                    {
                        if (memory.Length + n > limit) { try { p.Kill(true); } catch (InvalidOperationException) { } return null; }
                        memory.Write(buffer, 0, n);
                    }
                    await p.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
                    await error.ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    try { p.Kill(true); } catch (InvalidOperationException) { }
                    cancel.ThrowIfCancellationRequested();
                    return null;
                }
                return p.ExitCode == 0 && memory.Length > 0 ? memory.ToArray() : null;
            }
            catch (Exception e) when (e is System.ComponentModel.Win32Exception || e is IOException || e is InvalidOperationException)
            {
                return null;
            }
        }

        private Task<(bool ok, string output)> RunAsync(IEnumerable<string> args, int timeoutMs, CancellationToken cancel) => _run(args, timeoutMs, cancel);
    }

    /// <summary>Android's three buttons under the screen (2741A), as the key codes "adb shell input keyevent" takes.</summary>
    public enum PhoneKey { Back = 4, Home = 3, Recent = 187 }

    /// <summary>Which phone the Phone room shows. Pure (the tests use it).</summary>
    public static class PhoneChoice
    {
        /// <summary>
        /// The phone to show among those adb knows: the remembered one first (by serial, or by its name, since a phone
        /// on Wi-Fi gets a new address each time), then the first one ready, then the first one waiting to be allowed.
        /// A connection on the fixed port is never picked: it only finds the phone. Null when adb knows none that can be used.
        /// </summary>
        public static Phone Pick(IEnumerable<Phone> phones, string rememberedSerial, string rememberedName)
        {
            var list = (phones ?? Enumerable.Empty<Phone>()).Where(p => p != null && p.State != PhoneState.Other && p.State != PhoneState.Offline && !PhoneParse.IsFixedPort(p.Serial)).ToList();
            Phone mine = list.FirstOrDefault(p => !string.IsNullOrEmpty(rememberedSerial) && p.Serial == rememberedSerial)
                      ?? list.FirstOrDefault(p => !string.IsNullOrEmpty(rememberedName) && p.State == PhoneState.Ready && p.DisplayName == rememberedName);
            if (mine != null) return mine;
            return list.FirstOrDefault(p => p.State == PhoneState.Ready) ?? list.FirstOrDefault(p => p.State == PhoneState.Unauthorized);
        }
    }

    /// <summary>
    /// 2744A, "Roda offers, once": which phone plugged in by cable to offer ("Use Pixel 8 in Roda?"), and the phones
    /// the person said Not now to. Pure (the tests use it).
    /// </summary>
    public static class PhoneOffer
    {
        /// <summary>How many Not now answers are kept; the oldest goes first.</summary>
        public const int DeclinedKept = 20;

        /// <summary>
        /// The phone to offer: ready, on a cable, not the phone Roda already uses (by serial or by its name, as the same
        /// phone has another serial on Wi-Fi), not declined, and not offered already while it stays plugged in.
        /// Null when there is none.
        /// </summary>
        public static Phone Pick(IEnumerable<Phone> phones, string rememberedSerial, string rememberedName,
                                 IEnumerable<string> declined, IEnumerable<string> offered)
        {
            var no = new HashSet<string>((declined ?? Enumerable.Empty<string>()).Concat(offered ?? Enumerable.Empty<string>()), StringComparer.Ordinal);
            return (phones ?? Enumerable.Empty<Phone>()).FirstOrDefault(p =>
                p != null && p.State == PhoneState.Ready && !p.Wireless && !no.Contains(p.Serial) &&
                p.Serial != rememberedSerial &&
                (string.IsNullOrWhiteSpace(rememberedName) || p.DisplayName != rememberedName));
        }

        /// <summary>The declined phones' serials, from the setting's text (one per line).</summary>
        public static IReadOnlyList<string> Declined(string text) =>
            (text ?? "").Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).Where(s => s.Length > 0).ToList();

        /// <summary>The setting's text with one more Not now: no repeats, the newest last, at most DeclinedKept.</summary>
        public static string Decline(string text, string serial)
        {
            var list = Declined(text).Where(s => s != serial).ToList();
            if (!string.IsNullOrWhiteSpace(serial)) list.Add(serial.Trim());
            return string.Join("\n", list.Skip(Math.Max(0, list.Count - DeclinedKept)));
        }

        /// <summary>The setting's text without a phone (it was added to Roda after all).</summary>
        public static string Undecline(string text, string serial) =>
            string.Join("\n", Declined(text).Where(s => s != serial));
    }

    /// <summary>Starts scrcpy for a <see cref="PhoneView"/>, with the adb beside it.</summary>
    public static class Scrcpy
    {
        /// <summary>scrcpy from the scrcpy part, or on PATH; null when there is none.</summary>
        public static string Find() => PhoneTools.Find(PhoneTools.ScrcpyExe);

        public static Process Start(string exe, PhoneView view)
        {
            var psi = new ProcessStartInfo(exe)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = Path.GetDirectoryName(exe),
            };
            foreach (string a in ScrcpyCommand.Arguments(view)) psi.ArgumentList.Add(a);
            string adb = Path.Combine(Path.GetDirectoryName(exe), PhoneTools.AdbExe);
            if (File.Exists(adb)) psi.Environment["ADB"] = adb;   // the adb that came with it, as Roda's Adb uses
            return Process.Start(psi);
        }

        /// <summary>The phone's apps ("scrcpy --list-apps"), for the Phone room's "Apps" (2742A).</summary>
        public static async Task<IReadOnlyList<PhoneApp>> AppsAsync(string exe, string serial, CancellationToken cancel = default)
        {
            var psi = new ProcessStartInfo(exe)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                WorkingDirectory = Path.GetDirectoryName(exe),
            };
            psi.ArgumentList.Add("--serial=" + serial);
            psi.ArgumentList.Add("--list-apps");
            try
            {
                using var p = Process.Start(psi);
                if (p == null) return Array.Empty<PhoneApp>();
                var output = p.StandardOutput.ReadToEndAsync(cancel);
                var error = p.StandardError.ReadToEndAsync(cancel);
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel);
                timeout.CancelAfter(60000);
                try { await p.WaitForExitAsync(timeout.Token).ConfigureAwait(false); }
                catch (OperationCanceledException)
                {
                    try { p.Kill(true); } catch (InvalidOperationException) { }
                    cancel.ThrowIfCancellationRequested();
                    return Array.Empty<PhoneApp>();
                }
                return PhoneParse.Apps(await output.ConfigureAwait(false) + "\n" + await error.ConfigureAwait(false));
            }
            catch (Exception e) when (e is System.ComponentModel.Win32Exception || e is IOException || e is InvalidOperationException)
            {
                return Array.Empty<PhoneApp>();
            }
        }
    }
}
