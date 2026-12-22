// Roda addition (new file, 16 Dec 2026, roadmap 3ao: 2800D, 2801A, 2803A, 2804A, 2805C then B, steps E1-E3 and E5).
// Licensed under the Apache License 2.0.
// The console games in the Games room. Spoke-Otium finds the games in the folders the person chose (2801A) and starts
// them: with ares (2800D), a part of its own on the Spokes page that Roda fetches from ares's releases on the person's
// yes and never ships (Erlend, 16 Dec 2026), or with the emulator the person has for a newer console (2803A). Roda keeps the library file in the Roda folder (2770A), says before a game starts which system file
// its console lacks and takes it from a button (2804A), and holds the running game on the games screen as it does a
// Steam game (2243C). ScummVM's games (3340A, 17 Dec 2026) are folders that ScummVM's own detection names; ScummVM is a
// part of its own like ares, fetched from scummvm.org and checked (3341A), and starts them with its saves in the Games
// folder.

#if !RODAPE   // Spoke-Otium is not in RodaPE; the empty entry points at the end stand in for it there
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using ManagedShell.Common.Logging;
using Otium.Engine;
using Roda.FeatureDesktops.Games;

namespace Roda.FeatureDesktops
{
    public sealed partial class FeatureDesktopHost
    {
        /// <summary>2773: true when Roda may put things in its folder (asks where it is the first time). Set by Roda's
        /// start; null in tests, where the folder is always allowed.</summary>
        public static Func<Window, bool> EnsureRodaFolder { get; set; }

        /// <summary>3709A: mutes (true) or unmutes a program by its process, for the games in a background tab; set by the
        /// part that knows the sound system.</summary>
        public static Action<int, bool> MuteProgram { get; set; }

        /// <summary>3700A: the program icons that belong to a room, as a control for that room's bar; set by the part that
        /// has Windows' tray.</summary>
        public static Func<string, FrameworkElement> RoomTray { get; set; }

        private GameLibrary _consoleLibrary;
        private IReadOnlyList<GameEntry> _consoleGames = Array.Empty<GameEntry>();
        private bool _consoleScanning;
        private bool _consoleRescan;
        private readonly List<FileSystemWatcher> _consoleWatchers = new List<FileSystemWatcher>();
        private System.Windows.Threading.DispatcherTimer _consoleSoon;
        private ConsoleRun _consoleRun;
        private GameLibraryWindow _consoleOwner;   // the library whose tabs hold the running game
        private bool _startingAres;   // _consoleRun is set only once ares is up, so a second Play during the start needs its own guard

        /// <summary>A console game that is running: its program's process, for the bar and for holding its window.</summary>
        private sealed class ConsoleRun
        {
            public GameEntry Game;
            public int ProcessId;
            public string ProgramPath;
            public DateTime Started;
            public AresSession Ares;   // null for another emulator
        }

        private static string GamesFolder => Path.Combine(Roda.Places.RodaFolder.Root, "Games");
        private static string LibraryFile => Path.Combine(GamesFolder, "library.json");
        private static string CoversFolder => Path.Combine(GamesFolder, "Covers");
        private static string SystemFilesFolder => Path.Combine(GamesFolder, "System files");
        private static string SavesFolder => Path.Combine(GamesFolder, "Saves");
        private static string AresSettings => Path.Combine(GamesFolder, "ares", "settings.bml");

        /// <summary>The id of ares on the Spokes page. ares is a part of its own, fetched from its own releases on the
        /// person's yes; Roda never ships it (Erlend, 16 Dec 2026).</summary>
        internal const string AresPart = "ares";

        /// <summary>3340A: ScummVM, a part of its own like ares, fetched from scummvm.org (3341A); Roda never ships it.
        /// Its settings file and its saves stay in the Games folder.</summary>
        internal const string ScummVmPart = "scummvm";
        private static string ScummVmConfig => Path.Combine(GamesFolder, "ScummVM", "scummvm.ini");
        private static string ScummVmSaves => Path.Combine(SavesFolder, "ScummVM");

        /// <summary>3383A: DOSBox Staging, a part of its own like ScummVM, from its GitHub release (3342A); Roda never ships
        /// it. Roda's settings file for it is written before each DOS game (3672A).</summary>
        internal const string DosBoxPart = "dosbox-staging";
        private static string DosBoxConfig => Path.Combine(GamesFolder, "DOSBox", "roda.conf");

        /// <summary>3382A: the folder for the person's own MT-32 ROM files; Roda never fetches them.</summary>
        public static string Mt32RomsFolder => Path.Combine(GamesFolder, "MT-32 ROMs");

        /// <summary>3382A: true when the MT-32 ROM folder holds a pair ScummVM can use.</summary>
        public static bool Mt32RomsFound => ScummVm.HasMt32Roms(Mt32RomsFolder);

