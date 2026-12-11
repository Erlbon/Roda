// Roda addition (11 Dec 2026, Milestone A, 2740A-2746A). Licensed under the Apache License 2.0, like the rest of this tree.
// The Phone room's work: Roda's side of the program panel's Phone room. It finds the phone through adb, pairs a new one
// with a QR code (2743A), reconnects by itself when the phone comes back (2745A), and shows the phone's screen or one
// app in a window of its own through scrcpy, with the sound on the PC (2742A, 2746A). adb and scrcpy come with the
// scrcpy part on the Spokes page; nothing is fetched without a yes there (card 411). Desktop build only.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using ManagedShell.Common.Logging;
using Roda.ActionCentre;
using Roda.Common;
using Roda.Machines;
using static Roda.Machines.MachinesText;

namespace Roda.MenuBar
{
    public sealed class PhoneRoomService : IPhoneRoom
    {
        private static PhoneRoomService _instance;
        public static PhoneRoomService Instance => _instance;

        private readonly Settings _settings;
        private readonly object _gate = new object();
        private readonly Timer _timer;
        private PhoneRoomStage _stage = PhoneRoomStage.NoPhone;
        private Phone _phone;                 // the phone shown now (ready, or waiting to be allowed)
        private string _status;
        private string _pairingProblem;       // why the last pairing did not work, shown on the "Add your phone" card
        private PhonePairing _pairing;
        private bool[,] _code;
        private CancellationTokenSource _pairCancel;
        private List<AndroidTile> _apps = new List<AndroidTile>();
        private string _appsFor;              // the phone the apps were read from
        private bool _readingApps;
        private bool _checking, _again, _shown;
        private readonly HashSet<string> _forgotten = new HashSet<string>();   // "Stop using this phone", this session
        private readonly Dictionary<string, Process> _windows = new Dictionary<string, Process>();   // "" = the screen; else an app
        private readonly Dictionary<string, int> _apiLevels = new Dictionary<string, int>();

        public event EventHandler Changed;

        /// <summary>Starts the Phone room once per Roda and registers it with the program panel.</summary>
        public static PhoneRoomService Start(Settings settings)
        {
            if (_instance != null) return _instance;
            _instance = new PhoneRoomService(settings);
            PhoneRooms.Current = _instance;
            _instance.Refresh();
            return _instance;
        }

        private PhoneRoomService(Settings settings)
        {
            _settings = settings;
            _timer = new Timer(_ => Refresh(), null, Timeout.Infinite, Timeout.Infinite);
            // the room reads again when the Spokes page adds, updates or removes the scrcpy part
            Roda.MenuBar.Spokes.SpokeManager.Instance.Changed += id => { if (id == "scrcpy") Refresh(); };
        }

        public PhoneRoomStage Stage { get { lock (_gate) return _stage; } }

        public string PhoneName
        {
            get
            {
                lock (_gate)
                {
                    if (_phone != null) return _phone.DisplayName;
                    return string.IsNullOrWhiteSpace(_settings.PhoneName) ? null : _settings.PhoneName;
                }
            }
        }

        public string Status { get { lock (_gate) return _stage == PhoneRoomStage.NoPhone ? _pairingProblem : _status; } }
        public bool[,] PairingCode { get { lock (_gate) return _code; } }
        public IReadOnlyList<AndroidTile> Apps { get { lock (_gate) return _apps.ToList(); } }
        public bool ReadingApps { get { lock (_gate) return _readingApps; } }

        private bool Remembered => !string.IsNullOrWhiteSpace(_settings.PhoneSerial) || !string.IsNullOrWhiteSpace(_settings.PhoneName);

        private void Raise() => Changed?.Invoke(this, EventArgs.Empty);

        // ---- Looking for the phone ----

        public void Watching(bool shown)
        {
            lock (_gate) _shown = shown;
            LookAgainLater();
        }

        /// <summary>Sets the timer for the next look (PhoneRoomRules.LookEvery): often while the room is on screen, now
        /// and then while a phone is in use or away, not at all otherwise.</summary>
        private void LookAgainLater()
        {
            TimeSpan? every;
            lock (_gate) every = PhoneRoomRules.LookEvery(_stage, _shown);
            try { _timer.Change(every ?? Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan); }
            catch (ObjectDisposedException) { }
        }

        public void Refresh()
        {
            lock (_gate)
            {
                if (_checking) { _again = true; return; }
                _checking = true;
            }
            Task.Run(async () =>
            {
                while (true)
                {
                    try { await CheckAsync().ConfigureAwait(false); }
                    catch (Exception ex) { ShellLogger.Warning("Phone room: " + ex.Message); }
                    lock (_gate)
                    {
                        if (!_again) { _checking = false; break; }
                        _again = false;
                    }
                }
                LookAgainLater();
            });
        }

