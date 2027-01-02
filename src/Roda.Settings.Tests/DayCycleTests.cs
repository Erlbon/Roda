using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Roda.Common;
using Roda.DynamicDesktop.Wallpaper;
using Xunit;
using RodaSettings = Roda.Common.Settings;

namespace Roda.Settings.Tests
{
    // 1995D 2032-2039 (7 Dec 2026): Roda's wheel wallpaper through the day. A fake clock walks through the shares; the
    // pictures and the bars (via the "when light" and "when dark" lists, 2033A) must follow it.
    public class DayCycleTests
    {
        private static DateTime At(int hour, int minute = 0) => new DateTime(2026, 12, 7, hour, minute, 0);

        [Theory]
        [InlineData(0, 0, DayShare.Night)]
        [InlineData(3, 59, DayShare.Night)]
        [InlineData(4, 0, DayShare.Dawn)]
        [InlineData(9, 59, DayShare.Dawn)]
        [InlineData(10, 0, DayShare.Day)]
        [InlineData(15, 59, DayShare.Day)]
        [InlineData(16, 0, DayShare.Evening)]
        [InlineData(21, 59, DayShare.Evening)]
        [InlineData(22, 0, DayShare.Night)]
        [InlineData(23, 59, DayShare.Night)]
        public void The_four_shares_are_plain_clock_times(int hour, int minute, DayShare share)
        {
            Assert.Equal(share, DayCycle.ShareAt(At(hour, minute)));
        }

        [Theory]
        [InlineData(0, 0, 4)]
        [InlineData(4, 0, 10)]
        [InlineData(9, 30, 10)]
        [InlineData(15, 0, 16)]
        [InlineData(16, 0, 22)]
        [InlineData(21, 59, 22)]
        public void The_next_change_is_the_next_share_start(int hour, int minute, int next)
        {
            Assert.Equal(At(next), DayCycle.NextChange(At(hour, minute)));
        }

        [Fact]
        public void After_22_the_next_change_is_dawn_tomorrow()
        {
            Assert.Equal(At(4).AddDays(1), DayCycle.NextChange(At(22)));
            Assert.Equal(At(4).AddDays(1), DayCycle.NextChange(At(23, 30)));
        }

        [Fact]
        public void Bars_are_light_only_in_the_day_share()
        {
            Assert.True(DayCycle.IsLight(DayShare.Day));
            Assert.False(DayCycle.IsLight(DayShare.Dawn));
            Assert.False(DayCycle.IsLight(DayShare.Evening));
            Assert.False(DayCycle.IsLight(DayShare.Night));
        }

        [Theory]
        [InlineData(DayShare.Dawn, "dawn")]
        [InlineData(DayShare.Day, "bright")]
        [InlineData(DayShare.Evening, "dark")]
        [InlineData(DayShare.Night, "night")]
        public void Each_share_has_its_barn_picture(DayShare share, string key)
        {
            Assert.Equal(key, DayCycle.PictureFor(share));
        }

        [Theory]
        [InlineData("Dark")]
        [InlineData("Default")]        // Dark's old saved name
        [InlineData("Light")]
        [InlineData("Ianitor Light")]  // Light's old saved name
        [InlineData("Glass")]
        [InlineData("Metal Light")]
        [InlineData("My Own")]
        public void Every_theme_but_Metal_Dark_follows_the_day(string theme)
        {
            Assert.Equal(DayCycle.FollowTheDay, DayCycle.ChoiceFor(null, theme));
            Assert.Equal("night", DayCycle.PictureNow(null, theme, DayShare.Night));
            Assert.Equal("bright", DayCycle.PictureNow(null, theme, DayShare.Day));
        }

        [Fact]
        public void Metal_Dark_keeps_the_black_studio_all_day()
        {
            foreach (DayShare share in Enum.GetValues(typeof(DayShare)))
                Assert.Equal("black", DayCycle.PictureNow(null, "Metal Dark", share));
        }

        [Fact]
        public void A_changed_choice_is_kept_per_theme_and_dropped_at_its_start_choice()
        {
            string s = DayCycle.WithChoice(null, "Dark", "bright", false);
            Assert.Equal("Default=bright", s);   // saved under Dark's old name, like the theme lists
            s = DayCycle.WithChoice(s, "Metal Dark", @"C:\Pictures\a=b.jpg", false);
            Assert.Equal("bright", DayCycle.ChoiceFor(s, "Dark"));
            Assert.Equal(@"C:\Pictures\a=b.jpg", DayCycle.ChoiceFor(s, "Metal Dark"));
            Assert.Equal(@"C:\Pictures\a=b.jpg", DayCycle.PictureNow(s, "Metal Dark", DayShare.Day));
            Assert.Equal(DayCycle.FollowTheDay, DayCycle.ChoiceFor(s, "Glass"));
            s = DayCycle.WithChoice(s, "Dark", DayCycle.FollowTheDay, false);
            s = DayCycle.WithChoice(s, "Metal Dark", "black", false);
            Assert.Null(s);
        }

        [Fact]
        public void Own_pictures_are_told_from_keys()
        {
            Assert.True(DayCycle.IsOwnPicture(@"C:\Pictures\x.jpg"));
            Assert.False(DayCycle.IsOwnPicture("dawn"));
            Assert.False(DayCycle.IsOwnPicture(DayCycle.FollowTheDay));
            Assert.False(DayCycle.IsOwnPicture(null));
        }

