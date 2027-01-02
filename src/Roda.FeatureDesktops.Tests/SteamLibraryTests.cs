using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Threading;
using Roda.Common;
using Roda.FeatureDesktops.Games;
using Xunit;

namespace Roda.FeatureDesktops.Tests
{
    public class VdfTests
    {
        [Fact]
        public void Text_form_with_nesting_escapes_comments_and_conditions()
        {
            VdfNode root = Vdf.ParseText(
                "// a comment\n" +
                "\"AppState\"\n{\n" +
                "\t\"appid\"\t\t\"489830\"\n" +
                "\t\"name\"\t\t\"Say \\\"hi\\\"\"\n" +
                "\t\"path\"\t\t\"D:\\\\SteamLibrary\"\n" +
                "\t\"flag\"\t\t\"1\" [$WIN32]\n" +
                "\t\"UserConfig\"\n\t{\n\t\t\"language\"\t\t\"english\"\n\t}\n" +
                "\tbare\tword\n" +
                "}\n");
            VdfNode s = root["appstate"];
            Assert.NotNull(s);
            Assert.Equal(489830, s.GetLong("APPID"));
            Assert.Equal("Say \"hi\"", s.Get("name"));
            Assert.Equal("D:\\SteamLibrary", s.Get("path"));
            Assert.Equal("1", s.Get("flag"));
            Assert.Equal("english", s.Path("UserConfig", "language").Value);
            Assert.Equal("word", s.Get("bare"));
        }

        [Fact]
        public void Broken_text_gives_what_was_read()
        {
            VdfNode root = Vdf.ParseText("\"a\" { \"b\" \"1\" \"c\" { \"d\" ");
            Assert.Equal("1", root.Path("a", "b").Value);
            Assert.Null(Vdf.ParseText(null)["x"]);
        }

        [Fact]
        public void Binary_form_reads_strings_numbers_and_maps()
        {
            byte[] data = SteamFixture.Shortcuts(("Emulator Game", "\"C:\\Emu\\emu.exe\"", "\"C:\\Emu\\\"", -1234567, 1700000000));
            VdfNode s = Vdf.ParseBinary(data).Path("shortcuts", "0");
            Assert.Equal("Emulator Game", s.Get("AppName"));
            Assert.Equal("-1234567", s.Get("appid"));
            Assert.Equal(1700000000, s.GetLong("LastPlayTime"));
            Assert.Empty(Vdf.ParseBinary(new byte[] { 0x00, 0x61 }).Children.SelectMany(c => c.Children));   // cut off: no throw
        }
    }

    /// <summary>A small made-up Steam folder in a temporary directory of the test's own.</summary>
    public sealed class SteamFixture : IDisposable
    {
        public string Root { get; }
        public string Steam => Path.Combine(Root, "Steam");
        public string Library2 => Path.Combine(Root, "SteamLibrary");

        public SteamFixture()
        {
            Root = Directory.CreateTempSubdirectory("roda-steam-test-").FullName;
            Directory.CreateDirectory(Path.Combine(Steam, "steamapps", "common", "Skyrim Special Edition"));
            Directory.CreateDirectory(Path.Combine(Library2, "steamapps", "common", "Hot Wheels"));
        }

        public void Dispose()
        {
            try { Directory.Delete(Root, true); } catch (IOException) { }
        }

        public void Write(string relative, string text)
        {
            string p = Path.Combine(Root, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(p));
            File.WriteAllText(p, text);
        }

        public void WriteBytes(string relative, byte[] data)
        {
            string p = Path.Combine(Root, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(p));
            File.WriteAllBytes(p, data);
        }

        public static string Esc(string path) => path.Replace("\\", "\\\\");

