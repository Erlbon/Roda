using System;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Roda.Clock;
using Xunit;

namespace Roda.ActionCentre.Tests
{
    public class PlacementsTests
    {
        [Fact]
        public void FreshInstall_everyObjectButNowPlayingAndTheMicrophoneInThePanel_andSavesEmptyText()
        {
            var p = new Placements();
            Assert.Equal(new[] { BarObject.NowPlaying, BarObject.Speech }, p.In(BarPlace.MenuBar));   // 1927A, 4416A
            Assert.Equal("", p.ToString());
        }

        [Fact]
        public void NowPlaying_startsOnTheMenuBar_withAnOlderFileToo_andStaysInThePanelOnceMovedThere()   // 1927A
        {
            var p = Placements.Parse("WiFi=MenuBar");
            Assert.True(p.IsInMenuBar(BarObject.NowPlaying));
            p.Move(BarObject.NowPlaying, BarPlace.Panel);
            p = Placements.Parse(p.ToString());
            Assert.True(p.IsInPanel(BarObject.NowPlaying));
            p.Move(BarObject.NowPlaying, BarPlace.MenuBar);
            Assert.Equal("WiFi=MenuBar", p.ToString());
        }

        [Fact]
        public void Move_isOneOrTheOther_neverBoth()
        {
            var p = new Placements();
            Assert.True(p.Move(BarObject.WiFi, BarPlace.MenuBar));
            Assert.False(p.Move(BarObject.WiFi, BarPlace.MenuBar));   // no change
            Assert.True(p.IsInMenuBar(BarObject.WiFi));
            Assert.False(p.IsInPanel(BarObject.WiFi));
            Assert.True(p.IsInPanel(BarObject.Volume));
        }

        [Fact]
        public void RoundTrip_keepsPlaces()
        {
            var p = new Placements();
            p.Move(BarObject.WiFi, BarPlace.MenuBar);
            p.Move(BarObject.Battery, BarPlace.MenuBar);
            string text = p.ToString();
            Assert.Equal("WiFi=MenuBar;Battery=MenuBar", text);
            var q = Placements.Parse(text);
            Assert.True(q.IsInMenuBar(BarObject.WiFi));
            Assert.True(q.IsInMenuBar(BarObject.Battery));
            Assert.True(q.IsInPanel(BarObject.Volume));
            // moving back removes it from the saved text
            q.Move(BarObject.WiFi, BarPlace.Panel);
            Assert.Equal("Battery=MenuBar", q.ToString());
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("nonsense")]
        [InlineData("WiFi=Moon;Foo=MenuBar;=;;WiFi")]
        public void BadText_givesDefaults(string text)
        {
            Assert.Equal(new Placements().In(BarPlace.Panel), Placements.Parse(text).In(BarPlace.Panel));
        }

        // ---- 2553A (10 Dec 2026): the panel's three buttons move like the icons ----

        [Fact]
        public void EveryObject_theIconsThenTheButtons()
        {
            Assert.Equal(new[]
            {
                BarObject.WiFi, BarObject.Volume, BarObject.Battery, BarObject.PowerPlan, BarObject.Bluetooth, BarObject.Brightness, BarObject.Mouse, BarObject.Keyboard,
                BarObject.LightDark, BarObject.Search, BarObject.Clipboard, BarObject.Camera, BarObject.Timers, BarObject.NowPlaying, BarObject.Speech,
                BarObject.Tray,
                BarObject.Dnd, BarObject.Presenting
            }, Placements.All);
        }

        [Fact]
        public void Rail_showsTheFourGroupsInOrder_evenFromAnOldSavedOrder()
        {
            // an order saved before the groups (13 Dec) put Dnd first and the Wi-Fi last: the groups still come in their order
            var p = Placements.Parse("Order=Dnd,Tray,Camera,WiFi");
            RailGroup[] groups = p.In(BarPlace.Panel).Select(Placements.GroupOf).ToArray();
            Assert.Equal(groups.OrderBy(g => g), groups);
            Assert.Equal(new[] { RailGroup.Hardware, RailGroup.Windows, RailGroup.Tray, RailGroup.State }, groups.Distinct());
            Assert.Equal(BarObject.WiFi, p.In(BarPlace.Panel).First());
            Assert.Equal(RailGroup.Hardware, Placements.GroupOf(BarObject.Keyboard));   // 16 Dec 2026: with Bluetooth and Volume
        }

