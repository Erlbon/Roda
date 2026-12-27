using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Threading;
using ManagedShell.Common.Logging;
using Roda.Common;

namespace Roda.DynamicDesktop.Wallpaper
{
    /// <summary>
    /// 1853A: a slideshow from a folder is one more choice of background, beside the wheel and the solid colour. Every so many
    /// minutes each screen gets a picture of its own from the folder (the folder itself, no subfolders). As the shell Roda's
    /// desktop draws them; beside Explorer Roda sets Windows' wallpaper for each screen. Like a solid colour it lies over the
    /// wheel, which is kept; Windows' wallpaper from before is kept and put back when another choice is made.
    /// </summary>
    public sealed partial class WheelWallpaperService
    {
        /// <summary>The number of screens, one picture each.</summary>
        public Func<int> Screens = () => System.Windows.Forms.Screen.AllScreens.Length;

        /// <summary>A program covers the screen: the picture waits until it does not.</summary>
        public Func<bool> FullScreenApp = () => false;

        public Func<string, IReadOnlyList<string>> ListPictures = SlideshowFolder.Pictures;

        public Func<string, bool> CanRead = SlideshowFolder.CanRead;

        /// <summary>A picture for each screen becomes Windows' picture there; null leaves a screen as it is.</summary>
        public Action<string[]> SetOnScreens = WindowsWallpaper.SetOnMonitors;

        /// <summary>Roda's desktop draws <see cref="SlidePictures"/> (set by DesktopManager).</summary>
        public Action DrawSlides;

        /// <summary>As the shell: the picture for each screen, in the order of the screens; null while none was chosen yet.</summary>
        public string[] SlidePictures { get; private set; }

        private bool _slides;                  // the slideshow is the background now
        private Task _change = Task.CompletedTask;   // the change being made (off the UI thread)

        /// <summary>The change being made, for the tests to wait for.</summary>
        public Task SlidesChanging => _change;
        private bool _due;                     // the time came while a program was full screen
        private string[] _shown;               // what the screens show now
        private string _said;                  // the folder that was last logged as giving nothing, so it is said once and not at every change
        private string _slideBase;             // Windows' picture when the slideshow began
        private bool _slideTaken;              // Windows has taken one of the slides: from then on _slideBase showing is a pick
        private SlideshowOrder _order;
        private DispatcherTimer _slideTimer;
        private readonly HashSet<string> _slideSet = new(StringComparer.OrdinalIgnoreCase);   // the pictures Roda set in Windows

        // Windows names its own copy, TranscodedWallpaper, for a moment after a picture is set (observed on Windows 11)
        private bool IsSlide(string picture) => !string.IsNullOrEmpty(picture)
            && (_slideSet.Contains(picture) || Path.GetFileName(picture) == "TranscodedWallpaper");

        // what the slideshow may have left in Windows: a picture it set, one from its folder (Roda was closed and opened since), or the
        // one Windows showed when it began, until Windows has taken a slide (the folder had nothing yet, or Windows refused it)
        private bool IsShown(string picture) => IsSlide(picture) || DayCycle.IsUnder(picture, _settings.SlideshowFolder)
            || (!_slideTaken && !string.IsNullOrEmpty(picture) && DayCycle.SamePath(picture, _slideBase));

        private void StartSlides()
        {
            _slideBase = Picture();
            _slideTaken = false;
            BeginSlides();
        }

        private void BeginSlides(bool changeNow = true)
        {
            _slideTimer?.Stop();
            _slideTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(_settings.SlideshowMinutes) };
            _slideTimer.Tick += (s, e) =>
            {
                if (FullScreenApp()) _due = true;
                else _ = ChangeSlides();
            };
            _slideTimer.Start();
            if (changeNow) _ = ChangeSlides();
        }

        /// <summary>Beside the 10-second look: the picture that was due during a full-screen program comes when it is over.</summary>
        private void ChangeSlidesWhenDue()
        {
            if (!_due || !_slides || FullScreenApp()) return;
            _due = false;
            _ = ChangeSlides();
        }

        /// <summary>Roda's desktop and Windows get the next pictures. The folder is read, and each picture tried, off the UI thread.
        /// Public for the tests.</summary>
        public Task ChangeSlides()
        {
            if (!_slides) return Task.CompletedTask;
            return _change.IsCompleted ? _change = MakeChange() : _change;   // one at a time: a change asked for during one is that one
        }

        private async Task MakeChange()
        {
            try
            {
                string folder = _settings.SlideshowFolder;
                int screens = Math.Max(1, Screens());
                SlideshowOrder order = _order ??= new SlideshowOrder(_settings.SlideshowShuffle);
                var (found, chosen) = await Task.Run(() =>
                {
                    IReadOnlyList<string> list = ListPictures(folder);
                    return (list.Count, list.Count == 0 ? null : order.Next(list, screens, CanRead));
                });
                if (!_slides || folder != _settings.SlideshowFolder) return;   // another choice was made meanwhile

                if (found == 0 || chosen.All(p => p == null))
                {
                    if (_said != (folder ?? "")) ShellLogger.Warning($"WheelWallpaper: slideshow: nothing to show from \"{folder}\" (not set, empty, not there, or no picture can be read); the pictures that stand stay");
                    _said = folder ?? "";
                    return;
                }
                _said = null;

                var shown = new string[screens];
                for (int i = 0; i < screens; i++)
                    shown[i] = chosen[i] ?? (_shown != null && i < _shown.Length ? _shown[i] : null);
                _shown = shown;
                ShellLogger.Info($"WheelWallpaper: slideshow shows {string.Join(", ", shown.Select(p => p == null ? "-" : Path.GetFileName(p)))}");

                if (DrawsItself())
                {
                    SlidePictures = shown;
                    DrawSlides?.Invoke();
                    return;
                }
                if (Waits()) return;
                foreach (string picture in shown.Where(p => p != null)) _slideSet.Add(picture);
                SetOnScreens(shown);
                if (IsSlide(Picture())) _slideTaken = true;
            }
            catch (Exception ex)
            {
                ShellLogger.Error($"WheelWallpaper: slideshow: {ex.Message}");
            }
        }