        [Theory]
        [InlineData(null, true, true)]
        [InlineData(null, false, false)]
        [InlineData(true, false, true)]
        [InlineData(false, true, false)]
        public void Never_set_means_on_as_the_shell_and_off_beside_Explorer(bool? setting, bool shell, bool on)
        {
            Assert.Equal(on, DayCycle.IsOn(setting, shell));
        }

        [Fact]
        public void A_picture_picked_in_Windows_is_told_from_Roda_and_W11PPI()
        {
            string w11ppi = @"C:\Users\x\AppData\Local\W11PPI";
            string ours = @"C:\Users\x\AppData\Local\Programs\Roda\Wallpapers\Roda_desktop_dawn.jpg";
            Assert.False(DayCycle.PickedElsewhere(ours, ours, w11ppi));
            Assert.False(DayCycle.PickedElsewhere(ours.ToUpperInvariant(), ours, w11ppi));
            Assert.False(DayCycle.PickedElsewhere(w11ppi + @"\info-20261207100000.png", ours, w11ppi));
            Assert.False(DayCycle.PickedElsewhere(w11ppi + @"\base.jpg", ours, w11ppi));
            Assert.True(DayCycle.PickedElsewhere(@"C:\Pictures\holiday.jpg", ours, w11ppi));
            Assert.True(DayCycle.PickedElsewhere(@"C:\Users\x\AppData\Local\W11PPIx\a.jpg", ours, w11ppi));
        }

        [Fact]
        public void The_picture_before_keeps_its_style()
        {
            string text = DayCycle.BeforeText(@"C:\Pictures\a|b.jpg", "10", "0");
            var (path, style, tile) = DayCycle.ParseBefore(text);
            Assert.Equal(@"C:\Pictures\a|b.jpg", path);
            Assert.Equal("10", style);
            Assert.Equal("0", tile);
            Assert.Equal((null, null, null), DayCycle.ParseBefore(null));
        }

        // --- the clock, with a fake time --------------------------------------------------------------------------

        [Fact]
        public void The_clock_tells_each_share_change_once()
        {
            DateTime now = At(9, 58);
            var clock = new DayClock(() => now);
            var seen = new List<DayShare>();
            clock.ShareChanged += (s, share) => seen.Add(share);

            Assert.Equal(DayShare.Dawn, clock.Share);
            Assert.False(clock.Check());
            now = At(9, 59, 30);
            Assert.False(clock.Check());
            now = At(10, 0);
            Assert.True(clock.Check());
            Assert.False(clock.Check());
            now = At(16, 0, 30);
            clock.Check();
            now = At(22, 1);
            clock.Check();
            Assert.Equal(new[] { DayShare.Day, DayShare.Evening, DayShare.Night }, seen);
        }

        [Fact]
        public void A_sleep_over_two_changes_lands_on_the_share_now()
        {
            DateTime now = At(9);
            var clock = new DayClock(() => now);
            var seen = new List<DayShare>();
            clock.ShareChanged += (s, share) => seen.Add(share);
            now = At(17);   // woke up in the evening: day was missed
            clock.Check();
            Assert.Equal(new[] { DayShare.Evening }, seen);
        }

        [Fact]
        public void The_bars_follow_the_clock_through_the_lists()
        {
            // what the theme service does at each change (FollowDay): the matching list's theme for light or dark
            DateTime now = At(3);
            var clock = new DayClock(() => now);
            var themes = new List<string>();
            clock.ShareChanged += (s, share) =>
                themes.Add(ThemeNames.ToDisplay(ThemeModes.ThemeFor(DayCycle.IsLight(share), "Metal Dark", "Metal Light", false)));
            foreach (int h in new[] { 4, 10, 16, 22 })
            {
                now = At(h);
                clock.Check();
            }
            Assert.Equal(new[] { "Metal Dark", "Metal Light", "Metal Dark", "Metal Dark" }, themes);
        }

        [Fact]
        public void Picture_and_theme_change_together_with_the_default_lists()
        {
            // Dark by night, dawn and evening; Light by day: the picture follows the share for both (2034A)
            foreach (var (hour, picture, theme) in new[] { (5, "dawn", "Dark"), (11, "bright", "Light"), (17, "dark", "Dark"), (23, "night", "Dark") })
            {
                DayShare share = DayCycle.ShareAt(At(hour));
                string t = ThemeNames.ToDisplay(ThemeModes.ThemeFor(DayCycle.IsLight(share), null, null, false));
                Assert.Equal(theme, t);
                Assert.Equal(picture, DayCycle.PictureNow(null, t, share));
            }
        }

        // 1854A: a stand-in for Windows. Only Explorer hides and shows the picture; Windows names none while it is hidden.
        // As the shell a picture can be set, and Windows names it, but whether Explorer still hides it later is not known:
        // here it does.
        private sealed class FakeWindows
        {
            public string File, Named;
            public string Screens, ScreensPut;   // 1851C: Windows' pictures on each screen as the text kept, and what was put back
            public bool Hidden;
            public Action<string, Action<bool>> FileThere = (path, then) => then(System.IO.File.Exists(path));   // a drive that answers at once