        public static string Manifest(uint id, string name, string dir, long flags = 4, long lastPlayed = 0, long size = 1000,
            long toDownload = 0, long downloaded = 0) =>
            "\"AppState\"\n{\n" +
            $"\t\"appid\"\t\t\"{id}\"\n\t\"name\"\t\t\"{name}\"\n\t\"StateFlags\"\t\t\"{flags}\"\n" +
            $"\t\"installdir\"\t\t\"{dir}\"\n\t\"LastPlayed\"\t\t\"{lastPlayed}\"\n\t\"SizeOnDisk\"\t\t\"{size}\"\n" +
            $"\t\"BytesToDownload\"\t\t\"{toDownload}\"\n\t\"BytesDownloaded\"\t\t\"{downloaded}\"\n" +
            "\t\"BytesToStage\"\t\t\"0\"\n\t\"BytesStaged\"\t\t\"0\"\n}\n";

        public static byte[] Shortcuts(params (string Name, string Exe, string Start, int AppId, int Last)[] items)
        {
            var b = new List<byte>();
            void Str(string s) { b.AddRange(Encoding.UTF8.GetBytes(s)); b.Add(0); }
            b.Add(0x00); Str("shortcuts");
            for (int i = 0; i < items.Length; i++)
            {
                b.Add(0x00); Str(i.ToString());
                b.Add(0x02); Str("appid"); b.AddRange(BitConverter.GetBytes(items[i].AppId));
                b.Add(0x01); Str("AppName"); Str(items[i].Name);
                b.Add(0x01); Str("Exe"); Str(items[i].Exe);
                b.Add(0x01); Str("StartDir"); Str(items[i].Start);
                b.Add(0x02); Str("LastPlayTime"); b.AddRange(BitConverter.GetBytes(items[i].Last));
                b.Add(0x00); Str("tags"); b.Add(0x08);
                b.Add(0x08);
            }
            b.Add(0x08);
            b.Add(0x08);
            return b.ToArray();
        }

        /// <summary>The usual fixture: two libraries, two games, one runtime part, one account, one non-Steam game.</summary>
        public void Standard()
        {
            Write("Steam/steamapps/libraryfolders.vdf",
                "\"libraryfolders\"\n{\n\t\"0\"\n\t{\n\t\t\"path\"\t\t\"" + Esc(Steam) + "\"\n\t}\n" +
                "\t\"1\"\n\t{\n\t\t\"path\"\t\t\"" + Esc(Library2) + "\"\n\t}\n}\n");
            Write("Steam/steamapps/appmanifest_489830.acf", Manifest(489830, "The Elder Scrolls V: Skyrim Special Edition", "Skyrim Special Edition", lastPlayed: 1777309650, size: 16092533099));
            Write("Steam/steamapps/appmanifest_228980.acf", Manifest(228980, "Steamworks Common Redistributables", "Steamworks Shared"));
            Write("SteamLibrary/steamapps/appmanifest_1271700.acf", Manifest(1271700, "HOT WHEELS UNLEASHED", "Hot Wheels", flags: 4 | 2 | 1048576, lastPlayed: 1779393682, size: 28857792745, toDownload: 1000, downloaded: 410));
            Write("Steam/config/loginusers.vdf",
                "\"users\"\n{\n\t\"76561197992598975\"\n\t{\n\t\t\"AccountName\"\t\t\"someone\"\n\t\t\"MostRecent\"\t\t\"1\"\n\t}\n}\n");
            // 76561197992598975 - 76561197960265728 = 32333247
            Write("Steam/userdata/32333247/config/localconfig.vdf",
                "\"UserLocalConfigStore\"\n{\n\t\"Software\"\n\t{\n\t\t\"Valve\"\n\t\t{\n\t\t\t\"Steam\"\n\t\t\t{\n\t\t\t\t\"apps\"\n\t\t\t\t{\n" +
                "\t\t\t\t\t\"489830\"\n\t\t\t\t\t{\n\t\t\t\t\t\t\"LastPlayed\"\t\t\"1777309650\"\n\t\t\t\t\t\t\"Playtime\"\t\t\"12373\"\n\t\t\t\t\t}\n" +
                "\t\t\t\t\t\"1271700\"\n\t\t\t\t\t{\n\t\t\t\t\t\t\"LastPlayed\"\t\t\"1779393683\"\n\t\t\t\t\t\t\"Playtime\"\t\t\"90\"\n\t\t\t\t\t}\n" +
                "\t\t\t\t}\n\t\t\t}\n\t\t}\n\t}\n}\n");
            WriteBytes("Steam/userdata/32333247/config/shortcuts.vdf",
                Shortcuts(("Emulator Game", "\"" + Path.Combine(Root, "Emu", "emu.exe") + "\"", "\"" + Path.Combine(Root, "Emu") + "\"", -1234567, 1700000000)));
            WriteBytes("Steam/userdata/32333247/config/grid/" + unchecked((uint)-1234567) + "p.png", new byte[] { 1 });
            WriteBytes("Steam/appcache/librarycache/489830/library_hero.jpg", new byte[] { 1 });
            WriteBytes("Steam/appcache/librarycache/489830/logo.png", new byte[] { 1 });
            WriteBytes("Steam/appcache/librarycache/1271700/abc123/header.jpg", new byte[] { 1 });   // newer cache: a hashed folder
        }
    }