        [Fact]
        public void Reordering_staysInsideTheItemsGroup()
        {
            var p = new Placements();
            Assert.True(p.MoveBefore(BarObject.Camera, BarObject.LightDark));   // same group: moves
            Assert.Equal(BarObject.Camera, p.In(BarPlace.Panel).First(o => Placements.GroupOf(o) == RailGroup.Windows));

            // dropped before an item of another group, the Wi-Fi stays a hardware item, last of its group
            p.MoveBefore(BarObject.WiFi, BarObject.Search);
            BarObject[] hardware = p.In(BarPlace.Panel).Where(o => Placements.GroupOf(o) == RailGroup.Hardware).ToArray();
            Assert.Equal(BarObject.WiFi, hardware.Last());
            Assert.Equal(BarObject.Volume, hardware.First());
        }

        [Fact]
        public void StateButton_levelsAreFullQuietDoNotDisturbPresenting()
        {
            Assert.Equal(StateLevel.QuietAlert, StateButton.LevelOf(new DndState()));
            Assert.Equal(StateLevel.FullAlert, StateButton.LevelOf(new DndState { Full = true }));
            Assert.Equal(StateLevel.DoNotDisturb, StateButton.LevelOf(new DndState { Manual = true, Full = true }));
            Assert.Equal(StateLevel.DoNotDisturb, StateButton.LevelOf(new DndState { Fullscreen = true }));
            Assert.Equal(StateLevel.Presenting, StateButton.LevelOf(new DndState { Manual = true, Presenting = true }));
        }

        [Fact]
        public void FullAlert_toastsANewAlert_QuietAlertDoesNot()
        {
            var alert = new Alert { Colour = AlertColour.Blue, Urgency = AlertUrgency.Normal };
            Assert.Equal(AlertDecision.ShowAndToast, DndPolicy.Decide(alert, new DndState { Full = true }));
            Assert.Equal(AlertDecision.Show, DndPolicy.Decide(alert, new DndState()));
            Assert.Equal(AlertDecision.Hold, DndPolicy.Decide(alert, new DndState { Full = true, Manual = true }));
            Assert.Equal(AlertDecision.Hold, DndPolicy.Decide(alert, new DndState { Full = true, Presenting = true }));
            Assert.False(DndPolicy.Holds(AlertDecision.ShowAndToast));
        }

        [Fact]
        public void IsPanelButton_onlyTheFourButtons()
        {
            foreach (BarObject o in Placements.All)
            {
                bool button = o == BarObject.LightDark || o == BarObject.Timers || o == BarObject.Dnd || o == BarObject.Presenting;
                Assert.Equal(button, Placements.IsPanelButton(o));
            }
        }

        [Fact]
        public void OldSettingsText_keepsTheThreeButtonsInThePanel()
        {
            // a file saved before 2553A has no word about the buttons: they stay in the panel, the icons keep their places
            var p = Placements.Parse("WiFi=MenuBar;Battery=MenuBar");
            Assert.True(p.IsInPanel(BarObject.LightDark));
            Assert.True(p.IsInPanel(BarObject.Timers));
            Assert.True(p.IsInPanel(BarObject.Dnd));
            Assert.True(p.IsInMenuBar(BarObject.WiFi));
            Assert.Equal("WiFi=MenuBar;Battery=MenuBar", p.ToString());   // saving it again adds nothing
        }

        [Fact]
        public void Buttons_moveAndRoundTrip()
        {
            var p = new Placements();
            Assert.True(p.Move(BarObject.Timers, BarPlace.MenuBar));
            Assert.True(p.Move(BarObject.Dnd, BarPlace.MenuBar));
            Assert.True(p.Move(BarObject.Volume, BarPlace.MenuBar));
            string text = p.ToString();
            Assert.Equal("Volume=MenuBar;Timers=MenuBar;Dnd=MenuBar", text);   // in Placements.All's order
            var q = Placements.Parse(text);
            Assert.True(q.IsInMenuBar(BarObject.Timers));
            Assert.True(q.IsInMenuBar(BarObject.Dnd));
            Assert.True(q.IsInPanel(BarObject.LightDark));
            Assert.True(q.Move(BarObject.Dnd, BarPlace.Panel));
            Assert.Equal("Volume=MenuBar;Timers=MenuBar", q.ToString());
        }

        [Fact]
        public void InPanel_givesTheGroupsOrder_iconsBeforeButtons()
        {
            var p = Placements.Parse("Volume=MenuBar;LightDark=MenuBar");
            Assert.Equal(new[]
            {
                BarObject.WiFi, BarObject.Battery, BarObject.PowerPlan, BarObject.Bluetooth, BarObject.Brightness, BarObject.Mouse, BarObject.Keyboard,
                BarObject.Search, BarObject.Clipboard, BarObject.Camera, BarObject.Timers,
                BarObject.Tray,
                BarObject.Dnd, BarObject.Presenting
            }, p.In(BarPlace.Panel));
            Assert.Equal(new[] { BarObject.Volume, BarObject.LightDark, BarObject.NowPlaying, BarObject.Speech }, p.In(BarPlace.MenuBar));
        }