            public WheelWallpaperService Start(RodaSettings settings, bool asShell)
            {
                var service = new WheelWallpaperService(settings, new DayClock(() => At(12)), asShell)
                {
                    DrawsItself = () => asShell,
                    Picture = () => Named,
                    Slideshow = () => false,
                    ShowPicture = show =>
                    {
                        if (asShell) return false;
                        Hidden = !show;
                        Named = show ? File : "";
                        return true;
                    },
                    SetBack = (path, style, tile) =>
                    {
                        File = Named = path;
                        if (!asShell) Hidden = false;
                    },
                    SetPicture = path => File = Named = path,
                    ScreensBefore = () => Screens,
                    SetBackScreens = text => ScreensPut = text,
                    FileThere = FileThere,
                };
                service.Start();
                return service;
            }

            public void Shows(string picture)
            {
                Assert.Equal(picture, Named);
                Assert.False(Hidden);
            }
        }

        // files that are there; the stand-in only names them
        private static readonly string Mine = typeof(DayCycleTests).Assembly.Location, Another = typeof(RodaSettings).Assembly.Location;

        // 1854A: Windows hides its picture for a solid colour and shows it again after, and the wheel is back where it was
        [Fact]
        public void A_solid_colour_hides_the_picture_and_leaving_it_brings_back_what_was_there()
        {
            var windows = new FakeWindows { File = Mine, Named = Mine };
            var settings = new RodaSettings { WheelWallpaper = false };
            using var service = windows.Start(settings, asShell: false);

            settings.DesktopBackgroundType = RodaSettings.SolidColour;
            Assert.True(windows.Hidden);
            settings.DesktopBackgroundType = RodaSettings.WindowsBackground;
            windows.Shows(Mine);
            service.CheckPicked();
            Assert.Null(settings.WallpaperBefore);

            var wheel = new RodaSettings { WheelWallpaper = true, DesktopBackgroundType = RodaSettings.SolidColour };
            Assert.False(wheel.WheelShows(asShell: true));
            wheel.DesktopBackgroundType = RodaSettings.WindowsBackground;
            Assert.True(wheel.WheelShows(asShell: true));

            wheel.DesktopBackgroundType = RodaSettings.SolidColour;
            wheel.PickWheel();
            Assert.True(wheel.WheelShows(asShell: true));
        }

        // 1854A: Windows names no picture while a colour hides it, and may be late to after. The wheel ticked then must
        // still know the picture to put back. The wheel's own picture is a file that is not there, so none is ever set.
        [Fact]
        public void The_wheel_ticked_over_a_solid_colour_keeps_the_picture_from_before_the_colour()
        {
            var windows = new FakeWindows { File = Mine, Named = Mine };
            var settings = new RodaSettings { WheelWallpaper = false };
            settings.WheelPictures = DayCycle.WithChoice(null, settings.Theme, NoSuchPicture, false);
            using var service = windows.Start(settings, asShell: false);

            settings.DesktopBackgroundType = RodaSettings.SolidColour;
            settings.PickWheel();
            service.CheckPicked();
            Assert.Equal(Mine, DayCycle.ParseBefore(settings.WallpaperBefore).Path);
        }

        private const string NoSuchPicture = "D:/Pictures/no such picture.jpg";

        // 1854A: the settings are shared by Roda beside Explorer and Roda as the shell, where Windows cannot hide or show a
        // picture (the call fails). Whichever way the two are crossed, the picture is not lost.
        [Fact]
        public void A_colour_chosen_beside_Explorer_and_left_as_the_shell_gives_the_picture_back_in_both()
        {
            var windows = new FakeWindows { File = Mine, Named = Mine };
            var settings = new RodaSettings { WheelWallpaper = false };
            using (windows.Start(settings, asShell: false)) settings.DesktopBackgroundType = RodaSettings.SolidColour;

            using (var shell = windows.Start(settings, asShell: true))
            {
                settings.DesktopBackgroundType = RodaSettings.WindowsBackground;
                shell.CheckPicked();
                Assert.Equal(Mine, windows.Named);
                Assert.Equal(RodaSettings.WindowsBackground, settings.DesktopBackgroundType);
                Assert.Equal(Mine, DayCycle.ParseBefore(settings.WallpaperBefore).Path);
            }

            using var beside = windows.Start(settings, asShell: false);
            windows.Shows(Mine);
            beside.CheckPicked();
            Assert.Null(settings.WallpaperBefore);
        }

        [Fact]
        public void A_colour_chosen_as_the_shell_is_shown_beside_Explorer_and_the_picture_comes_back_after_it()
        {
            var windows = new FakeWindows { File = Mine, Named = Mine };
            var settings = new RodaSettings { WheelWallpaper = false };
            using (windows.Start(settings, asShell: true)) settings.DesktopBackgroundType = RodaSettings.SolidColour;
            windows.Shows(Mine);

            using var beside = windows.Start(settings, asShell: false);
            Assert.True(windows.Hidden);
            beside.CheckPicked();
            Assert.Equal(RodaSettings.SolidColour, settings.DesktopBackgroundType);
            settings.DesktopBackgroundType = RodaSettings.WindowsBackground;
            windows.Shows(Mine);
        }

        // 2 Jan 2027: the picture from before can lie on a drive that does not answer. Roda asks, and goes on without the answer.
        [Fact]
        public void The_picture_from_before_is_shown_again_once_its_drive_has_answered_and_nothing_waits_for_it()
        {
            var windows = new FakeWindows { File = Mine, Named = "", Hidden = true };
            var asked = new List<Action<bool>>();
            windows.FileThere = (path, then) => asked.Add(then);
            var settings = new RodaSettings { WheelWallpaper = false, WallpaperBefore = DayCycle.BeforeText(Mine, "6", "0") };

            using var beside = windows.Start(settings, asShell: false);   // came back with the drive still silent
            beside.CheckPicked();                                         // and so does the look ten seconds on
            Assert.True(windows.Hidden);
            Assert.Equal(Mine, DayCycle.ParseBefore(settings.WallpaperBefore).Path);   // not given up meanwhile

            asked[0](true);
            windows.Shows(Mine);
            windows.Hidden = true;
            foreach (Action<bool> later in asked.Skip(1)) later(true);   // the answers to the later looks ask nothing more of Windows
            Assert.True(windows.Hidden);
        }