        /// <summary>True when the ScummVM part is on the PC; the music settings only show then (3385A).</summary>
        public static bool ScummVmThere => ScummVmExe != null;

        /// <summary>True when the DOSBox Staging part is on the PC; the music settings show then too (3383A).</summary>
        public static bool DosBoxThere => DosBoxExe != null;

        /// <summary>3380A: General MIDI through FluidSynth (true) or ScummVM's own choice. Set by Roda's start from the
        /// settings; null in tests, where it is on.</summary>
        public static Func<bool> FluidSynthMusic { get; set; }

        /// <summary>3381C: the person's own SoundFont file, or empty for the one inside ScummVM. Set by Roda's start.</summary>
        public static Func<string> OwnSoundFont { get; set; }

        /// <summary>The music lines (3380A-3382A) for ScummVM, from the settings and the ROM folder as they are now. An own
        /// SoundFont that is gone falls back to the one inside ScummVM.</summary>
        private static ScummVmMusic ScummVmMusicNow()
        {
            string font = OwnSoundFont?.Invoke();
            return new ScummVmMusic(FluidSynthMusic?.Invoke() ?? true,
                !string.IsNullOrEmpty(font) && File.Exists(font) ? font : GeneralUserSoundFont,
                Mt32RomsFound ? Mt32RomsFolder : null);
        }

        /// <summary>3381C: GeneralUser GS, a part of its own on the Spokes page, used as soon as it is there.</summary>
        public const string GeneralUserPartId = "generaluser-gs";

        /// <summary>GeneralUser GS's file when the part is on the PC; null when it is not.</summary>
        public static string GeneralUserSoundFont
        {
            get
            {
                string file = PartProgram?.Invoke(GeneralUserPartId, "GeneralUser-GS.sf2");
                return file != null && File.Exists(file) ? file : null;
            }
        }

        private static string DosBoxExe
        {
            get
            {
                string exe = PartProgram?.Invoke(DosBoxPart, "dosbox.exe");
                return exe != null && File.Exists(exe) ? exe : null;
            }
        }

        /// <summary>3672A: a DOS game's music, from the same SoundFont as ScummVM's (but DOSBox has none inside it, so no
        /// SoundFont file means Windows' synth) and the MT-32 ROMs when the person switched the game to MT-32.</summary>
        private DosMusic DosMusicNow(GameEntry g)
        {
            string font = OwnSoundFont?.Invoke();
            string soundFont = !(FluidSynthMusic?.Invoke() ?? true) ? null : !string.IsNullOrEmpty(font) && File.Exists(font) ? font : GeneralUserSoundFont;
            return new DosMusic(soundFont, Mt32RomsFound ? Mt32RomsFolder : null, ConsoleLibrary.DosMt32.Contains(g.Path));
        }

        private static string ScummVmExe
        {
            get
            {
                string exe = PartProgram?.Invoke(ScummVmPart, "scummvm.exe");
                return exe != null && File.Exists(exe) ? exe : null;
            }
        }

        /// <summary>Where a part's program is, when the part is on the PC (part id, program file); null when it is not.
        /// Set by Roda's start from the Spoke manager.</summary>
        public static Func<string, string, string> PartProgram { get; set; }

        /// <summary>Opens the Spokes page at a part and starts its Add there ("Get ares..."). Set by Roda's start.</summary>
        public static Action<string> GetPart { get; set; }

        /// <summary>Raised by Roda's start when a part was added or removed, so the console games' line is drawn again.</summary>
        public static event Action PartsChanged;

        public static void RaisePartsChanged() => PartsChanged?.Invoke();

        /// <summary>ares.exe from the ares part, or null when the part is not on the PC.</summary>
        private static string AresExe
        {
            get
            {
                string exe = PartProgram?.Invoke(AresPart, "ares.exe");
                return exe != null && File.Exists(exe) ? exe : null;
            }
        }

        #region The library and the scan (2801A, E1)

        /// <summary>Read once when the first games library opens; the file is in the Roda folder.</summary>
        private GameLibrary ConsoleLibrary
        {
            get
            {
                if (_consoleLibrary != null) return _consoleLibrary;
                try { _consoleLibrary = File.Exists(LibraryFile) ? GameLibrary.Load(LibraryFile) : new GameLibrary(); }
                catch (Exception ex)
                {
                    ShellLogger.Warning("Games: the console library file could not be read, so it starts empty: " + ex.Message);
                    _consoleLibrary = new GameLibrary();
                }
                return _consoleLibrary;
            }
        }

        private void SaveConsoleLibrary()
        {
            try { ConsoleLibrary.Save(LibraryFile); }
            catch (Exception ex) { ShellLogger.Warning("Games: saving the console library: " + ex.Message); }
        }