        /// <summary>A screen came or went: the new one gets a picture now, not at the next time.</summary>
        public void ScreensChanged()
        {
            if (_slides && _shown != null && Screens() != _shown.Length) _ = ChangeSlides();
        }

        /// <summary>1852A: the background type shown now: the desktop's own, or the main one (DesktopManager sets it as the shell).</summary>
        public Func<string> BackgroundType;

        private string TypeNow => BackgroundType != null ? BackgroundType() : _settings.DesktopBackgroundType;

        /// <summary>Another desktop is shown: its slideshow starts, or the one that ran stops.</summary>
        public void BackgroundChanged() => SlidesOnOrOff();

        private void SlidesOnOrOff()
        {
            bool on = TypeNow == Settings.SlideshowType;
            if (on == _slides) return;
            _slides = on;
            ShellLogger.Info($"WheelWallpaper: the slideshow is {(on ? "the wallpaper; Windows' picture is kept" : "no longer the wallpaper")}");
            if (on)
            {
                if (!DrawsItself() && !Waits()) KeepBefore(Picture(), tookOver: true);
                StartSlides();
            }
            else
            {
                EndSlides();
            }
        }

        private void SlideshowSettingChanged(string name)
        {
            if (!_slides) return;
            if (name == nameof(Settings.SlideshowShuffle) || name == nameof(Settings.SlideshowFolder)) _order = null;
            BeginSlides(changeNow: name == nameof(Settings.SlideshowFolder));
        }

        /// <summary>The wheel, or Windows' picture from before, is back. Roda's own desktop needs nothing: it redraws for the new type.
        /// A picture the user picked in Windows meanwhile stays.</summary>
        private void EndSlides()
        {
            _slideTimer?.Stop();
            _slideTimer = null;
            _due = false;
            _order = null;
            _shown = null;
            SlidePictures = null;
            if (!DrawsItself() && !Waits()) TakeSlidesAway();
        }

        private void TakeSlidesAway()
        {
            // A slide is still on the screen when the wheel has no picture to put over it: then the picture from before goes back, and
            // stays kept for the wheel. Whatever is on the screen then is not one Roda set, so it is never taken for a pick in Windows.
            if (IsShown(Picture()))
            {
                if (IsOn) Apply(tookOver: false);
                string now = Picture();
                bool wheel = IsOn && WheelPictureFiles.IsWheelPicture(now);   // the wheel's own folder can be the slideshow's
                if (!wheel && (IsSlide(now) || DayCycle.IsUnder(now, _settings.SlideshowFolder))) PutBackBefore();
            }
            if (!IsSlide(Picture())) _slideSet.Clear();
            _slideBase = null;
            _slideTaken = false;
            if (!IsOn) _home = null;
        }

        private void PutBackBefore()
        {
            var (path, style, tile) = DayCycle.ParseBefore(_settings.WallpaperBefore);
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                ShellLogger.Info($"WheelWallpaper: slideshow off; no picture from before to put back, Windows keeps {Picture()}");
                return;
            }
            string screens = _settings.WallpaperBeforeScreens;
            if (!IsOn)
            {
                _settings.WallpaperBefore = null;
                _settings.WallpaperBeforeScreens = null;
            }
            _lastSeen = path;
            ShellLogger.Info($"WheelWallpaper: slideshow off; Windows' wallpaper set back to {path} (style {style}, tile {tile})");
            PutBack(path, style, tile, screens);
        }

        /// <summary>A picture picked in Windows wins over the slideshow, as over the wheel (2039A).</summary>
        private void CheckSlidesPicked()
        {
            if (DrawsItself() && _settings.DesktopBackgroundType != Settings.SlideshowType) return;   // one desktop's own slideshow (1852A) lies over the picture
            string now = Picture();
            if (IsShown(now) || !IsUsers(now)) return;
            ShellLogger.Info($"WheelWallpaper: a picture was picked in Windows ({now}); the slideshow goes off");
            Alert("slides:picked", "Roda's slideshow is off: you picked a picture in Windows",
                $"Windows shows {now}. Roda will not change it.",
                "Back to the slideshow", () => _settings.DesktopBackgroundType = Settings.SlideshowType);
            _lastSeen = null;   // so the wheel, if ticked, sees the pick too and goes off with it
            _settings.DesktopBackgroundType = Settings.WindowsBackground;
            SlidesOnOrOff();   // a look during the switch finds the setting changed already, which tells nobody: CheckPicked would come back here for ever
            CheckPicked();
        }
    }
}