        private async Task CheckAsync()
        {
            lock (_gate) if (_stage == PhoneRoomStage.Pairing) return;   // the QR code stays until the phone scans it

            Adb adb = Adb.Find();
            if (adb == null || Scrcpy.Find() == null) { Set(PhoneRoomStage.NoTools, null, null); return; }

            Phone pick = await PickAsync(adb).ConfigureAwait(false);
            if ((pick == null || pick.State != PhoneState.Ready) && Remembered)
            {
                // 2745A: the phone was here; a phone on Wi-Fi gets a new address, so connect to the paired ones announced now
                if (await adb.ReconnectAsync().ConfigureAwait(false)) pick = await PickAsync(adb).ConfigureAwait(false);
            }

            if (pick?.State == PhoneState.Ready)
            {
                Ui(() => { _settings.PhoneSerial = pick.Serial; _settings.PhoneName = pick.DisplayName; });
                Set(PhoneRoomStage.Ready, pick, pick.Wireless ? L("Connected over Wi-Fi") : L("Connected with a USB cable"));
                bool read;
                lock (_gate) read = _appsFor != pick.Serial && !_readingApps;
                if (read) RefreshApps();
            }
            else if (pick?.State == PhoneState.Unauthorized) Set(PhoneRoomStage.Unauthorized, pick, null);
            else if (Remembered) Set(PhoneRoomStage.Away, null, L("Lost contact with the phone. Roda reconnects by itself when it is back."));
            else Set(PhoneRoomStage.NoPhone, null, null);
        }

        private async Task<Phone> PickAsync(Adb adb)
        {
            IReadOnlyList<Phone> phones = await adb.PhonesAsync().ConfigureAwait(false);
            List<Phone> usable;
            lock (_gate) usable = phones.Where(p => !_forgotten.Contains(p.Serial)).ToList();
            return PhoneChoice.Pick(usable, _settings.PhoneSerial, _settings.PhoneName);
        }

        private void Set(PhoneRoomStage stage, Phone phone, string status)
        {
            bool changed;
            lock (_gate)
            {
                changed = _stage != stage || _status != status || _phone?.Serial != phone?.Serial || _phone?.DisplayName != phone?.DisplayName;
                _stage = stage;
                _phone = phone;
                _status = status;
            }
            if (changed) Raise();
        }

        // ---- The part ----

        public void GetTools()
        {
            Ui(() =>
            {
                if (Roda.MenuBar.Spokes.SpokeManager.ShowPage == null)
                {
                    RodaMessage.Show(L("Roda's Spokes page could not be opened."), L("Your phone"), RodaMessageImage.Error);
                    return;
                }
                Roda.MenuBar.Spokes.SpokeManager.ShowPage("scrcpy");
            });
        }

        // ---- Adding a phone (2743A) ----

        public void StartPairing()
        {
            Adb adb = Adb.Find();
            if (adb == null) { Refresh(); return; }
            PhonePairing pairing = PhonePairing.New();
            bool[,] code = pairing.QrModules();
            CancellationToken token;
            lock (_gate)
            {
                _pairCancel?.Cancel();
                _pairCancel = new CancellationTokenSource();
                token = _pairCancel.Token;
                _pairing = pairing;
                _code = code;
                _pairingProblem = null;
                _stage = PhoneRoomStage.Pairing;
                _forgotten.Clear();
            }
            Raise();
            LookAgainLater();

            Task.Run(async () =>
            {
                string why;
                try
                {
                    why = await adb.PairAsync(pairing, TimeSpan.FromMinutes(3), token).ConfigureAwait(false);
                    if (why == null)
                    {
                        // paired: adb finds the phone on the network by itself; help it for a few seconds
                        for (int i = 0; i < 5; i++)
                        {
                            IReadOnlyList<Phone> phones = await adb.PhonesAsync(token).ConfigureAwait(false);
                            if (phones.Any(p => p.Wireless && p.State == PhoneState.Ready)) break;
                            await adb.ReconnectAsync(token).ConfigureAwait(false);
                            await Task.Delay(2000, token).ConfigureAwait(false);
                        }
                    }
                }
                catch (OperationCanceledException) { return; }
                catch (Exception ex) { why = ex.Message; ShellLogger.Warning("Phone room: pairing: " + ex.Message); }

                lock (_gate)
                {
                    if (_pairing != pairing) return;   // cancelled, or a new code was made
                    _pairing = null;
                    _code = null;
                    _stage = PhoneRoomStage.NoPhone;
                    _pairingProblem = why == null ? null : L("The phone was not added: {0}.", L(why));
                }
                ShellLogger.Info(why == null ? "Phone room: a phone was paired" : "Phone room: pairing did not work: " + why);
                Raise();
                Refresh();
            });
        }

        public void CancelPairing()
        {
            lock (_gate)
            {
                _pairCancel?.Cancel();
                _pairing = null;
                _code = null;
                _stage = PhoneRoomStage.NoPhone;
            }
            Raise();
            Refresh();
        }

        // ---- Using the phone ----

