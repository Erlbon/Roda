// Roda addition (25 Dec 2026, 4276A). Licensed under the Apache License 2.0, like the rest of this tree.
// A change of the screens that goes back by itself unless it is kept. The picture may be gone or unreadable, so nothing here
// waits for a person or for Roda's windows:
//  - the time runs on a thread of its own, so a Roda whose windows stand still goes back all the same;
//  - how the screens stood is written down first, and a second small copy of Roda is started ("/screens-back"). It puts them
//    back when Roda has ended, or has not said how it went after 25 seconds;
//  - Windows does not save the change until it is kept, so a restart brings the old places and resolutions back. Scale and HDR it
//    saves at once: the next Roda start finds the note and puts those back.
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
    /// <summary>What the change asks of Windows. The real one is <see cref="WindowsScreens"/>; the tests give their own.</summary>
    public interface IScreenControl
    {
        /// <summary>The screens in use, or null when Windows does not say.</summary>
        List<LiveScreen> Read();

        /// <summary>Places and resolutions, for all of the screens in use, until Windows restarts. 0, or Windows' error number.</summary>
        int Place(IReadOnlyList<ScreenState> screens);

        /// <summary>The places and resolutions Windows has saved for the screens that are connected now.</summary>
        void PlaceSaved();

        /// <summary>Windows saves the places and resolutions as they are now. 0, or Windows' error number.</summary>
        int Save();

        /// <summary>False when the screen did not end up at that scale.</summary>
        bool SetScale(string id, int percent);

        bool SetHdr(string id, bool on);
    }

    public sealed class ScreenChange
    {
        private const string Switch = "/screens-back";
        private static readonly TimeSpan KeepTime = TimeSpan.FromSeconds(15), GuardTime = TimeSpan.FromSeconds(25);
        private static string WindowsNote => Path.Combine(RodaPaths.DataFolder, "screens-note.json");

        private sealed record Note(string Change, List<ScreenState> Before);

        private readonly object _gate = new object();
        private readonly IScreenControl _screens;
        private readonly string _notePath;
        private readonly Func<string, bool> _startGuard;
        private readonly TimeSpan _time;
        private readonly Timer _timer;
        private List<ScreenState> _before;   // while a change waits to be kept
        private bool _placed;
        private long _ends;

        /// <summary>The time ran out and the screens went back. True when they stand as they did. Raised on a thread of its own.</summary>
        public event Action<bool> TimeUp;

        public ScreenChange() : this(new WindowsScreens(), WindowsNote, StartGuard, KeepTime) { }

        internal ScreenChange(IScreenControl screens, string notePath, Func<string, bool> startGuard, TimeSpan time)
        {
            _screens = screens;
            _notePath = notePath;
            _startGuard = startGuard;
            _time = time;
            _timer = new Timer(_ =>
            {
                if (GoBack() is bool back) TimeUp?.Invoke(back);
            });
        }

        /// <summary>A change is on the screens and not yet kept.</summary>
        public bool Waiting => _before != null;

        public TimeSpan Left => TimeSpan.FromMilliseconds(Math.Max(0, _ends - Environment.TickCount64));

        /// <summary>Makes the change and starts the time. The answer is what the person must know, or nothing; <see cref="Waiting"/>
        /// says whether there is a change to keep.</summary>
        public string Try(IReadOnlyList<ScreenState> wanted)
        {
            lock (_gate)
            {
                List<ScreenState> before = States(_screens);
                if (!ScreenSets.SameScreens(before, wanted)) return "The screens are not the same as a moment ago. Nothing was changed.";
                string change = Guid.NewGuid().ToString("N");
                if (!WriteNote(new Note(change, before)) || !_startGuard(change))
                {
                    DropNote();
                    return "Roda could not make sure of the way back. Nothing was changed.";
                }
                _placed = !SamePlaces(before, wanted);
                int error = _placed ? _screens.Place(wanted) : 0;
                if (error != 0)
                {
                    bool back = PutBack(_screens, before);
                    DropNote();
                    return back ? $"Windows did not take it (error {error}). Nothing was changed." : $"Windows did not take it (error {error}), and the screens do not stand as they did.";
                }
                List<string> left = ScaleAndHdr(_screens, wanted);
                _before = before;
                _ends = Environment.TickCount64 + (long)_time.TotalMilliseconds;
                _timer.Change(_time, Timeout.InfiniteTimeSpan);
                return string.Join("\n", left);
            }
        }

        /// <summary>The change stays. The answer is what the person must know, or nothing.</summary>
        public string Keep()
        {
            lock (_gate)
            {
                if (_before == null || !File.Exists(_notePath))   // the note is gone when the other copy of Roda has put the screens back
                {
                    _before = null;
                    return "The time was out, and the screens had gone back.";
                }
                _timer.Change(Timeout.Infinite, Timeout.Infinite);
                DropNote();
                _before = null;
                int error = _placed ? _screens.Save() : 0;
                return error == 0 ? "" : $"The screens stay like this until Windows restarts: Windows did not save it (error {error}).";
            }
        }

        /// <summary>True when the screens stand as they did before the change, null when no change was waiting.</summary>
        public bool? GoBack()
        {
            lock (_gate)
            {
                if (_before == null) return null;
                _timer.Change(Timeout.Infinite, Timeout.Infinite);
                bool back = PutBack(_screens, _before);
                DropNote();
                _before = null;
                return back;
            }
        }

        // ---- the way back ----

        private static bool PutBack(IScreenControl screens, List<ScreenState> before)
        {
            if (!SamePlaces(States(screens), before))
            {
                // Windows' own saved places first: they fit whatever is connected now, also when a screen was pulled out meanwhile
                screens.PlaceSaved();
                List<ScreenState> now = States(screens);
                if (ScreenSets.SameScreens(now, before) && !SamePlaces(now, before)) screens.Place(before);
            }
            ScaleAndHdr(screens, before);
            return ScreenSets.SameSetup(States(screens), before);
        }

        /// <summary>Scale and HDR for each screen that is there and has another; one line for each that Windows did not take.</summary>
        private static List<string> ScaleAndHdr(IScreenControl screens, IReadOnlyList<ScreenState> wanted)
        {
            var left = new List<string>();
            foreach ((ScreenState s, ScreenState now) in WithNow())
                if (s.Hdr is bool hdr && now.Hdr != hdr && !screens.SetHdr(s.Id, hdr)) left.Add($"{s.Name}: Windows did not change HDR.");
            foreach ((ScreenState s, ScreenState now) in WithNow())
                if (s.Scale != 0 && now.Scale != s.Scale && !screens.SetScale(s.Id, s.Scale)) left.Add($"{s.Name}: Windows did not take a scale of {s.Scale} %, so the scale was left.");
            return left;

            List<(ScreenState, ScreenState)> WithNow() => wanted.Join(States(screens), s => s.Id, s => s.Id, (s, now) => (s, now)).ToList();
        }

        private static List<ScreenState> States(IScreenControl screens) => (screens.Read() ?? new List<LiveScreen>()).Select(s => s.State).ToList();

        private static bool SamePlaces(IEnumerable<ScreenState> a, IEnumerable<ScreenState> b) =>
            ScreenSets.SameSetup(a.Select(s => s with { Scale = 0, Hdr = null }), b.Select(s => s with { Scale = 0, Hdr = null }));

        private bool WriteNote(Note note)
        {
            try
            {
                File.WriteAllText(_notePath, JsonSerializer.Serialize(note));
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                ShellLogger.Warning($"Screens: the note could not be written: {ex.Message}");
                return false;
            }
        }

        private void DropNote()
        {
            try { File.Delete(_notePath); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { ShellLogger.Warning($"Screens: the note could not be deleted: {ex.Message}"); }
        }

        // ---- the second copy of Roda ----

        private static bool StartGuard(string change)
        {
            try
            {
                using Process guard = Process.Start(new ProcessStartInfo(Environment.ProcessPath) { UseShellExecute = false, ArgumentList = { Switch, Environment.ProcessId.ToString(), change } });
                return guard != null;
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                ShellLogger.Warning($"Screens: the copy of Roda that guards the way back did not start: {ex.Message}");
                return false;
            }
        }

        /// <summary>True when the command line is "/screens-back &lt;process&gt; &lt;change&gt;"; Main then ends.</summary>
        public static bool TryRunFromCommandLine(string[] args)
        {
            int at = Array.IndexOf(args, Switch);
            if (at < 0) return false;
            if (at + 2 >= args.Length || !int.TryParse(args[at + 1], out int id)) return true;
            Process roda = null;
            try { roda = Process.GetProcessById(id); }
            catch (ArgumentException) { }   // it has ended already
            using (roda) Guard(new WindowsScreens(), WindowsNote, args[at + 2], wait => roda == null || roda.WaitForExit(wait), GuardTime);
            return true;
        }

        /// <summary>Waits until the change is settled (its note is gone), Roda has ended or the time is out. In the last two cases
        /// the screens go back.</summary>
        internal static void Guard(IScreenControl screens, string notePath, string change, Func<int, bool> rodaEnded, TimeSpan time)
        {
            var clock = Stopwatch.StartNew();
            while (clock.Elapsed < time && !rodaEnded(250))
                if (!IsAbout(notePath, change)) return;
            if (IsAbout(notePath, change)) PutBack(screens, notePath);
        }

        private static bool IsAbout(string notePath, string change)
        {
            try { return File.Exists(notePath) && ReadNote(notePath).Contains(change); }
            catch (IOException) { return File.Exists(notePath); }   // Roda is deleting it, or another program looks at it
        }

        // Roda deletes the note when the change is kept, and must not be stopped by the other copy reading it
        private static string ReadNote(string notePath)
        {
            using var reader = new StreamReader(new FileStream(notePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
            return reader.ReadToEnd();
        }

        /// <summary>For Roda's start: a note that is still there means that the PC or Roda went off while a change was not yet kept.</summary>
        public static void PutBackAfterCrash()
        {
            try
            {
                if (File.Exists(WindowsNote)) PutBack(new WindowsScreens(), WindowsNote);
            }
            catch (Exception ex)   // Roda's start must go on whatever the file holds
            {
                ShellLogger.Error("Screens: could not put the screens back: " + ex.Message);
            }
        }

        internal static void PutBack(IScreenControl screens, string notePath)
        {
            string text = ReadNote(notePath);
            File.Delete(notePath);
            PutBack(screens, JsonSerializer.Deserialize<Note>(text).Before);
        }
    }
}
