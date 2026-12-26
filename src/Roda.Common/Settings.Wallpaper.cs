namespace Roda.Common
{
    // Roda addition (7 Dec 2026, 1995D 2032-2039): Roda's wheel wallpaper and its day cycle, in a file of their own.
    // The settings are on the Wallpaper page (1850B).
    public partial class Settings
    {
        #region Wheel wallpaper and the day cycle

        // Roda's wheel as the wallpaper. Null = never set: on as the shell, off beside Explorer (2000A, DayCycle.IsOn).
        private bool? _wheelWallpaper;
        public bool? WheelWallpaper
        {
            get => _wheelWallpaper;
            set => Set(ref _wheelWallpaper, value);
        }

        // The light and dark bars follow the time of day (2033A, 2038B: a tick of its own). Null = as WheelWallpaper's
        // default: on as the shell, off beside Explorer.
        private bool? _barsFollowDay;
        public bool? BarsFollowDay
        {
            get => _barsFollowDay;
            set => Set(ref _barsFollowDay, value);
        }

        // One "theme=choice" pair per theme whose picture was changed (DayCycle.ChoiceFor): "day", a picture key, or the
        // path of a picture of one's own. Null = every theme at its start choice (2034A).
        private string _wheelPictures;
        public string WheelPictures
        {
            get => _wheelPictures;
            set => Set(ref _wheelPictures, value);
        }

        // Beside Explorer: Windows' wallpaper as it was before the wheel took over ("style|tile|path",
        // DayCycle.BeforeText). Put back when the wheel is turned off, then cleared. Null = nothing kept. A solid colour
        // (1854A) keeps it too while it is on: Windows names no picture then, and the wheel may be ticked next.
        private string _wallpaperBefore;
        public string WallpaperBefore
        {
            get => _wallpaperBefore;
            set => Set(ref _wallpaperBefore, value);
        }

        // 1851C: Windows' per-screen pictures as they were, when they differed, kept beside WallpaperBefore (DayCycle.ScreensBeforeText).
        // A separate setting, so that a Roda from before reads WallpaperBefore as it always did. Only meant with a WallpaperBefore.
        private string _wallpaperBeforeScreens;
        public string WallpaperBeforeScreens
        {
            get => _wallpaperBeforeScreens;
            set => Set(ref _wallpaperBeforeScreens, value);
        }

        // 1851C: each screen has a picture of its own (ScreenPictureChoices). Span is not here: it is still the fit "Span", as before.
        private bool _pictureEach;
        public bool PictureEach
        {
            get => _pictureEach;
            set => Set(ref _pictureEach, value);
        }

        private string _screenPictures;
        public string ScreenPictures
        {
            get => _screenPictures;
            set => Set(ref _screenPictures, value);
        }

        // 1854A: the DesktopBackgroundType of a solid colour, and of what Windows shows. The colour itself is Windows' own.
        public const string SolidColour = "colorWallpaper", WindowsBackground = "windowsDefaultBackground";

        // 1853A: the DesktopBackgroundType of a slideshow from a folder. Like a solid colour it lies over the wheel, which is kept.
        public const string SlideshowType = "slideshow";

        private string _slideshowFolder;
        public string SlideshowFolder
        {
            get => _slideshowFolder;
            set => Set(ref _slideshowFolder, value);
        }

        private int _slideshowMinutes = 10;
        public int SlideshowMinutes
        {
            get => _slideshowMinutes;
            set => Set(ref _slideshowMinutes, System.Math.Max(1, value));
        }

        private bool _slideshowShuffle;
        public bool SlideshowShuffle
        {
            get => _slideshowShuffle;
            set => Set(ref _slideshowShuffle, value);
        }

        // 1852A: the virtual desktops that have a wallpaper of their own (DesktopWallpaperChoices). Null = every desktop uses the main one.
        private string _desktopWallpapers;
        public string DesktopWallpapers
        {
            get => _desktopWallpapers;
            set => Set(ref _desktopWallpapers, value);
        }

        public DesktopWallpaper WallpaperOfDesktop(System.Guid? desktop) => DesktopWallpaperChoices.Get(DesktopWallpapers, desktop);

        /// <summary>The background type shown on a desktop: its own kind, or the main wallpaper's.</summary>
        public string BackgroundTypeOn(System.Guid? desktop) => WallpaperOfDesktop(desktop)?.Kind ?? DesktopBackgroundType;

        /// <summary>The wheel is the wallpaper now: it is on, and no solid colour or slideshow lies over it.</summary>
        public bool WheelShows(bool asShell) => DayCycle.IsOn(WheelWallpaper, asShell) && DesktopBackgroundType != SolidColour && DesktopBackgroundType != SlideshowType;

        /// <summary>Turns the wheel on; a solid colour or a slideshow gives way.</summary>
        public void PickWheel()
        {
            WheelWallpaper = true;
            if (DesktopBackgroundType == SolidColour || DesktopBackgroundType == SlideshowType) DesktopBackgroundType = WindowsBackground;
        }

        #endregion
    }
}