    public class SteamLibraryTests
    {
        [Fact]
        public void Reads_both_libraries_and_hides_runtime_parts() // 2235C
        {
            using var f = new SteamFixture();
            f.Standard();
            SteamLibrary lib = SteamLibrary.Read(f.Steam);
            Assert.True(lib.Found);
            Assert.Equal(2, lib.LibraryPaths.Count);
            Assert.Contains(lib.Games, g => g.AppId == 489830);
            Assert.Contains(lib.Games, g => g.AppId == 1271700 && g.LibraryPath == f.Library2.TrimEnd('\\'));
            Assert.DoesNotContain(lib.Games, g => g.AppId == 228980);
        }

        [Fact]
        public void Play_time_and_last_played_from_the_account_last_signed_in()
        {
            using var f = new SteamFixture();
            f.Standard();
            SteamLibrary lib = SteamLibrary.Read(f.Steam);
            Assert.EndsWith("32333247", lib.UserFolder);
            SteamGame skyrim = lib.Games.Single(g => g.AppId == 489830);
            Assert.Equal(12373, skyrim.PlaytimeMinutes);
            Assert.Equal("206 h played", GameText.Playtime(skyrim.PlaytimeMinutes));
            Assert.Equal("15.0 GB", GameText.Size(skyrim.SizeOnDisk));
            Assert.Equal(new DateTime(2026, 5, 21, 20, 1, 23, DateTimeKind.Utc), lib.Games.Single(g => g.AppId == 1271700).LastPlayed);
        }

        [Fact]
        public void Download_progress_from_the_manifest() // 2247B
        {
            using var f = new SteamFixture();
            f.Standard();
            SteamLibrary lib = SteamLibrary.Read(f.Steam);
            Assert.Equal(0.41, lib.Games.Single(g => g.AppId == 1271700).Progress.Value, 3);
            Assert.Null(lib.Games.Single(g => g.AppId == 489830).Progress);
            Assert.Null(SteamLibrary.ProgressOf(4, 100, 100, 0, 0));
        }

        [Fact]
        public void Pictures_from_the_cache_including_hashed_folders() // 2248A
        {
            using var f = new SteamFixture();
            f.Standard();
            SteamLibrary lib = SteamLibrary.Read(f.Steam);
            SteamGame skyrim = lib.Games.Single(g => g.AppId == 489830);
            Assert.EndsWith("library_hero.jpg", skyrim.HeroPath);
            Assert.EndsWith("logo.png", skyrim.LogoPath);
            Assert.Null(skyrim.HeaderPath);   // none in the cache: a drawn card
            Assert.EndsWith(Path.Combine("abc123", "header.jpg"), lib.Games.Single(g => g.AppId == 1271700).HeaderPath);
        }