        /// <summary>The phone now, when it is ready, with scrcpy; else null.</summary>
        private (Phone phone, string scrcpy) Ready()
        {
            Phone phone;
            lock (_gate) phone = _stage == PhoneRoomStage.Ready ? _phone : null;
            string exe = phone == null ? null : Scrcpy.Find();
            return exe == null ? (null, null) : (phone, exe);
        }

        public void ShowScreen()
        {
            var (phone, exe) = Ready();
            if (phone == null) { Refresh(); return; }
            Show("", exe, new PhoneView { Serial = phone.Serial, Title = phone.DisplayName, SoundOnPc = true }, phone.DisplayName);
        }

        public void OpenApp(AndroidTile app)
        {
            var (phone, exe) = Ready();
            if (phone == null || app == null) { Refresh(); return; }
            Task.Run(async () =>
            {
                int level;
                lock (_gate) _apiLevels.TryGetValue(phone.Serial, out level);
                Adb adb = Adb.Find();
                if (level == 0 && adb != null)
                {
                    level = await adb.ApiLevelAsync(phone.Serial).ConfigureAwait(false);
                    lock (_gate) _apiLevels[phone.Serial] = level;
                }
                // an app in a window of its own needs Android 10 (API 29); before that the whole phone is shown instead
                if (level > 0 && level < 29)
                {
                    ShellLogger.Info($"Phone room: Android API {level} cannot show one app on its own; showing the whole phone");
                    Ui(ShowScreen);
                    return;
                }
                Ui(() => Show(app.Package, exe, new PhoneView { Serial = phone.Serial, Title = app.Name ?? app.Package, App = app.Package, SoundOnPc = true }, app.Name ?? app.Package));
            });
        }

        /// <summary>Starts scrcpy for one window, or brings its window forward when it runs.</summary>
        private void Show(string key, string exe, PhoneView view, string what)
        {
            lock (_gate)
            {
                if (_windows.TryGetValue(key, out Process running))
                {
                    if (!running.HasExited && running.MainWindowHandle != IntPtr.Zero)
                    {
                        IntPtr h = running.MainWindowHandle;
                        if (IsIconic(h)) ShowWindow(h, 9);   // SW_RESTORE
                        SetForegroundWindow(h);
                        return;
                    }
                    if (running.HasExited) { running.Dispose(); _windows.Remove(key); }
                    else return;   // still starting
                }
            }
            try
            {
                Process p = Scrcpy.Start(exe, view);
                if (p != null) lock (_gate) _windows[key] = p;
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"Phone room: scrcpy for {key}: {ex.Message}");
                Ui(() => RodaMessage.Show(L("{0} could not be shown: {1}", what, ex.Message), L("Your phone"), RodaMessageImage.Error));
            }
        }

        public void Press(PhoneButton button)
        {
            var (phone, _) = Ready();
            Adb adb = Adb.Find();
            if (phone == null || adb == null) return;
            PhoneKey key = button switch { PhoneButton.Back => PhoneKey.Back, PhoneButton.Home => PhoneKey.Home, _ => PhoneKey.Recent };
            Task.Run(() => adb.PressAsync(phone.Serial, key));
        }

        public void RefreshApps()
        {
            var (phone, exe) = Ready();
            if (phone == null) return;
            lock (_gate)
            {
                if (_readingApps) return;
                _readingApps = true;
            }
            Raise();
            Task.Run(async () =>
            {
                List<AndroidTile> tiles = null;
                try
                {
                    IReadOnlyList<PhoneApp> apps = await Scrcpy.AppsAsync(exe, phone.Serial).ConfigureAwait(false);
                    tiles = apps.Where(a => ScrcpyCommand.IsPackage(a.Package))
                                .Select(a => new AndroidTile { Package = a.Package, Name = string.IsNullOrWhiteSpace(a.Name) ? a.Package : a.Name })
                                .ToList();
                }
                catch (Exception ex) { ShellLogger.Warning("Phone room: the apps could not be read: " + ex.Message); }
                lock (_gate)
                {
                    _readingApps = false;
                    if (tiles != null) { _apps = tiles; _appsFor = phone.Serial; }
                }
                Raise();
            });
        }

        public void Forget()
        {
            Phone phone;
            lock (_gate)
            {
                phone = _phone;
                if (phone != null) _forgotten.Add(phone.Serial);
                _phone = null;
                _apps = new List<AndroidTile>();
                _appsFor = null;
                _stage = PhoneRoomStage.NoPhone;
                _status = null;
            }
            Ui(() => { _settings.PhoneSerial = ""; _settings.PhoneName = ""; });
            Adb adb = Adb.Find();
            if (phone != null && phone.Wireless && adb != null) Task.Run(() => adb.DisconnectAsync(phone.Serial));
            ShellLogger.Info("Phone room: the phone was forgotten");
            Raise();
            LookAgainLater();
        }

        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hwnd, int cmd);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hwnd);

        private static void Ui(Action a)
        {
            var d = System.Windows.Application.Current?.Dispatcher;
            if (d == null || d.CheckAccess()) a();
            else d.Invoke(a);
        }
    }
}
#endif