        [Fact]
        public void Another_picture_picked_while_Roda_was_closed_ends_the_colour()
        {
            var windows = new FakeWindows { File = Mine, Named = Mine };
            var settings = new RodaSettings { WheelWallpaper = false };
            using (windows.Start(settings, asShell: false)) settings.DesktopBackgroundType = RodaSettings.SolidColour;
            windows.File = windows.Named = Another;
            windows.Hidden = false;

            using var again = windows.Start(settings, asShell: false);
            windows.Shows(Another);
            Assert.Equal(RodaSettings.WindowsBackground, settings.DesktopBackgroundType);
            again.CheckPicked();
            Assert.Null(settings.WallpaperBefore);
        }

        // the wheel's picture is Windows' own picture when it was turned on beside Explorer
        [Fact]
        public void The_wheel_turned_on_beside_Explorer_and_off_as_the_shell_gives_the_picture_back()
        {
            var windows = new FakeWindows { File = NoSuchPicture, Named = NoSuchPicture };
            var settings = new RodaSettings { WheelWallpaper = true, WallpaperBefore = DayCycle.BeforeText(Mine, "6", "0") };
            settings.WheelPictures = DayCycle.WithChoice(null, settings.Theme, NoSuchPicture, false);
            using var shell = windows.Start(settings, asShell: true);

            settings.WheelWallpaper = false;
            Assert.Equal(Mine, windows.Named);
        }

        private static DateTime At(int hour, int minute, int second) => new DateTime(2026, 12, 7, hour, minute, second);

        // 1853A: a slideshow from a folder
        private static readonly string[] Five = { "a.jpg", "b.jpg", "c.jpg", "d.jpg", "e.jpg" };

        [Fact]
        public void A_slideshow_gives_each_screen_a_different_picture_in_order_skips_unreadable_ones_and_goes_round()
        {
            var order = new SlideshowOrder(shuffle: false);
            Assert.Equal(new[] { "a.jpg", "b.jpg", "c.jpg" }, order.Next(Five, 3, _ => true));
            Assert.Equal(new[] { "d.jpg", "e.jpg", "a.jpg" }, order.Next(Five, 3, _ => true));
            Assert.Equal(new[] { "a.jpg", "c.jpg", "d.jpg" }, new SlideshowOrder(false).Next(Five, 3, p => p != "b.jpg"));
            Assert.Equal(new[] { "a.jpg", "b.jpg", "a.jpg" }, new SlideshowOrder(false).Next(new[] { "a.jpg", "b.jpg" }, 3, _ => true));
            Assert.All(new SlideshowOrder(false).Next(Five, 2, _ => false), p => Assert.Null(p));
        }

        [Fact]
        public void A_shuffled_slideshow_shows_every_picture_once_before_any_comes_again()
        {
            var order = new SlideshowOrder(shuffle: true, new Random(7));
            var four = new[] { "a.jpg", "b.jpg", "c.jpg", "d.jpg" };
            var shown = new List<string>();
            for (int i = 0; i < 8; i++) shown.Add(order.Next(four, 1, _ => true)[0]);
            Assert.Equal(four, shown.Take(4).OrderBy(p => p));
            Assert.Equal(four, shown.Skip(4).OrderBy(p => p));
            Assert.NotEqual(shown[3], shown[4]);
        }

        [Fact]
        public void The_slideshow_folder_is_the_folder_itself_with_readable_pictures_only()
        {
            string folder = Path.Combine(Path.GetTempPath(), "roda-slideshow-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(Path.Combine(folder, "sub"));
                var png = new PngBitmapEncoder();
                png.Frames.Add(BitmapFrame.Create(BitmapSource.Create(2, 2, 96, 96, PixelFormats.Bgr32, null, new byte[16], 8)));
                using (var stream = File.Create(Path.Combine(folder, "b.PNG"))) png.Save(stream);
                byte[] whole = File.ReadAllBytes(Path.Combine(folder, "b.PNG"));
                File.WriteAllBytes(Path.Combine(folder, "cut.png"), whole.Take(whole.Length / 2).ToArray());
                File.WriteAllText(Path.Combine(folder, "a.jpg"), "not a picture");
                File.WriteAllText(Path.Combine(folder, "notes.txt"), "");
                File.Copy(Path.Combine(folder, "b.PNG"), Path.Combine(folder, "sub", "d.png"));

                Assert.Equal(new[] { "a.jpg", "b.PNG", "cut.png" }, SlideshowFolder.Pictures(folder).Select(Path.GetFileName));
                Assert.True(SlideshowFolder.CanRead(Path.Combine(folder, "b.PNG")));
                Assert.False(SlideshowFolder.CanRead(Path.Combine(folder, "a.jpg")));
                Assert.False(SlideshowFolder.CanRead(Path.Combine(folder, "cut.png")));
                Assert.Empty(SlideshowFolder.Pictures(Path.Combine(folder, "gone")));
                Assert.Empty(SlideshowFolder.Pictures(null));
            }
            finally
            {
                Directory.Delete(folder, recursive: true);
            }
        }

