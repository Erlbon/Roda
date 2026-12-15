// Roda addition (12-13 Dec 2026, 2890-2892). Licensed under the Apache License 2.0.
// The Logitech mice and keyboards that answer over HID++, read and set through OpenLogi.net (MIT, ThirdParty/openlogi-net):
// which are there, their batteries, and for 2892A the speed, the free-spinning wheel and which computer they talk to.
// Desktop build only. Every talk with a device runs off the UI thread, one at a time, with a time limit. A new read
// starts when Windows reports a Logitech device coming or going, when the item's pop-up opens, when the screen comes
// back on, and every 15 minutes while the screen is on (1304: "Do not scan while the windows screen is off").

using ManagedShell.Common.Logging;
using OpenLogi.Core.DeviceInfo;
using OpenLogi.Core.Logging;
using OpenLogi.Hid;
using OpenLogi.HidPP.Channel;
using Roda.Common;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Interop;
using System.Windows.Threading;

namespace Roda.MenuBarExtensions
{
    public sealed class LogitechDevice
    {
        public string Name { get; init; }
        public DeviceKind Kind { get; init; }
        public bool Online { get; init; }
        public int? BatteryPercent { get; init; }
        public bool Charging { get; init; }
        /// <summary>The receiver's name ("Bolt Receiver"), or null for Bluetooth and cable.</summary>
        public string Receiver { get; init; }
        /// <summary>How to reach it; null when the receiver did not give its id (then nothing is written to it).</summary>
        public DeviceRoute Route { get; init; }
        public bool IsPointer => LogitechDeviceLogic.IsPointer(Kind);
    }

    /// <summary>What the pop-up shows of one device; a part the device lacks is null.</summary>
    public sealed class LogitechDetails
    {
        public BatteryInfo Battery { get; init; }
        public DpiSnapshot Speed { get; init; }
        public SmartShiftSnapshot Wheel { get; init; }
        public HostSnapshot Computers { get; init; }
    }

    /// <summary>The rules, kept apart from the device talk so they can be tested without a device.</summary>
    public static class LogitechDeviceLogic
    {
        // Logitech's own programs drive the same receivers; only one program can at a time (OpenLogi.net's README).
        // Process names from OpenLogi.App/Utils/SystemInfo.cs.
        private static readonly (string Name, string[] Processes)[] Owners =
        {
            ("Logi Options+", new[] { "logioptionsplus_agent", "logioptionsplus" }),
            ("Logitech G HUB", new[] { "lghub", "lghub_agent" }),
            ("Logitech Options", new[] { "LogiOptions", "LogiOptionsMgr" }),
        };

        /// <summary>Every process of those programs, for the pop-up's button that closes them.</summary>
        public static IEnumerable<string> OwnerProcesses => Owners.SelectMany(o => o.Processes);

        /// <summary>The Logitech program that is looking after the devices, from the running process names, or null.</summary>
        public static string OwningProgram(IEnumerable<string> processNames)
        {
            var running = new HashSet<string>(processNames, StringComparer.OrdinalIgnoreCase);
            foreach (var (name, processes) in Owners)
                if (processes.Any(running.Contains)) return name;
            return null;
        }

        /// <summary>Mice and keyboards only, each once: a device reached both through its receiver and over Bluetooth is listed once.</summary>
        public static List<LogitechDevice> ToDevices(IEnumerable<DeviceInventory> inventories)
        {
            var list = new List<LogitechDevice>();
            foreach (var inv in inventories)
            {
                bool direct = inv.Paired.All(d => d.Slot == DeviceRoute.DirectDeviceIndex);
                foreach (var d in inv.Paired)
                {
                    if (!IsPointer(d.Kind) && d.Kind is not (DeviceKind.Keyboard or DeviceKind.Numpad)) continue;
                    var device = new LogitechDevice
                    {
                        Name = d.Codename ?? inv.Receiver.Name,
                        Kind = d.Kind,
                        Online = d.Online,
                        BatteryPercent = d.Battery?.Percentage,
                        Charging = IsCharging(d.Battery),
                        Receiver = direct ? null : inv.Receiver.Name,
                        Route = DeviceRoute.DeviceRouteFor(inv, d.Slot),
                    };
                    int same = list.FindIndex(x => x.Name == device.Name && x.Kind == device.Kind);
                    if (same < 0) list.Add(device);
                    else if (device.Online && !list[same].Online) list[same] = device;
                }
            }
            return list;
        }

