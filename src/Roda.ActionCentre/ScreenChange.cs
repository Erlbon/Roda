// Roda addition (25 Dec 2026, 4276A; screens off and on 4316A). Licensed under the Apache License 2.0, like the rest of this tree.
// A change of the screens that goes back by itself unless it is kept. The picture may be gone or unreadable, so nothing here
// waits for a person or for Roda's windows:
//  - the time runs on a thread of its own, so a Roda whose windows stand still goes back all the same;
//  - how the screens stood is written down first, and a second small copy of Roda is started ("/screens-back"). It puts them
//    back when Roda has ended, or has not said how it went 25 seconds after the change;
//  - Windows does not save the change until it is kept, so a restart brings the old places and resolutions back. Scale and HDR it
//    saves at once: the next Roda start finds the note and puts those back, and all of it when every copy of Roda was ended at once.
// The note is there for as long as the change is neither kept nor gone back. Whoever keeps it or goes back holds the file open
// alone meanwhile and deletes it last, so only one of the two happens, and a copy that dies on the way leaves the note behind.
// Everything here blocks: call it off the UI thread.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using ManagedShell.Common.Logging;
using Roda.Common;

namespace Roda.ActionCentre
{
    /// <summary>What the change asks of Windows. The real one is <see cref="WindowsScreens"/>; the tests give their own. The
    /// numbers are 0, or Windows' error number.</summary>
    public interface IScreenControl
    {
        /// <summary>The screens that are connected, or null when Windows does not say.</summary>
        List<LiveScreen> Read();

        /// <summary>Which screens are on, their places and resolutions, until Windows restarts. All that are on now must be in it.</summary>
        int Place(IReadOnlyList<ScreenState> screens);

        /// <summary>What Windows has saved for the screens that are connected now: which are on, places and resolutions.</summary>
        int PlaceSaved();

        /// <summary>Windows' own "Extend", as it was last used: that may leave a screen out.</summary>
        int LightAll();

        /// <summary>Windows saves the places and resolutions as they are now.</summary>
        int Save();

        /// <summary>Also an error when Windows took it and the screen still has another scale.</summary>
        int SetScale(string id, int percent);

        int SetHdr(string id, bool on);
    }

    /// <summary>How the way back went. Partly: as far as it goes, a screen is gone or Windows refused something for good. NotYet: Windows did
    /// not let it happen now (likely so while its lock screen or an administrator question shows), and it is tried again.</summary>
    public enum WayBack { Nothing, Back, Partly, NotYet }

    public sealed class ScreenChange
    {
        internal const int AccessDenied = 5, MostRefusals = 60;   // a try a second: about a minute
        private const int NoProcess = -1;   // for a second copy that must not wait for any Roda
        private const string Switch = "/screens-back", NoteName = "screens-note-";
        private static readonly TimeSpan KeepTime = TimeSpan.FromSeconds(15), GuardTime = TimeSpan.FromSeconds(25);

        private sealed record Note(List<ScreenState> Before, IReadOnlyList<ScreenState> Tried);

        private readonly object _gate = new object();
        private readonly IScreenControl _screens;
        private readonly string _folder;
        private readonly Func<string, bool> _startGuard;
        private readonly TimeSpan _time;
        private readonly Timer _timer;
        private string _note;   // the file, while a change waits
        private List<ScreenState> _before;
        private bool _placed;
        private int _refusals;
        private long _ends;

        /// <summary>The time ran out. Raised on a thread of its own, and once more after each try while the answer is NotYet.</summary>
        public event Action<WayBack> TimeUp;

        public ScreenChange() : this(new WindowsScreens(), RodaPaths.DataFolder, StartGuard, KeepTime) { }

        internal ScreenChange(IScreenControl screens, string folder, Func<string, bool> startGuard, TimeSpan time)
        {
            _screens = screens;
            _folder = folder;
            _startGuard = startGuard;
            _time = time;
            _timer = new Timer(_ => Tick());
        }

        /// <summary>A change is on the screens, neither kept nor gone back.</summary>
        public bool Waiting => _note != null;

        public TimeSpan Left => TimeSpan.FromMilliseconds(Math.Max(0, _ends - Environment.TickCount64));