        private static readonly string[] Three = { "a.jpg", "b.jpg", "c.jpg" };

        [Fact]
        public async Task A_slideshow_beside_Explorer_sets_a_picture_on_each_screen_and_brings_back_the_picture_from_before()
        {
            var windows = new FakeWindows { File = Mine, Named = Mine };
            var settings = new RodaSettings { WheelWallpaper = false, SlideshowFolder = "x" };
            using var service = windows.Start(settings, asShell: false);
            var set = new List<string[]>();
            service.Screens = () => 2;
            service.ListPictures = _ => Three;
            service.CanRead = _ => true;
            service.SetOnScreens = p => { set.Add(p); windows.Named = p[0]; };

            settings.DesktopBackgroundType = RodaSettings.SlideshowType;
            await service.SlidesChanging;
            Assert.Equal(new[] { "a.jpg", "b.jpg" }, set[0]);
            Assert.Equal(Mine, DayCycle.ParseBefore(settings.WallpaperBefore).Path);

            service.ListPictures = _ => Array.Empty<string>();   // a stick taken out: what stands stays
            await service.ChangeSlides();
            Assert.Single(set);
            service.ListPictures = _ => Three;
            await service.ChangeSlides();
            Assert.Equal(new[] { "c.jpg", "a.jpg" }, set[1]);
            service.CheckPicked();
            Assert.Equal(RodaSettings.SlideshowType, settings.DesktopBackgroundType);

            settings.DesktopBackgroundType = RodaSettings.WindowsBackground;
            windows.Shows(Mine);
            Assert.Null(settings.WallpaperBefore);
        }

        // Beside Explorer Windows keeps a picture for each virtual desktop. A switch to another one is no pick, and nothing Roda does
        // reaches that desktop's own picture: not the next picture, nor the one from before when the wheel or the slideshow goes.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task Another_desktop_keeps_its_own_picture_and_the_first_gets_its_own_back_when_it_is_shown_again(bool slideshow)
        {
            Guid first = Guid.NewGuid(), second = Guid.NewGuid(), shown = first;
            string theirs = typeof(Assert).Assembly.Location;
            var windows = new FakeWindows { File = Mine, Named = Mine };
            var settings = new RodaSettings { WheelWallpaper = false, SlideshowFolder = "x" };
            settings.WheelPictures = DayCycle.WithChoice(null, settings.Theme, Another, false);
            using var service = windows.Start(settings, asShell: false);
            service.Desktops = () => (shown, new[] { first, second });
            service.Screens = () => 1;
            service.ListPictures = _ => Three;
            service.CanRead = _ => true;
            service.SetOnScreens = p => windows.File = windows.Named = p[0];
            if (slideshow) settings.DesktopBackgroundType = RodaSettings.SlideshowType;
            else settings.WheelWallpaper = true;
            await service.SlidesChanging;
            string rodas = windows.Named;
            Assert.NotEqual(Mine, rodas);

            shown = second;
            windows.Named = theirs;
            service.CheckPicked();
            await service.ChangeSlides();
            Assert.Equal(slideshow, settings.DesktopBackgroundType == RodaSettings.SlideshowType);
            Assert.Equal(!slideshow, settings.WheelWallpaper);
            settings.DesktopBackgroundType = RodaSettings.WindowsBackground;
            settings.WheelWallpaper = false;
            service.CheckPicked();
            Assert.Equal(theirs, windows.Named);

            shown = first;
            windows.Named = rodas;
            service.CheckPicked();
            Assert.Equal(Mine, windows.Named);
            Assert.Null(settings.WallpaperBefore);
        }

        // With a picture for each screen Windows forgets the desktop's own and shows the other desktop's when it comes back
        [Fact]
        public async Task A_slideshow_with_a_picture_for_each_screen_is_set_again_when_its_desktop_comes_back_with_another_one_s_picture()
        {
            Guid first = Guid.NewGuid(), second = Guid.NewGuid(), shown = first;
            var windows = new FakeWindows { File = Mine, Named = Mine };
            var settings = new RodaSettings { WheelWallpaper = false, SlideshowFolder = "x" };
            using var service = windows.Start(settings, asShell: false);
            service.Desktops = () => (shown, new[] { first, second });
            service.Screens = () => 2;
            service.ListPictures = _ => Three;
            service.CanRead = _ => true;
            service.SetOnScreens = p => windows.Named = p[0];
            settings.DesktopBackgroundType = RodaSettings.SlideshowType;
            await service.SlidesChanging;

            shown = second;
            windows.Named = Another;
            service.CheckPicked();
            Assert.Equal(Another, windows.Named);
            shown = first;
            service.CheckPicked();
            Assert.Equal("a.jpg", windows.Named);
            Assert.Equal(RodaSettings.SlideshowType, settings.DesktopBackgroundType);

            windows.Named = Another;   // now it is a pick
            service.CheckPicked();
            Assert.Equal(RodaSettings.WindowsBackground, settings.DesktopBackgroundType);
        }

