// Roda addition (13 Dec 2026, 3008A): a finished job's answer, from Markdown to the page the answer window shows.
// The page's frame and style are AnswerPage.html, built into the program.
#if !RODAPE
using System.IO;
using Markdig;

namespace Roda.FeatureDesktops
{
    public static class AnswerPage
    {
        // Raw HTML in an answer is shown as text, never run (the answer is a model's output).
        private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder().UseAdvancedExtensions().DisableHtml().Build();

        private static readonly string Frame = ReadFrame();

        private static string ReadFrame()
        {
            using Stream s = typeof(AnswerPage).Assembly.GetManifestResourceStream("Roda.FeatureDesktops.AnswerPage.html");
            using var r = new StreamReader(s);
            return r.ReadToEnd();
        }

        public static string Html(string markdown) => Frame.Replace("<!--answer-->", Markdown.ToHtml(markdown ?? "", Pipeline));
    }
}
#endif