        [Fact]
        public void Non_steam_games_from_shortcuts() // 2242B
        {
            using var f = new SteamFixture();
            f.Standard();
            SteamLibrary lib = SteamLibrary.Read(f.Steam);
            SteamGame emu = lib.Games.Single(g => g.IsShortcut);
            Assert.Equal("Emulator Game", emu.Name);
            Assert.Equal(unchecked((uint)-1234567), emu.AppId);
            Assert.Equal(((ulong)unchecked((uint)-1234567) << 32) | 0x02000000UL, emu.GameId);
            Assert.EndsWith("p.png", emu.CoverPath);
            Assert.Same(emu, lib.GameOf(Path.Combine(f.Root, "Emu", "emu.exe")));
            Assert.Null(lib.GameOf(Path.Combine(f.Root, "Emu", "other.exe")));
        }

        [Fact]
        public void Which_programs_are_games_and_which_are_steam() // 2241A, 2242B
        {
            using var f = new SteamFixture();
            f.Standard();
            SteamLibrary lib = SteamLibrary.Read(f.Steam);
            string exe = Path.Combine(f.Steam, "steamapps", "common", "Skyrim Special Edition", "SkyrimSE.exe");
            Assert.Equal(489830u, lib.GameOf(exe).AppId);
            Assert.True(lib.IsInLibraryFolder(Path.Combine(f.Library2, "steamapps", "common", "New Game", "game.exe")));
            Assert.False(lib.IsInLibraryFolder(Path.Combine(f.Root, "Emu", "emu.exe")));
            Assert.True(lib.IsSteamClient(Path.Combine(f.Steam, "bin", "cef", "cef.win7x64", "steamwebhelper.exe")));
            Assert.True(lib.IsSteamClient(Path.Combine(f.Steam, "steam.exe")));
            Assert.False(lib.IsSteamClient(Path.Combine(f.Root, "steam.exe")));
        }

        [Fact]
        public void Sort_last_played_first_by_default() // 2238C
        {
            var games = new[]
            {
                new SteamGame { Name = "b", LastPlayed = new DateTime(2026, 1, 1), PlaytimeMinutes = 5, SizeOnDisk = 9 },
                new SteamGame { Name = "a", LastPlayed = null, PlaytimeMinutes = 50, SizeOnDisk = 1 },
                new SteamGame { Name = "c", LastPlayed = new DateTime(2026, 5, 1), PlaytimeMinutes = 0, SizeOnDisk = 5 },
            };
            Assert.Equal("cba", string.Concat(SteamLibrary.Sorted(games, GameSort.LastPlayed).Select(g => g.Name)));
            Assert.Equal("abc", string.Concat(SteamLibrary.Sorted(games, GameSort.Name).Select(g => g.Name)));
            Assert.Equal("abc", string.Concat(SteamLibrary.Sorted(games, GameSort.Playtime).Select(g => g.Name)));
            Assert.Equal("bca", string.Concat(SteamLibrary.Sorted(games, GameSort.Size).Select(g => g.Name)));
        }

        [Fact]
        public void No_steam_gives_an_empty_library()
        {
            using var f = new SteamFixture();
            SteamLibrary lib = SteamLibrary.Read(Path.Combine(f.Root, "nothing-here"));
            Assert.False(lib.Found);
            Assert.Empty(lib.Games);
            Assert.Null(SteamLibrary.FindUserFolder(f.Steam));   // no userdata folder
        }

        [Fact]
        public void The_signature_changes_when_steam_writes_a_manifest_in_any_library()
        {
            using var f = new SteamFixture();
            f.Standard();
            SteamLibrary lib = SteamLibrary.Read(f.Steam);
            string before = SteamLibrary.Signature(lib);
            Assert.Equal(before, SteamLibrary.Signature(lib));
            f.Write("SteamLibrary/steamapps/appmanifest_620.acf", SteamFixture.Manifest(620, "Portal 2", "Portal 2"));
            Assert.NotEqual(before, SteamLibrary.Signature(lib));
        }

