using System;
using System.Collections.Generic;
using Xunit;

namespace Roda.ActionCentre.Tests
{
    // 12 Dec 2026: an error in one part goes to the panel; only what threatens Roda gets the "Restart Roda?" box.
    public class ErrorReportTests
    {
        // The error of 12 Dec 2026: thrown inside WPF, so its own stack names no Roda code.
        private const string PickerErrorStack =
            "   at System.Windows.Window.InternalClose(Boolean shutdown, Boolean ignoreCancel)\r\n" +
            "   at System.Windows.Window.WmActivate(IntPtr wParam)";

        private const string PickerRunningStack =
            "   at Roda.RodaApplication.Application_DispatcherUnhandledException(Object sender, DispatcherUnhandledExceptionEventArgs e)\r\n" +
            "   at System.Windows.Window.ShowDialog()\r\n" +
            "   at Roda.MenuBarExtensions.ScreenGrabService.Grab()\r\n" +
            "   at Roda.Program.Main(String[] args)";

        [Fact]
        public void An_error_in_one_part_does_not_need_the_box()
        {
            var report = new ErrorReport(() => new DateTime(2026, 12, 12, 13, 48, 48));
            Assert.False(report.NeedsBox(new InvalidOperationException("Cannot set Visibility to Visible ... while a Window is closing.")));
        }

        [Fact]
        public void An_error_that_threatens_Roda_needs_the_box()
        {
            Assert.True(new ErrorReport().NeedsBox(new OutOfMemoryException()));
            Assert.True(new ErrorReport().NeedsBox(new InvalidOperationException("UCEERR_RENDERTHREADFAILURE (0x88980406)")));
            Assert.True(new ErrorReport().NeedsBox(new Exception("outer", new InsufficientExecutionStackException())));
            Assert.True(new ErrorReport().NeedsBox(new Exception("by number") { HResult = unchecked((int)0x88980406) }));
        }

        [Fact]
        public void Rodas_own_code_no_longer_loading_needs_the_box()
        {
            Assert.True(ErrorReport.ThreatensRoda(new TypeInitializationException("Roda.Common.Settings", new Exception("x"))));
            Assert.True(ErrorReport.ThreatensRoda(new MissingMethodException()));
            Assert.True(ErrorReport.ThreatensRoda(new System.IO.FileNotFoundException("gone", "Roda.Common, Version=0.4.0.0, Culture=neutral")));
            Assert.True(ErrorReport.ThreatensRoda(new System.IO.FileNotFoundException("gone", "Roda.Programs.dll")));
        }

        [Fact]
        public void A_missing_file_of_the_users_or_access_denied_does_not()
        {
            Assert.False(ErrorReport.ThreatensRoda(new System.IO.FileNotFoundException("gone", "notes.txt")));
            Assert.False(ErrorReport.ThreatensRoda(new System.IO.FileNotFoundException("gone")));
            Assert.False(ErrorReport.ThreatensRoda(new UnauthorizedAccessException()));
        }

        [Fact]
        public void A_run_of_errors_that_does_not_stop_needs_the_box()
        {
            DateTime now = new DateTime(2026, 12, 12, 9, 0, 0);
            var report = new ErrorReport(() => now);
            for (int i = 1; i < ErrorReport.StormCount; i++)
            {
                Assert.False(report.NeedsBox(new InvalidOperationException("x")));
                now = now.AddSeconds(1);
            }
            Assert.True(report.NeedsBox(new InvalidOperationException("x")));
        }

        [Fact]
        public void Errors_far_apart_never_add_up_to_a_run()
        {
            DateTime now = new DateTime(2026, 12, 12, 9, 0, 0);
            var report = new ErrorReport(() => now);
            for (int i = 0; i < ErrorReport.StormCount * 3; i++)
            {
                Assert.False(report.NeedsBox(new InvalidOperationException("x")));
                now = now.AddMinutes(1);
            }
        }

        [Fact]
        public void The_part_is_named_from_the_running_code_when_the_error_names_none()
        {
            Assert.Equal("The screen grabber had an error", ErrorReport.PartTitle(PickerErrorStack, PickerRunningStack));
        }