        public static bool IsCharging(BatteryInfo b) => b is { Status: BatteryStatus.Charging or BatteryStatus.ChargingSlow or BatteryStatus.Full };

        /// <summary>The device the bar's icon stands for: a mouse first, one that answers before one asleep.</summary>
        public static LogitechDevice IconDevice(IReadOnlyList<LogitechDevice> devices) =>
            devices.OrderBy(d => d.IsPointer ? 0 : 1).ThenBy(d => d.Online ? 0 : 1).FirstOrDefault();

        public static bool IsPointer(DeviceKind k) => k is DeviceKind.Mouse or DeviceKind.Trackball or DeviceKind.Touchpad;

        // ---- the free-spinning wheel (SmartShift), mapped as OpenLogi.App does: a ratchet whose auto-disengage
        // threshold is 1-254 frees itself when flicked; 0xFF never does; no ratchet at all spins freely always ----

        public const byte NeverFree = 0xFF;
        public const byte DefaultThreshold = 16;   // OpenLogi.App's default

        public static bool FreeSpinOn(SmartShiftSnapshot s) => !s.Ratchet || s.AutoDisengage is not (0 or NeverFree);

        /// <summary>The auto-disengage threshold to write for the switch: the device's own when it has one.</summary>
        public static byte Threshold(bool freeSpin, SmartShiftSnapshot s) =>
            !freeSpin ? NeverFree : s.AutoDisengage is 0 or NeverFree ? DefaultThreshold : s.AutoDisengage;

        // ---- choices kept for a device that forgets them while it sleeps: "MX Master 3S=1600,16;MX Keys=,"
        // (speed, then the wheel's threshold; empty = not chosen in Roda) ----

        public static Dictionary<string, (ushort? Speed, byte? Wheel)> ParseChoices(string saved)
        {
            var result = new Dictionary<string, (ushort?, byte?)>(StringComparer.Ordinal);
            foreach (string part in (saved ?? "").Split(';'))
            {
                int eq = part.LastIndexOf('=');
                if (eq <= 0) continue;
                string[] v = part.Substring(eq + 1).Split(',');
                ushort? speed = v.Length > 0 && ushort.TryParse(v[0], NumberStyles.None, CultureInfo.InvariantCulture, out ushort s) ? s : null;
                byte? wheel = v.Length > 1 && byte.TryParse(v[1], NumberStyles.None, CultureInfo.InvariantCulture, out byte w) ? w : null;
                result[part.Substring(0, eq)] = (speed, wheel);
            }
            return result;
        }

        public static string WithChoice(string saved, string device, ushort? speed = null, byte? wheel = null)
        {
            var all = ParseChoices(saved);
            all.TryGetValue(device, out var was);
            all[device] = (speed ?? was.Speed, wheel ?? was.Wheel);
            return string.Join(";", all.Select(kv => string.Create(CultureInfo.InvariantCulture, $"{kv.Key}={kv.Value.Speed},{kv.Value.Wheel}")));
        }
    }

    /// <summary>One for the shell, made on the UI thread. <see cref="Changed"/> is raised on a worker thread.</summary>
    public sealed class LogitechDevices
    {
        public static readonly LogitechDevices Instance = new LogitechDevices();

        // A sweep pays a few seconds of ping time-outs per sleeping device (HidInventory); past this it is abandoned.
        private static readonly TimeSpan TalkLimit = TimeSpan.FromSeconds(20);
        private static readonly TimeSpan Every = TimeSpan.FromMinutes(15);
        private static readonly ChannelUse Use = new ChannelUse(ChannelPurpose.DevicePage);