        // 1 Jan 2027: a drive that did not answer for minutes froze Roda from the games desktop's three-second timer
        [Fact]
        public void A_read_that_does_not_come_back_leaves_the_window_thread_free_and_starts_no_other()
        {
            var drive = new ManualResetEventSlim();
            int reads = 0, got = 0;
            bool freeMeanwhile = false, gotOnWindowThread = true;
            var window = new Thread(() =>
            {
                Dispatcher dispatcher = Dispatcher.CurrentDispatcher;
                var read = new DriveRead();
                void Tick() => read.Start(
                    () => { Interlocked.Increment(ref reads); drive.Wait(); return 7; },
                    value =>
                    {
                        gotOnWindowThread &= value == 7 && Dispatcher.FromThread(Thread.CurrentThread) == dispatcher;
                        if (++got == 2) dispatcher.InvokeShutdown();
                    },
                    ex => dispatcher.InvokeShutdown());
                Tick();
                Tick();
                dispatcher.BeginInvoke(new Action(() =>
                {
                    Tick();   // a later tick, with the first read still out: read once more when that has come back
                    freeMeanwhile = true;
                    drive.Set();
                }));
                Dispatcher.Run();
            });
            window.SetApartmentState(ApartmentState.STA);
            window.Start();
            Assert.True(window.Join(TimeSpan.FromSeconds(30)), "the window thread waited for the read");
            Assert.True(freeMeanwhile);
            Assert.True(gotOnWindowThread);
            Assert.Equal(2, got);
            Assert.Equal(2, reads);
        }

        // 2 Jan 2027: what a click writes (a job's file, the tasks file) goes to the drive the same way, and none of it is dropped
        [Fact]
        public void Writes_wait_their_turn_behind_one_that_does_not_come_back_and_are_all_made_in_order()
        {
            var drive = new ManualResetEventSlim();
            int started = 0, startedWhileOut = -1;
            var made = new List<string>();
            bool freeMeanwhile = false;
            var window = new Thread(() =>
            {
                Dispatcher dispatcher = Dispatcher.CurrentDispatcher;
                var write = new DriveRead();
                void Click(string name, Action then = null) => write.InTurn(
                    () => { Interlocked.Increment(ref started); drive.Wait(); return name; },
                    done =>
                    {
                        made.Add(done);
                        then?.Invoke();
                        if (made.Count == 4) dispatcher.InvokeShutdown();
                    },
                    ex => dispatcher.InvokeShutdown());
                Click("first", () => Click("first's own"));   // as a change to the tasks file: its read, then its write
                Click("second");
                Click("third");
                dispatcher.BeginInvoke(new Action(() =>
                {
                    freeMeanwhile = true;
                    startedWhileOut = Volatile.Read(ref started);
                    drive.Set();
                }));
                Dispatcher.Run();
            });
            window.SetApartmentState(ApartmentState.STA);
            window.Start();
            Assert.True(window.Join(TimeSpan.FromSeconds(30)), "the window thread waited for the write");
            Assert.True(freeMeanwhile);
            Assert.True(startedWhileOut <= 1, "a second write was started beside the one that had not come back");
            Assert.Equal(new[] { "first", "first's own", "second", "third" }, made);
        }

        [Fact]
        public void Older_library_list_and_user_folder_without_loginusers()
        {
            using var f = new SteamFixture();
            f.Write("Steam/steamapps/libraryfolders.vdf",
                "\"LibraryFolders\"\n{\n\t\"TimeNextStatsReport\"\t\t\"1\"\n\t\"1\"\t\t\"" + SteamFixture.Esc(f.Library2) + "\"\n}\n");
            f.Write("Steam/userdata/111/config/localconfig.vdf", "\"x\" {}");
            Assert.Equal(2, SteamLibrary.ReadLibraryPaths(f.Steam).Count);
            Assert.EndsWith("111", SteamLibrary.FindUserFolder(f.Steam));
        }

        [Fact]
        public void Elapsed_text()
        {
            Assert.Equal("0:42", GameText.Elapsed(TimeSpan.FromMinutes(42)));
            Assert.Equal("2:05", GameText.Elapsed(TimeSpan.FromMinutes(125)));
            Assert.Equal("1.5 h played", GameText.Playtime(90));
        }
    }
}
