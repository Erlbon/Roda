using System;
using System.Collections.Generic;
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
            public bool Hidden;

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
    }
}