        /// <summary>Makes the change and starts the time. The answer is what the person must know, or nothing; <see cref="Waiting"/>
        /// says whether there is a change to keep.</summary>
        public string Try(IReadOnlyList<ScreenState> wanted)
        {
            lock (_gate)
            {
                List<ScreenState> before = States(_screens);
                if (ScreenSets.Missing(wanted, before).Count > 0 || ScreenSets.Unknown(wanted, before).Count > 0) return "The screens are not the same as a moment ago. Nothing was changed.";
                if (wanted.All(s => s.Off)) return "One screen must stay on. Nothing was changed.";
                string note = Path.Combine(_folder, $"{NoteName}{Guid.NewGuid():N}.json");
                if (!OnDisk(() => Write(note, new Note(before, wanted))) || !_startGuard(note))
                {
                    OnDisk(() => File.Delete(note));
                    return "Roda could not make sure of the way back. Nothing was changed.";
                }
                (_note, _before, _placed, _refusals) = (note, before, !SamePlaces(before, wanted), 0);
                StartTime();
                int error = _placed ? _screens.Place(wanted) : 0;
                if (error != 0)
                    return GoBack() == WayBack.Back ? $"Windows did not take it (error {error}). Nothing was changed." : $"Windows did not take it (error {error}), and the screens do not stand as they did.";
                List<string> left = ScaleAndHdr(_screens, wanted).Left;
                if (!File.Exists(note))   // it took so long that the second copy went back: undo what was set after that
                {
                    _note = null;
                    return Words(PutBack(_screens, before, ref _refusals) == WayBack.Back ? WayBack.Back : WayBack.Partly);
                }
                OnDisk(() => File.SetLastWriteTimeUtc(note, DateTime.UtcNow));   // the second copy counts its time from here
                StartTime();
                return string.Join("\n", left.Distinct());
            }
        }

        /// <summary>The change stays. The answer is what the person must know, or nothing.</summary>
        public string Keep()
        {
            lock (_gate)
            {
                while (Waiting && Left > TimeSpan.Zero)
                {
                    try
                    {
                        using FileStream claim = Claim(_note);
                        if (claim == null)   // the second copy has put the screens back
                        {
                            _note = null;
                            break;
                        }
                        File.Delete(_note);
                    }
                    catch (Exception ex) when (IsDisk(ex))   // the second copy is at it, or another program looks at the file
                    {
                        Thread.Sleep(50);
                        continue;
                    }
                    _note = null;
                    int error = _placed ? _screens.Save() : 0;
                    return error == 0 ? "" : $"The screens stay like this until Windows restarts: Windows did not save it (error {error}).";
                }
                return "The time was out. The screens were not kept.";
            }
        }

        /// <summary>Ends the time. When the answer is NotYet it is tried again until it works, and <see cref="TimeUp"/> tells.</summary>
        public WayBack GoBack()
        {
            lock (_gate)
            {
                if (!Waiting) return WayBack.Nothing;
                _ends = Environment.TickCount64;
                WayBack back = GoBack(_screens, _note, ref _refusals);
                if (back == WayBack.Nothing) back = Compare(_screens, _before);   // the second copy was first
                if (back != WayBack.NotYet) _note = null;
                return back;
            }
        }

        public static string Words(WayBack back) => back switch
        {
            WayBack.Back => "The screens are back as they were.",
            WayBack.Partly => "Not everything is back as it was.",
            _ => "Windows does not let Roda put the screens back now. Roda tries again until it does.",
        };

        private void StartTime()
        {
            _ends = Environment.TickCount64 + (long)_time.TotalMilliseconds;
            _timer.Change(100, Timeout.Infinite);
        }

        private void Tick()
        {
            WayBack back;
            lock (_gate)
            {
                if (!Waiting) return;
                back = Left > TimeSpan.Zero ? WayBack.Nothing : GoBack();
                if (Waiting) _timer.Change(back == WayBack.NotYet ? 1000 : 100, Timeout.Infinite);
            }
            if (back != WayBack.Nothing) TimeUp?.Invoke(back);
        }

        // ---- the way back ----

        /// <summary>For the change with this note. Nothing: the note is gone, so the change is kept or has gone back.</summary>
        private static WayBack GoBack(IScreenControl screens, string note, ref int refusals)
        {
            try
            {
                using FileStream claim = Claim(note);
                if (claim == null) return WayBack.Nothing;
                WayBack back = PutBack(screens, JsonSerializer.Deserialize<Note>(claim).Before, ref refusals);
                if (back != WayBack.NotYet) File.Delete(note);
                return back;
            }
            catch (Exception ex) when (IsDisk(ex)) { return WayBack.NotYet; }   // the other copy is at it, or another program looks at the file
        }

        /// <summary>NotYet as long as Windows denies it. Any other refusal of the places is tried for about a minute only: a try that
        /// went on for good could undo what the person sets by hand meanwhile.</summary>
        private static WayBack PutBack(IScreenControl screens, List<ScreenState> before, ref int refusals)
        {
            if (ReadOrLight(screens) == null) return WayBack.NotYet;
            int error = PlacesBack(screens, before);
            bool denied = ScaleAndHdr(screens, before).Denied || error == AccessDenied || AllDark(States(screens));   // in the dark there is nothing to undo, so no end to it
            if (denied || (error != 0 && ++refusals < MostRefusals)) return WayBack.NotYet;
            return Compare(screens, before);
        }

