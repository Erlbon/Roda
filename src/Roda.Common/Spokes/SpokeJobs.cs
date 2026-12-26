// Roda addition (25 Dec 2026, 4259A, the Do box). Licensed under the Apache License 2.0, like the rest of this tree.
// The jobs Roda's parts can be started straight into, as spokes.json lists them ("jobs"), and the ones a typed text means.
using System;
using System.Collections.Generic;
using System.Linq;
using Roda.Common.Localization;

namespace Roda.Common.Spokes
{
    /// <summary>One job of a part: "Find duplicate files".</summary>
    public sealed class PartJob
    {
        public string Text { get; init; }
        /// <summary>More words that find it, English and Norwegian.</summary>
        public string Words { get; init; }
        /// <summary>What Roda runs (a Roda command, or a name JobStarter knows); null when the part's own program is started.</summary>
        public string Command { get; init; }
        /// <summary>The options the part's own program is started with.</summary>
        public string Arguments { get; init; }

        public string ShownText => DisplayString.Translate(Text);
    }

    public static class SpokeJobs
    {
        /// <summary>Set by Roda: the list of parts in use.</summary>
        public static Func<IReadOnlyList<PartEntry>> Parts { get; set; }
        public static Func<PartEntry, bool> IsThere { get; set; }
        public static Action<PartEntry, PartJob> Start { get; set; }
        /// <summary>Opens the Spokes page at a part that is not on this PC; nothing is fetched until Add there.</summary>
        public static Action<PartEntry> Add { get; set; }

        /// <summary>The jobs where every typed word starts a word of the job, of its extra words or of the part's name.</summary>
        public static List<(PartEntry Part, PartJob Job)> Match(IEnumerable<PartEntry> parts, string text, int max)
        {
            var words = text.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            return parts.SelectMany(p => p.Jobs.Select(j => (Part: p, Job: j)))
                .Where(x => NameMatch.EachWordStartsAWord($"{x.Job.Text} {x.Job.ShownText} {x.Job.Words} {x.Part.Name}", words))
                .Take(max).ToList();
        }
    }
}
