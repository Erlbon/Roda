// Roda addition (new file, 16 Dec 2026, roadmap 3ao: 2800D, 2801A, 2803A, 2804A, 2805C then B, steps E1-E3 and E5).
// Licensed under the Apache License 2.0.
// The console games in the Games room. Spoke-Otium, a program of its own (OtiumClient.cs), finds the games in the folders
// the person chose (2801A) and starts them: with ares (2800D), a part of its own on the Spokes page that Roda fetches
// from ares's releases on the person's yes and never ships (the owner, 16 Dec 2026), or with the emulator the person has for
// a newer console (2803A). Roda keeps the library file in the Roda folder (2770A), says before a game starts which system
// file its console lacks and takes it from a button (2804A), and holds the running game on the games screen as it does a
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
using Roda.Common;
using Roda.Common.Localization;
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

        private ConsoleLibrary _consoleLibrary;
        private ConsoleScan _consoleScan = ConsoleScan.None;
        private bool _consoleScanning;
        private bool _consoleRescan;
        private readonly List<FileSystemWatcher> _consoleWatchers = new List<FileSystemWatcher>();
        private System.Windows.Threading.DispatcherTimer _consoleSoon;
        private ConsoleRun _consoleRun;
        private GameLibraryWindow _consoleOwner;   // the library whose tabs hold the running game
        private bool _startingConsole;   // _consoleRun is set only once the game is up, so a second Play during the start needs its own guard

        /// <summary>A console game that is running: its program's process, for the bar and for holding its window.</summary>
        private sealed class ConsoleRun
        {
            public GameEntry Game;
            public int ProcessId;
            public string ProgramPath;
            public DateTime Started;
            public ConsoleSession Session;
            public bool Closes;   // Otium can close it as its own close button does
        }

        private static string LibraryFile => Path.Combine(GamesFolder, "library.json");
        private static string KnownFile => Path.Combine(GamesFolder, "known-games.json");   // Otium's: what it learnt about each file
        private static string CoversFolder => Path.Combine(GamesFolder, "Covers");
        private static string SystemFilesFolder => Path.Combine(GamesFolder, "System files");
        private static string SavesFolder => Path.Combine(GamesFolder, "Saves");
        private static string AresSettings => Path.Combine(GamesFolder, "ares", "settings.bml");

        /// <summary>3340A: ScummVM, a part of its own like ares, fetched from scummvm.org (3341A); Roda never ships it.
        /// Its settings file and its saves stay in the Games folder.</summary>
        internal const string ScummVmPart = "scummvm";
        private static string ScummVmConfig => Path.Combine(GamesFolder, "ScummVM", "scummvm.ini");

        /// <summary>3383A: DOSBox Staging, a part of its own like ScummVM, from its GitHub release (3342A); Roda never ships
        /// it. Roda's settings file for it is written before each DOS game (3672A).</summary>
        internal const string DosBoxPart = "dosbox-staging";
        private static string DosBoxConfig => Path.Combine(GamesFolder, "DOSBox", "roda.conf");

        /// <summary>3382A: the folder for the person's own MT-32 ROM files; Roda never fetches them.</summary>
        public static string Mt32RomsFolder => Path.Combine(GamesFolder, "MT-32 ROMs");

        /// <summary>3382A: true when the MT-32 ROM folder holds a pair ScummVM can use.</summary>
        public static bool Mt32RomsFound => new[] { "MT32", "CM32L" }.Any(kind =>
            File.Exists(Path.Combine(Mt32RomsFolder, kind + "_CONTROL.ROM")) && File.Exists(Path.Combine(Mt32RomsFolder, kind + "_PCM.ROM")));

        /// <summary>True when the ScummVM part is on the PC; the music settings only show then (3385A).</summary>
        public static bool ScummVmThere => ScummVmExe != null;

        /// <summary>True when the DOSBox Staging part is on the PC; the music settings show then too (3383A).</summary>
        public static bool DosBoxThere => DosBoxExe != null;

        /// <summary>3380A: General MIDI through FluidSynth (true) or ScummVM's own choice. Set by Roda's start from the
        /// settings; null in tests, where it is on.</summary>
        public static Func<bool> FluidSynthMusic { get; set; }

        /// <summary>3381C: the person's own SoundFont file, or empty for the one inside ScummVM. Set by Roda's start.</summary>
        public static Func<string> OwnSoundFont { get; set; }

        /// <summary>3381C: the SoundFont the music plays from; null for the one inside ScummVM. An own SoundFont that is gone
        /// falls back to GeneralUser GS, then to that one.</summary>
        private static string SoundFontNow()
        {
            string font = OwnSoundFont?.Invoke();
            return !string.IsNullOrEmpty(font) && File.Exists(font) ? font : GeneralUserSoundFont;
        }

        /// <summary>3381C: GeneralUser GS, a part of its own on the Spokes page, used as soon as it is there.</summary>
        public const string GeneralUserPartId = "generaluser-gs";

        /// <summary>GeneralUser GS's file when the part is on the PC; null when it is not.</summary>
        public static string GeneralUserSoundFont => PartExe(GeneralUserPartId, "GeneralUser-GS.sf2");

        private static string DosBoxExe => PartExe(DosBoxPart, "dosbox.exe");

        private static string ScummVmExe => PartExe(ScummVmPart, "scummvm.exe");

        /// <summary>Where a part's program is, when the part is on the PC (part id, program file); null when it is not.
        /// Set by Roda's start from the Spoke manager.</summary>
        public static Func<string, string, string> PartProgram { get; set; }

        /// <summary>Opens the Spokes page at a part and starts its Add there ("Get ares..."). Set by Roda's start.</summary>
        public static Action<string> GetPart { get; set; }

        /// <summary>Raised by Roda's start when a part was added or removed, so the console games' line is drawn again.</summary>
        public static event Action PartsChanged;

        public static void RaisePartsChanged() => PartsChanged?.Invoke();

        /// <summary>A part's program, or null when the part is not on the PC.</summary>
        private static string PartExe(string part, string program)
        {
            string exe = PartProgram?.Invoke(part, program);
            return exe != null && File.Exists(exe) ? exe : null;
        }

        #region The library and the scan (2801A, E1)

        /// <summary>Read once when the first games library opens; the file is in the Roda folder.</summary>
        private ConsoleLibrary ConsoleLibrary
        {
            get
            {
                if (_consoleLibrary != null) return _consoleLibrary;
                try { _consoleLibrary = ConsoleLibrary.Load(LibraryFile); }
                catch (Exception ex)
                {
                    ShellLogger.Warning("Games: the console library file could not be read, so it starts empty: " + ex.Message);
                    _consoleLibrary = new ConsoleLibrary();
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
            if (ConsoleLibrary.Folders.Count == 0) { ShowConsoleGames(); return; }
            _consoleScanning = true;
            ShowConsoleGames();
            string scummVm = ScummVmExe;
            Task.Run(() =>
            {
                try { return OtiumProgram.Scan(LibraryFile, KnownFile, CoversFolder, scummVm, ScummVmConfig); }
                catch (Exception ex)
                {
                    ShellLogger.Warning("Games: looking for console games: " + ex.Message);
                    return null;
                }
            }).ContinueWith(t =>
            {
                _consoleScanning = false;
                if (t.Result != null) _consoleScan = t.Result;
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
                w.Consoles.SetGames(_consoleScan, ConsoleLibrary.Folders, ConsoleLibrary.Covers, _consoleScanning);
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

        private bool _fetchingCovers;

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
            var missing = _consoleScan.Games.Where(g => g.CoverMissing).ToList();
            if (missing.Count == 0) return;
            _fetchingCovers = true;
            Task.Run(() =>
            {
                try { return OtiumProgram.FetchCovers(CoversFolder, missing); }
                catch (Exception ex)
                {
                    ShellLogger.Warning("Games: fetching covers: " + ex.Message);
                    return 0;
                }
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
            if (system.Part != null)
                return new StarterState { Name = PartNames.GetValueOrDefault(system.Part, system.Part), Found = PartExe(system.Part, system.Program) != null, PartId = system.Part };
            GameEmulator e = EmulatorWith(system.Emulator);
            if (e == null) return new StarterState();
            bool pointedAt = ConsoleLibrary.Emulators.TryGetValue(e.Id, out string pointed) && File.Exists(pointed);
            return new StarterState { Name = e.Name, Found = pointedAt || e.Found != null, EmulatorId = e.Id };
        }

        /// <summary>The names people know the parts by, where the id is not the name (as it is for ares).</summary>
        private static readonly Dictionary<string, string> PartNames = new Dictionary<string, string>
        {
            [ScummVmPart] = "ScummVM", [DosBoxPart] = "DOSBox Staging",
        };

        private GameEmulator EmulatorWith(string id) => _consoleScan.Emulators.FirstOrDefault(e => e.Id == id);

        private void ActOnConsoleGame(GameLibraryWindow owner, GameEntry g, ConsoleAction a)
        {
            if (a == ConsoleAction.OpenFolder)
            {
                // Explorer opens the folder with the game picked in it
                try { Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + g.Path + "\"") { UseShellExecute = false })?.Dispose(); }
                catch (Exception ex) { ShellLogger.Warning("Games: opening the folder of " + g.Path + ": " + ex.Message); }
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
            if (g.System == null || _startingConsole) return;
            if (EnsureRodaFolder != null && !EnsureRodaFolder(owner)) return;
            StarterState starter = StarterFor(g.System);
            if (!starter.Found && starter.PartId != null)
            {
                GetPart?.Invoke(starter.PartId);   // the Spokes page, where the person says yes to fetching it
                return;
            }
            if (!starter.Found && !PointAtEmulator(owner, starter.EmulatorId)) return;
            // 3671A: a DOS game whose program could not be told asks for it first
            dosProgram ??= g.Dos?.Program;
            if (g.Dos != null && dosProgram == null && g.Dos.Floppy == null)
            {
                ChooseDosProgram(owner, g);
                return;
            }
            _consoleOwner = owner;
            _startingConsole = true;
            _music?.Pause();
            ConsoleSession session;
            try { session = await ConsoleSession.StartAsync(RunRequest(g, dosProgram)); }
            catch (Exception ex)
            {
                TellNotStarted(g, ex.Message);
                return;
            }
            finally { _startingConsole = false; }
            GameEvent first = session.First;
            if (first.Event != "started")
            {
                // 2804A: a missing system file is said before the game starts, with a button to point at it
                if (first.Problems.FirstOrDefault(p => p.SystemFile != null) is GameProblem missing)
                {
                    bool taken;
                    _startingConsole = true;   // the library stays usable behind the question: a second Play must not ask it again
                    try { taken = await AskForSystemFile(owner, missing.SystemFile); }
                    finally { _startingConsole = false; }
                    if (taken) await PlayConsoleGame(owner, g, dosProgram);
                    return;
                }
                TellNotStarted(g, string.Join(" ", first.Problems.Select(p => p.Text)));
                return;
            }
            Started(g, first, session);
            GameEvent end = await session.Ended;
            if (end?.Problems.Count > 0) ShellLogger.Info("Games: " + g.Name + " ended: " + string.Join(" ", end.Problems.Select(p => p.Text)));
            Ended(first.ProcessId);
        }

        private object RunRequest(GameEntry g, string dosProgram) => new
        {
            game = g.Given,
            library = LibraryFile,
            programs = _consoleScan.Systems.Where(s => s.Part != null).DistinctBy(s => s.Part)
                .Select(s => (s.Part, Exe: PartExe(s.Part, s.Program))).Where(p => p.Exe != null).ToDictionary(p => p.Part, p => p.Exe),
            saves = SavesFolder,
            aresSettings = AresSettings,
            scummVmConfig = ScummVmConfig,
            dosBoxConfig = DosBoxConfig,
            dosProgram,
            fluidSynth = FluidSynthMusic?.Invoke() ?? true,   // 3380A
            soundFont = SoundFontNow(),
            mt32Roms = Mt32RomsFound ? Mt32RomsFolder : null,
            pads = _pads?.Connected,
        };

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

        private void Started(GameEntry g, GameEvent start, ConsoleSession session)
        {
            _consoleRun = new ConsoleRun { Game = g, ProcessId = start.ProcessId, ProgramPath = start.Program, Started = DateTime.Now, Session = session, Closes = start.Closes };
            _note = new PlayingNote
            {
                GamePath = g.Path, Name = g.Name, ProgramPath = start.Program, ProcessId = start.ProcessId,
                ProcessStart = ProcessStartUtc(start.ProcessId), Started = DateTime.UtcNow, LastSeen = DateTime.UtcNow,
            };
            WriteNote();
            KeepNote();
            ConsoleLibrary.LastPlayed[g.Path] = DateTime.UtcNow;
            SaveConsoleLibrary();
            ShellLogger.Info("Games: started " + g.Name + " (" + g.System.Name + ") with " + Path.GetFileName(start.Program));
            CountFrames(g.Path, start.ProcessId);
            _ = PutInTab(g.Name, start.ProcessId);
            ArrangeSoon();
        }

        /// <summary>3703A: the game's own window goes in a tab of the library. When it never shows a window, the game stays
        /// as it started (a window of its own).</summary>
        private async Task PutInTab(string name, int processId, bool focus = true)
        {
            if (_consoleOwner == null || await _consoleOwner.Tabs.AddAsync(name, processId, focus)) return;
            ShellLogger.Warning("Games: " + name + " showed no window to put in a tab");
        }

        private void Ended(int processId)
        {
            if (_consoleRun == null || _consoleRun.ProcessId != processId) return;
            AddPlayTime(_consoleRun.Game.Path, DateTime.Now - _consoleRun.Started);
            _consoleRun = null;
            _noteBeat?.Stop();
            _note = null;
            try { File.Delete(PlayingFile); }
            catch (IOException ex) { ShellLogger.Warning("Games: removing the note of the running game: " + ex.Message); }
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

        private static string PlayingFile => Path.Combine(GamesFolder, "playing.json");
        private PlayingNote _note;
        private System.Windows.Threading.DispatcherTimer _noteBeat;

        private static DateTime? ProcessStartUtc(int processId)
        {
            try
            {
                using Process p = Process.GetProcessById(processId);
                return p.StartTime.ToUniversalTime();
            }
            catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException || ex is System.ComponentModel.Win32Exception) { return null; }
        }

        private void WriteNote()
        {
            try
            {
                Directory.CreateDirectory(GamesFolder);
                _note.Write(PlayingFile);
            }
            catch (IOException ex) { ShellLogger.Warning("Games: saving the note of the running game: " + ex.Message); }
        }

        private void KeepNote()
        {
            _noteBeat ??= new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
            _noteBeat.Tick -= NoteBeat;
            _noteBeat.Tick += NoteBeat;
            _noteBeat.Start();
        }

        private void NoteBeat(object sender, EventArgs e)
        {
            _note.LastSeen = DateTime.UtcNow;
            WriteNote();
        }

        /// <summary>3981A: a game that ran when Roda last ended. The same process still running is followed again from its
        /// first start; one that has ended counts up to the last time Roda saw it running. A damaged note counts nothing.</summary>
        private void SettleNote()
        {
            PlayingNote note;
            try { note = PlayingNote.Read(PlayingFile); }
            catch (Exception ex) when (ex is IOException || ex is JsonException)
            {
                ShellLogger.Warning("Games: the note of the running game could not be read, so its time is not counted: " + ex.Message);
                note = null;
            }
            if (note == null) return;
            if (note.GamePath != null && note.IsStillRunning(ProcessStartUtc(note.ProcessId)))
            {
                _note = note;
                _consoleRun = new ConsoleRun
                {
                    Game = new GameEntry(note.GamePath, null, note.Name, 0, null), ProcessId = note.ProcessId,
                    ProgramPath = note.ProgramPath, Started = note.Started.ToLocalTime(),
                };
                KeepNote();
                GamesWhenNeeded();   // Roda has only just started: the room's window is made here
                _consoleOwner = _libraries.Values.FirstOrDefault();
                Native.ProgramPath(Native.GetForegroundWindow(), out uint front);
                _ = PutInTab(note.Name, note.ProcessId, Tabs.FocusGuard.MayTakeForeground((int)front, Environment.ProcessId, note.ProcessId));
                CountFrames(note.GamePath, note.ProcessId);
                _ = FollowRun(note.ProcessId);
                return;
            }
            if (note.GamePath != null) AddPlayTime(note.GamePath, note.KnownTime);
            try { File.Delete(PlayingFile); }
            catch (IOException ex) { ShellLogger.Warning("Games: removing the note of the running game: " + ex.Message); }
        }

        private async Task FollowRun(int processId)
        {
            try
            {
                using Process p = Process.GetProcessById(processId);
                await p.WaitForExitAsync();
            }
            catch (ArgumentException) { }
            Ended(processId);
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
        private async Task<bool> AskForSystemFile(Window owner, SystemFileOf missing)
        {
            string text = string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0} needs its {1} file.", missing.Console, missing.Type)
                + "\n\n" + "It is the console's own file, so Roda does not come with it. Point at your copy, and Roda keeps it in its folder for the next time.";
            string title = AutoTranslate.Text("A system file is needed");
            bool NotKept(Exception ex)
            {
                RodaMessage.Show(AutoTranslate.Text(string.Format(System.Globalization.CultureInfo.InvariantCulture, "Roda could not keep the file: {0}", ex.Message)), title, RodaMessageImage.Warning);
                return false;
            }
            if (!await RodaMessage.AskAsync(owner, AutoTranslate.Text(text), title, RodaMessageImage.Information, AutoTranslate.Text("Choose file..."))) return false;
            var picker = new Microsoft.Win32.OpenFileDialog { Title = string.Format(System.Globalization.CultureInfo.InvariantCulture, "The {0} {1} file", missing.Console, missing.Type) };
            if (picker.ShowDialog(owner) != true) return false;

            SystemFileAnswer answer;
            try { answer = await Task.Run(() => OtiumProgram.SystemFile(picker.FileName, missing.Console)); }
            catch (Exception ex) { return NotKept(ex); }
            if (!answer.Fits)
            {
                string wrong = answer.Found == null
                    ? "That is not a system file Roda knows: its checksum matches none of them."
                    : string.Format(System.Globalization.CultureInfo.InvariantCulture, "That is the {0} file of {1}, not of {2}.", answer.Found.Type, answer.Found.Console, missing.Console);
                RodaMessage.Show(AutoTranslate.Text(wrong), AutoTranslate.Text("Not the right file"), RodaMessageImage.Warning);
                return false;
            }
            try
            {
                Directory.CreateDirectory(SystemFilesFolder);
                string kept = Path.Combine(SystemFilesFolder, answer.KeepAs + " - " + Path.GetFileName(picker.FileName));
                File.Copy(picker.FileName, kept, overwrite: true);
                ConsoleLibrary.SystemFiles.RemoveAll(f => string.Equals(f, kept, StringComparison.OrdinalIgnoreCase));
                ConsoleLibrary.SystemFiles.Add(kept);
                SaveConsoleLibrary();
                return true;
            }
            catch (Exception ex) { return NotKept(ex); }
        }

        /// <summary>2803A: an emulator Roda did not find; the person points at its program. True when one was taken.</summary>
        private bool PointAtEmulator(Window owner, string emulatorId)
        {
            GameEmulator e = EmulatorWith(emulatorId);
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
            w.Consoles.Starter = StarterFor;
            w.Consoles.PlayMinutes = g => PlayTimes.Minutes(g.Path);
            w.Consoles.Frames = g => FramesOf(g.Path);
            w.Frames = g => FramesOf(FramesKey(g));
            w.Consoles.DosMt32 = g => Mt32RomsFound ? ConsoleLibrary.DosMt32.Contains(g.Path) : null;
            w.Consoles.Music = MusicSource;
            w.Consoles.ActionAsked += (g, a) => ActOnConsoleGame(w, g, a);
            w.Consoles.ConsoleNamed += NameConsole;
            w.Consoles.FolderAsked += () => AskForGamesFolder(w);
            w.Consoles.CoversAnswered += AnswerCovers;
            w.Consoles.EmulatorAsked += id => PointAtEmulator(w, id);
            w.Consoles.PartAsked += id => GetPart?.Invoke(id);
            // a scan, not only a redraw: ScummVM's games are found only while ScummVM is on the PC (3340A)
            // and the pads anew: they are read by Otium, which may be the part that changed
            Action redraw = () => _dispatcher.BeginInvoke(new Action(() =>
            {
                StopPads();
                StartPads();
                ScanConsoles();
            }));
            PartsChanged += redraw;
            w.Closed += (s, e) => PartsChanged -= redraw;
            w.LibraryChosen += area =>
            {
                w.Desktop.LibraryArea = area;
                Save();
                if (area == LibraryArea.Epic || area == LibraryArea.Gog) ReadStores();
            };
            SetUpWebGames(w);
            w.ShowArea(w.Desktop.LibraryArea ?? (_steam?.Found == true ? LibraryArea.Steam : LibraryArea.Consoles));
            w.Consoles.SetGames(_consoleScan, ConsoleLibrary.Folders, ConsoleLibrary.Covers, _consoleScanning);
            if (_consoleScan.Games.Count == 0 && !_consoleScanning) ScanConsoles();
            StartPads();
        }

        #region A ScummVM game's music (4224A 4225A 4226A)

        private GameMusic _music;

        private GameMusicSource MusicSource => new GameMusicSource
        {
            Player = _music ??= new GameMusic((g, id, wav) => OtiumProgram.Sound(g.Path, id, wav, FluidSynthLibrary, SoundFontNow()), IsSkipped),
            Sounds = g => OtiumProgram.Sounds(g.Path),
            MissingPart = () => FluidSynthLibrary == null ? (DosBoxPart, "DOSBox Staging") : SoundFontNow() == null ? (GeneralUserPartId, "GeneralUser GS") : null,
            GetPart = id => GetPart?.Invoke(id),
            NameOf = (g, s) => ConsoleLibrary.SoundNames.GetValueOrDefault(g.Path)?.GetValueOrDefault(s.Id),
            Rename = RenameSound,
            Skipped = IsSkipped,
            Skip = SkipSound,
        };

        /// <summary>FluidSynth comes with DOSBox Staging; Otium plays a game's notes with it.</summary>
        private static string FluidSynthLibrary => PartExe(DosBoxPart, "libfluidsynth-3.dll");

        private bool IsSkipped(GameEntry g, GameSound s) => ConsoleLibrary.SoundsSkipped.GetValueOrDefault(g.Path)?.Contains(s.Id) == true;

        private void RenameSound(GameEntry g, GameSound s, string name)
        {
            if (!ConsoleLibrary.SoundNames.TryGetValue(g.Path, out var names)) ConsoleLibrary.SoundNames[g.Path] = names = new Dictionary<string, string>();
            if (name.Length > 0) names[s.Id] = name;
            else names.Remove(s.Id);
            SaveConsoleLibrary();
        }

        private void SkipSound(GameEntry g, GameSound s, bool skip)
        {
            if (!ConsoleLibrary.SoundsSkipped.TryGetValue(g.Path, out var skipped)) ConsoleLibrary.SoundsSkipped[g.Path] = skipped = new HashSet<string>();
            if (skip) skipped.Add(s.Id);
            else skipped.Remove(s.Id);
            SaveConsoleLibrary();
        }

        #endregion

        #region Pads (3330A: read by Otium through SDL3, which comes with Roda, 3331A)

        private ConsolePads _pads;
        private bool _padsAway;

        private void StartPads()
        {
            if (_pads != null) return;
            try { _pads = new ConsolePads(a => _dispatcher.BeginInvoke(new Action(() => OnPad(a)))); }
            catch (System.ComponentModel.Win32Exception ex) { ShellLogger.Warning("Games: no pads without otium.exe: " + ex.Message); }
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
            if (w == null || w.Tabs.ShowsContent) return;   // a web game reads the pad itself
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

        /// <summary>Close game (3980A) for the running console game when it runs in ares: through Otium,
        /// which closes it as its close button does, so it saves. False for any other game, which the menu closes itself.</summary>
        private bool CloseConsoleGame(int processId)
        {
            if (_consoleRun?.Closes != true || _consoleRun.ProcessId != processId) return false;
            ShellLogger.Info("Games: closing " + _consoleRun.Game.Name);
            _consoleRun.Session.Close();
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
            _libraries.TryGetValue(d, out GameLibraryWindow w);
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
            var covers = new MenuItem { Header = "Download covers", IsCheckable = true, IsChecked = ConsoleLibrary.Covers == true };
            covers.OnTick(() => AnswerCovers(covers.IsChecked));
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
            _music?.Stop();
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