        /// <summary>The screens. When Windows does not say, they may all be dark, so its own saved setup is asked for first.</summary>
        private static List<LiveScreen> ReadOrLight(IScreenControl screens)
        {
            if (screens.Read() is { } read) return read;
            screens.PlaceSaved();
            return screens.Read();
        }

        /// <summary>Which screens are on, places and resolutions. 0, or Windows' error number.</summary>
        private static int PlacesBack(IScreenControl screens, List<ScreenState> before)
        {
            if (SamePlaces(States(screens), before)) return 0;
            // Windows' own saved places first: they fit whatever is connected now, also when a screen was pulled out meanwhile
            int error = screens.PlaceSaved();
            List<ScreenState> now = States(screens);
            if (SamePlaces(now, before)) return 0;
            bool same = ScreenSets.Missing(before, now).Count == 0 && ScreenSets.Unknown(before, now).Count == 0;
            if (same || now.Exists(n => n.Off && before.Exists(b => b.Id == n.Id && !b.Off)))   // with other screens, only when one that was on is still dark
            {
                List<ScreenState> back = now.Select(n => before.Find(b => b.Id == n.Id) ?? n).ToList();
                error = screens.Place(same ? back : ScreenLayout.CloseUp(back));
            }
            List<ScreenState> dark = States(screens);
            if (!AllDark(dark)) return error;
            int lit = screens.Place(ScreenLayout.CloseUp(dark.Select(n => (before.Find(b => b.Id == n.Id) ?? n) with { Off = false }).ToList()));
            if (lit != 0) lit = screens.LightAll();
            return error != 0 ? error : lit;   // lit for now, and what was refused is tried again
        }

        /// <summary>A screen is connected, and none is on.</summary>
        private static bool AllDark(List<ScreenState> now) => now.Count > 0 && now.TrueForAll(s => s.Off);

        private static WayBack Compare(IScreenControl screens, List<ScreenState> before) => ScreenSets.SameSetup(States(screens), before) ? WayBack.Back : WayBack.Partly;

        /// <summary>Scale and HDR for each screen that is there and has another; one line for each that Windows did not take. Denied:
        /// Windows lets nothing be changed now.</summary>
        private static (List<string> Left, bool Denied) ScaleAndHdr(IScreenControl screens, IEnumerable<ScreenState> wanted)
        {
            var left = new List<string>();
            bool denied = false;
            foreach ((ScreenState s, ScreenState now) in WithNow())
                if (s.Hdr is bool hdr && now.Hdr != hdr) Check(screens.SetHdr(s.Id, hdr), $"{s.Name}: Windows did not change HDR.");
            foreach ((ScreenState s, ScreenState now) in WithNow())
                if (s.Scale != 0 && now.Scale != s.Scale) Check(screens.SetScale(s.Id, s.Scale), $"{s.Name}: Windows did not take a scale of {s.Scale} %, so the scale was left.");
            return (left, denied);

            void Check(int error, string words)
            {
                if (error == 0) return;
                left.Add(words);
                denied |= error == AccessDenied;
            }

            List<(ScreenState, ScreenState)> WithNow()
            {
                if (screens.Read() == null) Check(AccessDenied, "Windows does not say how the screens stand.");
                return wanted.Where(s => !s.Off).Join(States(screens).Where(s => !s.Off), s => s.Id, s => s.Id, (s, now) => (s, now)).ToList();
            }
        }

        private static List<ScreenState> States(IScreenControl screens) => (screens.Read() ?? new List<LiveScreen>()).Select(s => s.State).ToList();

        private static bool SamePlaces(IEnumerable<ScreenState> a, IEnumerable<ScreenState> b) =>
            ScreenSets.SameSetup(a.Select(s => s with { Scale = 0, Hdr = null }), b.Select(s => s with { Scale = 0, Hdr = null }));

        // ---- the note ----

        private static void Write(string path, Note note)
        {
            using var file = new FileStream(path, FileMode.CreateNew);
            JsonSerializer.Serialize(file, note);
            file.Flush(true);   // the PC may go off with the change on the screens
        }

        /// <summary>The note, held so that nobody else can open it (an IOException when somebody has). Null when it is gone.</summary>
        private static FileStream Claim(string note)
        {
            try { return new FileStream(note, FileMode.Open, FileAccess.Read, FileShare.Delete); }   // Delete: the holder itself deletes it
            catch (Exception ex) when (ex is FileNotFoundException || ex is DirectoryNotFoundException) { return null; }
        }

        private static bool IsDisk(Exception ex) => ex is IOException || ex is UnauthorizedAccessException;

        private static bool OnDisk(Action act)
        {
            try
            {
                act();
                return true;
            }
            catch (Exception ex) when (IsDisk(ex))
            {
                ShellLogger.Warning($"Screens: the note on disk: {ex.Message}");
                return false;
            }
        }