        [Fact]
        public void The_errors_own_stack_comes_first()
        {
            string own = "   at Roda.Search.Shell.CentreSearchWindow.Open()";
            Assert.Equal("Search had an error", ErrorReport.PartTitle(own, PickerRunningStack));
        }

        [Fact]
        public void No_known_part_gives_the_general_sentence()
        {
            Assert.Equal(ErrorReport.UnknownPart, ErrorReport.PartTitle(PickerErrorStack, "   at Roda.Program.Main(String[] args)"));
            Assert.Equal(ErrorReport.UnknownPart, ErrorReport.PartTitle(null, null));
        }

        [Fact]
        public void The_alert_is_one_plain_sentence_and_one_button()   // 2812A
        {
            int shown = 0;
            Alert alert = ErrorReport.ToAlert("The screen grabber had an error", () => shown++);
            Assert.Equal("The screen grabber had an error", alert.Title);
            Assert.Equal("Roda carried on.", alert.Message);
            Assert.Equal("Show what happened", alert.ActionText);
            Assert.Null(alert.SecondText);

            var center = new AlertCenter();
            center.Post(alert);
            Assert.True(center.RunAction(alert.Id));
            Assert.Equal(1, shown);
        }

        [Fact]
        public void The_technical_text_is_only_behind_the_button()   // 2812A
        {
            var error = new InvalidOperationException("Cannot open C:\\Users\\someone\\file.txt");
            Alert alert = ErrorReport.ToAlert("Search had an error", () => { });
            Assert.DoesNotContain("someone", alert.Title + alert.Message);

            string details = ErrorReport.Details(error, "Search had an error", "0.4.889", new DateTime(2026, 12, 12, 13, 48, 48));
            Assert.Contains("2026-12-12 13:48:48", details);
            Assert.Contains("Search had an error", details);
            Assert.Contains("0.4.889", details);
            Assert.Contains("InvalidOperationException", details);
        }

        [Fact]
        public void The_account_folder_is_shown_as_a_tilde_behind_the_button()   // 2835
        {
            string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var error = new InvalidOperationException("Cannot open " + profile + "\\Documents\\file.txt");

            string details = ErrorReport.Details(error, "Search had an error", "0.4.889", new DateTime(2026, 12, 14, 12, 0, 0));
            Assert.DoesNotContain(profile, details, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("~\\Documents\\file.txt", details);

            Alert alert = ErrorReport.ToAlert("Search had an error", () => { });
            Assert.DoesNotContain(profile, alert.Title + alert.Message, StringComparison.OrdinalIgnoreCase);
        }

        [Theory]
        [InlineData("C:\\Users\\someone\\AppData\\x.log", "~\\AppData\\x.log")]
        [InlineData("c:\\users\\SOMEONE\\x", "~\\x")]
        [InlineData("C:/Users/someone/x", "~/x")]
        [InlineData("D:\\Other\\someone\\x", "D:\\Other\\someone\\x")]
        [InlineData("C:\\Users\\someone2\\x", "C:\\Users\\someone2\\x")]
        public void HideAccount_replaces_only_the_account_folder(string text, string expected)
        {
            Assert.Equal(expected, ErrorReport.HideAccount(text, "C:\\Users\\someone"));
        }

        [Fact]
        public void Another_parts_error_does_not_hide_the_first()
        {
            var center = new AlertCenter();
            center.Post(ErrorReport.ToAlert("The screen grabber had an error", () => { }));
            center.Post(ErrorReport.ToAlert("Search had an error", () => { }));
            Assert.Equal(2, center.Active.Count);
        }

        [Fact]
        public void A_second_error_from_the_same_part_replaces_the_first_in_the_panel()
        {
            var center = new AlertCenter();
            int first = 0, second = 0;
            center.Post(ErrorReport.ToAlert(null, () => first++));
            Alert latest = center.Post(ErrorReport.ToAlert(null, () => second++));
            Assert.Single(center.Active);
            Assert.Equal("A part of Roda had an error", center.Active[0].Title);
            Assert.True(center.RunAction(latest.Id));
            Assert.Equal(0, first);
            Assert.Equal(1, second);
        }
    }