        [Fact]
        public void ALayoutThatStillNamesTheRemovedCpuAndRamItem_keepsEverythingElse()
        {
            var p = Placements.Parse("Volume=MenuBar;Meter=Panel;Order=Volume,Meter,WiFi;Groups=Tray,+Mine,Hardware,Windows,State;Of=Meter:+Mine,Camera:+Mine");
            Assert.True(p.IsInMenuBar(BarObject.Volume));
            Assert.Equal("+Mine", p.Group(BarObject.Camera));
            Assert.Equal(new[] { "Tray", "+Mine", "Hardware", "Windows", "State" }, p.Groups);
            Assert.StartsWith("Volume=MenuBar;Order=Volume,WiFi,", p.ToString());
            Assert.DoesNotContain("Meter", p.ToString());
        }

        [Fact]
        public void Parse_buttonNamesAreCaseSensitiveLikeTheOthers()
        {
            // Enum.TryParse without ignoreCase, as for the icons: a wrong case is ignored, the default stays
            var p = Placements.Parse("dnd=MenuBar");
            Assert.True(p.IsInPanel(BarObject.Dnd));
        }

        [Fact]
        public void Parse_ignoresNumbersAsPlaces()
        {
            // Enum.TryParse accepts "9"; it must not stick as a place that is neither
            var p = Placements.Parse("Volume=9");
            Assert.True(p.IsInPanel(BarObject.Volume));
            Assert.False(p.IsInMenuBar(BarObject.Volume));
            // nor numbers as objects (2553A: "7" would have been Timers), nor a place given as a number ("1" = MenuBar)
            var q = Placements.Parse("7=MenuBar;Dnd=1");
            Assert.Equal(new Placements().In(BarPlace.Panel), q.In(BarPlace.Panel));
        }

        [Fact]
        public void MoveBefore_reordersTheRail_andRoundTripsWithThePlaces()
        {
            var p = new Placements();
            Assert.True(p.MoveBefore(BarObject.Battery, BarObject.WiFi));
            Assert.True(p.MoveBefore(BarObject.WiFi, null));   // last of its group
            Assert.False(p.MoveBefore(BarObject.WiFi, null));  // already last
            p.Move(BarObject.Volume, BarPlace.MenuBar);

            var back = Placements.Parse(p.ToString());
            Assert.Equal(p.In(BarPlace.Panel), back.In(BarPlace.Panel));
            Assert.Equal(BarObject.Battery, back.In(BarPlace.Panel).First());
            Assert.Equal(BarObject.WiFi, back.In(BarPlace.Panel).Last(o => Placements.GroupOf(o) == RailGroup.Hardware));
            Assert.True(back.IsInMenuBar(BarObject.Volume));
        }

        [Fact]
        public void OnRail_alsoShowsWhatTheMenuBarHasNoRoomFor_inItsOwnGroup()
        {
            var p = Placements.Parse("Tray=MenuBar;WiFi=MenuBar");
            Assert.DoesNotContain(BarObject.Tray, p.OnRail(new BarObject[0]));

            var rail = p.OnRail(new[] { BarObject.Tray }).ToList();
            Assert.DoesNotContain(BarObject.WiFi, rail);
            Assert.True(rail.IndexOf(BarObject.Tray) < rail.IndexOf(BarObject.Dnd));
            Assert.True(p.IsInMenuBar(BarObject.Tray));   // the saved place is kept: it goes back when there is room
        }

        [Fact]
        public void Order_badNamesAreDropped_andMissingOnesKeepTheirPlaceAfterTheSavedOnes()
        {
            // a text saved before the order existed reads as before; a saved order with a repeat, a number and an
            // unknown name keeps only the real names, and every object is still there once
            Assert.Equal("Volume=MenuBar", Placements.Parse("Volume=MenuBar").ToString());
            var p = Placements.Parse("Order=Dnd,Dnd,7,Nothing,Camera");
            var order = p.In(BarPlace.Panel).Concat(p.In(BarPlace.MenuBar)).ToList();
            Assert.True(order.IndexOf(BarObject.Camera) >= 0 && order.IndexOf(BarObject.Dnd) > order.IndexOf(BarObject.Camera));   // each in its own group
            Assert.Equal(BarObject.Camera, order.First(o => Placements.GroupOf(o) == RailGroup.Windows));
            Assert.Equal(Placements.All.Length, order.Distinct().Count());
            Assert.Equal(order.Count, Placements.All.Length);
        }

        // 3950A-3952A (21 Dec 2026): own groups

