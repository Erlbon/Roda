using System;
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
            "   at Fanum.Engine.ScreenGrabber.Grab()\r\n" +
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
            Assert.True(ErrorReport.ThreatensRoda(new System.IO.FileNotFoundException("gone", "Fanum.Engine.dll")));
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
            Assert.Contains("someone", details);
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
}