        // ---- the second copy of Roda ----

        private static string GuardName(string note) => @"Local\Roda-" + Path.GetFileNameWithoutExtension(note);

        private static bool StartGuard(string note) => StartGuard(note, Environment.ProcessId);

        private static bool StartGuard(string note, int roda)
        {
            try
            {
                using Process guard = Process.Start(new ProcessStartInfo(Environment.ProcessPath) { UseShellExecute = false, ArgumentList = { Switch, roda.ToString(), note } });
                return guard != null;
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                ShellLogger.Warning($"Screens: the copy of Roda that guards the way back did not start: {ex.Message}");
                return false;
            }
        }

        /// <summary>True when the command line is "/screens-back &lt;process&gt; &lt;note&gt;"; Main then ends.</summary>
        public static bool TryRunFromCommandLine(string[] args)
        {
            int at = Array.IndexOf(args, Switch);
            if (at < 0) return false;
            if (at + 2 >= args.Length || !int.TryParse(args[at + 1], out int id)) return true;
            Process roda = null;
            try { roda = Process.GetProcessById(id); }
            catch (ArgumentException) { }   // it has ended already
            using (roda) Guard(new WindowsScreens(), args[at + 2], wait => roda == null || roda.WaitForExit(wait), GuardTime);
            return true;
        }

        /// <summary>Waits until the change is settled (its note is gone), Roda has ended or the time is out. In the last two cases
        /// the screens go back, and it does not end before that has worked or been given up.</summary>
        internal static void Guard(IScreenControl screens, string note, Func<int, bool> rodaEnded, TimeSpan time)
        {
            using var atWork = new Mutex(false, GuardName(note));
            var clock = Stopwatch.StartNew();
            DateTime made = default;
            int refusals = 0;
            while (File.Exists(note))
            {
                DateTime written = File.GetLastWriteTimeUtc(note);
                if (written != made)   // Roda marks the note when Windows has made the change
                {
                    made = written;
                    clock.Restart();
                }
                if (!rodaEnded(250) && clock.Elapsed < time) continue;
                if (GoBack(screens, note, ref refusals) != WayBack.NotYet) return;
                Thread.Sleep(1000);
            }
        }

        /// <summary>For Roda's start: a note that is still there means that the PC or Roda went off while a change was not yet kept.</summary>
        public static void PutBackAfterCrash()
        {
            try
            {
                PutBackAtStart(new WindowsScreens(), RodaPaths.DataFolder, note => StartGuard(note, NoProcess));
            }
            catch (Exception ex)   // Roda's start must go on whatever the files hold
            {
                ShellLogger.Error("Screens: could not put the screens back: " + ex.Message);
            }
        }

        /// <summary>Only what is still as it was tried: the note may be old, and what the person has set since then stays. After a
        /// restart of Windows the places and resolutions are its own saved ones again. When the screens stay dark, a second copy takes
        /// the note over and goes on trying.</summary>
        internal static void PutBackAtStart(IScreenControl screens, string folder, Func<string, bool> startGuard)
        {
            foreach (string path in Directory.GetFiles(folder, NoteName + "*.json"))
            {
                if (Mutex.TryOpenExisting(GuardName(path), out Mutex atWork))   // its second copy still runs and does all of it
                {
                    atWork.Dispose();
                    continue;
                }
                using FileStream claim = Claim(path);
                if (claim == null) continue;
                try
                {
                    Note note = JsonSerializer.Deserialize<Note>(claim);
                    if (ReadOrLight(screens) is not { } read)
                    {
                        startGuard(path);
                        continue;
                    }
                    List<ScreenState> now = read.Select(s => s.State).ToList();
                    if (now.Count == 0) continue;   // no screen is connected: the note waits for the next start
                    bool StillTried(ScreenState s, Func<ScreenState, object> what)
                    {
                        ScreenState tried = note.Tried.First(t => t.Id == s.Id), at = now.Find(n => n.Id == s.Id && !n.Off);
                        return tried.Off || at == null ? tried.Off && at == null : Equals(what(tried), what(at));
                    }
                    // chosen before the places go back: another resolution can give another scale
                    List<ScreenState> back = note.Before.Where(s => !s.Off).Select(s => s with { Scale = StillTried(s, t => t.Scale) ? s.Scale : 0, Hdr = StillTried(s, t => t.Hdr) ? s.Hdr : null }).ToList();
                    int error = SamePlaces(now, note.Tried) || AllDark(now) ? PlacesBack(screens, note.Before) : 0;
                    if (ScaleAndHdr(screens, back).Denied || error != 0)
                    {
                        if (AllDark(States(screens))) startGuard(path);
                        continue;
                    }
                }
                catch (JsonException) { }   // cut short while it was written, so the change was never made
                File.Delete(path);
            }
        }
    }
}
