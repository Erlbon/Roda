// Roda addition (13 Dec 2026, 3008A-3010B): the page and the header of a finished job's answer window.
#if !RODAPE
using System;
using Roda.Ai;
using Roda.FeatureDesktops;
using Xunit;

namespace Roda.FeatureDesktops.Tests
{
    public class AnswerPageTests
    {
        [Fact]
        public void MarkdownIsDrawnAsAPage()
        {
            string html = AnswerPage.Html("# Result\n\n**3 files changed**\n\n- fixed the gate\n- added 2 tests");
            Assert.Contains("<h1", html);
            Assert.Contains("<strong>3 files changed</strong>", html);
            Assert.Contains("<li>fixed the gate</li>", html);
        }

        [Fact]
        public void HtmlInAnAnswerIsShownAsTextAndTheQuietPolicyIsThere()
        {
            string html = AnswerPage.Html("<script>alert(1)</script> and <img src=\"https://example.com/x.png\">");
            Assert.DoesNotContain("<script>", html);
            Assert.DoesNotContain("<img", html);
            Assert.Contains("&lt;script&gt;", html);
            Assert.Contains("default-src 'none'", html);
        }

        [Fact]
        public void TheHeaderSaysWhenAJobRanAndLeavesItOutWhenTheFileHasNoStart()
        {
            var j = new JobEntry { Started = new DateTime(2026, 12, 13, 2, 41, 0), Ended = new DateTime(2026, 12, 13, 3, 12, 0) };
            Assert.Equal("Ran 02:41 to 03:12 (31 min)", AnswerWindow.Ran(j));
            j.Ended = j.Started.Value.AddSeconds(20);
            Assert.Equal("Ran 02:41 to 02:41", AnswerWindow.Ran(j));
            j.Started = null;
            Assert.Null(AnswerWindow.Ran(j));
        }
    }
}
#endif