        [Fact]
        public void OwnGroups_surviveASaveAndLoad_andAnOldTextStillReadsTheSame()
        {
            const string old = "Volume=MenuBar";
            Assert.Equal(old, Placements.Parse(old).ToString());   // no group text in an old file: Roda's four, nothing chosen

            var p = Placements.Parse(old);
            string mine = p.AddGroup("My screens");
            p.SetGroup(BarObject.Camera, mine);
            p.MoveGroupBefore(mine, RailGroup.Windows.ToString());
            var back = Placements.Parse(p.ToString());
            Assert.Equal(p.Groups, back.Groups);
            Assert.Equal(mine, back.Group(BarObject.Camera));
            Assert.Equal(RailGroup.Hardware.ToString(), back.Group(BarObject.Volume));
            Assert.Equal(p.ToString(), back.ToString());
        }

        [Fact]
        public void DeletingAGroup_sendsItsItemsToTheGroupBefore_andNeverLosesOne()
        {
            var p = new Placements();
            string mine = p.AddGroup("Mine");   // last, after Alerts
            p.SetGroup(BarObject.Camera, mine);
            p.SetGroup(BarObject.Clipboard, mine);
            Assert.True(p.DeleteGroup(mine));
            Assert.Equal(RailGroup.State.ToString(), p.Group(BarObject.Camera));
            Assert.Equal(Placements.All.Length, p.In(BarPlace.Panel).Count() + p.In(BarPlace.MenuBar).Count());
            Assert.False(p.DeleteGroup(RailGroup.Tray.ToString()));   // Roda's four stay

            string first = p.AddGroup("First");
            p.MoveGroupBefore(first, RailGroup.Hardware.ToString());
            p.SetGroup(BarObject.Mouse, first);
            p.DeleteGroup(first);   // nothing before it: the group after takes them
            Assert.Equal(RailGroup.Hardware.ToString(), p.Group(BarObject.Mouse));
        }

        [Fact]
        public void ASavedChoiceForAGroupThatIsGone_leavesTheItemInItsOwnGroup()
        {
            var p = Placements.Parse("Of=Camera:+Gone,Volume:Tray");
            Assert.Equal(RailGroup.Windows.ToString(), p.Group(BarObject.Camera));
            Assert.Equal(RailGroup.Tray.ToString(), p.Group(BarObject.Volume));
            Assert.Equal(new[] { "State", "Hardware", "Windows", "Tray" }, Placements.Parse("Groups=State,Hardware").Groups);   // a missing one of Roda's four goes last
        }

        [Fact]
        public void TheRail_followsTheGroupOrder_andNamesAreChecked()
        {
            var p = new Placements();
            string mine = p.AddGroup("Mine");
            p.SetGroup(BarObject.Camera, mine);
            p.MoveGroupBefore(mine, RailGroup.Hardware.ToString());
            Assert.Equal(BarObject.Camera, p.In(BarPlace.Panel).First());
            Assert.Null(p.AddGroup("mine"));       // taken
            Assert.Null(p.AddGroup("hardware"));   // Roda's own name
            Assert.Null(p.AddGroup("  ;= "));      // nothing left
            Assert.Equal("Wife", p.CleanName("W;if=e"));
        }

        [Fact]
        public void TheTimersMark_isHollowOnlyWhileNothingRuns_andTheButtonSaysTheSame()   // 2179A
        {
            Exception error = null;
            var thread = new Thread(() =>
            {
                try
                {
                    var now = new DateTime(2026, 12, 25, 12, 0, 0);
                    var timers = new ClockTimers(() => now);
                    var dot = new Ellipse { Resources = { ["RodaBarAmber"] = Brushes.Orange } };
                    var button = new Button();
                    void Check(Visibility shown, bool filled, string says)
                    {
                        BarButtonItem.ShowTimersMark(timers, button, dot);
                        Assert.Equal(shown, dot.Visibility);
                        Assert.Equal(filled, dot.Fill == Brushes.Orange);
                        Assert.Contains(says, (string)button.ToolTip);
                    }
                    ClockCountdown tea = timers.StartCountdown(TimeSpan.FromMinutes(5), "Tea");
                    timers.StartStopwatch();
                    Check(Visibility.Visible, true, "running");
                    timers.Pause(tea);   // the stopwatch still runs
                    Check(Visibility.Visible, true, "running");
                    now = now.AddMinutes(1);
                    timers.PauseStopwatch();
                    Check(Visibility.Visible, false, "paused");
                    timers.Resume(tea);
                    Check(Visibility.Visible, true, "running");
                    timers.Cancel(tea);
                    timers.ResetStopwatch();
                    Check(Visibility.Collapsed, true, "Timers, stopwatch and alarms");
                }
                catch (Exception ex) { error = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            Assert.Null(error);
        }
    }
}
