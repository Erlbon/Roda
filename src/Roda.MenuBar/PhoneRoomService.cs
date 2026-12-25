// Roda addition (11 Dec 2026, Milestone A, 2740A-2746A). Licensed under the Apache License 2.0, like the rest of this tree.
// The Phone room's work: Roda's side of the program panel's Phone room. It finds the phone through adb, pairs a new one
// with a QR code (2743A), reconnects by itself when the phone comes back (2745A), and shows the phone's screen or one
// app in a window of its own through scrcpy, with the sound on the PC (2742A, 2746A). adb and scrcpy come with the
// scrcpy part on the Spokes page; nothing is fetched without a yes there (card 411). A phone plugged in by cable
// brings an offer in the status panel, "Use Pixel 8 in Roda?", once; Not now is remembered for that phone (2744A).
// Desktop build only.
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
    public sealed partial class PhoneRoomService : IPhoneRoom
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
        private readonly HashSet<string> _findable = new HashSet<string>();    // connections checked for the fixed port
        private readonly Dictionary<string, Process> _windows = new Dictionary<string, Process>();   // "" = the screen; else an app
        private readonly Dictionary<string, int> _apiLevels = new Dictionary<string, int>();
        private UsbWatch _usb;
        private CancellationTokenSource _cableLook;
        private readonly HashSet<string> _offered = new HashSet<string>();   // offered while plugged in (2744A)
        private string _offerSerial;                                         // the phone the offer on screen is for
        private Process _docked;                                             // the screen docked in the room (2740A)
        private IntPtr _dockedHwnd;
        private readonly Dictionary<string, double> _aspects = new Dictionary<string, double>();   // height over width, per phone
        private const string OfferKey = "phone-cable";
        private PhoneIconStore _icons;                                       // Roda's copies of the apps' icons
        private CancellationTokenSource _iconsCancel;
        private string _iconsFor;                                            // the phone whose icons are read, or being read

        public event EventHandler Changed;

        /// <summary>Starts the Phone room once per Roda and registers it with the program panel.</summary>
        public static PhoneRoomService Start(Settings settings)
        {
            if (_instance != null) return _instance;
            _instance = new PhoneRoomService(settings);
            PhoneRooms.Current = _instance;
            _instance.Refresh();
            // 2744A: Windows tells when a USB device is plugged in; only then does Roda look for a phone on a cable
            try
            {
                _instance._usb = UsbWatch.Start();
                _instance._usb.Changed += _instance.OnUsb;
            }
            catch (Exception ex) { ShellLogger.Warning("Phone room: no USB watch, so no offer on a cable: " + ex.Message); }
            // the docked screen is hidden while the panel is closed; it must not outlive Roda
            AppDomain.CurrentDomain.ProcessExit += (s, e) => _instance?.Undock();
            return _instance;
        }

        private PhoneRoomService(Settings settings)
        {
            _settings = settings;
            _timer = new Timer(_ => Refresh(), null, Timeout.Infinite, Timeout.Infinite);
            // the room reads again when the Spokes page adds, updates or removes the scrcpy part
            Roda.MenuBar.Spokes.SpokeManager.Instance.Changed += id => { if (id == "scrcpy") Refresh(); else if (id == "phonebox") Raise(); };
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

        /// <summary>The phone while it can be used, else null.</summary>
        internal Phone PhoneHere { get { lock (_gate) return _stage == PhoneRoomStage.Ready ? _phone : null; } }

        public string Status { get { lock (_gate) return _stage == PhoneRoomStage.NoPhone ? _pairingProblem : _status; } }
        public bool Wireless { get { lock (_gate) return _phone?.Wireless ?? false; } }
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
            if (adb == null || Scrcpy.Find() == null)
            {
                await RefreshMtpFallbackAsync().ConfigureAwait(false);
                Set(PhoneRoomStage.NoTools, null, null);
                return;
            }

            Phone pick = await PickAsync(adb).ConfigureAwait(false);
            if ((pick == null || pick.State != PhoneState.Ready) && Remembered)
            {
                // 2745A: the phone was here; a phone on Wi-Fi gets a new address, so connect to the paired ones announced now
                if (await adb.ReconnectAsync().ConfigureAwait(false)) pick = await PickAsync(adb).ConfigureAwait(false);
                // asleep, the phone stops announcing itself, but it still answers on the fixed port at its last address
                string host = _settings.PhoneHost;
                if ((pick == null || pick.State != PhoneState.Ready) && !string.IsNullOrEmpty(host) &&
                    await adb.FindByFixedPortAsync(host).ConfigureAwait(false))
                {
                    ShellLogger.Info("Phone room: found the phone on the fixed port");
                    pick = await PickAsync(adb).ConfigureAwait(false);
                }
            }
            // a phone Roda does not know yet is taken only while the person looks at the Phone room; otherwise a phone on
            // a cable is offered first (2744A) and its Not now holds
            bool shown;
            lock (_gate) shown = _shown;
            if (pick != null && !shown && !IsRemembered(pick)) pick = null;
            if (pick?.State == PhoneState.Ready && pick.Wireless) pick = await KeepFindableAsync(adb, pick).ConfigureAwait(false);

            if (pick?.State == PhoneState.Ready)
            {
                Ui(() =>
                {
                    _settings.PhoneSerial = pick.Serial;
                    _settings.PhoneName = pick.DisplayName;
                    _settings.PhoneDeclined = PhoneOffer.Undecline(_settings.PhoneDeclined, pick.Serial);
                });
                Ui(() => { if (_offerSerial == pick.Serial) ActionCentreHost.Instance?.Center.DismissKey(OfferKey); });
                Set(PhoneRoomStage.Ready, pick, pick.Wireless ? L("Connected over Wi-Fi") : L("Connected with a USB cable"));
                RefreshBackupSummary(pick.DisplayName);
                bool read, sized;
                lock (_gate)
                {
                    read = _appsFor != pick.Serial && !_readingApps;
                    sized = _aspects.ContainsKey(pick.Serial);
                }
                if (read) RefreshApps();
                if (!sized)
                {
                    // the phone's shape, for the docked screen: tall side over short side, as the phone is held
                    var size = await adb.ScreenSizeAsync(pick.Serial).ConfigureAwait(false);
                    double aspect = size == null ? 20.0 / 9.0 : Math.Max(size.Value.Width, size.Value.Height) / (double)Math.Min(size.Value.Width, size.Value.Height);
                    lock (_gate) _aspects[pick.Serial] = aspect;
                    Raise();
                }
            }
            else if (pick?.State == PhoneState.Unauthorized)
            {
                await RefreshMtpFallbackAsync().ConfigureAwait(false);
                Set(PhoneRoomStage.Unauthorized, pick, null);
            }
            else if (Remembered)
            {
                await RefreshMtpFallbackAsync().ConfigureAwait(false);
                Set(PhoneRoomStage.Away, null, L("Lost contact with the phone. Roda reconnects by itself when it is back."));
            }
            else
            {
                await RefreshMtpFallbackAsync().ConfigureAwait(false);
                Set(PhoneRoomStage.NoPhone, null, null);
            }
        }

        /// <summary>
        /// Keeps a phone on Wi-Fi findable while it sleeps: remembers its address, and has adb on the phone also listen
        /// on the fixed port (once after each restart of the phone). That restarts adb on the phone, so the phone is
        /// found again at once, through the fixed port; the phone to use then, or <paramref name="pick"/>. Tried again
        /// at the next look while the phone's address cannot be read.
        /// </summary>
        private async Task<Phone> KeepFindableAsync(Adb adb, Phone pick)
        {
            lock (_gate) if (_findable.Contains(pick.Serial)) return pick;
            // the phone says its own address: the announcement that also gives it is missing while the phone sleeps
            string host = await adb.WifiAddressAsync(pick.Serial).ConfigureAwait(false);
            if (host == null) return pick;
            Ui(() => _settings.PhoneHost = host);
            if (await adb.ListenOnFixedPortAsync(pick.Serial).ConfigureAwait(false))
            {
                ShellLogger.Info("Phone room: the phone also listens on the fixed port now");
                await Task.Delay(3000).ConfigureAwait(false);   // adb on the phone restarts
                if (await adb.FindByFixedPortAsync(host).ConfigureAwait(false))
                    pick = await PickAsync(adb).ConfigureAwait(false) ?? pick;
            }
            lock (_gate) _findable.Add(pick.Serial);
            return pick;
        }

        private async Task<Phone> PickAsync(Adb adb)
        {
            IReadOnlyList<Phone> phones = await adb.PhonesAsync().ConfigureAwait(false);
            List<Phone> usable;
            lock (_gate) usable = phones.Where(p => !_forgotten.Contains(p.Serial)).ToList();
            return PhoneChoice.Pick(usable, _settings.PhoneSerial, _settings.PhoneName);
        }

        private bool IsRemembered(Phone p) =>
            p.Serial == _settings.PhoneSerial || (!string.IsNullOrWhiteSpace(_settings.PhoneName) && p.DisplayName == _settings.PhoneName);

        // ---- A phone on a cable (2744A) ----

        /// <summary>A USB device came or went: the room looks again, and Roda looks for a phone to offer. adb needs a
        /// moment, and a new phone first asks its owner to allow USB debugging, so Roda looks a few times over a minute
        /// and stops at the first answer.</summary>
        private void OnUsb(bool arrived)
        {
            Refresh();
            CancellationToken token;
            lock (_gate)
            {
                _cableLook?.Cancel();
                _cableLook = new CancellationTokenSource();
                token = _cableLook.Token;
            }
            int[] waits = arrived ? new[] { 2, 3, 5, 10, 20, 30 } : new[] { 1 };
            Task.Run(async () =>
            {
                try
                {
                    foreach (int wait in waits)
                    {
                        await Task.Delay(TimeSpan.FromSeconds(wait), token).ConfigureAwait(false);
                        if (await LookForCableAsync(token).ConfigureAwait(false)) return;
                    }
                }
                catch (OperationCanceledException) { }
                catch (Exception ex) { ShellLogger.Warning("Phone room: looking for a phone on a cable: " + ex.Message); }
            });
        }

        /// <summary>One look: forgets offers for phones taken out (and takes their offer away), then offers a new one.
        /// True when an offer was made.</summary>
        private async Task<bool> LookForCableAsync(CancellationToken token)
        {
            Adb adb = Adb.Find();
            if (adb == null) return false;   // no part, no adb: nothing to offer with
            IReadOnlyList<Phone> phones = await adb.PhonesAsync(token).ConfigureAwait(false);
            bool offerGone;
            List<string> offered;
            lock (_gate)
            {
                _offered.RemoveWhere(serial => !phones.Any(p => p.Serial == serial));
                offerGone = _offerSerial != null && !phones.Any(p => p.Serial == _offerSerial);
                if (offerGone) _offerSerial = null;
                offered = _offered.ToList();
            }
            if (offerGone) Ui(() => ActionCentreHost.Instance?.Center.DismissKey(OfferKey));
            UpdateBackupPlugInOffer(phones);

            Phone phone = PhoneOffer.Pick(phones, _settings.PhoneSerial, _settings.PhoneName, PhoneOffer.Declined(_settings.PhoneDeclined), offered);
            if (phone == null) return false;
            Offer(phone);
            return true;
        }

        private void Offer(Phone phone)
        {
            var center = Ui(() => ActionCentreHost.Instance?.Center);
            if (center == null) { ShellLogger.Info("Phone room: a phone on a cable, but the status panel is off; no offer"); return; }
            lock (_gate)
            {
                _offered.Add(phone.Serial);
                _offerSerial = phone.Serial;
            }
            ShellLogger.Info("Phone room: offering a phone plugged in by cable");
            Ui(() => center.Post(new Alert
            {
                Key = OfferKey,
                Source = L("Your phone"),
                Title = L("Use {0} in Roda?", phone.DisplayName),
                Message = L("See its screen and use its apps on this PC, in the Phone room."),
                Colour = AlertColour.Blue,
                ActionText = L("Yes"),
                Act = () => Accept(phone),
                SecondText = L("Not now"),
                SecondAct = () => Decline(phone),
            }));
        }

        /// <summary>Yes: the phone becomes Roda's phone, and the Phone room opens on it.</summary>
        private void Accept(Phone phone)
        {
            lock (_gate)
            {
                _forgotten.Remove(phone.Serial);
                if (_offerSerial == phone.Serial) _offerSerial = null;
            }
            _settings.PhoneSerial = phone.Serial;
            _settings.PhoneName = phone.DisplayName;
            _settings.PhoneDeclined = PhoneOffer.Undecline(_settings.PhoneDeclined, phone.Serial);
            ShellLogger.Info("Phone room: a phone on a cable was added");
            Refresh();
            AppBarHost bar = AppBarHost.Instance;
            if (bar != null) bar.OpenRoom(PanelRooms.Phone);
            else
            {
                // the program panel is off: show the phone's screen at once instead
                string exe = Scrcpy.Find();
                if (exe != null) Show("", exe, new PhoneView { Serial = phone.Serial, Title = phone.DisplayName, SoundOnPc = true }, phone.DisplayName);
            }
        }

        /// <summary>Not now: remembered for this phone; Roda does not offer it again.</summary>
        private void Decline(Phone phone)
        {
            lock (_gate) if (_offerSerial == phone.Serial) _offerSerial = null;
            _settings.PhoneDeclined = PhoneOffer.Decline(_settings.PhoneDeclined, phone.Serial);
            ShellLogger.Info("Phone room: Not now for a phone on a cable (remembered)");
        }

        private void Set(PhoneRoomStage stage, Phone phone, string status)
        {
            bool changed;
            lock (_gate)
            {
                if (_stage == PhoneRoomStage.Pairing) return;   // a check that began before "Add your phone" must not wipe the QR code
                changed = _stage != stage || _status != status || _phone?.Serial != phone?.Serial || _phone?.DisplayName != phone?.DisplayName;
                if (stage != PhoneRoomStage.Ready) StopIcons();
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
                    RodaMessage.Show(L("Roda and its parts could not be opened."), L("Your phone"), RodaMessageImage.Error);
                    return;
                }
                Roda.MenuBar.Spokes.SpokeManager.ShowPage("scrcpy");
            });
        }

        // 3662C: the info screen's part; its Add fetches scrcpy too when that is missing (3664A, "needs")
        public bool InfoScreenThere
        {
            get
            {
                var spokes = Roda.MenuBar.Spokes.SpokeManager.Instance;
                var part = spokes.Find("phonebox");
                return part == null || spokes.IsThere(part);
            }
        }

        public void GetInfoScreen() => Ui(() => Roda.MenuBar.Spokes.SpokeManager.AddPart?.Invoke("phonebox"));

        public async void PutInfoScreenApp()
        {
            string said = await InfoScreenAgent.PutAppOnPhoneAsync();
            Ui(() => RodaMessage.Show(said, L("Your phone"), RodaMessageImage.Information));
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
            Phone phone = PhoneHere;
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
                if (tiles != null)
                {
                    // the icons Roda has from before show at once; the rest are read when the Apps view is shown
                    PhoneIconStore store = Icons();
                    foreach (AndroidTile tile in tiles) tile.Icon = LoadIcon(store.FileFor(tile.Package));
                }
                lock (_gate)
                {
                    _readingApps = false;
                    if (tiles != null) { _apps = tiles; _appsFor = phone.Serial; StopIcons(); }
                }
                Raise();
            });
        }

        // ---- The apps' icons (2742A) ----

        private PhoneIconStore Icons()
        {
            lock (_gate)
                return _icons ??= new PhoneIconStore(Roda.Places.RodaFolder.InLocalData("PhoneIcons"));
        }

        /// <summary>Stops reading icons; the next WantIcons starts again. Call with the gate held.</summary>
        private void StopIcons()
        {
            _iconsCancel?.Cancel();
            _iconsCancel = null;
            _iconsFor = null;
        }

        private static System.Windows.Media.ImageSource LoadIcon(string png)
        {
            if (png == null || !System.IO.File.Exists(png)) return null;
            try
            {
                var bmp = new System.Windows.Media.Imaging.BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;   // the file is not kept open
                bmp.UriSource = new Uri(png);
                bmp.EndInit();
                bmp.Freeze();
                return bmp;
            }
            catch (Exception ex) when (ex is System.IO.IOException || ex is NotSupportedException || ex is UnauthorizedAccessException || ex is ArgumentException)
            {
                return null;
            }
        }

        /// <summary>
        /// Reads the icons Roda does not have yet out of the apps' own files on the phone, one app at a time, and
        /// keeps them. An app that was updated is read again; one without an icon Roda can draw keeps its letter and
        /// is not asked again until it is updated.
        /// </summary>
        public void WantIcons()
        {
            var (phone, _) = Ready();
            Adb adb = Adb.Find();
            if (phone == null || adb == null) return;
            List<AndroidTile> tiles;
            CancellationToken token;
            lock (_gate)
            {
                if (_iconsFor == phone.Serial || _apps.Count == 0) return;
                StopIcons();
                _iconsFor = phone.Serial;
                _iconsCancel = new CancellationTokenSource();
                token = _iconsCancel.Token;
                tiles = _apps.ToList();
            }
            PhoneIconStore store = Icons();
            Task.Run(async () =>
            {
                int asked = 0, read = 0, none = 0, failed = 0, inARow = 0;
                bool news = false;
                DateTime told = DateTime.UtcNow;
                void Tell(bool now)
                {
                    if (!news || (!now && DateTime.UtcNow - told < TimeSpan.FromSeconds(2))) return;
                    Raise();
                    news = false;
                    told = DateTime.UtcNow;
                }
                try
                {
                    IReadOnlyDictionary<string, string> paths = await adb.PackagePathsAsync(phone.Serial, token).ConfigureAwait(false);
                    List<AndroidTile> wanted = tiles.Where(t => paths.TryGetValue(t.Package, out string apk) && store.Wants(t.Package, apk)).ToList();

                    // First Android's own answer, through Roda's helper on the phone: the icons as the phone shows them.
                    if (wanted.Count > 0 && await adb.SendHelperAsync(phone.Serial, token).ConfigureAwait(false))
                    {
                        const int AtATime = 24;
                        for (int i = 0; i < wanted.Count; i += AtATime)
                        {
                            token.ThrowIfCancellationRequested();
                            List<AndroidTile> some = wanted.Skip(i).Take(AtATime).ToList();
                            var icons = await adb.HelperIconsAsync(phone.Serial, some.Select(t => t.Package).ToList(), token).ConfigureAwait(false);
                            if (icons == null)
                            {
                                ShellLogger.Info("Phone room: the helper on the phone did not answer; reading the apps' own files instead");
                                break;
                            }
                            foreach (AndroidTile tile in some)
                            {
                                if (!icons.TryGetValue(tile.Package, out byte[] png)) continue;
                                store.Keep(tile.Package, paths[tile.Package], png);
                                tile.Icon = LoadIcon(store.FileFor(tile.Package));
                                asked++;
                                news = true;
                            }
                            Tell(false);
                        }
                    }

                    // Then, for what is still missing, the icon out of the app's own file.
                    foreach (AndroidTile tile in wanted)
                    {
                        token.ThrowIfCancellationRequested();
                        string apk = paths[tile.Package];
                        if (!store.Wants(tile.Package, apk)) continue;
                        try
                        {
                            byte[] png = await ApkIcon.ReadAsync((entries, c) => adb.ReadFromApkAsync(phone.Serial, apk, entries, cancel: c), token).ConfigureAwait(false);
                            store.Keep(tile.Package, apk, png);
                            inARow = 0;
                            if (png == null) { none++; continue; }
                            read++;
                            tile.Icon = LoadIcon(store.FileFor(tile.Package));
                            news = true;
                        }
                        catch (System.IO.IOException)
                        {
                            // the phone did not hand the file over: not "no icon". Several in a row: the phone is
                            // away, or it has no unzip (before Android 11); stop, and try again another time.
                            failed++;
                            if (++inARow >= 5) break;
                        }
                        Tell(false);
                    }
                }
                catch (OperationCanceledException) { }
                catch (Exception ex) { ShellLogger.Warning("Phone room: the apps' icons: " + ex.Message); }
                if (asked + read + none + failed > 0)
                    ShellLogger.Info($"Phone room: {asked} app icons from the phone itself, {read} read from the apps' files, {none} apps without one Roda can draw, {failed} not read");
                Tell(true);
            });
        }

        // ---- The screen docked in the room (2740A, 2664C) ----

        public double ScreenAspect
        {
            get
            {
                lock (_gate) return _phone != null && _aspects.TryGetValue(_phone.Serial, out double a) ? a : 20.0 / 9.0;
            }
        }

        public bool OwnWindow => _settings.PhoneOwnWindow;

        public void SetOwnWindow(bool own)
        {
            Ui(() => _settings.PhoneOwnWindow = own);
            if (own) Undock();
            else
            {
                // docked again: the screen's own window closes (one picture of the phone at a time)
                Process own0;
                lock (_gate) { _windows.TryGetValue("", out own0); _windows.Remove(""); }
                Stop(own0);
            }
            ShellLogger.Info(own ? "Phone room: the screen opens in its own window" : "Phone room: the screen is docked in the room");
            Raise();
        }

        public IntPtr DockedWindow
        {
            get { lock (_gate) return _docked != null && !_docked.HasExited ? _dockedHwnd : IntPtr.Zero; }
        }

        public void Dock(int x, int y, int width, int height)
        {
            var (phone, exe) = Ready();
            if (phone == null || width <= 0 || height <= 0) return;
            lock (_gate) if (_docked != null && !_docked.HasExited) return;   // runs, or is starting

            Process p;
            try
            {
                p = Scrcpy.Start(exe, new PhoneView
                {
                    Serial = phone.Serial, Title = phone.DisplayName, SoundOnPc = true,
                    Borderless = true, AlwaysOnTop = true, X = x, Y = y, Width = width, Height = height,
                });
            }
            catch (Exception ex)
            {
                ShellLogger.Warning("Phone room: the docked screen did not start: " + ex.Message);
                return;
            }
            if (p == null) return;
            p.EnableRaisingEvents = true;
            p.Exited += (s, e) =>
            {
                lock (_gate) { if (_docked != p) return; _docked = null; _dockedHwnd = IntPtr.Zero; }
                ShellLogger.Info("Phone room: the docked screen ended");
                Raise();
            };
            lock (_gate) { _docked = p; _dockedHwnd = IntPtr.Zero; }
            ShellLogger.Info("Phone room: the screen is starting, docked");

            // scrcpy's window comes when the video starts; it is then kept out of the window bar and Alt+Tab
            Task.Run(async () =>
            {
                for (int i = 0; i < 150; i++)
                {
                    await Task.Delay(100).ConfigureAwait(false);
                    try
                    {
                        if (p.HasExited) return;
                        p.Refresh();
                        IntPtr h = p.MainWindowHandle;
                        if (h == IntPtr.Zero) continue;
                        ShowWindow(h, 0);   // hidden until the panel places it over the room
                        long style = GetWindowLongPtr(h, GWL_EXSTYLE).ToInt64();
                        SetWindowLongPtr(h, GWL_EXSTYLE, new IntPtr((style | WS_EX_TOOLWINDOW) & ~WS_EX_APPWINDOW));
                        lock (_gate) { if (_docked == p) _dockedHwnd = h; }
                        Raise();
                        return;
                    }
                    catch (InvalidOperationException) { return; }
                }
                ShellLogger.Warning("Phone room: the docked screen showed no window in 15 seconds");
            });
        }

        public void Undock()
        {
            Process p;
            lock (_gate) { p = _docked; _docked = null; _dockedHwnd = IntPtr.Zero; }
            if (p == null) return;
            Stop(p);
            ShellLogger.Info("Phone room: the docked screen stopped");
            Raise();
        }

        private static void Stop(Process p)
        {
            if (p == null) return;
            try { if (!p.HasExited) p.Kill(); }
            catch (Exception ex) when (ex is InvalidOperationException || ex is System.ComponentModel.Win32Exception) { }
            p.Dispose();
        }

        private const int GWL_EXSTYLE = -20;
        private const long WS_EX_TOOLWINDOW = 0x80, WS_EX_APPWINDOW = 0x40000;
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern IntPtr GetWindowLongPtr(IntPtr hwnd, int index);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] private static extern IntPtr SetWindowLongPtr(IntPtr hwnd, int index, IntPtr value);

        public void Forget()
        {
            Undock();
            Phone phone;
            lock (_gate)
            {
                phone = _phone;
                if (phone != null) _forgotten.Add(phone.Serial);
                _phone = null;
                _apps = new List<AndroidTile>();
                _appsFor = null;
                StopIcons();
                _stage = PhoneRoomStage.NoPhone;
                _status = null;
            }
            Ui(() => { _settings.PhoneSerial = ""; _settings.PhoneName = ""; _settings.PhoneHost = ""; });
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

        private static T Ui<T>(Func<T> f)
        {
            var d = System.Windows.Application.Current?.Dispatcher;
            if (d == null || d.CheckAccess()) return f();
            return d.Invoke(f);
        }
    }
}
#endif