        [Fact]
        public void When_the_wheel_s_desktop_is_closed_the_wheel_goes_on_on_the_one_shown_and_keeps_that_one_s_picture()
        {
            Guid first = Guid.NewGuid(), second = Guid.NewGuid(), shown = first;
            var all = new List<Guid> { first, second };
            string theirs = typeof(Assert).Assembly.Location;
            var windows = new FakeWindows { File = Mine, Named = Mine };
            var settings = new RodaSettings { WheelWallpaper = false };
            settings.WheelPictures = DayCycle.WithChoice(null, settings.Theme, Another, false);
            using var service = windows.Start(settings, asShell: false);
            service.Desktops = () => (shown, all);
            settings.WheelWallpaper = true;

            shown = second;
            all.Remove(first);
            windows.Named = theirs;
            service.CheckPicked();
            Assert.Equal(Another, windows.Named);
            settings.WheelWallpaper = false;
            Assert.Equal(theirs, windows.Named);
        }

        // 1851C: pictures that differ per screen must not be lost when the slideshow (or the wheel) goes over them
        [Fact]
        public async Task Pictures_that_differ_per_screen_are_kept_beside_the_picture_before_and_put_back_screen_by_screen()
        {
            string screens = DayCycle.ScreensBeforeText("Span", new[] { ("m1", "a.jpg"), ("m2", "b.jpg") });
            var windows = new FakeWindows { File = Mine, Named = Mine, Screens = screens };
            var settings = new RodaSettings { WheelWallpaper = false, SlideshowFolder = "x" };
            using var service = windows.Start(settings, asShell: false);
            service.Screens = () => 2;
            service.ListPictures = _ => Three;
            service.CanRead = _ => true;
            service.SetOnScreens = p => windows.Named = p[0];

            settings.DesktopBackgroundType = RodaSettings.SlideshowType;
            await service.SlidesChanging;
            Assert.Equal(screens, settings.WallpaperBeforeScreens);
            Assert.Equal(Mine, DayCycle.ParseBefore(settings.WallpaperBefore).Path);   // a Roda from before reads the first picture as it always did

            settings.DesktopBackgroundType = RodaSettings.WindowsBackground;
            Assert.Equal(screens, windows.ScreensPut);
            Assert.Null(settings.WallpaperBeforeScreens);
        }

        [Fact]
        public void The_pictures_of_the_screens_are_read_back_as_they_were_kept()
        {
            var (position, screens) = DayCycle.ParseScreensBefore(DayCycle.ScreensBeforeText("Fill", new[] { ("m1", @"C:\Pictures\a.jpg"), ("m2", @"C:\Pictures\b.jpg") }));
            Assert.Equal("Fill", position);
            Assert.Equal(new[] { ("m1", @"C:\Pictures\a.jpg"), ("m2", @"C:\Pictures\b.jpg") }, screens);
            Assert.Empty(DayCycle.ParseScreensBefore(null).Screens);
        }

        // 1851C: one picture for each screen, kept by the screen's name
        [Fact]
        public void A_screen_has_a_picture_of_its_own_until_it_is_taken_off_and_the_others_keep_theirs()
        {
            const string One = @"\\?\DISPLAY#AAA#1", Two = @"\\?\DISPLAY#BBB#2";
            string text = ScreenPictureChoices.With(null, One, @"\\.\DISPLAY1", @"C:\Pictures\a b.jpg");
            text = ScreenPictureChoices.With(text, Two, @"\\.\DISPLAY2", @"C:\Pictures\c.jpg");
            Assert.Equal(@"C:\Pictures\a b.jpg", ScreenPictureChoices.Get(text, One.ToLowerInvariant(), @"\\.\DISPLAY1"));
            text = ScreenPictureChoices.With(text, One, @"\\.\DISPLAY1", @"C:\Pictures\d.jpg");
            Assert.Equal(@"C:\Pictures\d.jpg", ScreenPictureChoices.Get(text, One, @"\\.\DISPLAY1"));
            Assert.Equal(@"C:\Pictures\c.jpg", ScreenPictureChoices.Get(text, Two, @"\\.\DISPLAY3"));   // plugged in again
            text = ScreenPictureChoices.With(ScreenPictureChoices.With(text, One, @"\\.\DISPLAY1", null), Two, @"\\.\DISPLAY3", null);
            Assert.Null(text);
            Assert.Null(ScreenPictureChoices.Get("broken line", One, @"\\.\DISPLAY1"));
        }

        // Before 30 Dec 2026 the screen's name was kept, not its monitor's
        [Fact]
        public void A_picture_kept_by_the_screens_old_name_is_found_and_goes_when_another_is_picked()
        {
            string old = @"\\.\DISPLAY2|C:\Pictures\c.jpg";
            Assert.Equal(@"C:\Pictures\c.jpg", ScreenPictureChoices.Get(old, @"\\?\DISPLAY#BBB#2", @"\\.\DISPLAY2"));
            Assert.Equal(@"\\?\DISPLAY#BBB#2|C:\Pictures\d.jpg", ScreenPictureChoices.With(old, @"\\?\DISPLAY#BBB#2", @"\\.\DISPLAY2", @"C:\Pictures\d.jpg"));
        }

        // Windows may register the user's own picture under the name TranscodedWallpaper: it is kept like any other
        [Fact]
        public void A_picture_named_TranscodedWallpaper_is_kept_when_a_colour_takes_over_and_comes_back_when_it_goes()
        {
            string folder = Path.Combine(Path.GetTempPath(), "roda-transcoded-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                string picture = Path.Combine(folder, "TranscodedWallpaper");
                File.WriteAllText(picture, "");
                var windows = new FakeWindows { File = picture, Named = picture };
                var settings = new RodaSettings { WheelWallpaper = false };
                using var service = windows.Start(settings, asShell: false);

                settings.DesktopBackgroundType = RodaSettings.SolidColour;
                Assert.Equal(picture, DayCycle.ParseBefore(settings.WallpaperBefore).Path);
                settings.DesktopBackgroundType = RodaSettings.WindowsBackground;
                windows.Shows(picture);
            }
            finally
            {
                Directory.Delete(folder, recursive: true);
            }
        }

