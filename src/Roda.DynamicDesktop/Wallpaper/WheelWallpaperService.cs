using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ManagedShell.Common.Helpers;
using ManagedShell.Common.Logging;
using Microsoft.Win32;
using Roda.Common;
using Roda.InfoStamp;
using Roda.VirtualDesktops;

namespace Roda.DynamicDesktop.Wallpaper
{
    /// <summary>
    /// Roda addition (7 Dec 2026, 1995D 1998B 2032 2034A 2039A): Roda's wheel as the wallpaper, changing with the four
    /// shares of the day. As the shell, Roda's desktop draws the picture and fades to the next over a minute (Draw);
    /// beside Explorer, Roda hands the picture to Windows (Windows' own switch). Windows' wallpaper as it was is kept
    /// first and put back when the wheel is turned off. A picture picked in Windows wins: the wheel goes off (2039A).
    /// A solid colour (1854A) lies over the wheel: Windows hides its picture and keeps it, so that whatever was there, the
    /// wheel too, is back when the colour goes.
    /// Every change is logged; taking over, giving back and stopping are told in the action centre.
    /// </summary>
    public sealed partial class WheelWallpaperService : IDisposable
    {
        /// <summary>Posts an action-centre alert (set by Program.cs): key, title, message, button text, button action.
        /// Returns false while the action centre is not there yet.</summary>
        public static Func<string, string, string, string, Action, bool> PostAlert;

        private readonly Settings _settings;
        private readonly DayClock _clock;
        private readonly bool _asShell;
        private readonly string _w11ppiFolder;

        /// <summary>True while Roda's own desktop draws the background (as the shell): then the picture goes to Draw.</summary>
        public Func<bool> DrawsItself = () => false;

        /// <summary>Roda's desktop shows this picture (null: its usual background), fading over a minute.</summary>
        public Action<string> Draw;

        // Windows, as the four things asked of it here; a test puts its own in their place
        /// <summary>Windows shows its picture (true), or hides it and shows the colour (false). Returns false when it did
        /// not: only Explorer does it, so never as the shell.</summary>
        public Func<bool, bool> ShowPicture = WindowsWallpaper.ShowPicture;

        /// <summary>The picture Windows shows now; empty while it is hidden.</summary>
        public Func<string> Picture = WindowsWallpaper.Current;

        /// <summary>A picture with its style and tiling becomes Windows' picture; works with and without Explorer.</summary>
        public Action<string, string, string> SetBack = WindowsWallpaper.SetBack;

        /// <summary>A picture becomes Windows' picture on every screen, filling it.</summary>
        public Action<string> SetPicture = WindowsWallpaper.Set;

        /// <summary>1851C: Windows' pictures per screen as they are now, when they differ; null when they do not. The COM calls run on a
        /// thread of the pool and the UI thread waits: the pictures must be kept before they are changed.</summary>
        public Func<string> ScreensBefore = () => System.Threading.Tasks.Task.Run(WindowsWallpaper.ScreensBeforeText).GetAwaiter().GetResult();

        /// <summary>1851C: the pictures kept by <see cref="ScreensBefore"/> are Windows' pictures again.</summary>
        public Action<string> SetBackScreens = text => System.Threading.Tasks.Task.Run(() => WindowsWallpaper.SetBackScreens(text)).GetAwaiter().GetResult();

        public Func<bool> Slideshow = WindowsWallpaper.IsSlideshow;

        /// <summary>Whether a file is there, answered on the window thread. The picture kept from before can lie on any drive, and
        /// one that does not answer must not stop Roda (2 Jan 2027): the drive is asked on another thread, one question at a time.</summary>
        public Action<string, Action<bool>> FileThere;

        private DriveRead _keptRead;

        /// <summary>The virtual desktop shown now and all of them, read from Windows now (the service itself hears of a switch up to
        /// two seconds late); null when they are not known.</summary>
        public Func<(Guid Here, IReadOnlyList<Guid> All)?> Desktops = () =>
        {
            DesktopService service = DesktopService.Instance;
            service?.Refresh();
            return service?.Current is { } here ? (here.Id, service.Desktops.Select(d => d.Id).ToList()) : null;
        };

        private Guid? _home;               // the desktop whose picture Roda changes (Waits)
        private bool _waits;               // a change is to be made there when it is shown again
        private bool _left;                // another desktop was shown since
        private string _lastSeen;          // Windows' wallpaper as Roda last saw or set it
        private bool _colour;              // a solid colour is the wallpaper now (1854A)
        private bool _told = true;         // Windows did as ShowPicture last asked
        private bool _started;
        private bool _pickedElsewhere;     // the wheel goes off because the user picked a picture: nothing is put back
        private string _lookedAt;          // Windows' picture and colour when their brightness was last looked at
        private DispatcherTimer _watch;    // looks at Windows' picture every 10 seconds (CheckPicked, LookAtBrightness)

