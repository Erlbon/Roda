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
    /// <summary>4276A, on made-up screens: where a screen can stand, and above all that a change comes back when nobody keeps it.</summary>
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
            public int Denied;   // so many ways back find that Windows lets nothing be changed
            public Action<string> OnGuard = _ => { };
            public Action OnWayBack = () => { };

            public FakeScreens(params ScreenState[] screens) { Now = screens.ToList(); Saved = screens.ToList(); }

            public List<LiveScreen> Read() => Now.Select(s => new LiveScreen(s, new List<ScreenMode>(), new List<int>())).ToList();

            public int Place(IReadOnlyList<ScreenState> screens)
            {
                if (Refuses) return 87;
                if (Denied > 0)
                {
                    Denied--;
                    return ScreenChange.AccessDenied;
                }
                if (Error == 0) Take(screens);
                return Error;
            }

            public int PlaceSaved()
            {
                OnWayBack();
                if (Refuses) return 87;
                if (Denied > 0) return ScreenChange.AccessDenied;
                Take(Saved);
                return 0;
            }

            public int Save() { Saved = Now.ToList(); return 0; }
            public int SetScale(string id, int percent) => RefusesScale ? 87 : Change(id, s => s with { Scale = percent });
            public int SetHdr(string id, bool on) => Change(id, s => s with { Hdr = on });

            private void Take(IReadOnlyList<ScreenState> places) =>
                Now = Now.Select(s => places.FirstOrDefault(p => p.Id == s.Id) is { } p ? p with { Scale = s.Scale, Hdr = s.Hdr } : s).ToList();

            private int Change(string id, Func<ScreenState, ScreenState> to)
            {
                Now = Now.Select(s => s.Id == id ? to(s) : s).ToList();
                return 0;
            }
        }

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
            ScreenChange.PutBackAtStart(screens, _folder);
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
                ScreenChange.PutBackAtStart(screens, _folder);
                Assert.Equal(Wanted, screens.Now);
                return true;
            }, TimeSpan.FromMinutes(1));
            Assert.Equal(new[] { Left, Right }, screens.Now);

            Change(screens).Try(Wanted);
            ScreenState later = Wanted[0] with { Width = 1280, Height = 720, Scale = 150 };
            screens.Now[0] = later;
            ScreenChange.PutBackAtStart(screens, _folder);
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