    // 2830-2832 (14 Dec 2026): an error goes back to its part, which is reset; one that keeps failing is switched off.
    public class PartTests
    {
        private DateTime _now = new DateTime(2026, 12, 14, 10, 0, 0);

        private (PartList list, Part part, int[] calls) Grabber()
        {
            var list = PartList.WithKnownParts(() => _now);
            Part part = list.Find("grabber");
            var calls = new int[3];   // recover, stop, start
            part.Recover = () => calls[0]++;
            part.Stop = () => calls[1]++;
            part.Start = () => calls[2]++;
            return (list, part, calls);
        }

        [Fact]
        public void A_failing_part_is_reset_and_tells_it_is_ready_again()
        {
            var (list, part, calls) = Grabber();
            var told = new System.Collections.Generic.List<PartOutcome>();
            list.Reported += (p, ex, outcome) => told.Add(outcome);

            Assert.Equal(PartOutcome.Recovered, list.Report(part, new InvalidOperationException()));
            Assert.Equal(1, calls[0]);
            Assert.Equal(PartState.On, part.State);
            Assert.Equal(new[] { PartOutcome.Recovered }, told);
        }

        [Fact]
        public void Three_failures_in_ten_minutes_switch_the_part_off_and_Start_again_brings_it_back()
        {
            var (list, part, calls) = Grabber();
            list.Report(part, new Exception());
            _now = _now.AddMinutes(4);
            list.Report(part, new Exception());
            _now = _now.AddMinutes(4);
            Assert.Equal(PartOutcome.SwitchedOff, list.Report(part, new Exception()));
            Assert.Equal(PartState.Off, part.State);
            Assert.Equal(1, calls[1]);

            // an error still in flight from the stopped part says nothing more
            Assert.Equal(PartOutcome.AlreadyOff, list.Report(part, new Exception()));

            part.StartAgain();
            Assert.Equal(PartState.On, part.State);
            Assert.Equal(1, calls[2]);
            Assert.Equal(PartOutcome.Recovered, list.Report(part, new Exception()));   // its count started over
        }

        [Fact]
        public void Failures_further_apart_than_ten_minutes_do_not_add_up()
        {
            var (list, part, _) = Grabber();
            for (int i = 0; i < 5; i++)
            {
                Assert.Equal(PartOutcome.Recovered, list.Report(part, new Exception()));
                _now = _now.AddMinutes(11);
            }
        }

        [Fact]
        public void A_part_that_cannot_be_reset_is_switched_off_at_once()
        {
            var (list, part, calls) = Grabber();
            part.Recover = () => throw new InvalidOperationException("still broken");
            Assert.Equal(PartOutcome.SwitchedOff, list.Report(part, new Exception()));
            Assert.Equal(1, calls[1]);
        }

        [Fact]
        public void A_part_nobody_can_stop_is_only_told()
        {
            var list = PartList.WithKnownParts(() => _now);
            Part search = list.Find("search");
            for (int i = 0; i < 5; i++)
                Assert.Equal(PartOutcome.Told, list.Report(search, new Exception()));
            Assert.Equal(PartState.On, search.State);
        }

        [Fact]
        public void Guard_sends_an_error_to_its_part_and_lets_the_caller_go_on()
        {
            var (list, part, calls) = Grabber();
            part.Guard(() => throw new InvalidOperationException("tick"))();
            Assert.Equal(1, calls[0]);
        }

        [Fact]
        public void The_alert_for_a_switched_off_part_is_red_and_urgent_with_Start_again()
        {
            var (_, part, _) = Grabber();
            int started = 0, shown = 0;
            Alert alert = ErrorReport.ToAlert(part, PartOutcome.SwitchedOff, () => shown++, () => started++);
            Assert.Equal("The screen grabber keeps stopping, so Roda has switched it off.", alert.Title);
            Assert.Equal(AlertColour.Red, alert.Colour);
            Assert.Equal(AlertUrgency.Urgent, alert.Urgency);
            Assert.Equal("Start again", alert.ActionText);
            Assert.Equal("Show what happened", alert.SecondText);
            alert.Act(); alert.SecondAct();
            Assert.Equal((1, 1), (started, shown));

            // the part's next outcome replaces it in the panel
            var center = new AlertCenter();
            center.Post(alert);
            center.Post(ErrorReport.ToAlert(part, PartOutcome.Recovered, () => { }, () => { }));
            Assert.Single(center.Active);
        }