        public WheelWallpaperService(Settings settings, DayClock clock, bool asShell)
        {
            _settings = settings;
            _clock = clock;
            _asShell = asShell;
            _w11ppiFolder = W11ppiHandover.W11ppiCacheFolder(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
            FileThere = (path, then) => (_keptRead ??= new DriveRead()).Start(() => File.Exists(path), then, ex => ShellLogger.Error($"WheelWallpaper: {ex.Message}"));
        }

        /// <summary>The picture Roda's desktop draws now (as the shell); null when it draws its usual background.</summary>
        public string DrawnPicture { get; private set; }

        public bool IsOn => _settings.WheelShows(_asShell);

        public void Start()
        {
            if (_started) return;
            _started = true;
            _colour = _settings.DesktopBackgroundType == Settings.SolidColour;
            _slides = TypeNow == Settings.SlideshowType;
            _lastSeen = Chosen();
            _clock.ShareChanged += ShareChanged;
            _settings.PropertyChanged += Settings_PropertyChanged;
            SystemEvents.UserPreferenceChanged += UserPreferenceChanged;
            _watch = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(10) };
            _watch.Tick += (s, e) => { CheckPicked(); LookAtBrightness(); ChangeSlidesWhenDue(); };
            _watch.Start();
            ShellLogger.Info($"WheelWallpaper: {(IsOn ? "on" : "off")}, {DayCycle.ShareName(_clock.Share)}, {(DrawsItself() ? "Roda draws it" : "Windows shows it")}; Windows' wallpaper is {_lastSeen}");
            if (!_asShell) CatchUp();
            if (IsOn) Apply(tookOver: true);
            if (_slides) StartSlides();
            LookAtBrightness();
        }

        /// <summary>4338A: beside Explorer Windows shows the picture, so Roda reads it, small, to see whether it is light. As the shell
        /// Roda's own desktop does it with the picture it draws.</summary>
        private void LookAtBrightness()
        {
            if (DrawsItself()) return;
            string path = WindowsWallpaper.Current();
            string shown = path + System.Windows.SystemColors.DesktopColor;   // one solid colour can follow another
            if (shown == _lookedAt) return;
            _lookedAt = shown;
            WallpaperLight.Look(() =>
            {
                if (!File.Exists(path)) return new SolidColorBrush(System.Windows.SystemColors.DesktopColor);
                var small = new BitmapImage();
                small.BeginInit();
                small.CacheOption = BitmapCacheOption.OnLoad;
                small.DecodePixelWidth = 192;
                small.UriSource = new Uri(path);
                small.EndInit();
                return new ImageBrush(small);
            });
        }

        /// <summary>The picture for the theme and the share now, or null when its file is missing.</summary>
        public string PicturePath()
        {
            string choice = DayCycle.PictureNow(_settings.WheelPictures, _settings.Theme, _clock.Share);
            string path = WheelPictureFiles.PathFor(choice);
            if (path == null) ShellLogger.Warning($"WheelWallpaper: the picture \"{choice}\" is not there (looked in {WheelPictureFiles.Folder})");
            return path;
        }

        private void Apply(bool tookOver)
        {
            string path = PicturePath();
            if (path == null) return;

            if (DrawsItself())
            {
                if (DayCycle.SamePath(path, DrawnPicture)) return;
                ShellLogger.Info($"WheelWallpaper: Roda's desktop shows {path}");
                DrawnPicture = path;
                Draw?.Invoke(path);
                return;
            }

            if (Waits()) return;
            string now = Picture();
            if (DayCycle.SamePath(path, now)) { _lastSeen = now; return; }

            KeepBefore(now, tookOver);
            _lastSeen = path;   // before the change, so Windows' own notice of it is not taken for a pick (2039A)
            ShellLogger.Info($"WheelWallpaper: Windows' wallpaper set to {path} (was {now})");
            SetPicture(path);

            if (tookOver)
            {
                var (before, _, _) = DayCycle.ParseBefore(_settings.WallpaperBefore);
                // whole sentences, so the action centre finds them in texts.json (AutoTranslate)
                string message = string.IsNullOrEmpty(before)
                    ? "Roda changes the picture at 04, 10, 16 and 22 o'clock. Turn the wheel off on the Wallpaper page of Roda's settings."
                    : $"Roda changes the picture at 04, 10, 16 and 22 o'clock. Your picture before ({before}) is kept and comes back when you turn the wheel off on the Wallpaper page of Roda's settings.";
                Alert("wheel:on", "Roda's wheel is your wallpaper", message, null, null);
            }
        }