        // The slideshow ends in favour of the wheel, in either order, with the wheel's picture there or missing: a slide Roda set is never
        // taken for a pick in Windows, the owner's own picture stays kept, and the screen shows the wheel's picture or else the owner's.
        [Theory]
        [InlineData(false, false)]
        [InlineData(false, true)]
        [InlineData(true, false)]
        [InlineData(true, true)]
        public async Task Leaving_the_slideshow_for_the_wheel_keeps_the_own_picture_and_takes_no_slide_for_a_pick(bool wheelPicturesThere, bool wheelTickedFirst)
        {
            var windows = new FakeWindows { File = Mine, Named = Mine };
            var settings = new RodaSettings { WheelWallpaper = wheelTickedFirst, SlideshowFolder = "x" };
            settings.WheelPictures = DayCycle.WithChoice(null, settings.Theme, wheelPicturesThere ? Another : NoSuchPicture, false);
            using var service = windows.Start(settings, asShell: false);
            service.Screens = () => 1;
            service.ListPictures = _ => Three;
            service.CanRead = _ => true;
            service.SetOnScreens = p => windows.File = windows.Named = p[0];

            settings.DesktopBackgroundType = RodaSettings.SlideshowType;
            await service.SlidesChanging;
            service.CheckPicked();
            Assert.Equal(RodaSettings.SlideshowType, settings.DesktopBackgroundType);

            if (wheelTickedFirst) settings.DesktopBackgroundType = RodaSettings.WindowsBackground;
            else settings.PickWheel();
            service.CheckPicked();

            Assert.Equal(RodaSettings.WindowsBackground, settings.DesktopBackgroundType);
            Assert.True(settings.WheelWallpaper);
            Assert.Equal(wheelPicturesThere ? Another : Mine, windows.Named);
            Assert.Equal(Mine, DayCycle.ParseBefore(settings.WallpaperBefore).Path);
        }

        // The owner picks the very picture that was the wallpaper when the slideshow began: that is a pick once Windows has taken a slide,
        // for the slideshow and for a wheel ticked under it. While Windows takes no slide, the picture standing is still no pick.
        [Theory]
        [InlineData(false, true)]
        [InlineData(true, true)]
        [InlineData(false, false)]
        public async Task Picking_the_picture_the_slideshow_began_over_is_a_pick_once_a_slide_was_taken(bool wheelTicked, bool windowsTakesSlides)
        {
            var windows = new FakeWindows { File = Mine, Named = Mine };
            var settings = new RodaSettings { WheelWallpaper = wheelTicked, SlideshowFolder = "x" };
            settings.WheelPictures = DayCycle.WithChoice(null, settings.Theme, NoSuchPicture, false);
            using var service = windows.Start(settings, asShell: false);
            service.Screens = () => 1;
            service.ListPictures = _ => Three;
            service.CanRead = _ => true;
            service.SetOnScreens = p => { if (windowsTakesSlides) windows.File = windows.Named = p[0]; };

            settings.DesktopBackgroundType = RodaSettings.SlideshowType;
            await service.SlidesChanging;
            windows.File = windows.Named = Mine;
            service.CheckPicked();

            if (windowsTakesSlides)
            {
                Assert.Equal(RodaSettings.WindowsBackground, settings.DesktopBackgroundType);
                Assert.False(settings.WheelWallpaper);
                Assert.Null(settings.WallpaperBefore);
                Assert.Equal(Mine, windows.Named);
            }
            else
            {
                Assert.Equal(RodaSettings.SlideshowType, settings.DesktopBackgroundType);
            }
        }

        // A look at Windows' picture can come after the setting has changed and before the service has heard of it (settings are saved
        // first). That look ends the slideshow itself: it used to start the next one, and that one the next, until Roda fell over.
        [Fact]
        public async Task A_look_at_the_picture_while_the_slideshow_is_being_switched_off_ends_it()
        {
            var windows = new FakeWindows { File = Mine, Named = Mine };
            var settings = new RodaSettings { WheelWallpaper = true, SlideshowFolder = "x" };
            settings.WheelPictures = DayCycle.WithChoice(null, settings.Theme, NoSuchPicture, false);
            WheelWallpaperService service = null;
            settings.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(RodaSettings.DesktopBackgroundType) && settings.DesktopBackgroundType == RodaSettings.WindowsBackground)
                    service.CheckPicked();
            };
            using (service = windows.Start(settings, asShell: false))
            {
                service.Screens = () => 1;
                service.ListPictures = _ => Three;
                service.CanRead = _ => true;
                service.SetOnScreens = p => windows.File = windows.Named = p[0];
                settings.DesktopBackgroundType = RodaSettings.SlideshowType;
                await service.SlidesChanging;

                windows.File = windows.Named = Mine;
                service.CheckPicked();

                Assert.Equal(RodaSettings.WindowsBackground, settings.DesktopBackgroundType);
                Assert.False(settings.WheelWallpaper);
                Assert.Equal(Mine, windows.Named);
            }
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task A_picture_picked_in_Windows_ends_the_slideshow_and_stays(bool asShell)
        {
            var windows = new FakeWindows { File = Mine, Named = Mine };
            var settings = new RodaSettings { WheelWallpaper = false, SlideshowFolder = "x" };
            using var service = windows.Start(settings, asShell);
            service.Screens = () => 1;
            service.ListPictures = _ => Three;
            service.CanRead = _ => true;
            service.SetOnScreens = p => windows.Named = p[0];
            settings.DesktopBackgroundType = RodaSettings.SlideshowType;
            await service.SlidesChanging;

            windows.Named = Another;
            service.CheckPicked();
            Assert.Equal(RodaSettings.WindowsBackground, settings.DesktopBackgroundType);
            Assert.Equal(Another, windows.Named);
            service.CheckPicked();
            Assert.Null(settings.WallpaperBefore);
        }

