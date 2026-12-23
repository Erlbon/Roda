// The web games' list comes from a downloaded package (cards 3950-3954).
using System;
using System.IO;
using System.Linq;
using Roda.FeatureDesktops.Games;
using Xunit;

namespace Roda.FeatureDesktops.Tests
{
    public class WebGamesTests
    {
        [Fact]
        public void The_list_keeps_the_packages_order_and_leaves_out_pages_outside_the_package()
        {
            string folder = Path.Combine(Path.GetTempPath(), "roda-webgames-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                File.WriteAllText(Path.Combine(folder, "games.json"), """
                    [
                      { "name": "Chess", "page": "games/chess.html", "kind": "Board" },
                      { "name": "Up", "page": "../other.html", "kind": "Board" },
                      { "name": "Away", "page": "https://example.com/game.html", "kind": "Board" },
                      { "name": "Root", "page": "/game.html", "kind": "Board" },
                      { "page": "games/nameless.html", "kind": "Board" },
                      { "name": "Net", "page": "js/net.html", "kind": "Puzzles" }
                    ]
                    """);

                Assert.Equal(new[] { "Chess", "Net" }, WebGamesView.ReadCatalogue("littlejs", folder).Select(g => g.Name).ToArray());
                File.WriteAllText(Path.Combine(folder, "games.json"), "not json");
                Assert.Empty(WebGamesView.ReadCatalogue("littlejs", folder));
            }
            finally { Directory.Delete(folder, true); }
        }
    }
}