        /// <summary>
        /// Beside Explorer Windows keeps a picture for each virtual desktop, and a picture that is set reaches only the desktop shown
        /// (observed on Windows 11). So the wheel and the slideshow belong to the desktop they began on. True while another one is
        /// shown: its picture is the user's own and is left alone, and what was to be changed waits (<see cref="AtHome"/>).
        /// </summary>
        private bool Waits()
        {
            if (DrawsItself() || Desktops() is not { } now) return false;
            _home ??= now.Here;
            _waits = now.Here != _home;
            if (_waits) ShellLogger.Info("WheelWallpaper: another desktop is shown; the change waits for the wallpaper's own desktop");
            return _waits;
        }

        /// <summary>Whether the wheel's or the slideshow's own desktop is shown; what waited for it is done. When that desktop was
        /// closed, the one shown takes its place.</summary>
        private bool AtHome()
        {
            if (Desktops() is not { } now) return false;
            if (!now.All.Contains(_home.Value))
            {
                ShellLogger.Info("WheelWallpaper: the wallpaper's own desktop was closed");
                _home = now.Here;
                _waits = false;
                if (_slides)
                {
                    KeepBefore(Picture(), tookOver: true);
                    StartSlides();
                }
                else if (IsOn) Apply(tookOver: true);
                else Forget();   // what was to be put back went with the desktop
                return true;
            }
            if (now.Here != _home)
            {
                _left = true;
                return false;
            }
            // Windows remembers a desktop's picture only when it is the same on all screens (observed on Windows 11): with one for
            // each screen it leaves the other desktop's picture standing here
            if (_left && !_waits && _slides && _shown?.Distinct().Count() > 1) SetOnScreens(_shown);
            _left = false;
            if (!_waits) return true;
            _waits = false;
            if (_slides) StartSlides();
            else if (_slideBase != null) TakeSlidesAway();
            else if (IsOn) Apply(tookOver: false);
            else TurnOff();
            return true;
        }

        private void Forget()
        {
            _home = null;
            _waits = false;
            _slideBase = null;
            _slideSet.Clear();
            _settings.WallpaperBefore = null;
            _settings.WallpaperBeforeScreens = null;
        }

        /// <summary>Keeps Windows' picture for when the wheel or the colour goes. One that is kept gives way only to the
        /// user's own picture, seen as the wheel or the colour takes over.</summary>
        private void KeepBefore(string now, bool tookOver)
        {
            if (string.IsNullOrEmpty(now) || WheelPictureFiles.IsWheelPicture(now) || _slideSet.Contains(now)) return;
            if (!string.IsNullOrEmpty(_settings.WallpaperBefore) && !(tookOver && IsUsers(now))) return;
            _settings.WallpaperBefore = WindowsWallpaper.Before(now);
            _settings.WallpaperBeforeScreens = ScreensBefore();
            ShellLogger.Info($"WheelWallpaper: kept Windows' wallpaper before the wheel: {_settings.WallpaperBefore}");
        }

        private bool WheelTicked => DayCycle.IsOn(_settings.WheelWallpaper, _asShell);   // on, or under a colour

        private string KeptPath => DayCycle.ParseBefore(_settings.WallpaperBefore).Path;

        // asked of Explorer only: as the shell Windows cannot say
        private string Chosen() => _colour && !_asShell && Slideshow() ? "slideshow" : Picture();

        private bool IsWheels(string picture) => !string.IsNullOrEmpty(picture)
            && (WheelPictureFiles.IsWheelPicture(picture) || (_settings.WheelPictures ?? "").Contains(picture, StringComparison.OrdinalIgnoreCase));

        // Windows names its own copy, TranscodedWallpaper, for a moment after a colour (observed on Windows 11)
        private bool IsUsers(string picture) => !string.IsNullOrEmpty(picture) && !IsWheels(picture)
            && !DayCycle.IsUnder(picture, _w11ppiFolder) && Path.GetFileName(picture) != "TranscodedWallpaper";

        /// <summary>
        /// 1854A: beside Explorer, what was chosen while Roda was the shell reaches Windows here. The settings are shared,
        /// and as the shell Windows could not be told. Run at the start, and again while Explorer does not answer.
        /// </summary>
        private void CatchUp()
        {
            string now = Picture();
            if (!_colour)
            {
                string kept = KeptPath;
                _told = WheelTicked || string.IsNullOrEmpty(kept);
                if (_told) return;
                // not told until the drive has said whether the kept picture is there; CheckPicked asks again meanwhile
                FileThere(kept, there =>
                {
                    if (_told || _colour || WheelTicked || kept != KeptPath) return;   // told, or something else was chosen, while the drive was asked
                    _told = !there || ShowPicture(true);
                });
                return;
            }
            if (string.IsNullOrEmpty(now))   // hidden already
            {
                _told = true;
                return;
            }
            if (IsUsers(now) && IsUsers(KeptPath) && !DayCycle.SamePath(now, KeptPath) && Chosen() == now)
            {
                PickedOverColour(now);   // while Roda was closed
                return;
            }
            KeepBefore(now, tookOver: true);
            _told = ShowPicture(false);
        }

