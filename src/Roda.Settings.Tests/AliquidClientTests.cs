using System;
using System.Text.Json;
using Roda.Common.Aliquid;
using Xunit;

namespace Roda.Settings.Tests
{
    // The search helper on the PC can be another version than Roda, so the two agree only on these lines.
    public class AliquidClientTests
    {
        [Fact]
        public void A_search_is_sent_as_the_helper_reads_it() =>
            Assert.Equal("{\"op\":\"search\",\"query\":{\"text\":\"tax\",\"maxResults\":8}}",
                JsonSerializer.Serialize(new PipeRequest { Op = "search", Query = new SearchQuery { Text = "tax", MaxResults = 8 } }, SearchPipe.Json));

        [Fact]
        public void An_answer_is_read_past_fields_Roda_does_not_know()
        {
            // as RodaSearchHost 0.1.0 writes it
            var answer = JsonSerializer.Deserialize<PipeResponse>("{\"result\":{\"hits\":[{\"drive\":\"C\",\"name\":\"tax.pdf\",\"folder\":\"C:\\\\Papers\",\"size\":2048," +
                "\"modifiedUtc\":\"2026-12-01T10:00:00Z\",\"isDirectory\":false,\"isDeleted\":false,\"fullPath\":\"C:\\\\Papers\\\\tax.pdf\"}],\"totalMatches\":31,\"elapsedMs\":1.5," +
                "\"drives\":[{\"letter\":\"C\",\"state\":1,\"method\":\"table\",\"live\":true}]},\"drives\":[],\"error\":null}", SearchPipe.Json);
            var hit = Assert.Single(answer.Result.Hits);
            Assert.Equal(@"C:\Papers\tax.pdf", hit.FullPath);
            Assert.Equal(2048, hit.Size);
            Assert.Equal(new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc), hit.ModifiedUtc);
            Assert.Equal(31, answer.Result.TotalMatches);
            Assert.Equal(DriveState.Loading, Assert.Single(answer.Result.Drives).State);
        }
    }
}