        private readonly SemaphoreSlim _oneTalk = new SemaphoreSlim(1, 1);
        private HidDeviceWatcher _watcher;
        private DispatcherTimer _timer;
        private ScreenState _screen;

        public IReadOnlyList<LogitechDevice> Devices { get; private set; } = Array.Empty<LogitechDevice>();
        /// <summary>Logitech's own program while it runs ("Logi Options+"): Roda then reads, and changes nothing.</summary>
        public string OwnedBy { get; private set; }
        public event Action Changed;

        private LogitechDevices() { }

        /// <summary>From the UI thread, once; later calls do nothing.</summary>
        public void Start()
        {
            if (_watcher != null) return;
            // OpenLogi.net would keep a log of its own under AppData\Local\OpenLogi; Roda writes in its own folder only (2770A).
            DiagnosticLog.Suppressed = true;
            _watcher = new HidDeviceWatcher();
            _watcher.Changed += () => _ = RefreshAsync();
            _screen = new ScreenState(on => { _timer.IsEnabled = on; if (on) _ = RefreshAsync(); });
            _timer = new DispatcherTimer(Every, DispatcherPriority.Background, (s, e) => _ = RefreshAsync(), Dispatcher.CurrentDispatcher);
            _ = RefreshAsync();
        }

        public async Task RefreshAsync()
        {
            var found = await TalkAsync(async () =>
            {
                OwnedBy = LogitechDeviceLogic.OwningProgram(RunningProcessNames());
                var devices = LogitechDeviceLogic.ToDevices(await HidInventory.EnumerateAsync());
                if (OwnedBy == null) await ReapplyChoicesAsync(devices);
                // 3130: other Bluetooth mice and keyboards, battery only (no route, so nothing is ever written to them)
                return BluetoothBatteryLogic.Merge(devices, BluetoothBatteries.Read());
            }, "read the devices");
            if (found == null) return;
            Devices = found;
            Changed?.Invoke();
        }

        public Task<LogitechDetails> ReadDetailsAsync(LogitechDevice device) =>
            WithSessionAsync(device, async s => new LogitechDetails
            {
                Battery = await s.ReadBatteryAsync(),
                Speed = await s.ReadDpiAsync(),
                Wheel = await s.ReadSmartShiftAsync(),
                Computers = await s.ReadHostsAsync(),
            }, $"read {device.Name}");

        public async Task<bool> SetSpeedAsync(LogitechDevice device, ushort dpi)
        {
            if (OwnedBy != null) return false;
            bool done = await WithSessionAsync(device, s => s.ApplyDpiAsync(dpi), "set the speed");
            if (done) Remember(device, speed: dpi);
            return done;
        }

        public async Task<bool> SetFreeSpinAsync(LogitechDevice device, bool freeSpin, SmartShiftSnapshot now)
        {
            if (OwnedBy != null) return false;
            byte threshold = LogitechDeviceLogic.Threshold(freeSpin, now);
            bool done = await WithSessionAsync(device, s => s.ApplySmartShiftAsync(true, threshold), "set the wheel");
            if (done) Remember(device, wheel: threshold);
            return done;
        }

        /// <summary>The device leaves this computer for another; it drops off here at once.</summary>
        public Task<bool> SwitchComputerAsync(LogitechDevice device, byte computer) =>
            OwnedBy != null ? Task.FromResult(false) : WithSessionAsync(device, s => s.SwitchHostAsync(computer), "switch computer");

        private static void Remember(LogitechDevice device, ushort? speed = null, byte? wheel = null) =>
            Settings.Instance.LogitechDeviceChoices = LogitechDeviceLogic.WithChoice(Settings.Instance.LogitechDeviceChoices, device.Name, speed, wheel);