        /// <summary>The kept picture is Windows' picture again, when Windows names none, or still the wheel's.</summary>
        private void GiveBack()
        {
            string now = Picture();
            var (path, style, tile) = DayCycle.ParseBefore(_settings.WallpaperBefore);
            bool lost = string.IsNullOrEmpty(now) || !WheelTicked && IsWheels(now) && !DayCycle.SamePath(now, path);
            if (!lost || !File.Exists(path)) return;
            _lastSeen = path;
            ShellLogger.Info($"WheelWallpaper: Windows' wallpaper set back to {path} (style {style}, tile {tile}; it was {now})");
            PutBack(path, style, tile, _settings.WallpaperBeforeScreens);
        }

        /// <summary>The kept picture is Windows' picture again, and so is each screen's own when Windows had one for each (1851C).</summary>
        private void PutBack(string path, string style, string tile, string screens)
        {
            SetBack(path, style, tile);
            if (!string.IsNullOrEmpty(screens)) SetBackScreens(screens);
        }

        /// <summary>The kept picture is let go once Windows names the user's picture itself. As the shell it stays: Explorer
        /// may still hide the picture, which is seen only beside it.</summary>
        private void LetGo()
        {
            if (_asShell || !_told || string.IsNullOrEmpty(_settings.WallpaperBefore)) return;
            string now = Picture();
            if (IsUsers(now) || DayCycle.SamePath(now, KeptPath)) _settings.WallpaperBefore = null;
            else GiveBack();
        }

        private void TurnOff()
        {
            if (DrawsItself())
            {
                ShellLogger.Info("WheelWallpaper: off; Roda's desktop shows its usual background");
                DrawnPicture = null;
                Draw?.Invoke(null);
                GiveBack();   // the wheel's picture is Windows' own when it was turned on beside Explorer
                return;
            }

            if (_pickedElsewhere)
            {
                _pickedElsewhere = false;
                _settings.WallpaperBefore = null;
                _home = null;
                return;
            }
            if (Waits()) return;
            _home = null;

            var (path, style, tile) = DayCycle.ParseBefore(_settings.WallpaperBefore);
            string screens = _settings.WallpaperBeforeScreens;
            _settings.WallpaperBefore = null;
            _settings.WallpaperBeforeScreens = null;
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                ShellLogger.Info($"WheelWallpaper: off; the picture before ({path}) is not there, Windows keeps {WindowsWallpaper.Current()}");
                return;
            }
            _lastSeen = path;
            ShellLogger.Info($"WheelWallpaper: off; Windows' wallpaper set back to {path} (style {style}, tile {tile})");
            PutBack(path, style, tile, screens);
            Alert("wheel:off", "Your wallpaper is back", $"Roda's wheel is off; Windows shows {path} again.", null, null);
        }

        private void ShareChanged(object sender, DayShare share)
        {
            if (IsOn) Apply(tookOver: false);
        }

