// Roda addition (new file, 7 Dec 2026, the games desktop 2235C, 2238C, 2242B, 2247B, 2248A). Licensed under the
// Apache License 2.0.
// What Steam leaves on this PC, read without signing in and without Steam's web service: the library folders
// (steamapps\libraryfolders.vdf), the installed games (appmanifest_*.acf), play time and last played for the account
// last signed in (userdata\<account>\config\localconfig.vdf), the non-Steam games added in Steam (shortcuts.vdf) and
// the pictures in Steam's own cache. Pure apart from reading files, so it is tested with small made-up Steam folders.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Roda.FeatureDesktops.Games
{
    /// <summary>One game in the library: a Steam game, or a non-Steam game added in Steam (2242B).</summary>
    public sealed class SteamGame
    {
        /// <summary>Steam's number for the game. For a non-Steam game, the shortcut's number as Steam writes its
        /// picture files (unsigned).</summary>
        public uint AppId { get; set; }

        public bool IsShortcut { get; set; }
        public string Name { get; set; }

        /// <summary>The game's folder (steamapps\common\<installdir>), or a non-Steam game's start folder.</summary>
        public string InstallPath { get; set; }

        /// <summary>A non-Steam game's program file.</summary>
        public string Exe { get; set; }

        /// <summary>3983A: "Epic" or "GOG" for a game of another store, listed as a shortcut; null for Steam's own.</summary>
        public string Store { get; set; }

        /// <summary>3983A: the store launcher's link that starts the game (Epic); null when Exe starts it.</summary>
        public string LaunchLink { get; set; }

        /// <summary>3983A: the arguments Exe is started with (GOG).</summary>
        public string LaunchArgs { get; set; }

        /// <summary>The library folder it is in (for "15.0 GB on C:").</summary>
        public string LibraryPath { get; set; }

        public long SizeOnDisk { get; set; }
        public DateTime? LastPlayed { get; set; }
        public int PlaytimeMinutes { get; set; }
        public long StateFlags { get; set; }

        /// <summary>Downloading or updating now (2247B), with how far it has come (0-1), or null.</summary>
        public double? Progress { get; set; }

        public bool FullyInstalled => IsShortcut || (StateFlags & 4) != 0;

        /// <summary>Pictures from Steam's local cache (2248A); null where there is none.</summary>
        public string HeroPath { get; set; }
        public string LogoPath { get; set; }
        public string HeaderPath { get; set; }
        public string CoverPath { get; set; }

        /// <summary>The number steam://rungameid takes: the appid, or for a non-Steam game its 64-bit game id.</summary>
        public ulong GameId => IsShortcut ? ((ulong)AppId << 32) | 0x02000000UL : AppId;

        public override string ToString() => Name + " (" + AppId + ")";
    }

    public enum GameSort
    {
        LastPlayed,
        Name,
        Playtime,
        Size,
    }

    /// <summary>The library tabs (3704A: "each of these tabs has a different library"): Steam's own list, and the three
    /// parts the console library is cut into. Here, not with the console view, because the saved setting names it.</summary>
    public enum LibraryArea
    {
        Steam,
        Consoles,
        ScummVm,
        Dos,
        Epic,
        Gog,
        WebGames,
    }

    public sealed class SteamLibrary
    {
        /// <summary>Steam's own runtime parts, which have appmanifests but are not games: by number where it is
        /// certain, otherwise by the start of the name (Proton and the Linux runtimes come in many numbered versions).</summary>
        private static readonly HashSet<uint> NotGameIds = new HashSet<uint> { 228980 /* Steamworks Common Redistributables */ };

        private static readonly string[] NotGameNames = { "Steamworks Common Redistributables", "Steam Linux Runtime", "Proton " };

        public static bool IsNotAGame(uint appId, string name) =>
            NotGameIds.Contains(appId)
            || (name != null && (NotGameNames.Any(n => name.StartsWith(n, StringComparison.OrdinalIgnoreCase)) || name.Equals("Proton", StringComparison.OrdinalIgnoreCase)));

        public string SteamPath { get; private set; }
        public IReadOnlyList<string> LibraryPaths { get; private set; } = Array.Empty<string>();
        public IReadOnlyList<SteamGame> Games { get; private set; } = Array.Empty<SteamGame>();

        /// <summary>userdata\<account>, for the account last signed in; null when none was found.</summary>
        public string UserFolder { get; private set; }

        public bool Found => SteamPath != null;

        /// <summary>Steam's folder from the registry (HKCU\Software\Valve\Steam SteamPath), or null when Steam is not
        /// installed for this user.</summary>
        public static string SteamPathFromRegistry()
        {
            try
            {
                using Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
                string p = k?.GetValue("SteamPath") as string;
                if (string.IsNullOrWhiteSpace(p)) return null;
                p = System.IO.Path.GetFullPath(p.Replace('/', System.IO.Path.DirectorySeparatorChar));
                return Directory.Exists(p) ? p : null;
            }
            catch (Exception) { return null; }
        }

        /// <summary>3705B (17 Dec 2026): starts Steam with no window (steam.exe -silent) when it is not running, and
        /// returns once it answers (its ActiveProcess pid is set) or after 45 seconds, so a game started from Roda's
        /// library does not bring Steam's own window up. False when Steam could not be started.</summary>
        public static async System.Threading.Tasks.Task<bool> EnsureRunningQuietlyAsync(string steamPath)
        {
            if (IsSteamRunning()) return true;
            string exe = System.IO.Path.Combine(steamPath ?? "", "steam.exe");
            if (!File.Exists(exe)) return false;
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe, "-silent") { UseShellExecute = false })?.Dispose(); }
            catch (Exception) { return false; }
            for (int i = 0; i < 90; i++)
            {
                await System.Threading.Tasks.Task.Delay(500);
                if (SteamAnswers()) return true;
            }
            return false;
        }

        private static bool IsSteamRunning()
        {
            System.Diagnostics.Process[] found = System.Diagnostics.Process.GetProcessesByName("steam");
            foreach (System.Diagnostics.Process p in found) p.Dispose();
            return found.Length > 0;
        }

        private static bool SteamAnswers()
        {
            try
            {
                using Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam\ActiveProcess");
                return k?.GetValue("pid") is int pid && pid != 0;
            }
            catch (Exception) { return false; }
        }

        /// <summary>The Steam game running now (HKCU\Software\Valve\Steam RunningAppID), 0 for none.</summary>
        public static uint RunningAppIdFromRegistry()
        {
            try
            {
                using Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
                object v = k?.GetValue("RunningAppID");
                return v is int i && i > 0 ? (uint)i : 0;
            }
            catch (Exception) { return 0; }
        }

        /// <summary>Reads the library under a Steam folder. A missing folder gives an empty library, never an error.</summary>
        public static SteamLibrary Read(string steamPath)
        {
            var lib = new SteamLibrary();
            if (string.IsNullOrWhiteSpace(steamPath) || !Directory.Exists(steamPath)) return lib;
            lib.SteamPath = steamPath;
            lib.LibraryPaths = ReadLibraryPaths(steamPath);
            lib.UserFolder = FindUserFolder(steamPath);

            VdfNode apps = null;
            if (lib.UserFolder != null)
                apps = Vdf.ReadTextFile(System.IO.Path.Combine(lib.UserFolder, "config", "localconfig.vdf"))
                    ?.Path("UserLocalConfigStore", "Software", "Valve", "Steam", "apps");

            var games = new List<SteamGame>();
            var seen = new HashSet<uint>();
            foreach (string libPath in lib.LibraryPaths)
            {
                string steamapps = System.IO.Path.Combine(libPath, "steamapps");
                if (!Directory.Exists(steamapps)) continue;
                IEnumerable<string> manifests;
                try { manifests = Directory.EnumerateFiles(steamapps, "appmanifest_*.acf").ToList(); }
                catch (Exception) { continue; }
                foreach (string acf in manifests)
                {
                    SteamGame g = ReadManifest(acf, libPath);
                    if (g == null || IsNotAGame(g.AppId, g.Name) || !seen.Add(g.AppId)) continue;
                    AddPlaytime(g, apps?[g.AppId.ToString(CultureInfo.InvariantCulture)]);
                    FindArt(g, steamPath);
                    games.Add(g);
                }
            }
            if (lib.UserFolder != null) games.AddRange(ReadShortcuts(lib.UserFolder));
            lib.Games = games;
            return lib;
        }

        /// <summary>What changes when Steam installs, updates, plays or adds a game: the write times of the manifests,
        /// libraryfolders.vdf, localconfig.vdf and shortcuts.vdf of the library as last read (null: none yet).</summary>
        public static string Signature(SteamLibrary last)
        {
            string path = last?.SteamPath ?? SteamPathFromRegistry();
            if (path == null) return "";
            var parts = new List<string> { path };
            void Add(string file)
            {
                try { if (File.Exists(file)) parts.Add(file + "|" + File.GetLastWriteTimeUtc(file).Ticks); }
                catch (Exception) { }
            }
            Add(System.IO.Path.Combine(path, "steamapps", "libraryfolders.vdf"));
            foreach (string lib in last?.LibraryPaths ?? new[] { path })
            {
                try
                {
                    foreach (string acf in Directory.EnumerateFiles(System.IO.Path.Combine(lib, "steamapps"), "appmanifest_*.acf")) Add(acf);
                }
                catch (Exception) { }
            }
            if (last?.UserFolder != null)
            {
                Add(System.IO.Path.Combine(last.UserFolder, "config", "localconfig.vdf"));
                Add(System.IO.Path.Combine(last.UserFolder, "config", "shortcuts.vdf"));
            }
            return string.Join(";", parts);
        }

        /// <summary>Every library folder in libraryfolders.vdf, the Steam folder first and always.</summary>
        public static IReadOnlyList<string> ReadLibraryPaths(string steamPath)
        {
            var list = new List<string> { steamPath };
            VdfNode root = Vdf.ReadTextFile(System.IO.Path.Combine(steamPath, "steamapps", "libraryfolders.vdf"));
            VdfNode folders = root?["libraryfolders"] ?? root?["LibraryFolders"];
            if (folders != null)
                foreach (VdfNode f in folders.Children)
                {
                    // the newer form: "0" { "path" "..." }; the older: "1" "D:\\SteamLibrary"
                    string p = f.Value ?? f.Get("path");
                    if (string.IsNullOrWhiteSpace(p) || !int.TryParse(f.Key, out _)) continue;
                    p = Normalise(p);
                    if (!list.Any(x => string.Equals(Normalise(x), p, StringComparison.OrdinalIgnoreCase))) list.Add(p);
                }
            return list;
        }

        private static string Normalise(string p)
        {
            try { return System.IO.Path.GetFullPath(p.Replace('/', System.IO.Path.DirectorySeparatorChar)).TrimEnd(System.IO.Path.DirectorySeparatorChar); }
            catch (Exception) { return p; }
        }

        public static SteamGame ReadManifest(string acfPath, string libraryPath)
        {
            VdfNode state = Vdf.ReadTextFile(acfPath)?["AppState"];
            if (state == null || !uint.TryParse(state.Get("appid"), out uint id)) return null;
            string installDir = state.Get("installdir");
            var g = new SteamGame
            {
                AppId = id,
                Name = state.Get("name") ?? ("App " + id),
                LibraryPath = libraryPath,
                InstallPath = string.IsNullOrEmpty(installDir) ? null : System.IO.Path.Combine(libraryPath, "steamapps", "common", installDir),
                SizeOnDisk = state.GetLong("SizeOnDisk"),
                StateFlags = state.GetLong("StateFlags"),
                LastPlayed = FromUnix(state.GetLong("LastPlayed")),
            };
            g.Progress = ProgressOf(g.StateFlags, state.GetLong("BytesToDownload"), state.GetLong("BytesDownloaded"),
                state.GetLong("BytesToStage"), state.GetLong("BytesStaged"));
            return g;
        }

        /// <summary>How far a download or update has come (2247B), from the manifest's counts; null when Steam is
        /// not working on the game. Busy bits of StateFlags: update running 256, started 1024, preallocating 524288,
        /// downloading 1048576, staging 2097152, committing 4194304; or "update required" 2 with bytes still to fetch.</summary>
        public static double? ProgressOf(long flags, long toDownload, long downloaded, long toStage, long staged)
        {
            const long busy = 256 | 1024 | 524288 | 1048576 | 2097152 | 4194304;
            bool working = (flags & busy) != 0 || ((flags & 2) != 0 && toDownload > downloaded);
            if (!working) return null;
            if (toDownload > 0 && downloaded < toDownload) return Math.Clamp((double)downloaded / toDownload, 0, 1);
            if (toStage > 0 && staged < toStage) return Math.Clamp((double)staged / toStage, 0, 1);
            return toDownload > 0 || toStage > 0 ? 1.0 : 0.0;
        }

        private static void AddPlaytime(SteamGame g, VdfNode app)
        {
            if (app == null) return;
            g.PlaytimeMinutes = (int)Math.Min(int.MaxValue, Math.Max(0, app.GetLong("Playtime")));
            DateTime? last = FromUnix(app.GetLong("LastPlayed"));
            if (last != null && (g.LastPlayed == null || last > g.LastPlayed)) g.LastPlayed = last;
        }

        private static DateTime? FromUnix(long seconds) =>
            seconds <= 0 ? (DateTime?)null : DateTimeOffset.FromUnixTimeSeconds(seconds).UtcDateTime;

        /// <summary>The account last signed in: loginusers.vdf's "MostRecent" (else the newest timestamp), its 64-bit
        /// id turned into the folder number under userdata. Without loginusers.vdf, the userdata folder whose
        /// localconfig.vdf was written last.</summary>
        public static string FindUserFolder(string steamPath)
        {
            string userdata = System.IO.Path.Combine(steamPath, "userdata");
            if (!Directory.Exists(userdata)) return null;

            VdfNode users = Vdf.ReadTextFile(System.IO.Path.Combine(steamPath, "config", "loginusers.vdf"))?["users"];
            if (users != null)
            {
                VdfNode pick = users.Children.FirstOrDefault(u => u.Get("MostRecent") == "1")
                    ?? users.Children.OrderByDescending(u => u.GetLong("Timestamp")).FirstOrDefault();
                if (pick != null && ulong.TryParse(pick.Key, out ulong id64) && id64 > 76561197960265728UL)
                {
                    string folder = System.IO.Path.Combine(userdata, (id64 - 76561197960265728UL).ToString(CultureInfo.InvariantCulture));
                    if (Directory.Exists(folder)) return folder;
                }
            }

            try
            {
                return Directory.EnumerateDirectories(userdata)
                    .Where(d => uint.TryParse(System.IO.Path.GetFileName(d), out uint n) && n > 0)
                    .OrderByDescending(d =>
                    {
                        string cfg = System.IO.Path.Combine(d, "config", "localconfig.vdf");
                        return File.Exists(cfg) ? File.GetLastWriteTimeUtc(cfg) : DateTime.MinValue;
                    })
                    .FirstOrDefault();
            }
            catch (Exception) { return null; }
        }

        /// <summary>The non-Steam games added in Steam (2242B): userdata\<account>\config\shortcuts.vdf, with their
        /// pictures from config\grid where Steam has them.</summary>
        public static List<SteamGame> ReadShortcuts(string userFolder)
        {
            var list = new List<SteamGame>();
            VdfNode shortcuts = Vdf.ReadBinaryFile(System.IO.Path.Combine(userFolder, "config", "shortcuts.vdf"))?["shortcuts"];
            if (shortcuts == null) return list;
            string grid = System.IO.Path.Combine(userFolder, "config", "grid");
            foreach (VdfNode s in shortcuts.Children)
            {
                string name = s.Get("AppName") ?? s.Get("appname");
                string exe = Unquote(s.Get("Exe") ?? s.Get("exe"));
                if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(exe)) continue;
                if (!int.TryParse(s.Get("appid"), out int signed)) continue;
                uint id = unchecked((uint)signed);
                string start = Unquote(s.Get("StartDir"));
                var g = new SteamGame
                {
                    AppId = id,
                    IsShortcut = true,
                    Name = name,
                    Exe = exe,
                    InstallPath = string.IsNullOrWhiteSpace(start) ? SafeDirectory(exe) : start,
                    LastPlayed = FromUnix(s.GetLong("LastPlayTime")),
                };
                string n = id.ToString(CultureInfo.InvariantCulture);
                g.HeroPath = FirstFile(grid, n + "_hero.png", n + "_hero.jpg");
                g.LogoPath = FirstFile(grid, n + "_logo.png");
                g.HeaderPath = FirstFile(grid, n + ".png", n + ".jpg");
                g.CoverPath = FirstFile(grid, n + "p.png", n + "p.jpg");
                list.Add(g);
            }
            return list;
        }

        private static string Unquote(string s) => string.IsNullOrEmpty(s) ? s : s.Trim().Trim('"');

        private static string SafeDirectory(string file)
        {
            try { return System.IO.Path.GetDirectoryName(file); }
            catch (Exception) { return null; }
        }

        private static string FirstFile(string folder, params string[] names)
        {
            foreach (string n in names)
            {
                string p = System.IO.Path.Combine(folder, n);
                if (File.Exists(p)) return p;
            }
            return null;
        }

        /// <summary>The pictures Steam keeps in appcache\librarycache\<appid>: directly in the folder, or (newer
        /// Steam) one folder down under a hashed name.</summary>
        private static void FindArt(SteamGame g, string steamPath)
        {
            string folder = System.IO.Path.Combine(steamPath, "appcache", "librarycache", g.AppId.ToString(CultureInfo.InvariantCulture));
            if (Directory.Exists(folder))
            {
                g.HeroPath = Art(folder, "library_hero.jpg", "library_hero.png");
                g.LogoPath = Art(folder, "logo.png");
                g.HeaderPath = Art(folder, "header.jpg", "library_header.jpg");
                g.CoverPath = Art(folder, "library_600x900.jpg", "library_capsule.jpg");
            }
            else
            {
                // the older cache: loose files named <appid>_library_hero.jpg and so on
                string flat = System.IO.Path.Combine(steamPath, "appcache", "librarycache");
                string n = g.AppId.ToString(CultureInfo.InvariantCulture);
                g.HeroPath = FirstFile(flat, n + "_library_hero.jpg");
                g.LogoPath = FirstFile(flat, n + "_logo.png");
                g.HeaderPath = FirstFile(flat, n + "_header.jpg");
                g.CoverPath = FirstFile(flat, n + "_library_600x900.jpg");
            }
        }

        private static string Art(string folder, params string[] names)
        {
            string direct = FirstFile(folder, names);
            if (direct != null) return direct;
            try
            {
                foreach (string sub in Directory.EnumerateDirectories(folder))
                {
                    string p = FirstFile(sub, names);
                    if (p != null) return p;
                }
            }
            catch (Exception) { }
            return null;
        }

        /// <summary>2238C: last played first (never played last, then by name), or by name, play time or size.</summary>
        public static List<SteamGame> Sorted(IEnumerable<SteamGame> games, GameSort sort)
        {
            IEnumerable<SteamGame> g = games ?? Enumerable.Empty<SteamGame>();
            return (sort switch
            {
                GameSort.Name => g.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase),
                GameSort.Playtime => g.OrderByDescending(x => x.PlaytimeMinutes).ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase),
                GameSort.Size => g.OrderByDescending(x => x.SizeOnDisk).ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase),
                _ => g.OrderByDescending(x => x.LastPlayed ?? DateTime.MinValue).ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase),
            }).ToList();
        }

        /// <summary>The game whose folder holds this program file (or a non-Steam game's own program), or null.</summary>
        public SteamGame GameOf(string programPath)
        {
            if (string.IsNullOrEmpty(programPath)) return null;
            foreach (SteamGame g in Games)
            {
                if (g.IsShortcut)
                {
                    if (string.Equals(Normalise(g.Exe), Normalise(programPath), StringComparison.OrdinalIgnoreCase)) return g;
                    continue;
                }
                if (Under(programPath, g.InstallPath)) return g;
            }
            return null;
        }

        /// <summary>True for a program inside any Steam library's steamapps\common folder (a game, 2242B), also one
        /// installed since the library was read.</summary>
        public bool IsInLibraryFolder(string programPath) =>
            !string.IsNullOrEmpty(programPath)
            && LibraryPaths.Any(l => Under(programPath, System.IO.Path.Combine(l, "steamapps", "common")));

        /// <summary>Steam's own client windows (2241A): steam.exe and its web helper in the Steam folder.</summary>
        public bool IsSteamClient(string programPath)
        {
            if (SteamPath == null || string.IsNullOrEmpty(programPath)) return false;
            string file = System.IO.Path.GetFileName(programPath);
            return (file.Equals("steam.exe", StringComparison.OrdinalIgnoreCase)
                    || file.Equals("steamwebhelper.exe", StringComparison.OrdinalIgnoreCase))
                   && Under(programPath, SteamPath);
        }

        private static bool Under(string file, string folder)
        {
            if (string.IsNullOrEmpty(file) || string.IsNullOrEmpty(folder)) return false;
            string f = Normalise(folder) + System.IO.Path.DirectorySeparatorChar;
            return Normalise(file).StartsWith(f, StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>Text for the library and the bar.</summary>
    public static class GameText
    {
        public static string Playtime(int minutes) =>
            minutes <= 0 ? "Not played"
            : minutes < 60 ? string.Format(CultureInfo.InvariantCulture, "{0} min played", minutes)
            : string.Format(CultureInfo.InvariantCulture, "{0} h played", (minutes / 60.0).ToString(minutes < 600 ? "0.#" : "0", CultureInfo.InvariantCulture));

        public static string Size(long bytes) =>
            bytes <= 0 ? null : (bytes / 1073741824.0).ToString("0.0", CultureInfo.InvariantCulture) + " GB";

        /// <summary>"0:42" for how long a game has run (2247B).</summary>
        public static string Elapsed(TimeSpan t) =>
            t < TimeSpan.Zero ? "0:00" : ((int)t.TotalHours).ToString(CultureInfo.InvariantCulture) + ":" + t.Minutes.ToString("00", CultureInfo.InvariantCulture);
    }
}