        [Fact]
        public async Task As_the_shell_the_slideshow_hands_its_pictures_to_Roda_s_desktop_and_keeps_them_when_the_folder_is_gone()
        {
            var windows = new FakeWindows { File = Mine, Named = Mine };
            var settings = new RodaSettings { WheelWallpaper = true, SlideshowFolder = "x" };
            using var service = windows.Start(settings, asShell: true);
            int drawn = 0;
            service.DrawSlides = () => drawn++;
            service.Screens = () => 3;
            service.ListPictures = _ => Three;
            service.CanRead = p => p != "b.jpg";

            settings.DesktopBackgroundType = RodaSettings.SlideshowType;
            await service.SlidesChanging;
            Assert.Equal(new[] { "a.jpg", "c.jpg", "a.jpg" }, service.SlidePictures);
            Assert.Equal(1, drawn);

            service.ListPictures = _ => Array.Empty<string>();
            await service.ChangeSlides();
            service.CanRead = _ => false;
            service.ListPictures = _ => Three;
            await service.ChangeSlides();
            Assert.Equal(new[] { "a.jpg", "c.jpg", "a.jpg" }, service.SlidePictures);
            Assert.Equal(1, drawn);

            Assert.False(settings.WheelShows(asShell: true));   // the wheel is kept under it, and comes back
            settings.PickWheel();
            Assert.Equal(RodaSettings.WindowsBackground, settings.DesktopBackgroundType);
            Assert.True(settings.WheelShows(asShell: true));
        }

        // 1852A
        [Fact]
        public void A_desktop_has_a_wallpaper_of_its_own_until_it_is_taken_off_and_the_others_use_the_main_one()
        {
            Guid one = Guid.NewGuid(), two = Guid.NewGuid();
            var settings = new RodaSettings { DesktopBackgroundType = RodaSettings.SolidColour };
            Assert.Equal(RodaSettings.SolidColour, settings.BackgroundTypeOn(one));

            settings.DesktopWallpapers = DesktopWallpaperChoices.With(settings.DesktopWallpapers, one, new DesktopWallpaper(DesktopWallpaper.Picture, "x y|z.png"));
            settings.DesktopWallpapers = DesktopWallpaperChoices.With(settings.DesktopWallpapers, two, new DesktopWallpaper(DesktopWallpaper.Colour, "#112233"));
            Assert.Equal(new DesktopWallpaper(DesktopWallpaper.Picture, "x y|z.png"), settings.WallpaperOfDesktop(one));
            Assert.Equal(DesktopWallpaper.Colour, settings.BackgroundTypeOn(two));
            Assert.Equal(RodaSettings.SolidColour, settings.BackgroundTypeOn(Guid.NewGuid()));
            Assert.Equal(RodaSettings.SolidColour, settings.BackgroundTypeOn(null));

            settings.DesktopWallpapers = DesktopWallpaperChoices.With(settings.DesktopWallpapers, one, new DesktopWallpaper(DesktopWallpaper.Wheel));
            Assert.Equal(new DesktopWallpaper(DesktopWallpaper.Wheel), settings.WallpaperOfDesktop(one));
            settings.DesktopWallpapers = DesktopWallpaperChoices.With(settings.DesktopWallpapers, one, null);
            settings.DesktopWallpapers = DesktopWallpaperChoices.With(settings.DesktopWallpapers, two, null);
            Assert.Null(settings.DesktopWallpapers);
            Assert.Null(settings.WallpaperOfDesktop(one));
            Assert.Null(DesktopWallpaperChoices.Get(one + "|colour|grey", one));   // a damaged colour counts as none: drawing it would fail
        }

        [Fact]
        public async Task A_slideshow_of_one_desktop_runs_over_the_main_wallpaper_and_stops_when_another_desktop_is_shown()
        {
            var windows = new FakeWindows { File = Mine, Named = Mine };
            var settings = new RodaSettings { SlideshowFolder = "x" };
            using var service = windows.Start(settings, asShell: true);
            Guid slides = Guid.NewGuid();
            Guid? shown = slides;
            service.BackgroundType = () => settings.BackgroundTypeOn(shown);
            service.Screens = () => 1;
            service.ListPictures = _ => Three;
            service.CanRead = _ => true;
            service.DrawSlides = () => { };

            settings.DesktopWallpapers = DesktopWallpaperChoices.With(null, slides, new DesktopWallpaper(DesktopWallpaper.Slideshow));
            await service.SlidesChanging;
            Assert.Equal(new[] { "a.jpg" }, service.SlidePictures);

            shown = Guid.NewGuid();
            service.BackgroundChanged();
            Assert.Null(service.SlidePictures);
            Assert.Equal(RodaSettings.WindowsBackground, settings.DesktopBackgroundType);
        }
    }
}
