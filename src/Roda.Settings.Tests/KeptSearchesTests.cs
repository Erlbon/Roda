// Roda addition (25 Dec 2026, card 4256A): renaming and removing a search that Find files kept (KeptSearches.cs).
using System;
using System.IO;
using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    public class KeptSearchesTests : IDisposable
    {
        private readonly string _file = Path.Combine(Path.GetTempPath(), "roda-kept-" + Guid.NewGuid().ToString("N") + ".json");

        public void Dispose() => File.Delete(_file);

        [Fact]
        public void A_search_is_renamed_or_removed_and_what_Find_files_wrote_in_it_stays()
        {
            Assert.Empty(KeptSearches.Names(_file));
            File.WriteAllText(_file, "[{\"name\":\"Photos\",\"text\":\"*.jpg\",\"days\":7,\"later\":{\"a\":1}},{\"name\":\"Big\",\"minSize\":5}]");

            KeptSearches.Rename(_file, "Photos", "Photos this week");
            KeptSearches.Remove(_file, "Big");
            KeptSearches.Remove(_file, "Not there");

            Assert.Equal(new[] { "Photos this week" }, KeptSearches.Names(_file));
            string left = File.ReadAllText(_file).Replace(" ", "").Replace("\r", "").Replace("\n", "");
            Assert.Equal("[{\"name\":\"Photosthisweek\",\"text\":\"*.jpg\",\"days\":7,\"later\":{\"a\":1}}]", left);
        }
    }
}