        // A device that forgot what was chosen in Roda while it slept gets it back (OpenLogi.net does the same, gh-18).
        private static async Task ReapplyChoicesAsync(List<LogitechDevice> devices)
        {
            var choices = LogitechDeviceLogic.ParseChoices(Settings.Instance.LogitechDeviceChoices);
            foreach (var d in devices.Where(x => x.Online && x.Route != null && choices.ContainsKey(x.Name)))
            {
                var (speed, wheel) = choices[d.Name];
                await using var s = await DeviceSession.OpenAsync(d.Route, Use);
                if (s == null) continue;
                if (speed is ushort dpi && (await s.ReadDpiAsync())?.Current is ushort now && now != dpi) await s.ApplyDpiAsync(dpi);
                if (wheel is byte w && await s.ReadSmartShiftAsync() is { } ss && ss.Ratchet && ss.AutoDisengage != w) await s.ApplySmartShiftAsync(true, w);
            }
        }

        private Task<T> WithSessionAsync<T>(LogitechDevice device, Func<DeviceSession, Task<T>> work, string what) =>
            device.Route == null ? Task.FromResult(default(T)) : TalkAsync(async () =>
            {
                await using var s = await DeviceSession.OpenAsync(device.Route, Use);
                return s == null ? default : await work(s);
            }, what);

        /// <summary>One talk at a time, off the UI thread, within the time limit. A talk that was left still holds the
        /// devices until it ends: the next one waits for that.</summary>
        private async Task<T> TalkAsync<T>(Func<Task<T>> work, string what)
        {
            if (!await _oneTalk.WaitAsync(TalkLimit)) return default;
            var talk = Task.Run(work);
            _ = talk.ContinueWith(_ => _oneTalk.Release(), TaskScheduler.Default);
            try
            {
                if (await Task.WhenAny(talk, Task.Delay(TalkLimit)) == talk) return await talk;
                ShellLogger.Warning($"Mouse and keyboard: could not {what} within {TalkLimit.TotalSeconds:0} s.");
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"Mouse and keyboard: could not {what}: {ex.Message}");
            }
            return default;
        }

        private static List<string> RunningProcessNames()
        {
            var names = new List<string>();
            foreach (var p in Process.GetProcesses())
                using (p) names.Add(p.ProcessName);
            return names;
        }

        /// <summary>Windows' notice when the screen goes off or comes back (GUID_CONSOLE_DISPLAY_STATE), on a
        /// message-only window.</summary>
        private sealed class ScreenState
        {
            private static readonly Guid ConsoleDisplayState = new Guid("6fe69556-704a-47a0-8f24-c28d936fda47");
            private const int WM_POWERBROADCAST = 0x0218, PBT_POWERSETTINGCHANGE = 0x8013;
            private readonly HwndSource _window;
            private readonly Action<bool> _changed;

            public ScreenState(Action<bool> changed)
            {
                _changed = changed;
                _window = new HwndSource(new HwndSourceParameters("Roda screen state") { ParentWindow = new IntPtr(-3) });
                _window.AddHook(Hook);
                Guid g = ConsoleDisplayState;
                RegisterPowerSettingNotification(_window.Handle, ref g, 0);
            }

            private IntPtr Hook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
            {
                if (msg == WM_POWERBROADCAST && wParam.ToInt32() == PBT_POWERSETTINGCHANGE && lParam != IntPtr.Zero)
                {
                    var s = Marshal.PtrToStructure<PowerBroadcastSetting>(lParam);
                    if (s.PowerSetting == ConsoleDisplayState) _changed(s.Data != 0);   // 0 off, 1 on, 2 dimmed
                }
                return IntPtr.Zero;
            }

            [StructLayout(LayoutKind.Sequential)]
            private struct PowerBroadcastSetting { public Guid PowerSetting; public uint DataLength; public uint Data; }

            [DllImport("user32.dll", SetLastError = true)]
            private static extern IntPtr RegisterPowerSettingNotification(IntPtr hRecipient, ref Guid powerSettingGuid, int flags);
        }
    }
}