        private void Settings_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            switch (e?.PropertyName)
            {
                case nameof(Settings.WheelWallpaper):
                    if (IsOn) Apply(tookOver: true);
                    else if (!WheelTicked && !(_slides && !DrawsItself())) TurnOff();   // on, but a colour lies over it: it comes when the colour goes. Under a slideshow beside Explorer Windows shows its pictures: the one from before comes back when it ends
                    break;
                case nameof(Settings.DesktopBackgroundType):
                case nameof(Settings.DesktopWallpapers):
                    SlidesOnOrOff();
                    ColourOnOrOff();
                    break;
                case nameof(Settings.SlideshowFolder):
                case nameof(Settings.SlideshowMinutes):
                case nameof(Settings.SlideshowShuffle):
                    SlideshowSettingChanged(e.PropertyName);
                    break;
                case nameof(Settings.Theme):
                case nameof(Settings.WheelPictures):
                    if (IsOn) Apply(tookOver: false);
                    break;
            }
        }

        private void ColourOnOrOff()
        {
            bool colour = _settings.DesktopBackgroundType == Settings.SolidColour;
            if (colour == _colour) return;
            _colour = colour;
            ShellLogger.Info($"WheelWallpaper: a solid colour is {(colour ? "the wallpaper; the picture is kept" : "no longer the wallpaper; the picture is back")}");
            if (colour && (_home == null || !Waits())) KeepBefore(Picture(), tookOver: true);   // before it is hidden: Windows names no picture then, and may be late to after
            _told = ShowPicture(!colour);
            _lastSeen = Chosen();
            if (!colour && !_told) GiveBack();   // hidden beside Explorer, and Roda is the shell now
            if (IsOn) Apply(tookOver: true);
        }

        /// <summary>1850B 2039A: a picture picked in Windows (or anywhere else) wins over the wheel, and over a solid colour.</summary>
        private void UserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (e.Category != UserPreferenceCategory.Desktop) return;
            System.Windows.Application.Current?.Dispatcher.BeginInvoke(new Action(CheckPicked), DispatcherPriority.Background);
        }

        /// <summary>
        /// Looks at what Windows shows. Windows' Settings (IDesktopWallpaper) changes the picture without telling the
        /// running programs (observed on Windows 11), so this runs every 10 seconds while the wheel or a solid colour is
        /// on, as well as on Windows' notice. Public for the tests.
        /// </summary>
        public void CheckPicked()
        {
            try
            {
                WindowsWallpaper.Look();
                if (!_told && !_asShell) CatchUp();
                if (_home != null && !_colour && !AtHome()) return;   // the picture of another desktop is not a pick
                if (_slides)
                {
                    CheckSlidesPicked();
                    return;
                }
                if (!IsOn && !_colour)
                {
                    LetGo();
                    return;
                }
                string now = Chosen();
                if (_colour && string.IsNullOrEmpty(now)) return;   // no picture in Windows either: nothing was picked
                bool picked = DayCycle.PickedElsewhere(now, _lastSeen, _w11ppiFolder) && !WheelPictureFiles.IsWheelPicture(now) && !_slideSet.Contains(now);   // a slide Roda set is never a pick
                _lastSeen = now;
                if (!picked) return;

                if (_colour)
                {
                    PickedOverColour(now);
                    return;
                }

                ShellLogger.Info($"WheelWallpaper: a picture was picked in Windows ({now}); the wheel goes off (2039A)");
                _pickedElsewhere = true;
                if (DrawsItself()) _settings.DesktopBackgroundType = "windowsDefaultBackground";   // 1850B: Roda shows it
                _settings.WheelWallpaper = false;
                Alert("wheel:picked", "Roda's wheel is off: you picked a picture in Windows",
                    $"Windows shows {now}. Roda will not change it.",
                    "Back to the wheel", _settings.PickWheel);
            }
            catch (Exception ex)
            {
                ShellLogger.Error($"WheelWallpaper: {ex.Message}");
            }
        }

        private void PickedOverColour(string now)
        {
            ShellLogger.Info($"WheelWallpaper: a picture was picked in Windows ({now}); the solid colour goes (1854A)");
            if (WheelTicked)   // the wheel under the colour goes too, or it would cover the pick
            {
                _pickedElsewhere = true;
                _settings.WheelWallpaper = false;
            }
            _settings.DesktopBackgroundType = Settings.WindowsBackground;
        }

        private static void Alert(string key, string title, string message, string actionText, Action act)
        {
            if (PostAlert == null) return;
            AlertRetry.Post(() => PostAlert(key, title, message, actionText, act));
        }

        public void Dispose()
        {
            if (!_started) return;
            _clock.ShareChanged -= ShareChanged;
            _settings.PropertyChanged -= Settings_PropertyChanged;
            SystemEvents.UserPreferenceChanged -= UserPreferenceChanged;
            _watch?.Stop();
            _slideTimer?.Stop();
        }
    }

    /// <summary>Windows' own wallpaper: read from the registry, set with Windows' IDesktopWallpaper (its own switch).</summary>
    public static class WindowsWallpaper
    {
        private const string DesktopKey = @"HKEY_CURRENT_USER\Control Panel\Desktop";
        private const string ColoursKey = @"HKEY_CURRENT_USER\Control Panel\Colors";

        /// <summary>The colour (1854A) or the fit alone (1851C) was set in Roda; Roda's own desktop draws it. On any thread.</summary>
        public static event Action LookChanged;

        /// <summary>1850B: Roda looked at Windows' wallpaper (every 10 seconds, and when Windows says it changed): the Wallpaper page reads it again.</summary>
        public static event Action Looked;

        public static void Look() => Looked?.Invoke();

        /// <summary>Windows' background colour: a solid wallpaper, and the edges around a picture that does not fill the
        /// screen. Black when Windows has none.</summary>
        public static Color Colour()
        {
            string[] parts = (Registry.GetValue(ColoursKey, "Background", "") as string ?? "").Split(' ');
            return parts.Length == 3 && byte.TryParse(parts[0], out byte r) && byte.TryParse(parts[1], out byte g) && byte.TryParse(parts[2], out byte b)
                ? Color.FromRgb(r, g, b)
                : Colors.Black;
        }

        public static void SetColour(Color colour)
        {
            Ask(w => w.SetBackgroundColor((uint)(colour.R | colour.G << 8 | colour.B << 16)));
            Registry.SetValue(ColoursKey, "Background", $"{colour.R} {colour.G} {colour.B}");   // read by Colour(), also where no Explorer runs
            LookChanged?.Invoke();
        }

        /// <summary>Windows shows its picture, or hides it and shows the colour. It keeps the picture: one for each screen,
        /// how it fits, a slideshow. Setting a picture anywhere shows it again (Microsoft's documentation of Enable).
        /// Returns false when Windows did not: as the shell there is no Explorer to do it.</summary>
        public static bool ShowPicture(bool show) => Ask(w => w.Enable(show));

        /// <summary>A slideshow was chosen in Windows; its pictures change by themselves.</summary>
        public static bool IsSlideshow()
        {
            const uint Slideshow = 2;   // DSS_SLIDESHOW: a slideshow is configured
            bool slideshow = false;
            Ask(w => slideshow = (w.GetStatus() & Slideshow) != 0);
            return slideshow;
        }

        private static bool Ask(Action<IDesktopWallpaper> call, [CallerMemberName] string caller = "")
        {
            try
            {
                var wallpaper = (IDesktopWallpaper)new DesktopWallpaperClass();
                try { call(wallpaper); }
                finally { Marshal.ReleaseComObject(wallpaper); }
                return true;
            }
            catch (Exception e)
            {
                ShellLogger.Warning($"WheelWallpaper: {caller} failed: {e.Message}");
                return false;
            }
        }

        /// <summary>
        /// The picture Windows shows. Asked of Windows itself (IDesktopWallpaper): on Windows 11 a picture set that way,
        /// by Roda or by Windows' Settings, is not always written to the registry's WallPaper value (observed on Windows 11).
        /// Different pictures on the screens: the main one's. The registry only when Windows cannot say.
        /// </summary>
        public static string Current()
        {
            try
            {
                var wallpaper = (IDesktopWallpaper)new DesktopWallpaperClass();
                try
                {
                    string all = null;
                    try { all = wallpaper.GetWallpaper(null); } catch (COMException) { }   // S_FALSE-like: they differ
                    if (string.IsNullOrEmpty(all) && wallpaper.GetMonitorDevicePathCount() > 0)
                        all = wallpaper.GetWallpaper(wallpaper.GetMonitorDevicePathAt(0));
                    if (!string.IsNullOrEmpty(all)) return all;
                }
                finally
                {
                    Marshal.ReleaseComObject(wallpaper);
                }
            }
            catch (Exception e)
            {
                ShellLogger.Debug($"WheelWallpaper: IDesktopWallpaper could not say ({e.Message}); reading the registry");
            }
            return Registry.GetValue(DesktopKey, "WallPaper", "") as string;
        }

        /// <summary>How Windows' picture sits, as the registry says (https://docs.microsoft.com/en-us/windows/desktop/Controls/themesfileformat-overview).</summary>
        public static RodaWallpaperStyle Fit()
        {
            string style = Registry.GetValue(DesktopKey, "WallpaperStyle", "") as string;
            string tile = Registry.GetValue(DesktopKey, "TileWallpaper", "") as string;
            return $"{style}{tile}" switch
            {
                "01" => RodaWallpaperStyle.Tile,
                "00" => RodaWallpaperStyle.Center,
                "60" => RodaWallpaperStyle.Fit,
                "100" => RodaWallpaperStyle.Fill,
                "220" => RodaWallpaperStyle.Span,
                _ => RodaWallpaperStyle.Stretch,
            };
        }

        public static string Before(string picture) => DayCycle.BeforeText(picture,
            Registry.GetValue(DesktopKey, "WallpaperStyle", "") as string,
            Registry.GetValue(DesktopKey, "TileWallpaper", "") as string);

        /// <summary>The picture on every screen, filling it (the wheel pictures are made for Fill).</summary>
        public static void Set(string path)
        {
            try
            {
                var wallpaper = (IDesktopWallpaper)new DesktopWallpaperClass();
                try
                {
                    wallpaper.SetPosition(DesktopWallpaperPosition.Fill);
                    wallpaper.SetWallpaper(null, path);
                    KeepRegistryAt(path);
                    return;
                }
                finally
                {
                    Marshal.ReleaseComObject(wallpaper);
                }
            }
            catch (Exception e)
            {
                ShellLogger.Warning($"WheelWallpaper: IDesktopWallpaper failed ({e.Message}); setting it the older way");
            }
            Registry.SetValue(DesktopKey, "WallpaperStyle", "10");
            Registry.SetValue(DesktopKey, "TileWallpaper", "0");
            SetOld(path);
        }

        /// <summary>1853A: a picture for each screen (the first picture for the first screen and so on; they come round again when
        /// there are fewer pictures), filling it. A null entry leaves its screen as it is. One picture for all is set for all at once:
        /// only then does Windows remember it for the virtual desktop shown.</summary>
        public static void SetOnMonitors(string[] pictures)
        {
            try
            {
                var wallpaper = (IDesktopWallpaper)new DesktopWallpaperClass();
                try
                {
                    wallpaper.SetPosition(DesktopWallpaperPosition.Fill);
                    bool same = pictures[0] != null && pictures.Distinct().Count() == 1;
                    if (same) wallpaper.SetWallpaper(null, pictures[0]);
                    uint count = same ? 0 : wallpaper.GetMonitorDevicePathCount();
                    for (uint i = 0; i < count; i++)
                    {
                        string picture = pictures[i % pictures.Length];
                        if (picture != null) wallpaper.SetWallpaper(wallpaper.GetMonitorDevicePathAt(i), picture);
                    }
                    foreach (string picture in pictures)
                    {
                        if (picture == null) continue;
                        KeepRegistryAt(picture);
                        break;
                    }
                }
                finally
                {
                    Marshal.ReleaseComObject(wallpaper);
                }
            }
            catch (Exception e)
            {
                ShellLogger.Warning($"WheelWallpaper: the slideshow's pictures could not be set: {e.Message}");
            }
        }

        /// <summary>1851C: one screen of Windows, as IDesktopWallpaper names it, with where it lies and the picture it shows.</summary>
        public sealed record Screen(string Monitor, System.Drawing.Rectangle Bounds, string Picture);

        /// <summary>The screens Windows has, each with its own picture, and how the picture sits (DWPOS name). Null when Windows cannot say
        /// (as the shell there is no Explorer to ask). Runs COM calls: never on the UI thread.</summary>
        public static (string Position, System.Collections.Generic.IReadOnlyList<Screen> Screens)? ReadScreens()
        {
            try
            {
                var wallpaper = (IDesktopWallpaper)new DesktopWallpaperClass();
                try
                {
                    var screens = new System.Collections.Generic.List<Screen>();
                    uint count = wallpaper.GetMonitorDevicePathCount();
                    for (uint i = 0; i < count; i++)
                    {
                        string monitor = wallpaper.GetMonitorDevicePathAt(i);
                        wallpaper.GetMonitorRECT(monitor, out Rect r);
                        if (r.Right <= r.Left) continue;   // Windows remembers screens that are not connected now
                        screens.Add(new Screen(monitor, new System.Drawing.Rectangle(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top), wallpaper.GetWallpaper(monitor)));
                    }
                    return (wallpaper.GetPosition().ToString(), screens);
                }
                finally
                {
                    Marshal.ReleaseComObject(wallpaper);
                }
            }
            catch (Exception e)
            {
                ShellLogger.Debug($"WheelWallpaper: the screens' pictures could not be read ({e.Message})");
                return null;
            }
        }

        /// <summary>The monitor on a screen (\\.\DISPLAY2) as <see cref="Screen.Monitor"/> names it, also where there is no Explorer to
        /// ask; the screen's own name when Windows does not say.</summary>
        public static string MonitorOf(string device)
        {
            const uint EDD_GET_DEVICE_INTERFACE_NAME = 1;
            var d = new DisplayDevice { Size = Marshal.SizeOf<DisplayDevice>() };
            return EnumDisplayDevices(device, 0, ref d, EDD_GET_DEVICE_INTERFACE_NAME) && !string.IsNullOrEmpty(d.Id) ? d.Id : device;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DisplayDevice
        {
            public int Size;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Text;
            public uint Flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Id;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Key;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool EnumDisplayDevices(string device, uint index, ref DisplayDevice found, uint flags);

        /// <summary>1851C: Windows' pictures per screen, to be kept when they differ; null when the screens show one picture (that one is
        /// kept already, as the picture before).</summary>
        public static string ScreensBeforeText()
        {
            var now = ReadScreens();
            if (now is not { } read || read.Screens.Select(s => s.Picture).Distinct(StringComparer.OrdinalIgnoreCase).Count() < 2) return null;
            return DayCycle.ScreensBeforeText(read.Position, read.Screens.Select(s => (s.Monitor, s.Picture)));
        }

        /// <summary>1851C: each screen shows its own picture (a screen gone is skipped); the fit is one for all screens.</summary>
        public static void SetScreens(System.Collections.Generic.IEnumerable<(string Monitor, string Picture)> pictures, RodaWallpaperStyle fit)
        {
            Ask(w =>
            {
                w.SetPosition(Position(fit));
                foreach (var (monitor, picture) in pictures) w.SetWallpaper(monitor, picture);
            });
            KeepRegistryAtFit(fit);
        }

        /// <summary>1851C: the fit alone, for every screen (the pictures stay).</summary>
        public static void SetFit(RodaWallpaperStyle fit)
        {
            Ask(w => w.SetPosition(Position(fit)));
            KeepRegistryAtFit(fit);
            LookChanged?.Invoke();
        }

        /// <summary>1851C: one picture spread across all screens (DWPOS_SPAN), as Windows' own Span.</summary>
        public static void SetSpan(string path)
        {
            if (!Ask(w =>
            {
                w.SetPosition(DesktopWallpaperPosition.Span);
                w.SetWallpaper(null, path);
            }))
            {
                Registry.SetValue(DesktopKey, "WallpaperStyle", "22");
                Registry.SetValue(DesktopKey, "TileWallpaper", "0");
                SetOld(path);
                return;
            }
            Registry.SetValue(DesktopKey, "WallPaper", path);
            KeepRegistryAtFit(RodaWallpaperStyle.Span);
        }

        /// <summary>1851C: the pictures kept by <see cref="ScreensBeforeText"/> are Windows' pictures again.</summary>
        public static void SetBackScreens(string text)
        {
            var (position, screens) = DayCycle.ParseScreensBefore(text);
            if (screens.Count == 0) return;
            Ask(w =>
            {
                foreach (var (monitor, picture) in screens)
                    if (System.IO.File.Exists(picture)) w.SetWallpaper(monitor, picture);
                if (Enum.TryParse(position, out DesktopWallpaperPosition p)) w.SetPosition(p);
            });
        }

        private static DesktopWallpaperPosition Position(RodaWallpaperStyle fit) => Enum.Parse<DesktopWallpaperPosition>(fit.ToString());

        /// <summary>The registry's WallpaperStyle and TileWallpaper for a fit (the older way Roda reads and writes it).</summary>
        public static (string Style, string Tile) StyleValues(RodaWallpaperStyle fit) => fit switch
        {
            RodaWallpaperStyle.Tile => ("0", "1"),
            RodaWallpaperStyle.Center => ("0", "0"),
            RodaWallpaperStyle.Fit => ("6", "0"),
            RodaWallpaperStyle.Fill => ("10", "0"),
            RodaWallpaperStyle.Span => ("22", "0"),
            _ => ("2", "0"),
        };

        private static void KeepRegistryAtFit(RodaWallpaperStyle fit)
        {
            var (style, tile) = StyleValues(fit);
            Registry.SetValue(DesktopKey, "WallpaperStyle", style);
            Registry.SetValue(DesktopKey, "TileWallpaper", tile);
        }

        // Windows may leave the registry's record at the old picture; programs that read it (W11PPI's panel,
        // which draws on that picture, 2025D) must see the new one
        private static void KeepRegistryAt(string path)
        {
            if (DayCycle.SamePath(Registry.GetValue(DesktopKey, "WallPaper", "") as string, path)) return;
            Registry.SetValue(DesktopKey, "WallPaper", path);
            Registry.SetValue(DesktopKey, "WallpaperStyle", "10");
            Registry.SetValue(DesktopKey, "TileWallpaper", "0");
            ShellLogger.Info($"WheelWallpaper: wrote HKCU\\Control Panel\\Desktop WallPaper = {path} (Windows had left the old name)");
        }

        /// <summary>The picture before the wheel, with its own style.</summary>
        public static void SetBack(string path, string style, string tile)
        {
            if (!string.IsNullOrEmpty(style)) Registry.SetValue(DesktopKey, "WallpaperStyle", style);
            if (!string.IsNullOrEmpty(tile)) Registry.SetValue(DesktopKey, "TileWallpaper", tile);
            SetOld(path);
        }

        private static void SetOld(string path)
        {
            const uint SPI_SETDESKWALLPAPER = 0x0014, SPIF_UPDATEINIFILE = 0x01, SPIF_SENDCHANGE = 0x02;
            if (!SystemParametersInfo(SPI_SETDESKWALLPAPER, 0, path, SPIF_UPDATEINIFILE | SPIF_SENDCHANGE))
                ShellLogger.Warning($"WheelWallpaper: Windows did not take {path} (error {Marshal.GetLastWin32Error()})");
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool SystemParametersInfo(uint action, uint param, string value, uint flags);

        private enum DesktopWallpaperPosition { Center = 0, Tile = 1, Stretch = 2, Fit = 3, Fill = 4, Span = 5 }

        [ComImport, Guid("C2CF3110-460E-4fc1-B9D0-8A1C0C9CC4BD")]
        private class DesktopWallpaperClass { }

        // The methods in Windows' order; the slideshow's own are never called
        [ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDesktopWallpaper
        {
            void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitorID, [MarshalAs(UnmanagedType.LPWStr)] string wallpaper);
            [return: MarshalAs(UnmanagedType.LPWStr)] string GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitorID);
            [return: MarshalAs(UnmanagedType.LPWStr)] string GetMonitorDevicePathAt(uint monitorIndex);
            uint GetMonitorDevicePathCount();
            void GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)] string monitorID, out Rect displayRect);
            void SetBackgroundColor(uint color);
            uint GetBackgroundColor();
            void SetPosition(DesktopWallpaperPosition position);
            DesktopWallpaperPosition GetPosition();
            void SetSlideshow(IntPtr items);
            IntPtr GetSlideshow();
            void SetSlideshowOptions(int options, uint tick);
            void GetSlideshowOptions(out int options, out uint tick);
            void AdvanceSlideshow([MarshalAs(UnmanagedType.LPWStr)] string monitorID, int direction);
            uint GetStatus();
            void Enable([MarshalAs(UnmanagedType.Bool)] bool enable);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Rect { public int Left, Top, Right, Bottom; }
    }
}
