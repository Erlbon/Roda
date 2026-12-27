using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Roda.ActionCentre.Tests
{
    /// <summary>4276A and 4316A, on made-up screens: where a screen can stand, and above all that a change comes back when nobody keeps it.</summary>
    public class ScreensTests : IDisposable
    {
        private readonly string _folder = Directory.CreateTempSubdirectory("roda-screens-").FullName;
        private string[] Notes => Directory.GetFiles(_folder);

        public void Dispose() => Directory.Delete(_folder, true);

        private static ScreenState Screen(string id, int x, int y, int width = 1920, int height = 1080, int scale = 100, bool? hdr = null) => new ScreenState(id, id, x, y, width, height, 60, scale, hdr);

        private static (int, int) At(List<ScreenState> screens, string id) => screens.Where(s => s.Id == id).Select(s => (s.X, s.Y)).Single();

        /// <summary>Screens that take what they are given. Windows' saved places are apart from what shows, as in Windows; scale and HDR are saved at once.</summary>
        private sealed class FakeScreens : IScreenControl
        {
            public List<ScreenState> Now, Saved;
            public int Error;
            public bool RefusesScale;
            public bool Refuses;   // the places, for good, and not because of a lock screen
            public bool NothingSaved;   // Windows has no saved places for the screens that are left
            public bool RefusesLight;
            public bool Silent;   // Windows does not say how the screens stand, until its saved setup is on
            public int Denied;   // so many ways back find that Windows lets nothing be changed
            public Action<string> OnGuard = _ => { };
            public Action OnWayBack = () => { };

            public FakeScreens(params ScreenState[] screens) { Now = screens.ToList(); Saved = screens.ToList(); }

            // of a screen that is off, Windows tells neither place nor scale nor HDR
            public List<LiveScreen> Read() => Silent ? null : Now.Select(s => new LiveScreen(s.Off ? s with { X = 0, Y = 0, Scale = 0, Hdr = null } : s, new List<ScreenMode>(), new List<int>())).ToList();

            public int Place(IReadOnlyList<ScreenState> screens)
            {
                if (Refuses) return 87;
                if (Denied > 0)
                {
                    Denied--;
                    return ScreenChange.AccessDenied;
                }
                if (ScreenSets.Missing(screens, Now).Count > 0 || ScreenSets.Unknown(screens, Now).Count > 0 || screens.All(s => s.Off)) return 31;
                if (Error == 0) Take(screens);
                return Error;
            }

            public int LightAll()
            {
                if (RefusesLight) return 87;
                Now = Now.Select(s => s with { Off = false }).ToList();
                return 0;
            }

            public int PlaceSaved()
            {
                OnWayBack();
                if (Refuses || NothingSaved) return 87;
                if (Denied > 0) return ScreenChange.AccessDenied;
                Take(Saved);
                Silent = false;
                return 0;
            }

            public int Save() { Saved = Now.ToList(); return 0; }
            public int SetScale(string id, int percent) => RefusesScale ? 87 : Change(id, s => s with { Scale = percent });
            public int SetHdr(string id, bool on) => Change(id, s => s with { Hdr = on });
            public ScreenState this[string id] => Now.Single(s => s.Id == id);

            private void Take(IReadOnlyList<ScreenState> places) =>
                Now = Now.Select(s => places.FirstOrDefault(p => p.Id == s.Id) is { } p ? p with { Scale = s.Scale, Hdr = s.Hdr } : s).ToList();

            private int Change(string id, Func<ScreenState, ScreenState> to)
            {
                Assert.False(this[id].Off);   // Windows has no scale and no HDR for a screen that is off
                Now = Now.Select(s => s.Id == id ? to(s) : s).ToList();
                return 0;
            }
        }

        private void Start(FakeScreens screens) => ScreenChange.PutBackAtStart(screens, _folder, _ => throw new InvalidOperationException("no second copy is needed"));

        private ScreenChange Change(FakeScreens screens, double seconds = 60) =>
            new ScreenChange(screens, _folder, note => { screens.OnGuard(note); return true; }, TimeSpan.FromSeconds(seconds));

        private static readonly ScreenState Left = Screen("left", 0, 0, 2560, 1440, 125, false), Right = Screen("right", 2560, 0);
        private static readonly List<ScreenState> Wanted = new List<ScreenState> { Left with { Width = 1920, Height = 1080, Scale = 100, Hdr = true }, Right with { X = 1920 } };

        // ---- the way back ----

        [Fact]
        public void A_change_nobody_keeps_goes_back_by_itself()
        {
            var screens = new FakeScreens(Left, Right);
            ScreenChange change = Change(screens, 0.2);
            using var up = new ManualResetEventSlim();
            WayBack back = WayBack.Nothing;
            change.TimeUp += b => { back = b; up.Set(); };

            Assert.Equal("", change.Try(Wanted));
            Assert.Equal(Wanted, screens.Now);
            Assert.Equal(new[] { Left, Right }, screens.Saved);   // until it is kept, a restart brings the old places back

            Assert.True(up.Wait(TimeSpan.FromSeconds(10)));
            Assert.Equal(WayBack.Back, back);
            Assert.Equal(new[] { Left, Right }, screens.Now);
            Assert.False(change.Waiting);
            Assert.Empty(Notes);
        }

        [Fact]
        public void A_kept_change_is_saved_and_stays_and_the_next_one_goes_back_to_it()
        {
            var screens = new FakeScreens(Left, Right);
            ScreenChange change = Change(screens);
            change.Try(Wanted);
            Assert.Equal("", change.Keep());
            Assert.Equal(WayBack.Nothing, change.GoBack());
            Assert.Equal(Wanted, screens.Now);
            Assert.Equal(Wanted.Select(s => s.X), screens.Saved.Select(s => s.X));

            change.Try(new List<ScreenState> { Left, Right });
            Assert.Equal(WayBack.Back, change.GoBack());
            Assert.Equal(Wanted, screens.Now);
        }

        [Fact]
        public void What_Windows_does_not_take_is_said_and_the_rest_still_goes_back()
        {
            var screens = new FakeScreens(Left, Right) { Error = 87 };
            ScreenChange change = Change(screens);
            Assert.Contains("87", change.Try(Wanted));
            Assert.False(change.Waiting);
            Assert.Equal(new[] { Left, Right }, screens.Now);
            Assert.Empty(Notes);

            screens.Error = 0;
            screens.RefusesScale = true;
            Assert.Contains("100 %", change.Try(Wanted));
            Assert.True(change.Waiting);
            Assert.Equal(125, screens.Now[0].Scale);
            Assert.Equal(WayBack.Back, change.GoBack());
            Assert.Equal(new[] { Left, Right }, screens.Now);
        }

        [Fact]
        public void With_a_screen_pulled_out_meanwhile_the_others_go_back()
        {
            var screens = new FakeScreens(Left, Right);
            ScreenChange change = Change(screens);
            change.Try(Wanted);
            screens.Now.RemoveAt(1);
            Assert.Equal(WayBack.Partly, change.GoBack());   // not all is as it was, and the window says so
            Assert.Equal(new[] { Left }, screens.Now);
        }

        [Fact]
        public void When_Windows_has_saved_other_places_the_ones_from_before_come_back()
        {
            var screens = new FakeScreens(Left, Right) { Saved = { [1] = Right with { X = -1920 } } };
            ScreenChange change = Change(screens);
            change.Try(Wanted);
            Assert.Equal(WayBack.Back, change.GoBack());
            Assert.Equal(new[] { Left, Right }, screens.Now);
        }

        [Fact]
        public void A_way_back_that_Windows_denies_is_tried_until_it_works()
        {
            var screens = new FakeScreens(Left, Right);
            ScreenChange change = Change(screens);
            using var up = new ManualResetEventSlim();
            change.TimeUp += b => { if (b != WayBack.NotYet) up.Set(); };
            change.Try(Wanted);
            screens.Denied = 2;
            Assert.Equal(WayBack.NotYet, change.GoBack());
            Assert.True(change.Waiting);
            Assert.Single(Notes);
            Assert.NotEqual("", change.Keep());   // the time is over
            Assert.True(up.Wait(TimeSpan.FromSeconds(10)));
            Assert.Equal(new[] { Left, Right }, screens.Now);
            Assert.Empty(Notes);

            string note = null;
            screens.OnGuard = n => note = n;
            Change(screens).Try(Wanted);
            screens.Denied = 1;
            ScreenChange.Guard(screens, note, _ => true, TimeSpan.FromMinutes(1));
            Assert.Equal(new[] { Left, Right }, screens.Now);
            Assert.Empty(Notes);
        }

        [Fact]
        public void A_way_back_that_Windows_refuses_is_given_up_after_a_while_and_scale_and_HDR_go_back_all_the_same()
        {
            var screens = new FakeScreens(Left, Right);
            ScreenChange change = Change(screens);
            change.Try(Wanted);
            screens.Refuses = true;
            Assert.Equal(WayBack.NotYet, change.GoBack());
            Assert.Equal((125, false), (screens.Now[0].Scale, screens.Now[0].Hdr));

            for (int tries = 1; tries < ScreenChange.MostRefusals; tries++) change.GoBack();   // the change's own clock may take some of them
            Assert.False(change.Waiting);   // the window can be closed
            Assert.Empty(Notes);            // and the second copy ends
        }

        [Fact]
        public void A_copy_that_dies_on_the_way_back_leaves_the_note_and_the_next_start_puts_all_of_it_back()
        {
            var screens = new FakeScreens(Left, Right);
            string note = null;
            screens.OnGuard = n => note = n;
            Change(screens).Try(Wanted);
            screens.OnWayBack = () => throw new InvalidOperationException("signed out");
            Assert.Throws<InvalidOperationException>(() => ScreenChange.Guard(screens, note, _ => true, TimeSpan.FromMinutes(1)));
            Assert.Single(Notes);

            screens.OnWayBack = () => { };
            Start(screens);
            Assert.Equal(new[] { Left, Right }, screens.Now);
            Assert.Empty(Notes);
        }

        [Fact]
        public void An_old_note_does_not_undo_what_was_set_later_and_a_note_with_a_living_second_copy_is_left_to_it()
        {
            var screens = new FakeScreens(Left, Right);
            string note = null;
            screens.OnGuard = n => note = n;
            Change(screens).Try(Wanted);
            ScreenChange.Guard(screens, note, _ =>
            {
                Start(screens);
                Assert.Equal(Wanted, screens.Now);
                return true;
            }, TimeSpan.FromMinutes(1));
            Assert.Equal(new[] { Left, Right }, screens.Now);

            Change(screens).Try(Wanted);
            ScreenState later = Wanted[0] with { Width = 1280, Height = 720, Scale = 150 };
            screens.Now[0] = later;
            Start(screens);
            Assert.Equal(later with { Hdr = false }, screens.Now[0]);   // HDR was still as tried
            Assert.Empty(Notes);
        }

        [Fact]
        public void Keep_and_the_way_back_never_both_happen()
        {
            var screens = new FakeScreens(Left, Right);
            string note = null;
            screens.OnGuard = n => note = n;
            ScreenChange roda = Change(screens);
            roda.Try(Wanted);
            Task<string> keep = null;
            screens.OnWayBack = () =>
            {
                keep = Task.Run(roda.Keep);
                Assert.False(keep.Wait(300));   // the second copy has the note
            };
            ScreenChange.Guard(screens, note, _ => true, TimeSpan.FromMinutes(1));
            Assert.NotEqual("", keep.Result);
            Assert.Equal(new[] { Left, Right }, screens.Now);

            screens.OnWayBack = () => { };
            ScreenChange change = Change(screens, 0.5);
            using var up = new ManualResetEventSlim();
            change.TimeUp += b => { if (b == WayBack.Back) up.Set(); };
            change.Try(Wanted);
            using (new FileStream(note, FileMode.Open, FileAccess.Read, FileShare.Read)) Assert.NotEqual("", change.Keep());   // the note cannot be deleted
            Assert.True(up.Wait(TimeSpan.FromSeconds(10)));
            Assert.Equal(new[] { Left, Right }, screens.Now);
        }

        [Fact]
        public void Nothing_is_changed_when_the_second_copy_of_Roda_does_not_start()
        {
            var screens = new FakeScreens(Left, Right);
            var change = new ScreenChange(screens, _folder, _ => false, TimeSpan.FromSeconds(60));
            Assert.NotEqual("", change.Try(Wanted));
            Assert.False(change.Waiting);
            Assert.Equal(new[] { Left, Right }, screens.Now);
        }

        [Fact]
        public void The_second_copy_puts_the_screens_back_when_Roda_is_gone_or_stands_still()
        {
            foreach (bool gone in new[] { true, false })
            {
                var screens = new FakeScreens(Left, Right);
                string note = null;
                screens.OnGuard = n => note = n;
                ScreenChange roda = Change(screens);
                roda.Try(Wanted);

                ScreenChange.Guard(screens, note, wait => { Thread.Sleep(1); return gone; }, gone ? TimeSpan.FromMinutes(1) : TimeSpan.FromMilliseconds(50));
                Assert.Equal(new[] { Left, Right }, screens.Now);
                Assert.NotEqual("", roda.Keep());   // a Roda that wakes up again must not say that the change is kept
            }
        }

        [Fact]
        public void The_second_copy_leaves_a_kept_change_and_a_later_change_alone()
        {
            var screens = new FakeScreens(Left, Right);
            var notes = new List<string>();
            screens.OnGuard = notes.Add;
            ScreenChange roda = Change(screens);
            roda.Try(Wanted);
            roda.Keep();
            ScreenChange.Guard(screens, notes[0], _ => true, TimeSpan.FromMinutes(1));
            Assert.Equal(Wanted, screens.Now);

            roda.Try(new List<ScreenState> { Left, Right });
            ScreenChange.Guard(screens, notes[0], _ => true, TimeSpan.FromMinutes(1));
            Assert.Equal(new[] { Left, Right }, screens.Now);
            Assert.True(roda.Waiting);
        }

        // ---- a screen off or on (4316A) ----

        /// <summary>The main screen off, and the other one main in its place.</summary>
        private static List<ScreenState> LeftOff => ScreenLayout.Switch(new List<ScreenState> { Left, Right }, "left", false);

        [Theory]
        [InlineData("the time runs out")]
        [InlineData("Roda is gone")]
        [InlineData("every copy is gone")]
        public void A_screen_that_was_switched_off_comes_back_on_by_itself(string how)
        {
            var screens = new FakeScreens(Left, Right);
            string note = null;
            screens.OnGuard = n => note = n;
            ScreenChange change = Change(screens, how == "the time runs out" ? 0.2 : 60);
            using var up = new ManualResetEventSlim();
            change.TimeUp += _ => up.Set();
            Assert.Equal("", change.Try(LeftOff));
            Assert.True(screens["left"].Off);
            Assert.True(screens["right"].IsMain);

            if (how == "the time runs out") Assert.True(up.Wait(TimeSpan.FromSeconds(10)));
            else if (how == "Roda is gone") ScreenChange.Guard(screens, note, _ => true, TimeSpan.FromMinutes(1));
            else Start(screens);
            Assert.Equal(new[] { Left, Right }, screens.Now);
            Assert.Empty(Notes);
        }

        [Theory]
        [InlineData(true, false)]    // Windows has nothing saved for the one that is left: Roda places it
        [InlineData(true, true)]     // and refuses that too: all that is connected comes on
        [InlineData(false, false)]
        public void When_the_only_screen_that_is_on_is_pulled_out_the_dark_one_comes_on(bool nothingSaved, bool refusesPlace)
        {
            foreach (bool atStart in new[] { false, true })
            {
                var screens = new FakeScreens(Left, Right);
                ScreenChange change = Change(screens);
                change.Try(LeftOff);
                screens.Now.RemoveAll(s => s.Id == "right");
                (screens.NothingSaved, screens.Error) = (nothingSaved, refusesPlace ? 87 : 0);
                if (atStart) Start(screens);
                else change.GoBack();
                Assert.False(screens["left"].Off);
                if (!refusesPlace) Assert.Equal(Left, screens["left"]);
                foreach (string note in Notes) File.Delete(note);
            }
        }

        [Fact]
        public void As_long_as_every_screen_is_dark_the_way_back_is_never_given_up()
        {
            var screens = new FakeScreens(Left, Right);
            ScreenChange change = Change(screens);
            change.Try(LeftOff);
            screens.Now.RemoveAll(s => s.Id == "right");
            screens.Refuses = screens.RefusesLight = true;
            for (int tries = 0; tries < ScreenChange.MostRefusals + 5; tries++) Assert.Equal(WayBack.NotYet, change.GoBack());
            Assert.Single(Notes);

            screens.Refuses = false;
            change.GoBack();
            Assert.Equal(new[] { Left }, screens.Now);
        }

        [Fact]
        public void When_Windows_does_not_say_how_the_screens_stand_its_saved_setup_is_asked_for()
        {
            var screens = new FakeScreens(Left, Right);
            ScreenChange change = Change(screens);
            change.Try(LeftOff);
            screens.Silent = true;
            Assert.Equal(WayBack.Back, change.GoBack());
            Assert.Equal(new[] { Left, Right }, screens.Now);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void When_the_next_start_finds_it_dark_and_cannot_light_it_a_second_copy_goes_on_trying(bool silent)
        {
            var screens = new FakeScreens(Left, Right);
            Change(screens).Try(LeftOff);
            screens.Now.RemoveAll(s => s.Id == "right");
            screens.Refuses = screens.RefusesLight = true;
            screens.Silent = silent;
            string handedOver = null;
            ScreenChange.PutBackAtStart(screens, _folder, note => { handedOver = note; return true; });
            Assert.Equal(Notes.Single(), handedOver);

            screens.Refuses = false;
            ScreenChange.Guard(screens, handedOver, _ => true, TimeSpan.FromMinutes(1));
            Assert.Equal(new[] { Left }, screens.Now);
            Assert.Empty(Notes);
        }

        [Fact]
        public void One_click_changes_between_two_kept_sets()
        {
            var screens = new FakeScreens(Left, Right);
            ScreenChange change = Change(screens);
            List<ScreenState> desk = new() { Left, Right with { Off = true } }, tv = ScreenSets.Read(ScreenSets.Text(new() { ["TV"] = LeftOff }))["TV"];
            foreach (List<ScreenState> set in new[] { tv, desk, tv })
            {
                Assert.Equal("", change.Try(set));
                Assert.Equal("", change.Keep());
                Assert.True(ScreenSets.SameSetup(set, screens.Now));
                Assert.True(ScreenSets.SameSetup(set, screens.Saved));   // a restart keeps it
            }
            Assert.Equal(125, screens["left"].Scale);
        }

        [Fact]
        public void Nothing_is_changed_when_the_screens_of_a_set_are_not_there_or_none_of_them_is_on()
        {
            ScreenState third = Screen("third", 4480, 0);
            foreach (List<ScreenState> set in new[] { new List<ScreenState> { Left, Right, third }, new List<ScreenState> { third }, new List<ScreenState> { Right }, new List<ScreenState> { Left with { Off = true }, Right with { Off = true } } })
            {
                var screens = new FakeScreens(Left, Right);
                ScreenChange change = Change(screens);
                Assert.NotEqual("", change.Try(set));
                Assert.False(change.Waiting);
                Assert.Equal(new[] { Left, Right }, screens.Now);
                Assert.Empty(Notes);
            }
        }

        [Fact]
        public void A_set_from_before_screens_could_be_off_means_what_it_meant()
        {
            const string old = "{'Desk':[{'Id':'left','Name':'left','X':0,'Y':0,'Width':2560,'Height':1440,'Hz':60,'Scale':125,'Hdr':false}]}";
            List<ScreenState> desk = ScreenSets.Read(old.Replace((char)39, (char)34))["Desk"];
            Assert.True(ScreenSets.SameSetup(new[] { Left }, desk));

            var screens = new FakeScreens(Left, Right);
            Assert.NotEqual("", Change(screens).Try(desk));   // it says nothing of the other screen in use, so that one is not switched off
            Assert.Equal(new[] { Left, Right }, screens.Now);
        }

        [Fact]
        public void A_screen_a_set_has_off_can_be_gone_and_on_another_cable_it_is_not_switched_off_unasked()
        {
            var alone = new FakeScreens(Right with { X = 0 });
            Assert.True(ScreenSets.SameSetup(LeftOff, alone.Now));   // in use already

            var moved = new FakeScreens(Left with { Id = "left on another cable" }, Right);   // one with no serial number
            Assert.NotEqual("", Change(moved).Try(LeftOff));
            Assert.DoesNotContain(moved.Now, s => s.Off);
        }

        [Fact]
        public void The_others_close_up_round_a_screen_that_goes_off_and_the_last_one_stays_on()
        {
            var screens = new List<ScreenState> { Screen("a", -1920, 0), Screen("main", 0, 0), Screen("c", 1920, 0) };
            List<ScreenState> after = ScreenLayout.Switch(screens, "main", false);
            Assert.True(after[0].IsMain);
            Assert.Equal((1920, 0), At(after, "c"));
            Assert.NotEqual((1920, 0), At(after, "main"));   // drawn where there is room

            after = ScreenLayout.Switch(after, "c", false);
            Assert.False(ScreenLayout.Switch(after, "a", false)[0].Off);

            List<ScreenState> on = ScreenLayout.Switch(ScreenLayout.Switch(screens, "c", false), "c", true);
            Assert.Equal(screens, on);
        }

        [Fact]
        public void Windows_is_asked_for_the_screens_that_are_to_be_on_and_no_other()
        {
            DisplayConfig.PATH Way(uint source, uint target, uint sourceMode = uint.MaxValue, uint targetMode = uint.MaxValue) => new DisplayConfig.PATH
            {
                source = new DisplayConfig.SOURCE { id = source, modeIndex = sourceMode },
                target = new DisplayConfig.TARGET { id = target, modeIndex = targetMode, rotation = 1, available = 1 },
                flags = sourceMode == uint.MaxValue ? 0u : 1u,
            };
            // left and right are on, tv is connected and off
            DisplayConfig.PATH left = Way(0, 10, 1, 0), right = Way(1, 11, 3, 2);
            var modes = new DisplayConfig.MODE[4];
            for (uint i = 0; i < 4; i++) modes[i] = new DisplayConfig.MODE { infoType = i % 2 == 0 ? 2u : 1u, id = i, width = 1920, height = 1080 };
            var seen = new WindowsScreens.Seen(new[] { left, right }, modes,
                new List<WindowsScreens.Picture> { new("left", "left", "1", new List<int> { 0 }), new("right", "right", "2", new List<int> { 1 }) },
                new List<WindowsScreens.Idle> { new("tv", "tv", Way(0, 12)) },
                new[] { left, right, Way(0, 12), Way(1, 12), Way(2, 12) });
            ScreenState Of(string id, int x, bool off = false, int turn = 0) => Screen(id, x, 0) with { Off = off, Turn = turn };

            var asked = WindowsScreens.Build(seen, new[] { Of("left", 0, true), Of("right", 0), Of("tv", 1920, turn: 2) }, _ => 60).Value;
            Assert.Equal(new uint[] { 11, 12 }, asked.Paths.Select(p => p.target.id));
            Assert.Equal(new uint[] { 1, 0 }, asked.Paths.Select(p => p.source.id));   // each with a picture of its own
            Assert.All(asked.Paths, p => Assert.Equal(1u, p.flags));
            Assert.Equal((0, 1920), (asked.Modes[asked.Paths[0].source.modeIndex].x, asked.Modes[asked.Paths[1].source.modeIndex].x));
            Assert.Equal(2u, asked.Modes[asked.Paths[0].target.modeIndex].id);   // its timing is left as it is
            Assert.Equal((uint.MaxValue, 2u), (asked.Paths[1].target.modeIndex, asked.Paths[1].target.rotation));
            Assert.Equal(3, asked.Modes.Length);

            Assert.Equal(2u, WindowsScreens.Build(seen, new[] { Of("left", 0), Of("right", 1920), Of("tv", 3840) }, _ => 60).Value.Paths[2].source.id);
            Assert.Null(WindowsScreens.Build(seen, new[] { Of("left", 0, true), Of("right", 0, true) }, _ => 60));   // never none
            Assert.Null(WindowsScreens.Build(seen, new[] { Of("left", 0) }, _ => 60));
            Assert.Null(WindowsScreens.Build(seen, new[] { Of("left", 0), Of("right", 1920), Of("gone", 3840) }, _ => 60));
        }

        // ---- where a screen can stand ----

        [Theory]
        [InlineData(3000, 40, 1920, 0)]        // apart, and nearly in line: beside, in line
        [InlineData(1500, 300, 1920, 300)]     // over it: out at the nearest side, as far down as it was dropped
        [InlineData(-2500, 0, -1920, 0)]
        [InlineData(400, -900, 400, -1080)]
        public void A_dropped_screen_ends_edge_to_edge(int x, int y, int atX, int atY)
        {
            var screens = new List<ScreenState> { Screen("a", 0, 0), Screen("b", 1920, 0) };
            Assert.Equal((atX, atY), At(ScreenLayout.Drop(screens, "b", x, y, 60), "b"));
        }

        [Fact]
        public void The_others_close_up_when_the_middle_one_is_dragged_away_and_the_main_screen_stays_at_zero()
        {
            var screens = new List<ScreenState> { Screen("a", -1920, 0), Screen("main", 0, 0), Screen("c", 1920, 0) };
            List<ScreenState> after = ScreenLayout.Drop(screens, "main", 5000, 0, 60);
            Assert.Equal(new[] { "a", "main", "c" }, after.Select(s => s.Id));
            Assert.Equal((0, 0), At(after, "main"));
            Assert.Equal((-3840, 0), At(after, "a"));
            Assert.Equal((-1920, 0), At(after, "c"));
        }

        [Fact]
        public void The_neighbour_follows_the_edge_of_a_screen_that_grows_or_shrinks()
        {
            var screens = new List<ScreenState> { Screen("a", 0, 0), Screen("b", 1920, 0) };
            List<ScreenState> grown = ScreenLayout.Resize(screens, "a", new ScreenMode(3840, 2160, 60));
            Assert.Equal((3840, 0), At(grown, "b"));
            Assert.Equal((1280, 0), At(ScreenLayout.Resize(grown, "a", new ScreenMode(1280, 720, 60)), "b"));
        }

        [Fact]
        public void The_arrow_keys_slide_a_screen_along_the_edge_and_take_it_to_the_other_side()
        {
            var screens = new List<ScreenState> { Screen("a", 0, 0), Screen("b", 1920, 30) };
            List<ScreenState> up = ScreenLayout.Nudge(screens, "b", 0, -1);
            Assert.Equal((1920, 10), At(up, "b"));
            Assert.Equal((1920, 0), At(ScreenLayout.Nudge(up, "b", 0, -1), "b"));   // stops in line
            Assert.Equal((-1920, 30), At(ScreenLayout.Nudge(screens, "b", -1, 0), "b"));
            Assert.Equal((1920, 30), At(ScreenLayout.Nudge(screens, "b", 1, 0), "b"));
        }

        // ---- which screen is which, and what Windows says of its scale ----

        [Fact]
        public void A_monitor_is_known_by_itself_and_twins_by_where_they_are_connected()
        {
            byte[] Edid(byte model, string serial)
            {
                var edid = new byte[128];
                edid[8] = 0x1E; edid[10] = model;
                edid[54] = 1;   // a timing
                edid[75] = 0xFF;
                Encoding.ASCII.GetBytes((serial + "\n").PadRight(13)).CopyTo(edid, 77);
                return edid;
            }
            List<string> ids = WindowsScreens.Identities(new[] { ("port 1", Edid(1, "A1")), ("port 2", Edid(2, "B")), ("port 3", Edid(2, "B")), ("port 4", (byte[])null) });
            Assert.Equal(ids[0], WindowsScreens.Identities(new[] { ("port 9", Edid(1, "A1")) })[0]);
            Assert.NotEqual(ids[0], WindowsScreens.Identities(new[] { ("port 1", Edid(1, "A2")) })[0]);
            Assert.Equal(4, ids.Distinct().Count());
            Assert.Equal("port 4", ids[3]);

            var twins = new[] { ("port 1", Edid(3, "")), ("port 2", Edid(3, "")) };   // no serial number
            Assert.Equal(2, WindowsScreens.Identities(twins).Distinct().Count());
            Assert.Equal(WindowsScreens.Identities(twins)[0], WindowsScreens.Identities(new[] { twins[0] })[0]);   // the other one pulled out
        }

        [Fact]
        public void Scales_are_counted_from_the_one_Windows_recommends()
        {
            (List<int> offered, int now) = WindowsScreens.Scales(-4, -1, 3);
            Assert.Equal(175, now);
            Assert.Equal(new[] { 100, 125, 150, 175, 200, 225, 250, 300 }, offered);
            Assert.Equal(0, WindowsScreens.Scales(-4, 0, 20).Now);   // not the answer we know: no guess
        }

        [Fact]
        public void A_saved_set_reads_back_as_it_was()
        {
            string text = ScreenSets.Text(new Dictionary<string, List<ScreenState>> { ["TV"] = Wanted });
            Assert.True(ScreenSets.SameSetup(Wanted, ScreenSets.Read(text)["TV"]));
            Assert.Empty(ScreenSets.Read("not a set"));
        }
    }
}
