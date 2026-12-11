using System.Text.RegularExpressions;
using Roda.Common.Logging;
using Xunit;

namespace Roda.Settings.Tests
{
    // Roda addition (8 Dec 2026, start time): the fine start-up laps behind "Roda ready in N ms; start-up detail: ...".
    // StartupMarks is static, so the tests run one after another in one class.
    public partial class StartupMarksTests
    {
        [Fact]
        public void Detail_lists_the_marks_in_order_with_their_milliseconds()
        {
            StartupMarks.Start();
            StartupMarks.Mark("first");
            StartupMarks.Mark("second step");
            StartupMarks.Mark("third");

            string detail = StartupMarks.TakeDetail();

            Assert.Matches(new Regex(@"^first \d+, second step \d+, third \d+$"), detail);
        }

        [Fact]
        public void Marks_after_the_detail_was_taken_are_not_kept()
        {
            StartupMarks.Start();
            StartupMarks.Mark("kept");
            Assert.StartsWith("kept ", StartupMarks.TakeDetail());

            StartupMarks.Mark("too late");
            Assert.DoesNotContain("too late", StartupMarks.TakeDetail());
        }

        [Fact]
        public void A_new_start_clears_the_old_marks()
        {
            StartupMarks.Start();
            StartupMarks.Mark("old");
            StartupMarks.Start();
            StartupMarks.Mark("new");

            Assert.Equal("new", StartupMarks.TakeDetail().Split(' ')[0]);
            Assert.DoesNotContain("old", StartupMarks.TakeDetail());
        }
    }
}