        [Fact]
        public void An_error_is_found_by_the_part_whose_code_is_first_in_the_stack()
        {
            var list = PartList.WithKnownParts(null);
            Assert.Equal("grabber", list.FindByStack("   at Roda.MenuBarExtensions.ScreenGrabService.Grab(GrabKind kind)", null).Name);
            Assert.Equal("menubar", list.FindByStack("   at Roda.MenuBar.MenuBar.Open()", null).Name);
            Assert.Null(list.FindByStack("   at Roda.Program.Main(String[] args)", null));
        }

        // 2837: an error alert outlives a restart until the user has seen it
        private static string KeptFile() =>
            System.IO.Path.Combine(System.IO.Path.GetTempPath(), "roda-test-" + Guid.NewGuid().ToString("N"), "error-alerts.json");

        private static void Forget(string file) => System.IO.Directory.Delete(System.IO.Path.GetDirectoryName(file), true);

        [Fact]
        public void An_error_alert_is_shown_again_after_a_restart_until_the_user_has_seen_it()
        {
            string file = KeptFile();
            try
            {
                var first = new AlertCenter();
                first.PersistErrorAlerts(file, () => { });
                first.Post(ErrorReport.ToAlert("Search had an error", () => { }));
                first.Post(new Alert { Key = "disk", Title = "Disk C: is nearly full" });

                int opened = 0;
                var second = new AlertCenter();
                second.PersistErrorAlerts(file, () => opened++);
                Alert back = Assert.Single(second.Active);
                Assert.Equal("Search had an error", back.Title);
                Assert.Equal("Show what happened", back.ActionText);
                Assert.Equal(AlertMark.Waiting, second.Mark);
                Assert.True(second.RunAction(back.Id));
                Assert.Equal(1, opened);

                // dismissed: gone for the next copy
                Assert.Empty(RestoredFrom(file));

                var third = new AlertCenter();
                third.PersistErrorAlerts(file, () => { });
                third.Post(ErrorReport.ToAlert("Search had an error", () => { }));
                third.MarkSeen();   // the user opened the panel
                Assert.Empty(RestoredFrom(file));
            }
            finally { if (System.IO.Directory.Exists(System.IO.Path.GetDirectoryName(file))) Forget(file); }
        }

        private static IReadOnlyList<Alert> RestoredFrom(string file)
        {
            var center = new AlertCenter();
            center.PersistErrorAlerts(file, () => { });
            return center.Active;
        }

        [Fact]
        public void A_corrupt_or_huge_file_does_not_stop_the_alerts_and_the_next_error_replaces_it()
        {
            string file = KeptFile();
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file));
            try
            {
                System.IO.File.WriteAllText(file, "[{\"Key\": \"roda-error:x\", \"Colour\": \"Purple\"");
                Assert.Empty(RestoredFrom(file));
                System.IO.File.WriteAllText(file, "[{\"Key\":\"roda-error:x\",\"Title\":\"" + new string('a', 200_000) + "\"}]");
                Assert.Empty(RestoredFrom(file));

                var center = new AlertCenter();
                center.PersistErrorAlerts(file, () => { });
                center.Post(ErrorReport.ToAlert("Search had an error", () => { }));
                Assert.Single(RestoredFrom(file));
            }
            finally { Forget(file); }
        }

        [Fact]
        public void The_kept_file_does_not_carry_the_account_name()
        {
            string file = KeptFile();
            try
            {
                string account = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                var center = new AlertCenter();
                center.PersistErrorAlerts(file, () => { });
                center.Post(ErrorReport.ToAlert("Could not open " + account + @"\Notes.txt", () => { }));
                string text = System.IO.File.ReadAllText(file);
                Assert.DoesNotContain(account.Replace(@"\", @"\\"), text, StringComparison.OrdinalIgnoreCase);
                Assert.Contains("~", text);
            }
            finally { Forget(file); }
        }
    }
}
