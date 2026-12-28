using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Roda.ActionCentre.Tests
{
    public class DndPolicyTests
    {
        private static Alert A(AlertUrgency u, bool toast = false) => new Alert { Title = "t", Urgency = u, MayToastOverFullscreen = toast };

        [Fact]
        public void NoDnd_everythingShows()
        {
            Assert.Equal(AlertDecision.Show, DndPolicy.Decide(A(AlertUrgency.Normal), new DndState()));
            Assert.Equal(AlertDecision.Show, DndPolicy.Decide(A(AlertUrgency.Urgent), new DndState()));
        }

        [Fact]
        public void ManualSwitch_normalWaits_urgentBreaksThrough()
        {
            var s = new DndState { Manual = true };
            Assert.Equal(AlertDecision.Hold, DndPolicy.Decide(A(AlertUrgency.Normal), s));
            Assert.Equal(AlertDecision.Show, DndPolicy.Decide(A(AlertUrgency.Urgent), s));
        }

        [Fact]
        public void Fullscreen_urgentToastsOnlyIfAllowed()
        {
            var s = new DndState { Fullscreen = true };
            Assert.Equal(AlertDecision.Toast, DndPolicy.Decide(A(AlertUrgency.Urgent, toast: true), s));
            Assert.Equal(AlertDecision.Hold, DndPolicy.Decide(A(AlertUrgency.Urgent, toast: false), s));
            Assert.Equal(AlertDecision.Hold, DndPolicy.Decide(A(AlertUrgency.Normal, toast: true), s));
        }

        [Fact]
        public void Presenting_noAlertShowsAsText_3055A()
        {
            var s = new DndState { Presenting = true, Fullscreen = true };
            var red = new Alert { Title = "t", Urgency = AlertUrgency.Urgent, Colour = AlertColour.Red, MayToastOverFullscreen = true };
            Assert.Equal(AlertDecision.Hold, DndPolicy.Decide(red, s));
            Assert.Equal(AlertDecision.Hold, DndPolicy.Decide(A(AlertUrgency.Urgent), new DndState { Presenting = true }));
        }

        [Fact]
        public void Fullscreen_everyRedAlertToasts_1785B()
        {
            var full = new DndState { Fullscreen = true };
            var red = new Alert { Title = "t", Urgency = AlertUrgency.Normal, Colour = AlertColour.Red, MayToastOverFullscreen = false };
            Assert.Equal(AlertDecision.Toast, DndPolicy.Decide(red, full));
            // The manual switch alone still holds a normal red alert back.
            Assert.Equal(AlertDecision.Hold, DndPolicy.Decide(red, new DndState { Manual = true }));
        }

        [Fact]
        public void ManualAndFullscreen_fullscreenRuleWins()
        {
            var s = new DndState { Manual = true, Fullscreen = true };
            Assert.Equal(AlertDecision.Toast, DndPolicy.Decide(A(AlertUrgency.Urgent, toast: true), s));
        }
    }

    public class AlertCenterTests
    {
        private DateTime _now = new DateTime(2026, 12, 5, 12, 0, 0);

        private AlertCenter Make() => new AlertCenter(() => _now, 500);

        private static Alert A(string title, AlertUrgency u = AlertUrgency.Normal, string key = null, bool toast = false, DateTime? expires = null)
            => new Alert { Title = title, Urgency = u, Key = key, MayToastOverFullscreen = toast, ExpiresAt = expires };

        [Fact]
        public void Alert_staysUntilDismissed_thenIsInHistory()
        {
            AlertCenter c = Make();
            Alert a = c.Post(A("Disk C: low"));
            _now = _now.AddDays(3);
            Assert.Equal(0, c.ExpireOld());
            Assert.Single(c.Active);

            Assert.True(c.Dismiss(a.Id));
            Assert.Empty(c.Active);
            Assert.Single(c.History);
            Assert.Equal(AlertEndReason.Dismissed, c.History[0].Reason);
            Assert.False(c.Dismiss(a.Id));
        }

        [Fact]
        public void ExpiryTime_movesAlertToHistory()
        {
            AlertCenter c = Make();
            c.Post(A("short", expires: _now.AddMinutes(10)));
            c.Post(A("long"));
            _now = _now.AddMinutes(11);
            Assert.Equal(1, c.ExpireOld());
            Assert.Single(c.Active);
            Assert.Equal("long", c.Active[0].Title);
            Assert.Equal(AlertEndReason.Expired, c.History.Single().Reason);
        }

        [Fact]
        public void SameKey_replacesActiveAlert_withoutHistory()
        {
            AlertCenter c = Make();
            c.Post(A("Disk C: 9% free", key: "disk:C"));
            c.Post(A("Disk C: 4% free", AlertUrgency.Urgent, key: "disk:C"));
            Assert.Single(c.Active);
            Assert.Equal("Disk C: 4% free", c.Active[0].Title);
            Assert.Empty(c.History);
        }

        [Fact]
        public void Reword_keepsTheAlertSeen_andNeverBringsBackADismissedOne()
        {
            AlertCenter c = Make();
            Alert a = c.Post(A("5 windows", key: "stuck"));
            c.Post(A("other"));
            c.MarkSeen();
            c.Reword("stuck", "4 windows", "which");
            Assert.Equal(("4 windows", "which", AlertMark.None), (a.Title, a.Message, c.Mark));

            c.Dismiss(a.Id);
            c.Reword("stuck", "3 windows", "which");
            Assert.Equal("other", c.Active.Single().Title);
        }
        [Fact]
        public void DismissKey_endsThatAlertOnly_intoHistory()
        {
            AlertCenter c = Make();
            Alert clock = A("The clock may be wrong");
            clock.Key = "clock-timesync";
            c.Post(clock);
            c.Post(A("other"));

            Assert.True(c.DismissKey("clock-timesync"));
            Assert.Equal("other", c.Active.Single().Title);
            Assert.Equal("The clock may be wrong", c.History.Single().Alert.Title);
            Assert.False(c.DismissKey("clock-timesync"));   // already gone
            Assert.False(c.DismissKey(null));
        }

        [Fact]
        public void NewestFirst()
        {
            AlertCenter c = Make();
            c.Post(A("one"));
            _now = _now.AddSeconds(1);
            c.Post(A("two"));
            Assert.Equal("two", c.Active[0].Title);
        }

        [Fact]
        public void ManualDnd_holdsNormal_releasesWhenOff()
        {
            AlertCenter c = Make();
            c.SetManualDnd(true);
            c.Post(A("update waiting"));
            c.Post(A("disk red", AlertUrgency.Urgent));
            Assert.Equal(1, c.HeldCount);
            Assert.Equal("disk red", c.Visible.Single().Title);

            c.SetManualDnd(false);
            Assert.Equal(0, c.HeldCount);
            Assert.Equal(2, c.Visible.Count);
        }

        [Fact]
        public void Fullscreen_urgentToasts_onlyWhenArriving()
        {
            AlertCenter c = Make();
            var toasts = new List<Alert>();
            c.ToastRequested += toasts.Add;

            Alert early = c.Post(A("cpu hot", AlertUrgency.Urgent, toast: true));   // before fullscreen: shows, no toast
            Assert.Empty(toasts);

            c.SetFullscreen(true);                                                  // turning fullscreen on does not toast old alerts
            Assert.Empty(toasts);
            Assert.True(early.Held);

            Alert late = c.Post(A("disk red", AlertUrgency.Urgent, toast: true));
            Alert noToast = c.Post(A("other", AlertUrgency.Urgent, toast: false));
            Alert normal = c.Post(A("update", AlertUrgency.Normal, toast: true));
            Assert.Equal(new[] { late }, toasts);
            Assert.True(late.Held && noToast.Held && normal.Held);

            c.SetFullscreen(false);
            Assert.Equal(0, c.HeldCount);
        }

        [Fact]
        public void Mark_blueForAnAlert_redWhenUrgent_goesWhenSeen_3054A()
        {
            AlertCenter c = Make();
            Assert.Equal(AlertMark.None, c.Mark);

            c.Post(A("update"));
            Assert.Equal(AlertMark.Waiting, c.Mark);
            c.Post(A("Roda started again", AlertUrgency.Urgent));
            Assert.Equal(AlertMark.Urgent, c.Mark);

            c.MarkSeen();
            Assert.Equal(AlertMark.None, c.Mark);
            c.Post(A("later"));
            Assert.Equal(AlertMark.Waiting, c.Mark);
        }

        [Fact]
        public void Mark_countsAlertsHeldBackByPresenting()
        {
            AlertCenter c = Make();
            c.SetPresenting(true);
            Alert a = c.Post(A("disk red", AlertUrgency.Urgent));
            Assert.True(a.Held);
            Assert.Equal(AlertMark.Urgent, c.Mark);
        }

        [Fact]
        public void HistoryLimit_dropsOldest()
        {
            var c = new AlertCenter(() => _now, 2);
            foreach (string t in new[] { "a", "b", "c" })
            {
                Alert x = c.Post(A(t));
                _now = _now.AddSeconds(1);
                c.Dismiss(x.Id);
                _now = _now.AddSeconds(1);
            }
            Assert.Equal(new[] { "c", "b" }, c.History.Select(h => h.Alert.Title).ToArray());
        }

        [Fact]
        public void History_sameGroupSharesOneRowWithCount_otherGroupsStaySeparate()
        {
            var c = Make();
            foreach (string t in new[] { "s1", "s2", "s3" })
            {
                Alert x = A(t);
                x.Group = "Claude Code";
                c.Dismiss(c.Post(x).Id);
                _now = _now.AddSeconds(1);
            }
            c.Dismiss(c.Post(A("other")).Id);

            Assert.Equal(2, c.History.Count);
            HistoryEntry grouped = c.History.Single(h => h.Alert.Group == "Claude Code");
            Assert.Equal(3, grouped.Count);
            Assert.Equal("s3", grouped.Alert.Title);
        }

        [Fact]
        public void DismissBundle_endsEveryActiveAlertOfTheGroup_andNoOthers()
        {
            var c = Make();
            Alert first = null;
            foreach (string t in new[] { "m1", "m2", "m3" })
            {
                Alert x = A(t);
                x.Group = "Outlook";
                Alert posted = c.Post(x);
                first ??= posted;
                _now = _now.AddSeconds(1);
            }
            Alert other = c.Post(A("other"));

            c.DismissBundle(first.Id);

            Assert.Equal(other.Id, Assert.Single(c.Active).Id);
            Assert.Equal(3, c.History.Single().Count);
        }

        [Fact]
        public void TheSameWordsUnderNewKeysStack_andGoTogether()   // a test VM made again between two stops
        {
            var c = Make();
            foreach (string key in new[] { "machine:1", "machine:2" })
            {
                Alert x = A("vm stopped");
                x.Key = key;
                c.Post(x);
            }
            Alert other = c.Post(A("vm2 stopped"));

            c.DismissBundle(c.Active.First(a => a.Key == "machine:1").Id);

            Assert.Equal(other.Id, Assert.Single(c.Active).Id);
            HistoryEntry row = Assert.Single(c.History);
            Assert.Equal("2× vm stopped", AlertItem.FromHistory(row, _now).Title);
        }

        [Fact]
        public void FromActive_bundleShowsGroupWithCountAndLatestTitle()
        {
            Alert a = A("newest");
            a.Group = "Outlook";

            AlertItem item = AlertItem.FromActive(a, _now, count: 4);

            Assert.Equal("Outlook (4)", item.Title);
            Assert.Equal("Latest: newest", item.Message);
        }

        [Fact]
        public void Changed_raisedOnPostDismissAndDndChange_notOnNoOpDnd()
        {
            AlertCenter c = Make();
            int n = 0;
            c.Changed += (s, e) => n++;
            Alert a = c.Post(A("x"));
            c.SetManualDnd(true);
            c.SetManualDnd(true);   // no change
            c.Dismiss(a.Id);
            Assert.Equal(3, n);
        }
    }

    public class EdgeTriggerTests
    {
        private static readonly DateTime T0 = new DateTime(2026, 12, 5, 12, 0, 0);
        private static DateTime At(int ms) => T0.AddMilliseconds(ms);

        [Fact]
        public void Opens_afterDwellAtEdge()
        {
            var t = new EdgeTrigger();
            Assert.Equal(EdgeAction.None, t.Update(At(0), true, false, false, false));
            Assert.Equal(EdgeAction.None, t.Update(At(100), true, false, false, false));
            Assert.Equal(EdgeAction.Open, t.Update(At(200), true, false, false, false));
            Assert.True(t.IsOpen);
        }

        [Fact]
        public void PointerPassingThrough_doesNotOpen()
        {
            var t = new EdgeTrigger();
            t.Update(At(0), true, false, false, false);
            t.Update(At(100), false, false, false, false);
            Assert.Equal(EdgeAction.None, t.Update(At(250), true, false, false, false));
            Assert.False(t.IsOpen);
        }

        [Fact]
        public void Suppressed_neverOpens()
        {
            var t = new EdgeTrigger();
            for (int ms = 0; ms < 2000; ms += 100)
                Assert.Equal(EdgeAction.None, t.Update(At(ms), true, false, false, true));
            Assert.False(t.IsOpen);
        }

        [Fact]
        public void Closes_afterPointerLeaves()
        {
            var t = new EdgeTrigger();
            t.Update(At(0), true, false, false, false);
            t.Update(At(200), true, false, false, false);   // open
            t.Update(At(300), false, true, false, false);   // over the panel
            Assert.Equal(EdgeAction.None, t.Update(At(400), false, false, false, false));
            Assert.Equal(EdgeAction.None, t.Update(At(700), false, false, false, false));
            Assert.Equal(EdgeAction.Close, t.Update(At(900), false, false, false, false));
            Assert.False(t.IsOpen);
        }

        [Fact]
        public void Pinned_staysOpen()
        {
            var t = new EdgeTrigger();
            t.Update(At(0), true, false, true, false);
            t.Update(At(200), true, false, true, false);
            for (int ms = 300; ms < 20000; ms += 100)
                Assert.Equal(EdgeAction.None, t.Update(At(ms), false, false, true, false));
            Assert.True(t.IsOpen);
        }

        [Fact]
        public void LeaveAndReturn_resetsCloseTimer()
        {
            var t = new EdgeTrigger();
            t.Update(At(0), true, false, false, false);
            t.Update(At(200), true, false, false, false);
            t.Update(At(300), false, true, false, false);
            t.Update(At(400), false, false, false, false);
            t.Update(At(700), false, true, false, false);   // back on the panel
            Assert.Equal(EdgeAction.None, t.Update(At(1000), false, false, false, false));
            Assert.True(t.IsOpen);
        }

        [Fact]
        public void ManualOpen_graceThenCloses_orClosesAfterEnterAndLeave()
        {
            var t = new EdgeTrigger();
            t.OpenManually(At(0));
            Assert.Equal(EdgeAction.None, t.Update(At(1000), false, false, false, false));   // pointer still on the menu bar
            Assert.Equal(EdgeAction.None, t.Update(At(4000), false, false, false, false));
            t.Update(At(5100), false, false, false, false);                                  // grace over, timer starts
            Assert.Equal(EdgeAction.Close, t.Update(At(5600), false, false, false, false));

            var u = new EdgeTrigger();
            u.OpenManually(At(0));
            u.Update(At(500), false, true, false, false);                                    // entered
            u.Update(At(600), false, false, false, false);
            Assert.Equal(EdgeAction.Close, u.Update(At(1100), false, false, false, false));
        }
    }
}
