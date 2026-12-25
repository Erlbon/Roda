using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Threading;
using ManagedShell.Common.Helpers;
using ManagedShell.Common.Logging;
using Microsoft.Win32;
using Roda.Common;
using Roda.InfoStamp;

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
    public sealed class WheelWallpaperService : IDisposable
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

        /// <summary>Windows shows its picture (true), or hides it and shows the colour (false). A test puts its own here.</summary>
        public Action<bool> ShowPicture = WindowsWallpaper.ShowPicture;

        /// <summary>The picture Windows shows now; empty while it is hidden. A test puts its own here.</summary>
        public Func<string> Picture = WindowsWallpaper.Current;

        private string _lastSeen;          // Windows' wallpaper as Roda last saw or set it
        private bool _colour;              // a solid colour is the wallpaper now (1854A)
        private bool _started;
        private bool _pickedElsewhere;     // the wheel goes off because the user picked a picture: nothing is put back
        private DispatcherTimer _watch;    // looks at Windows' picture every 10 seconds (CheckPicked)

        public WheelWallpaperService(Settings settings, DayClock clock, bool asShell)
        {
            _settings = settings;
            _clock = clock;
            _asShell = asShell;
            _w11ppiFolder = W11ppiHandover.W11ppiCacheFolder(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
        }

        /// <summary>The picture Roda's desktop draws now (as the shell); null when it draws its usual background.</summary>
        public string DrawnPicture { get; private set; }

        public bool IsOn => _settings.WheelShows(_asShell);

        public void Start()
        {
            if (_started) return;
            _started = true;
            _colour = _settings.DesktopBackgroundType == Settings.SolidColour;
            _lastSeen = _colour ? WindowsWallpaper.Chosen() : WindowsWallpaper.Current();
            _clock.ShareChanged += ShareChanged;
            _settings.PropertyChanged += Settings_PropertyChanged;
            SystemEvents.UserPreferenceChanged += UserPreferenceChanged;
            _watch = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(10) };
            _watch.Tick += (s, e) => CheckPicked();
            _watch.Start();
            ShellLogger.Info($"WheelWallpaper: {(IsOn ? "on" : "off")}, {DayCycle.ShareName(_clock.Share)}, {(DrawsItself() ? "Roda draws it" : "Windows shows it")}; Windows' wallpaper is {_lastSeen}");
            if (IsOn) Apply(tookOver: true);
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

            string now = Picture();
            if (DayCycle.SamePath(path, now)) { _lastSeen = now; return; }

            KeepBefore(now);
            _lastSeen = path;   // before the change, so Windows' own notice of it is not taken for a pick (2039A)
            ShellLogger.Info($"WheelWallpaper: Windows' wallpaper set to {path} (was {now})");
            WindowsWallpaper.Set(path);

            if (tookOver)
            {
                var (before, _, _) = DayCycle.ParseBefore(_settings.WallpaperBefore);
                // whole sentences, so the action centre finds them in texts.json (AutoTranslate)
                string message = string.IsNullOrEmpty(before)
                    ? "Roda changes the picture at 04, 10, 16 and 22 o'clock. Turn the wheel off on the Desktop page of Roda's settings."
                    : $"Roda changes the picture at 04, 10, 16 and 22 o'clock. Your picture before ({before}) is kept and comes back when you turn the wheel off on the Desktop page of Roda's settings.";
                Alert("wheel:on", "Roda's wheel is your wallpaper", message, null, null);
            }
        }

        /// <summary>Keeps Windows' picture for when the wheel goes off. One that is kept stays, and no picture is none to keep.</summary>
        private void KeepBefore(string now)
        {
            if (!string.IsNullOrEmpty(_settings.WallpaperBefore) || string.IsNullOrEmpty(now) || WheelPictureFiles.IsWheelPicture(now)) return;
            _settings.WallpaperBefore = WindowsWallpaper.Before(now);
            ShellLogger.Info($"WheelWallpaper: kept Windows' wallpaper before the wheel: {_settings.WallpaperBefore}");
        }

        private void TurnOff()
        {
            if (DrawsItself())
            {
                ShellLogger.Info("WheelWallpaper: off; Roda's desktop shows its usual background");
                DrawnPicture = null;
                Draw?.Invoke(null);
                return;
            }

            if (_pickedElsewhere)
            {
                _pickedElsewhere = false;
                _settings.WallpaperBefore = null;
                return;
            }

            var (path, style, tile) = DayCycle.ParseBefore(_settings.WallpaperBefore);
            _settings.WallpaperBefore = null;
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                ShellLogger.Info($"WheelWallpaper: off; the picture before ({path}) is not there, Windows keeps {WindowsWallpaper.Current()}");
                return;
            }
            _lastSeen = path;
            ShellLogger.Info($"WheelWallpaper: off; Windows' wallpaper set back to {path} (style {style}, tile {tile})");
            WindowsWallpaper.SetBack(path, style, tile);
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
                    else if (!DayCycle.IsOn(_settings.WheelWallpaper, _asShell)) TurnOff();   // on, but a colour lies over it: it comes when the colour goes
                    break;
                case nameof(Settings.DesktopBackgroundType):
                    ColourOnOrOff();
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
            if (colour) KeepBefore(Picture());   // before it is hidden: Windows names no picture then, and may be late to after
            else if (_settings.WheelWallpaper != true) _settings.WallpaperBefore = null;
            ShowPicture(!colour);
            _lastSeen = colour ? WindowsWallpaper.Chosen() : Picture();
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
        /// on, as well as on Windows' notice.
        /// </summary>
        private void CheckPicked()
        {
            try
            {
                if (!IsOn && !_colour) return;
                string now = _colour ? WindowsWallpaper.Chosen() : WindowsWallpaper.Current();
                if (_colour && string.IsNullOrEmpty(now)) return;   // no picture in Windows either: nothing was picked
                bool picked = DayCycle.PickedElsewhere(now, _lastSeen, _w11ppiFolder) && !WheelPictureFiles.IsWheelPicture(now);
                _lastSeen = now;
                if (!picked) return;

                if (_colour)
                {
                    ShellLogger.Info($"WheelWallpaper: a picture was picked in Windows ({now}); the solid colour goes (1854A)");
                    if (DayCycle.IsOn(_settings.WheelWallpaper, _asShell))   // the wheel under the colour goes too, or it would cover the pick
                    {
                        _pickedElsewhere = true;
                        _settings.WheelWallpaper = false;
                    }
                    _settings.DesktopBackgroundType = Settings.WindowsBackground;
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
        }
    }

    /// <summary>Windows' own wallpaper: read from the registry, set with Windows' IDesktopWallpaper (its own switch).</summary>
    public static class WindowsWallpaper
    {
        private const string DesktopKey = @"HKEY_CURRENT_USER\Control Panel\Desktop";
        private const string ColoursKey = @"HKEY_CURRENT_USER\Control Panel\Colors";

        /// <summary>1854A: the colour was set in Roda; Roda's own desktop draws it.</summary>
        public static event Action ColourChanged;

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
            ColourChanged?.Invoke();
        }

        /// <summary>Windows shows its picture, or hides it and shows the colour. It keeps the picture: one for each screen,
        /// how it fits, a slideshow. Setting a picture anywhere shows it again (Microsoft's documentation of Enable).</summary>
        public static void ShowPicture(bool show) => Ask(w => w.Enable(show));

        /// <summary>What was chosen in Windows: the picture, or "slideshow", whose pictures change by themselves.</summary>
        public static string Chosen()
        {
            const uint Slideshow = 2;   // DSS_SLIDESHOW: a slideshow is configured
            bool slideshow = false;
            Ask(w => slideshow = (w.GetStatus() & Slideshow) != 0);
            return slideshow ? "slideshow" : Current();
        }

        private static void Ask(Action<IDesktopWallpaper> call, [CallerMemberName] string caller = "")
        {
            try
            {
                var wallpaper = (IDesktopWallpaper)new DesktopWallpaperClass();
                try { call(wallpaper); }
                finally { Marshal.ReleaseComObject(wallpaper); }
            }
            catch (Exception e)
            {
                ShellLogger.Warning($"WheelWallpaper: {caller} failed: {e.Message}");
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
                    // Windows may leave the registry's record at the old picture; programs that read it (W11PPI's panel,
                    // which draws on that picture, 2025D) must see the new one
                    if (!DayCycle.SamePath(Registry.GetValue(DesktopKey, "WallPaper", "") as string, path))
                    {
                        Registry.SetValue(DesktopKey, "WallPaper", path);
                        Registry.SetValue(DesktopKey, "WallpaperStyle", "10");
                        Registry.SetValue(DesktopKey, "TileWallpaper", "0");
                        ShellLogger.Info($"WheelWallpaper: wrote HKCU\\Control Panel\\Desktop WallPaper = {path} (Windows had left the old name)");
                    }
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
