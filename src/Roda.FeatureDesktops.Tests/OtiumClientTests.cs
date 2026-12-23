// Roda addition (22 Dec 2026): Roda and the otium.exe in Spokes/Spoke-Otium understand each other.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Roda.FeatureDesktops.Games;
using Xunit;

namespace Roda.FeatureDesktops.Tests
{
    public class OtiumClientTests : IDisposable
    {
        private readonly string _folder = Path.Combine(Path.GetTempPath(), "roda-otium-" + Guid.NewGuid().ToString("N"));

        public OtiumClientTests()
        {
            Directory.CreateDirectory(Path.Combine(_folder, "games", "ps2"));
            OtiumProgram.Folder = () => typeof(OtiumClientTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(a => a.Key == "OtiumFolder").Value;
        }

        public void Dispose() => Directory.Delete(_folder, true);

        [Fact]
        public async Task A_game_Otium_finds_in_Rodas_library_starts_and_ends()
        {
            string game = Path.Combine(_folder, "games", "ps2", "Spill æøå.iso"), libraryFile = Path.Combine(_folder, "library.json");
            File.WriteAllText(game, "");
            File.WriteAllText(Path.Combine(_folder, "games", "Test.nes"), "x");
            string emulator = Path.Combine(_folder, "pcsx2.cmd");
            File.WriteAllText(emulator, "@echo words of its own\r\n");
            var library = new ConsoleLibrary();
            library.AddFolder(Path.Combine(_folder, "games"));
            library.Emulators["pcsx2"] = emulator;
            library.Save(libraryFile);

            ConsoleScan scan = OtiumProgram.Scan(libraryFile, Path.Combine(_folder, "known.json"), Path.Combine(_folder, "Covers"), null, null);

            Assert.Equal(2, scan.Games.Count);
            Assert.Equal(("NES", "ares", "ares.exe"), (scan.Games[0].System.Name, scan.Games[0].System.Part, scan.Games[0].System.Program));
            GameEntry found = scan.Games[1];
            Assert.Equal((game, "PlayStation 2", "pcsx2"), (found.Path, found.System.Name, found.System.Emulator));

            ConsoleSession session = await ConsoleSession.StartAsync(new
            {
                game = found.Given, library = libraryFile, programs = new { }, saves = _folder, aresSettings = "", scummVmConfig = "", dosBoxConfig = "", fluidSynth = true,
            });

            Assert.Equal(("started", emulator, false), (session.First.Event, session.First.Program, session.First.Closes));
            Assert.NotEqual(0, session.First.ProcessId);
            Assert.Equal("ended", (await session.Ended).Event);
        }

        [Fact]
        public async Task A_missing_system_file_is_said_and_a_wrong_one_is_refused()
        {
            string game = Path.Combine(_folder, "games", "Test.gba"), ares = Path.Combine(_folder, "ares.exe");
            File.WriteAllText(game, "x");
            File.WriteAllText(ares, "");   // looked for, never started: the file is missing before that

            ConsoleSession session = await ConsoleSession.StartAsync(new
            {
                game = new { path = game, system = "gba", name = "Test" }, library = Path.Combine(_folder, "library.json"),
                programs = new { ares }, saves = _folder, aresSettings = Path.Combine(_folder, "settings.bml"), scummVmConfig = "", dosBoxConfig = "",
            });

            Assert.Equal("notStarted", session.First.Event);
            SystemFileOf missing = Assert.Single(session.First.Problems).SystemFile;
            Assert.Equal(("Game Boy Advance", "BIOS"), (missing.Console, missing.Type));
            Assert.False(OtiumProgram.SystemFile(game, missing.Console).Fits);
        }

        /// <summary>Until 22 Dec 2026 the same file also held what was learnt about each game.</summary>
        [Fact]
        public void A_library_from_before_the_split_keeps_every_choice()
        {
            string file = Path.Combine(_folder, "library.json");
            File.WriteAllText(file, """{"folders":["D:\\Games"],"named":{"D:\\Games\\a.bin":"md"},"covers":true,"dosMt32":["D:\\Games\\DOS\\x"],"known":{"D:\\Games\\a.bin":{"size":1}}}""");

            ConsoleLibrary library = ConsoleLibrary.Load(file);

            Assert.Equal(@"D:\Games", Assert.Single(library.Folders));
            Assert.Equal("md", library.Named[@"d:\games\A.BIN"]);
            Assert.True(library.Covers);
            Assert.Contains(@"D:\GAMES\DOS\X", library.DosMt32);
        }
    }
}