        /// <summary>Looks through the folders on a worker thread and shows the games when done. A scan asked for while one
        /// runs is done after it.</summary>
        private void ScanConsoles()
        {
            if (_consoleScanning) { _consoleRescan = true; return; }
            GameLibrary library = ConsoleLibrary;
            if (library.Folders.Count == 0) { ShowConsoleGames(); return; }
            _consoleScanning = true;
            ShowConsoleGames();
            string scummVm = ScummVmExe;
            Func<string, IReadOnlyList<ScummVmGame>> detect = scummVm == null ? null : folder =>
            {
                try { return ScummVm.Detect(scummVm, folder, ScummVmConfig); }
                catch (Exception ex)
                {
                    ShellLogger.Warning("Games: ScummVM could not look through " + folder + ": " + ex.Message);
                    return Array.Empty<ScummVmGame>();
                }
            };
            Task.Run(() =>
            {
                try { return GameScanner.Scan(library, default, detect); }
                catch (Exception ex)
                {
                    ShellLogger.Warning("Games: looking for console games: " + ex.Message);
                    return null;
                }
            }).ContinueWith(t =>
            {
                _consoleScanning = false;
                if (t.Result != null)
                {
                    _consoleGames = t.Result;
                    SaveConsoleLibrary();
                }
                ShowConsoleGames();
                WatchConsoleFolders();
                FetchCovers();
                if (_consoleRescan)
                {
                    _consoleRescan = false;
                    ScanConsoles();
                }
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        private void ShowConsoleGames()
        {
            foreach (GameLibraryWindow w in _libraries.Values)
                w.Consoles.SetGames(_consoleGames, ConsoleLibrary.Folders, ConsoleLibrary.Covers, _consoleScanning);
        }

        /// <summary>A game added to or taken from a folder is seen within a few seconds.</summary>
        private void WatchConsoleFolders()
        {
            var wanted = ConsoleLibrary.Folders.Where(Directory.Exists).ToList();
            if (_consoleWatchers.Select(w => w.Path).SequenceEqual(wanted, StringComparer.OrdinalIgnoreCase)) return;
            StopWatchingConsoleFolders();
            foreach (string folder in wanted)
            {
                try
                {
                    var w = new FileSystemWatcher(folder) { IncludeSubdirectories = true, NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.Size };
                    FileSystemEventHandler changed = (s, e) => _dispatcher.BeginInvoke(new Action(ConsoleFolderChanged));
                    w.Created += changed;
                    w.Deleted += changed;
                    w.Changed += changed;
                    w.Renamed += (s, e) => _dispatcher.BeginInvoke(new Action(ConsoleFolderChanged));
                    w.EnableRaisingEvents = true;
                    _consoleWatchers.Add(w);
                }
                catch (Exception ex) { ShellLogger.Warning("Games: watching " + folder + ": " + ex.Message); }
            }
        }

        private void StopWatchingConsoleFolders()
        {
            foreach (FileSystemWatcher w in _consoleWatchers) w.Dispose();
            _consoleWatchers.Clear();
        }

        /// <summary>A copy of many files sends many changes: one scan, three seconds after the last.</summary>
        private void ConsoleFolderChanged()
        {
            if (_consoleSoon == null)
            {
                _consoleSoon = new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Background, _dispatcher) { Interval = TimeSpan.FromSeconds(3) };
                _consoleSoon.Tick += (s, e) =>
                {
                    _consoleSoon.Stop();
                    ScanConsoles();
                };
            }
            _consoleSoon.Stop();
            _consoleSoon.Start();
        }

        /// <summary>2801A: Windows' folder picker; the folder is added and looked through at once.</summary>
        private void AskForGamesFolder(GameLibraryWindow owner)
        {
            if (EnsureRodaFolder != null && !EnsureRodaFolder(owner)) return;
            var picker = new Microsoft.Win32.OpenFolderDialog { Title = "Choose a folder with console games" };
            if (picker.ShowDialog(owner) != true) return;
            if (!ConsoleLibrary.AddFolder(picker.FolderName)) return;
            SaveConsoleLibrary();
            ScanConsoles();
        }

        private void RemoveGamesFolder(string folder)
        {
            ConsoleLibrary.Folders.RemoveAll(f => string.Equals(f, folder, StringComparison.OrdinalIgnoreCase));
            SaveConsoleLibrary();
            ScanConsoles();
        }

        private void NameConsole(GameEntry game, GameSystem system)
        {
            ConsoleLibrary.Named[game.Path] = system.Id;
            SaveConsoleLibrary();
            ScanConsoles();
        }

        #endregion

        #region Covers (E1: fetched on a yes, never shipped)

        private static readonly System.Net.Http.HttpClient CoverClient = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        private bool _fetchingCovers;

        private static string CoverOf(GameEntry g) => g.System == null ? null : GameCovers.FileFor(CoversFolder, g.System, g.Name);

        private void AnswerCovers(bool yes)
        {
            ConsoleLibrary.Covers = yes;
            SaveConsoleLibrary();
            ShowConsoleGames();
            FetchCovers();
        }

        /// <summary>Fetches the missing covers one after another, after a yes; a game libretro has no cover for is left
        /// with its drawn card.</summary>
        private void FetchCovers()
        {
            if (ConsoleLibrary.Covers != true || _fetchingCovers) return;
            var missing = _consoleGames.Where(g => g.System?.Libretro != null && !File.Exists(CoverOf(g)) && !GameCovers.TriedBefore(CoversFolder, g.System, g.Name)).ToList();
            if (missing.Count == 0) return;
            _fetchingCovers = true;
            Task.Run(async () =>
            {
                int got = 0;
                foreach (GameEntry g in missing)
                {
                    try { if (await GameCovers.FetchAsync(CoverClient, CoversFolder, g.System, g.Name)) got++; }
                    catch (Exception ex) { Debug.WriteLine("Games: cover for " + g.Name + ": " + ex.Message); }
                }
                return got;
            }).ContinueWith(t =>
            {
                _fetchingCovers = false;
                if (t.Result > 0)
                {
                    foreach (GameLibraryWindow w in _libraries.Values) w.Consoles.ForgetPictures();
                    ShowConsoleGames();
                }
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        #endregion

        #region Starting a game (E3, E4, E5; 2804A)

        /// <summary>How a console's games are started on this PC, for the game's line.</summary>
        private StarterState StarterFor(GameSystem system)
        {
            if (system.Ares != null) return new StarterState { Name = "ares", Found = AresExe != null, PartId = AresPart };
            if (system == GameSystems.ScummVm) return new StarterState { Name = "ScummVM", Found = ScummVmExe != null, PartId = ScummVmPart };
            if (system == GameSystems.Dos) return new StarterState { Name = "DOSBox Staging", Found = DosBoxExe != null, PartId = DosBoxPart };
            Emulator e = Emulators.WithId(system.Emulator);
            if (e == null) return new StarterState();
            return new StarterState { Name = e.Name, Found = Emulators.Find(e, ConsoleLibrary) != null, EmulatorId = e.Id };
        }

        private void ActOnConsoleGame(GameLibraryWindow owner, GameEntry g, ConsoleAction a)
        {
            if (a == ConsoleAction.OpenFolder)
            {
                // Explorer opens the folder with the game picked in it
                try { Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + g.Path + "\"") { UseShellExecute = false })?.Dispose(); }
                catch (Exception ex) { Debug.WriteLine("Games: opening the folder of " + g.Path + ": " + ex.Message); }
                return;
            }
            if (a == ConsoleAction.ChooseProgram) { ChooseDosProgram(owner, g); return; }
            if (a == ConsoleAction.SwitchMusic)
            {
                if (!ConsoleLibrary.DosMt32.Remove(g.Path)) ConsoleLibrary.DosMt32.Add(g.Path);
                SaveConsoleLibrary();
                ShowConsoleGames();
                return;
            }
            _ = PlayConsoleGame(owner, g, a == ConsoleAction.RunSetup ? g.Dos?.Setups.FirstOrDefault() : null);
        }

        private async Task PlayConsoleGame(GameLibraryWindow owner, GameEntry g, string dosProgram = null)
        {
            if (_consoleRun != null && IsRunning(_consoleRun.ProcessId))
            {
                Alert?.Invoke("games-console-running", "A console game is running",
                    string.Format(System.Globalization.CultureInfo.InvariantCulture, "Leave {0} first (Escape), then start the next game.", _consoleRun.Game.Name));
                return;
            }
            if (g.System == null || _startingAres) return;
            if (EnsureRodaFolder != null && !EnsureRodaFolder(owner)) return;
            _consoleOwner = owner;
            if (g.System.Ares != null) await PlayWithAres(owner, g);
            else if (g.ScummVm != null) PlayWithScummVm(g);
            else if (g.Dos != null) PlayWithDosBox(owner, g, dosProgram ?? g.Dos.Program);
            else PlayWithEmulator(owner, g);
        }

        /// <summary>Starts a DOS game, or its setup (3673A), in DOSBox Staging. A game whose program Roda could not tell
        /// asks for it first (3671A).</summary>
        private void PlayWithDosBox(GameLibraryWindow owner, GameEntry g, string program)
        {
            string exe = DosBoxExe;
            if (exe == null)
            {
                GetPart?.Invoke(DosBoxPart);   // the Spokes page, where the person says yes to fetching it
                return;
            }
            if (program == null && g.Dos.Floppy == null)
            {
                ChooseDosProgram(owner, g);
                return;
            }
            try
            {
                Process p = DosBox.Start(exe, g.Dos, program, DosBoxConfig, DosMusicNow(g));
                Started(g, p.Id, exe);
                p.EnableRaisingEvents = true;
                p.Exited += (s, ev) => _dispatcher.BeginInvoke(new Action(() => Ended(p.Id)));
            }
            catch (Exception ex) { TellNotStarted(g, ex.Message); }
        }

        /// <summary>3671A: the person picks the program that starts a DOS game, from its folder; Roda remembers it.</summary>
        private void ChooseDosProgram(Window owner, GameEntry g)
        {
            var picker = new Microsoft.Win32.OpenFileDialog
            {
                Title = string.Format(System.Globalization.CultureInfo.InvariantCulture, "The program that starts {0}", g.Name),
                InitialDirectory = g.Dos.Folder,
                Filter = "DOS programs (*.exe;*.com;*.bat)|*.exe;*.com;*.bat",
            };
            if (picker.ShowDialog(owner) != true) return;
            ConsoleLibrary.DosPrograms[g.Dos.Folder] = picker.FileName;
            SaveConsoleLibrary();
            ScanConsoles();
        }

        private void PlayWithScummVm(GameEntry g)
        {
            string exe = ScummVmExe;
            if (exe == null)
            {
                GetPart?.Invoke(ScummVmPart);   // the Spokes page, where the person says yes to fetching it
                return;
            }
            try { ScummVm.WriteMusic(ScummVmConfig, ScummVmMusicNow()); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                ShellLogger.Warning("Games: ScummVM's music lines could not be written, so it plays with what its settings file had: " + ex.Message);
            }
            try
            {
                Process p = ScummVm.Start(exe, g.ScummVm, ScummVmSaves, ScummVmConfig);
                Started(g, p.Id, exe);
                p.EnableRaisingEvents = true;
                p.Exited += (s, ev) => _dispatcher.BeginInvoke(new Action(() => Ended(p.Id)));
            }
            catch (Exception ex) { TellNotStarted(g, ex.Message); }
        }

        private async Task PlayWithAres(GameLibraryWindow owner, GameEntry g)
        {
            string ares = AresExe;
            if (ares == null)
            {
                GetPart?.Invoke(AresPart);   // the Spokes page, where the person says yes to fetching it
                return;
            }
            var start = new AresStart(ares, g.Path, AresSettings)
            {
                Console = g.System.Ares,
                SystemFilePaths = ConsoleLibrary.SystemFiles,
                SavesFolder = SavesFolder,
                Pads = _pads?.Connected ?? Array.Empty<ConnectedPad>(),
            };
            // 2804A: a missing system file is said before ares starts, with a button to point at it
            IReadOnlyList<AresProblem> before = AresLauncher.Check(start, out _, out _);
            if (before.OfType<SystemFileMissing>().FirstOrDefault() is SystemFileMissing missing)
            {
                if (AskForSystemFile(owner, g.System.Ares, missing)) await PlayWithAres(owner, g);
                return;
            }
            AresStartResult result;
            _startingAres = true;
            try { result = await AresLauncher.StartAsync(start); }
            finally { _startingAres = false; }
            if (!result.Started)
            {
                if (result.Problems.OfType<SystemFileMissing>().FirstOrDefault() is SystemFileMissing said)
                {
                    if (AskForSystemFile(owner, g.System.Ares, said)) await PlayWithAres(owner, g);
                    return;
                }
                TellNotStarted(g, string.Join(" ", result.Problems.Select(p => p.Text)));
                return;
            }
            Started(g, result.Session.ProcessId, ares);
            _consoleRun.Ares = result.Session;
            AresEnd end = await result.Session.Ended;
            if (end.Problems.Count > 0) ShellLogger.Info("Games: ares ended: " + string.Join(" ", end.Problems.Select(p => p.Text)));
            Ended(result.Session.ProcessId);
        }

        private void PlayWithEmulator(GameLibraryWindow owner, GameEntry g)
        {
            Emulator e = Emulators.WithId(g.System.Emulator);
            string exe = e == null ? null : Emulators.Find(e, ConsoleLibrary);
            if (exe == null)
            {
                if (e != null && PointAtEmulator(owner, e.Id)) PlayWithEmulator(owner, g);
                return;
            }
            try
            {
                Process p = Emulators.Start(e, exe, g.Path);
                Started(g, p.Id, exe);
                p.EnableRaisingEvents = true;
                p.Exited += (s, ev) => _dispatcher.BeginInvoke(new Action(() => Ended(p.Id)));
            }
            catch (Exception ex) { TellNotStarted(g, ex.Message); }
        }

        private void Started(GameEntry g, int processId, string programPath)
        {
            _consoleRun = new ConsoleRun { Game = g, ProcessId = processId, ProgramPath = programPath, Started = DateTime.Now };
            ConsoleLibrary.LastPlayed[g.Path] = DateTime.UtcNow;
            SaveConsoleLibrary();
            ShellLogger.Info("Games: started " + g.Name + " (" + g.System.Name + ") with " + Path.GetFileName(programPath));
            _ = PutInTab(g.Name, processId);
            ArrangeSoon();
        }

        /// <summary>3703A: the game's own window goes in a tab of the library. When it never shows a window, the game stays
        /// as it started (a window of its own).</summary>
        private async Task PutInTab(string name, int processId)
        {
            if (_consoleOwner == null || await _consoleOwner.Tabs.AddAsync(name, processId)) return;
            ShellLogger.Warning("Games: " + name + " showed no window to put in a tab");
        }

        private void Ended(int processId)
        {
            if (_consoleRun == null || _consoleRun.ProcessId != processId) return;
            AddPlayTime(_consoleRun.Game.Path, DateTime.Now - _consoleRun.Started);
            _consoleRun = null;
            ScanConsoles();   // last played, in the library's line
            ArrangeSoon();
        }

        private static string PlayTimeFile => Path.Combine(GamesFolder, "playtime.json");
        private PlayTime _playTime;

        private PlayTime PlayTimes
        {
            get
            {
                if (_playTime != null) return _playTime;
                try { _playTime = PlayTime.Load(PlayTimeFile); }
                catch (Exception ex) when (ex is IOException || ex is JsonException)
                {
                    ShellLogger.Warning("Games: the play time file could not be read, so it starts empty: " + ex.Message);
                    _playTime = PlayTime.Load(null);
                }
                return _playTime;
            }
        }

        /// <summary>3981A: the time a game Roda started has run, added when it ends.</summary>
        private void AddPlayTime(string gamePath, TimeSpan played)
        {
            PlayTimes.Add(gamePath, played);
            try
            {
                Directory.CreateDirectory(GamesFolder);
                PlayTimes.Save(PlayTimeFile);
            }
            catch (IOException ex) { ShellLogger.Warning("Games: saving the play time: " + ex.Message); }
        }

        private static bool IsRunning(int processId)
        {
            try
            {
                using Process p = Process.GetProcessById(processId);
                return !p.HasExited;
            }
            catch (ArgumentException) { return false; }
            catch (InvalidOperationException) { return false; }
        }

        private void TellNotStarted(GameEntry g, string why)
        {
            ShellLogger.Warning("Games: " + g.Name + " did not start: " + why);
            Alert?.Invoke("games-console-failed", string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0} did not start", g.Name), why);
        }

        /// <summary>
        /// 2804A: says which system file the console lacks and that Roda does not come with it, and takes it from a file
        /// picker. A file ares names a checksum for must match it; the file is copied into the Roda folder, so the game
        /// still starts when the original is moved. True when a file was taken.
        /// </summary>
        private bool AskForSystemFile(Window owner, AresConsole console, SystemFileMissing missing)
        {
            string text = string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0} needs its {1} file.", console.Name, missing.Type)
                + "\n\n" + "It is the console's own file, so Roda does not come with it. Point at your copy, and Roda keeps it in its folder for the next time.";
            if (MessageBox.Show(owner, text, "A system file is needed", MessageBoxButton.OKCancel, MessageBoxImage.Information) != MessageBoxResult.OK) return false;
            var picker = new Microsoft.Win32.OpenFileDialog { Title = string.Format(System.Globalization.CultureInfo.InvariantCulture, "The {0} {1} file", console.Name, missing.Type) };
            if (picker.ShowDialog(owner) != true) return false;

            bool checkable = console.SystemFiles.Any(f => f.Sha256 != null);
            FoundSystemFile found = AresConsoles.IdentifySystemFile(picker.FileName);
            if (checkable && (found == null || found.Console != console))
            {
                MessageBox.Show(owner, found == null
                        ? "That is not a system file Roda knows: its checksum matches none of them."
                        : string.Format(System.Globalization.CultureInfo.InvariantCulture, "That is the {0} file of {1}, not of {2}.", found.File.Type, found.Console.Name, console.Name),
                    "Not the right file", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }
            try
            {
                Directory.CreateDirectory(SystemFilesFolder);
                string kept = Path.Combine(SystemFilesFolder, console.SettingsName + " - " + Path.GetFileName(picker.FileName));
                File.Copy(picker.FileName, kept, overwrite: true);
                ConsoleLibrary.SystemFiles.RemoveAll(f => string.Equals(f, kept, StringComparison.OrdinalIgnoreCase));
                ConsoleLibrary.SystemFiles.Add(kept);
                SaveConsoleLibrary();
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(owner, string.Format(System.Globalization.CultureInfo.InvariantCulture, "Roda could not keep the file: {0}", ex.Message), "A system file is needed", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }
        }

        /// <summary>2803A: an emulator Roda did not find; the person points at its program. True when one was taken.</summary>
        private bool PointAtEmulator(Window owner, string emulatorId)
        {
            Emulator e = Emulators.WithId(emulatorId);
            if (e == null) return false;
            var picker = new Microsoft.Win32.OpenFileDialog
            {
                Title = string.Format(System.Globalization.CultureInfo.InvariantCulture, "Where is {0}?", e.Name),
                Filter = e.Name + "|" + string.Join(";", e.ExeNames),
            };
            if (picker.ShowDialog(owner) != true) return false;
            ConsoleLibrary.Emulators[e.Id] = picker.FileName;
            SaveConsoleLibrary();
            ShowConsoleGames();
            return true;
        }

        #endregion

        #region The library window, the menu and the bar

        /// <summary>Wires a new library window's console side and shows it (called from PlaceLibraries).</summary>
        private List<SteamGame> _epicGames = new List<SteamGame>();
        private List<SteamGame> _gogGames = new List<SteamGame>();

        /// <summary>3983A: the games of Epic and GOG, read from their local files (nothing is sent); read again each time
        /// one of their tabs is turned to.</summary>
        private void ReadStores()
        {
            _epicGames = StoreLibraries.ReadEpic(StoreLibraries.EpicManifests);
            _gogGames = StoreLibraries.ReadGog();
            foreach (GameLibraryWindow w in _libraries.Values) ShowStores(w);
        }

        private void ShowStores(GameLibraryWindow w)
        {
            w.SetStoreGames(LibraryArea.Epic, SteamLibrary.Sorted(_epicGames, w.Desktop.Sort), "No games from the Epic Games Launcher are installed on this PC.");
            w.SetStoreGames(LibraryArea.Gog, SteamLibrary.Sorted(_gogGames, w.Desktop.Sort), "No games from GOG are installed on this PC.");
        }

        /// <summary>The Epic or GOG game whose folder holds this program, or null.</summary>
        private SteamGame StoreGameOf(string programPath)
        {
            if (string.IsNullOrEmpty(programPath)) return null;
            return _epicGames.Concat(_gogGames).FirstOrDefault(g => !string.IsNullOrEmpty(g.InstallPath)
                && programPath.StartsWith(g.InstallPath.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase));
        }

        private void SetUpConsoles(GameLibraryWindow w)
        {
            ReadStores();
            w.Consoles.CoverPath = CoverOf;
            w.Consoles.Starter = StarterFor;
            w.Consoles.PlayMinutes = g => PlayTimes.Minutes(g.Path);
            w.Consoles.DosMt32 = g => Mt32RomsFound ? ConsoleLibrary.DosMt32.Contains(g.Path) : null;
            w.Consoles.ActionAsked += (g, a) => ActOnConsoleGame(w, g, a);
            w.Consoles.ConsoleNamed += NameConsole;
            w.Consoles.FolderAsked += () => AskForGamesFolder(w);
            w.Consoles.CoversAnswered += AnswerCovers;
            w.Consoles.EmulatorAsked += id => PointAtEmulator(w, id);
            w.Consoles.PartAsked += id => GetPart?.Invoke(id);
            // a scan, not only a redraw: ScummVM's games are found only while ScummVM is on the PC (3340A)
            Action redraw = () => _dispatcher.BeginInvoke(new Action(ScanConsoles));
            PartsChanged += redraw;
            w.Closed += (s, e) => PartsChanged -= redraw;
            w.LibraryChosen += area =>
            {
                w.Desktop.LibraryArea = area;
                Save();
                if (area == LibraryArea.Epic || area == LibraryArea.Gog) ReadStores();
            };
            w.ShowArea(w.Desktop.LibraryArea ?? (_steam?.Found == true ? LibraryArea.Steam : LibraryArea.Consoles));
            w.Consoles.SetGames(_consoleGames, ConsoleLibrary.Folders, ConsoleLibrary.Covers, _consoleScanning);
            if (_consoleGames.Count == 0 && !_consoleScanning) ScanConsoles();
            StartPads();
        }

        #region Pads (3330A: read through SDL3, which comes with Roda, 3331A)

        private PadReader _pads;
        private bool _padsAway;

        private void StartPads()
        {
            if (_pads != null) return;
            try { _pads = new PadReader(); }
            catch (DllNotFoundException ex)
            {
                ShellLogger.Warning("Games: no pads without SDL3.dll beside Roda.exe: " + ex.Message);
                return;
            }
            _pads.Acted += a => _dispatcher.BeginInvoke(new Action(() => OnPad(a)));
        }

        /// <summary>A pad drives the library only while one of Roda's own windows is in front, so a press in a game or
        /// another program does nothing here; the press that brings Roda back is ignored too.</summary>
        private void OnPad(PadAction action)
        {
            IntPtr foreground = Native.GetForegroundWindow();
            Native.GetWindowThreadProcessId(foreground, out uint pid);
            if (_gameMenu != null)
            {
                // the menu over a game is Roda's own window, so the pad moves in it
                System.Windows.Input.Key? menuKey = action switch
                {
                    PadAction.Up => System.Windows.Input.Key.Up,
                    PadAction.Down => System.Windows.Input.Key.Down,
                    PadAction.Left => System.Windows.Input.Key.Left,
                    PadAction.Right => System.Windows.Input.Key.Right,
                    PadAction.Accept => System.Windows.Input.Key.Enter,
                    _ => System.Windows.Input.Key.Escape,   // Back, and Guide/PS again
                };
                _gameMenu.Press(menuKey.Value);
                return;
            }
            if (action == PadAction.Leave)
            {
                OpenGameMenu();   // 3980A: Guide/PS, or Select and Start together, opens the menu over the game in front
                return;
            }
            if (pid != (uint)Environment.ProcessId)
            {
                _padsAway = true;
                return;
            }
            if (_padsAway)
            {
                _padsAway = false;
                _pads.Reset();
                return;
            }
            GameLibraryWindow w = _libraries.Values.FirstOrDefault(l => new System.Windows.Interop.WindowInteropHelper(l).Handle == foreground)
                ?? _libraries.Values.FirstOrDefault(l => l.IsVisible);
            if (w == null) return;
            if (action == PadAction.Back)
            {
                w.PadSwitchSide();
                return;
            }
            System.Windows.Input.Key? key = action switch
            {
                PadAction.Up => System.Windows.Input.Key.Up,
                PadAction.Down => System.Windows.Input.Key.Down,
                PadAction.Left => System.Windows.Input.Key.Left,
                PadAction.Right => System.Windows.Input.Key.Right,
                PadAction.Accept => System.Windows.Input.Key.Enter,
                _ => null,
            };
            if (key != null) w.PadKey(key.Value);
        }

        /// <summary>Close game (3980A) for the running console game when it runs in ares: through ares's own session,
        /// which closes as its close button does, so it saves. False for any other game, which the menu closes itself.</summary>
        private bool CloseConsoleGame(int processId)
        {
            if (_consoleRun?.Ares == null || _consoleRun.ProcessId != processId) return false;
            ShellLogger.Info("Games: closing " + _consoleRun.Game.Name);
            _ = _consoleRun.Ares.CloseAsync(TimeSpan.FromSeconds(5));
            return true;
        }

        private void StopPads()
        {
            _pads?.Dispose();
            _pads = null;
        }

        #endregion

        /// <summary>The Games menu's console lines: the folders (2801A) and the covers.</summary>
        private void FillConsolesMenu(FeatureDesktop d, ItemsControl menu)
        {
            _libraries.TryGetValue(d.MonitorId, out GameLibraryWindow w);
            var folders = new MenuItem { Header = "Console games folders" };
            foreach (string folder in ConsoleLibrary.Folders)
            {
                var item = new MenuItem { Header = folder };
                var remove = new MenuItem { Header = "Stop looking here" };
                string captured = folder;
                remove.Click += (s, e) => RemoveGamesFolder(captured);
                item.Items.Add(remove);
                folders.Items.Add(item);
            }
            if (ConsoleLibrary.Folders.Count > 0) folders.Items.Add(new Separator());
            var add = new MenuItem { Header = ConsoleLibrary.Folders.Count == 0 ? "Choose a games folder..." : "Add another folder...", IsEnabled = w != null };
            add.Click += (s, e) => AskForGamesFolder(w);
            folders.Items.Add(add);
            menu.Items.Add(folders);
            var covers = new MenuItem { Header = "Fetch covers", IsCheckable = true, IsChecked = ConsoleLibrary.Covers == true };
            covers.Click += (s, e) => AnswerCovers(covers.IsChecked);
            menu.Items.Add(covers);
        }

        /// <summary>The running console game's program, so its windows count as a game's (moved to and held on the games
        /// screen, the bars stepping aside).</summary>
        private bool IsConsoleGameProgram(string programPath) =>
            _consoleRun != null && string.Equals(programPath, _consoleRun.ProgramPath, StringComparison.OrdinalIgnoreCase);

        /// <summary>The console game's name and how long it has run, for the bar.</summary>
        private string ConsoleGameNameOnBar(string programPath)
        {
            if (!IsConsoleGameProgram(programPath)) return null;
            return _consoleRun.Game.Name + " · " + GameText.Elapsed(DateTime.Now - _consoleRun.Started);
        }

        private void CloseConsoles()
        {
            StopWatchingConsoleFolders();
            _consoleSoon?.Stop();
            StopPads();
        }

        #endregion
    }
}
#else
using System.Windows.Controls;
using Roda.FeatureDesktops.Games;

namespace Roda.FeatureDesktops
{
    public sealed partial class FeatureDesktopHost
    {
        private void SetUpConsoles(GameLibraryWindow w) { }

        private void FillConsolesMenu(FeatureDesktop d, ItemsControl menu) { }

        private bool IsConsoleGameProgram(string programPath) => false;

        private string ConsoleGameNameOnBar(string programPath) => null;

        private SteamGame StoreGameOf(string programPath) => null;

        private bool CloseConsoleGame(int processId) => false;

        private void CloseConsoles() { }
    }
}
#endif
