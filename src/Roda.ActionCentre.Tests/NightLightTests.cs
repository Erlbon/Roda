using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace Roda.ActionCentre.Tests
{
    /// <summary>4273A: when it is warm, how warm, and above all that the screens come back to their own colours on every way out.</summary>
    public class NightLightTests : IDisposable
    {
        private const string Screen1 = @"\\.\DISPLAY1", Screen2 = @"\\.\DISPLAY2";

        private readonly string _folder = Path.Combine(Path.GetTempPath(), "roda-night-light-" + Guid.NewGuid().ToString("N"));
        private string Note => Path.Combine(_folder, "night-light-note.json");
        private DateTime _now = new DateTime(2026, 12, 24, 15, 0, 0);

        public void Dispose()
        {
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        // A calibrated screen's own ramp is a little under the plain one: "normal" is that, never the plain ramp.
        private static ushort[] Calibrated(double red = 0.976, double green = 0.98, double blue = 1.0)
        {
            double[] factor = { red, green, blue };
            var ramp = new ushort[NightLight.RampLength];
            for (int i = 0; i < ramp.Length; i++) ramp[i] = (ushort)Math.Round(i % 256 * 257 * factor[i / 256]);
            return ramp;
        }

        /// <summary>Screens that keep what they are given, and refuse a ramp Windows would refuse (a step under half of the plain one).</summary>
        private sealed class FakeScreens : IScreenColours
        {
            public List<ScreenColour> List = new List<ScreenColour> { new ScreenColour(Screen1, "Built-in screen", false) };
            public readonly Dictionary<string, ushort[]> Ramps = new Dictionary<string, ushort[]>();
            public readonly HashSet<string> Refusing = new HashSet<string>();
            public int Writes;

            public List<ScreenColour> Screens() => List == null ? null : new List<ScreenColour>(List);
            public ushort[] Read(string device) => Ramps.TryGetValue(device, out ushort[] ramp) ? (ushort[])ramp.Clone() : null;

            public bool Write(string device, ushort[] ramp)
            {
                if (Refusing.Contains(device)) return false;
                for (int i = 0; i < ramp.Length; i++)
                    if (ramp[i] < (i % 256 * 257 + 1) / 2) return false;
                Ramps[device] = (ushort[])ramp.Clone();
                Writes++;
                return true;
            }
        }

        private NightLightService Service(FakeScreens screens, string note = null)
        {
            var service = new NightLightService(screens, () => _now, note ?? Note, false);
            service.Configure(true, 55, 0, "");
            return service;
        }

        // ---- when ----

        [Fact]
        public void It_is_warm_in_Rodas_evening_and_night_and_at_the_hours_set()
        {
            DateTime At(int hour, int minute = 0) => new DateTime(2026, 12, 24, hour, minute, 0);
            Assert.False(NightLight.IsWarm(At(15, 59), null));
            Assert.True(NightLight.IsWarm(At(16), null));
            Assert.True(NightLight.IsWarm(At(22), null));
            Assert.True(NightLight.IsWarm(At(3, 59), null));
            Assert.False(NightLight.IsWarm(At(4), null));

            var evening = NightLight.ParseHours("20-6");   // over midnight
            Assert.False(NightLight.IsWarm(At(19, 59), evening));
            Assert.True(NightLight.IsWarm(At(20), evening));
            Assert.True(NightLight.IsWarm(At(5, 59), evening));
            Assert.False(NightLight.IsWarm(At(6), evening));

            Assert.True(NightLight.IsWarm(At(12), NightLight.ParseHours("8-8")));   // the same hour twice is all day
            Assert.Null(NightLight.NextChange(At(12), NightLight.ParseHours("8-8")));
            Assert.Equal(At(16), NightLight.NextChange(At(12), null));
            Assert.Equal(At(4).AddDays(1), NightLight.NextChange(At(17, 30), null));
            Assert.Null(NightLight.ParseHours("")); // Roda's own day
        }

        // ---- how warm ----

        [Fact]
        public void No_warmth_and_no_dimming_leave_the_screens_own_ramp_as_it_is()
        {
            ushort[] normal = Calibrated();
            Assert.Equal(normal, NightLight.Ramp(normal, NightLight.TintFor(0, 0)));
        }

        [Fact]
        public void The_ramp_never_goes_under_what_Windows_takes_whatever_the_sliders_and_the_screen_say()
        {
            var normals = new[] { Calibrated(1, 1, 1), Calibrated(), Calibrated(0.9, 0.9, 0.8) };
            var under = new List<string>();
            foreach (ushort[] normal in normals)
                for (int warmth = 0; warmth <= 100; warmth += 5)
                    for (int dim = 0; dim <= 100; dim += 5)
                        for (int nudge = 0; nudge <= 4; nudge++)
                        {
                            ushort[] ramp = NightLight.Ramp(normal, NightLight.TintFor(warmth, dim), nudge);
                            int low = Enumerable.Range(0, ramp.Length).FirstOrDefault(i => ramp[i] < (i % 256 * 257 + 1) / 2, -1);
                            if (low >= 0) under.Add($"warmth {warmth}, dim {dim}, nudge {nudge}: step {low} is {ramp[low]}");
                        }
            Assert.Empty(under);
        }

        [Fact]
        public void More_warmth_takes_more_blue_and_the_ends_stay_in_range()
        {
            ushort[] plain = Calibrated(1, 1, 1);
            ushort Blue(int warmth) => NightLight.Ramp(plain, NightLight.TintFor(warmth, 0))[2 * 256 + 255];
            Assert.True(Blue(100) < Blue(55) && Blue(55) < Blue(0));
            Assert.Equal(65535, (int)Blue(0));
            Assert.InRange((int)NightLight.Ramp(plain, Tint.None, 4)[255], 65531, 65535);
        }

        // ---- the engine: warm, and back ----

        [Fact]
        public void The_screen_is_warm_in_the_warm_hours_and_has_its_own_colours_back_after_them()
        {
            var screens = new FakeScreens();
            ushort[] normal = Calibrated();
            screens.Ramps[Screen1] = normal;
            using var service = Service(screens);

            service.Update();                       // 15:00: not warm
            Assert.Equal(normal, screens.Ramps[Screen1]);
            Assert.False(File.Exists(Note));

            _now = _now.AddHours(1);                // 16:00: Roda's evening
            service.Update();
            Assert.NotEqual(normal, screens.Ramps[Screen1]);
            Assert.True(File.Exists(Note));         // the note comes before the change, and stays while it is warm

            _now = new DateTime(2026, 12, 25, 4, 0, 0);   // 04:00: dawn
            service.Update();
            Assert.Equal(normal, screens.Ramps[Screen1]);   // its own ramp, not the plain one
            Assert.False(File.Exists(Note));
        }

        [Fact]
        public void A_screen_in_HDR_is_left_alone_and_the_one_beside_it_is_warmed()
        {
            var screens = new FakeScreens();
            screens.List.Add(new ScreenColour(Screen2, "Wall screen", true));
            screens.Ramps[Screen1] = Calibrated();
            screens.Ramps[Screen2] = Calibrated();
            _now = new DateTime(2026, 12, 24, 22, 0, 0);
            using var service = Service(screens);

            service.Update();
            Assert.NotEqual(Calibrated(), screens.Ramps[Screen1]);
            Assert.Equal(Calibrated(), screens.Ramps[Screen2]);
            Assert.Equal(1, screens.Writes);
        }

        [Fact]
        public void Colours_that_Windows_put_back_are_set_warm_again_and_a_display_change_sets_them_even_if_they_look_right()
        {
            var screens = new FakeScreens();
            screens.Ramps[Screen1] = Calibrated();
            _now = new DateTime(2026, 12, 24, 22, 0, 0);
            using var service = Service(screens);
            service.Update();
            ushort[] warm = screens.Ramps[Screen1];

            service.Update();
            Assert.Equal(1, screens.Writes);        // still as set: nothing is written again

            screens.Ramps[Screen1] = Calibrated();  // Windows resets them
            service.Update();
            Assert.Equal(warm, screens.Ramps[Screen1]);
            Assert.Equal(2, screens.Writes);

            service.Kick(TimeSpan.Zero);            // a display change: set again, with a hair of change in the ramp
            service.Update();
            Assert.Equal(3, screens.Writes);
            Assert.NotEqual(warm, screens.Ramps[Screen1]);
            Assert.True(NightLight.Same(warm, screens.Ramps[Screen1]));
        }

        [Fact]
        public void The_switch_going_off_puts_the_colours_back_at_once()
        {
            var screens = new FakeScreens();
            screens.Ramps[Screen1] = Calibrated();
            _now = new DateTime(2026, 12, 24, 22, 0, 0);
            using var service = Service(screens);
            service.Update();
            service.Configure(false, 55, 0, "");
            service.Update();
            Assert.Equal(Calibrated(), screens.Ramps[Screen1]);
            Assert.False(File.Exists(Note));
        }

        [Fact]
        public void A_slider_shows_its_effect_for_a_few_seconds_outside_the_warm_hours()
        {
            var screens = new FakeScreens();
            screens.Ramps[Screen1] = Calibrated();
            using var service = Service(screens);   // 15:00: not warm
            service.Preview();
            service.Update();
            Assert.NotEqual(Calibrated(), screens.Ramps[Screen1]);
            _now = _now.AddSeconds(9);
            service.Update();
            Assert.Equal(Calibrated(), screens.Ramps[Screen1]);
        }

        // ---- the way out: it must never leave the screens warm ----

        [Fact]
        public void Ending_Roda_while_warm_puts_the_colours_back_and_removes_the_note()
        {
            var screens = new FakeScreens();
            screens.Ramps[Screen1] = Calibrated();
            _now = new DateTime(2026, 12, 24, 22, 0, 0);
            var service = Service(screens);
            service.Update();
            Assert.NotEqual(Calibrated(), screens.Ramps[Screen1]);

            service.Dispose();

            Assert.Equal(Calibrated(), screens.Ramps[Screen1]);
            Assert.False(File.Exists(Note));
        }

        [Fact]
        public void An_old_copy_that_ends_after_the_new_one_started_leaves_the_new_ones_note_and_colours_alone()
        {
            var screens = new FakeScreens();
            screens.Ramps[Screen1] = Calibrated();
            _now = new DateTime(2026, 12, 24, 22, 0, 0);
            var old = Service(screens);
            old.Update();
            string newCopysNote = "[{\"Device\":\"" + Screen2.Replace("\\", "\\\\") + "\",\"Name\":\"Wall\",\"Normal\":\"x\"}]";
            File.WriteAllText(Note, newCopysNote);   // the restarted Roda has written its own note

            old.Dispose();

            Assert.Equal(Calibrated(), screens.Ramps[Screen1]);   // what the old copy held is back
            Assert.Equal(newCopysNote, File.ReadAllText(Note));   // and the new copy's note is still there

            var idle = Service(screens);   // an old copy that held nothing does not touch the note either
            idle.Dispose();
            Assert.Equal(newCopysNote, File.ReadAllText(Note));
        }

        [Fact]
        public void A_monitor_plugged_in_while_warm_that_shows_Rodas_warm_ramp_does_not_make_that_its_normal()
        {
            var screens = new FakeScreens();
            screens.Ramps[Screen1] = Calibrated();
            _now = new DateTime(2026, 12, 24, 22, 0, 0);
            using var service = Service(screens);
            service.Update();                                    // warm: Calibrated() is the normal one

            screens.List = new List<ScreenColour> { new ScreenColour(Screen1, "Another monitor", false) };   // the ramp stays on the connection
            service.Update();
            service.Configure(false, 55, 0, "");
            service.Update();

            Assert.Equal(Calibrated(), screens.Ramps[Screen1]);   // not the warm ramp taken for the monitor's own
        }

        [Fact]
        public void After_a_crash_the_note_puts_the_colours_back_even_in_a_Roda_that_knows_nothing()
        {
            var screens = new FakeScreens();
            screens.Ramps[Screen1] = Calibrated();
            _now = new DateTime(2026, 12, 24, 22, 0, 0);
            Service(screens).Update();                         // warm, and then Roda is killed: no Dispose
            Assert.NotEqual(Calibrated(), screens.Ramps[Screen1]);

            Assert.True(NightLightService.PutBack(screens, Note));   // the next start, or the watchdog

            Assert.Equal(Calibrated(), screens.Ramps[Screen1]);
            Assert.False(File.Exists(Note));
            Assert.False(NightLightService.PutBack(screens, Note));  // nothing noted: nothing to do
        }

        [Fact]
        public void A_note_left_by_an_earlier_Roda_is_cleared_before_the_screen_is_warmed_again()
        {
            var screens = new FakeScreens();
            screens.Ramps[Screen1] = Calibrated();
            _now = new DateTime(2026, 12, 24, 22, 0, 0);
            Service(screens).Update();                          // warm, then Roda is killed: the note is left
            ushort[] warm = screens.Ramps[Screen1];

            List<ScreenColour> list = screens.List;
            screens.List = null;                                // the next Roda cannot learn at first which screens there are
            using var next = Service(screens);
            next.Update();
            Assert.Equal(warm, screens.Ramps[Screen1]);

            screens.List = list;
            next.Update();                                      // the note is put back first, then the screen is warmed from its own colours
            next.Configure(false, 55, 0, "");
            next.Update();
            Assert.Equal(Calibrated(), screens.Ramps[Screen1]);   // not the earlier warm ramp taken for the screen's own
            Assert.False(File.Exists(Note));
        }

        [Fact]
        public void With_no_note_written_nothing_is_changed()
        {
            string blocker = Path.Combine(_folder, "a-file");
            Directory.CreateDirectory(_folder);
            File.WriteAllText(blocker, "");
            var screens = new FakeScreens();
            screens.Ramps[Screen1] = Calibrated();
            _now = new DateTime(2026, 12, 24, 22, 0, 0);
            using var service = Service(screens, Path.Combine(blocker, "note.json"));   // a folder cannot be made under a file

            service.Update();

            Assert.Equal(0, screens.Writes);
            Assert.Contains("Built-in screen", service.NotTaken);
        }

        [Fact]
        public void A_screen_that_is_another_monitor_by_the_next_start_gets_nothing_put_on_it()
        {
            var screens = new FakeScreens();
            screens.Ramps[Screen1] = Calibrated();
            _now = new DateTime(2026, 12, 24, 22, 0, 0);
            Service(screens).Update();                         // warm, then Roda is killed

            screens.List = new List<ScreenColour> { new ScreenColour(Screen1, "Another monitor", false) };
            screens.Ramps[Screen1] = Calibrated(0.8, 0.8, 0.8);
            int writes = screens.Writes;
            NightLightService.PutBack(screens, Note);

            Assert.Equal(writes, screens.Writes);
            Assert.False(File.Exists(Note));
        }

        [Fact]
        public void A_screen_that_refuses_its_colours_back_stays_in_the_note_until_it_takes_them()
        {
            var screens = new FakeScreens();
            screens.Ramps[Screen1] = Calibrated();
            _now = new DateTime(2026, 12, 24, 22, 0, 0);
            var service = Service(screens);
            service.Update();
            screens.Refusing.Add(Screen1);

            service.Dispose();
            Assert.NotEqual(Calibrated(), screens.Ramps[Screen1]);
            Assert.True(File.Exists(Note));

            screens.Refusing.Clear();
            NightLightService.PutBack(screens, Note);
            Assert.Equal(Calibrated(), screens.Ramps[Screen1]);
            Assert.False(File.Exists(Note));
        }

        [Fact]
        public void A_screens_own_ramp_that_is_under_what_Windows_takes_comes_back_as_near_as_Windows_allows()
        {
            var screens = new FakeScreens();
            ushort[] strong = Calibrated(1, 1, 0.4);   // Windows would refuse this one if it were set
            screens.Ramps[Screen1] = strong;
            _now = new DateTime(2026, 12, 24, 22, 0, 0);
            var service = Service(screens);
            service.Update();

            service.Dispose();

            Assert.Equal(NightLight.Ramp(strong, Tint.None), screens.Ramps[Screen1]);   // not left warm
            Assert.False(File.Exists(Note));
        }

        [Fact]
        public void Windows_not_saying_which_screens_there_are_changes_nothing()
        {
            var screens = new FakeScreens();
            screens.Ramps[Screen1] = Calibrated();
            _now = new DateTime(2026, 12, 24, 22, 0, 0);
            using var service = Service(screens);
            service.Update();
            ushort[] warm = screens.Ramps[Screen1];

            screens.List = null;                                 // a display change in progress
            service.Configure(false, 55, 0, "");
            service.Update();
            Assert.Equal(warm, screens.Ramps[Screen1]);          // not read as "no screens": it is tried again
            Assert.True(File.Exists(Note));

            screens.List = new List<ScreenColour> { new ScreenColour(Screen1, "Built-in screen", false) };
            service.Update();
            Assert.Equal(Calibrated(), screens.Ramps[Screen1]);
            Assert.False(File.Exists(Note));
        }
    }
}
