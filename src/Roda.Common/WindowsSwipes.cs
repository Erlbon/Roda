using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Roda.Common
{
    /// <summary>
    /// Roda addition (27 Dec 2026, 4279A): Windows' own setting for the swipes with three and four fingers, while Roda does some of them.
    /// Each swipe that is Roda's is set to "Nothing" in Windows, so that one swipe never does two things, and the others keep what they did.
    /// Windows' own values are kept in a note before anything is written, and come back when Roda ends, when the swipe is Windows' again,
    /// and at the next start (or from the watchdog) after a crash.
    /// </summary>
    public sealed class WindowsSwipes
    {
        public const string KeyPath = @"Software\Microsoft\Windows\CurrentVersion\PrecisionTouchPad";

        public const int Nothing = 0, SwitchPrograms = 1, TaskView = 2, ShowDesktop = 3, SwitchDesktops = 4;

        /// <summary>The value of the set when each direction has its own.</summary>
        public const int OwnChoices = 0xFFFF;

        private readonly Func<string, int?> _read;
        private readonly Action<string, int?> _write;
        private readonly string _notePath;

        /// <param name="read">One of Windows' values by its name; null when it is not there.</param>
        /// <param name="write">Writes one value; null deletes it.</param>
        public WindowsSwipes(Func<string, int?> read, Action<string, int?> write, string notePath)
        {
            _read = read;
            _write = write;
            _notePath = notePath;
        }

        /// <summary>The names of a finger count's values: the set, then its directions in the order of SwipeDirection.</summary>
        public static IReadOnlyList<string> Names(int fingers)
        {
            string finger = fingers == 3 ? "ThreeFinger" : "FourFinger";
            return TouchpadSwipes.Directions.Select(d => $"{finger}{d}").Prepend($"{finger}SlideEnabled").ToArray();
        }

        /// <summary>What Windows must hold while these directions are Roda's. Null when its set is one Roda does not know.</summary>
        public static int?[] Held(int fingers, int?[] own, IReadOnlyCollection<SwipeDirection> taken)
        {
            int[] does = Does(fingers, own);
            return does == null ? null
                : does.Select((value, i) => (int?)(taken.Contains((SwipeDirection)i) ? Nothing : value)).Prepend(OwnChoices).ToArray();
        }

        /// <summary>What each direction does in Windows, whether through a set or a choice of its own.</summary>
        private static int[] Does(int fingers, int?[] own)
        {
            int left = fingers == 3 ? SwitchPrograms : SwitchDesktops;   // Windows' own start choice: programs with three, desktops with four
            switch (own[0] ?? (fingers == 3 ? 1 : 2))
            {
                case 0: return new[] { Nothing, Nothing, Nothing, Nothing };
                case 1: return new[] { SwitchPrograms, TaskView, SwitchPrograms, ShowDesktop };
                case 2: return new[] { SwitchDesktops, TaskView, SwitchDesktops, ShowDesktop };
                case 3: return new[] { 15, 16, 14, 17 };   // the track before, louder, the next track, quieter
                case OwnChoices: return new[] { own[1] ?? left, own[2] ?? TaskView, own[3] ?? left, own[4] ?? ShowDesktop };
                default: return null;
            }
        }

        /// <summary>Windows' own values, when Windows holds "held" for them or did until a moment ago: each value that is still Roda's is the
        /// one in the note, and any other was picked in Windows' Settings since.</summary>
        public static int?[] OwnNow(int fingers, int?[] noted, int?[] held, int?[] now)
        {
            // a direction picked while a ready set was in use: Windows writes the direction only, as Roda had made the set "own choices" already
            bool picked = noted[0] != OwnChoices && now[0] == OwnChoices && !now.SequenceEqual(held);
            int[] did = picked ? Does(fingers, noted) : null;
            return now.Select((value, i) => value != held[i] ? value : did == null ? noted[i] : i == 0 ? OwnChoices : did[i - 1]).ToArray();
        }

        /// <summary>Makes Windows leave these swipes alone, and no others. Returns what Windows then holds for each finger count with a swipe of
        /// Roda's; a finger count whose set Roda does not know is left out.</summary>
        public IReadOnlyDictionary<int, int?[]> Take(IReadOnlyCollection<TouchpadSwipe> swipes)
        {
            GiveBack();
            var plans = new Dictionary<int, (int?[] Own, int?[] Held)>();
            foreach (var group in swipes.GroupBy(s => s.Fingers))
            {
                int?[] own = Now(group.Key);
                int?[] held = Held(group.Key, own, group.Select(s => s.Direction).ToArray());
                if (held != null) plans[group.Key] = (own, held);
            }
            if (plans.Count > 0) WriteNote(plans);
            // the set last: ended halfway, Windows still goes by its own set
            foreach (var plan in plans)
                foreach (int i in new[] { 1, 2, 3, 4, 0 }) _write(Names(plan.Key)[i], plan.Value.Held[i]);
            return plans.ToDictionary(p => p.Key, p => p.Value.Held);
        }

        /// <summary>Windows gets its own values back. True when Roda held any.</summary>
        public bool GiveBack()
        {
            if (!File.Exists(_notePath)) return false;
            foreach (var noted in ReadNote())
            {
                int?[] own = OwnNow(noted.Key, noted.Value.Own, noted.Value.Held, Now(noted.Key));
                // the set first: ended halfway, the directions that are left count for nothing or are put back the next time
                foreach (int i in new[] { 0, 1, 2, 3, 4 }) _write(Names(noted.Key)[i], own[i]);
            }
            File.Delete(_notePath);
            return true;
        }

        /// <summary>Somebody else (Windows' Settings) changed a value Roda holds.</summary>
        public bool ChangedByOther() => File.Exists(_notePath) && ReadNote().Any(n => !Now(n.Key).SequenceEqual(n.Value.Held));

        private int?[] Now(int fingers) => Names(fingers).Select(_read).ToArray();

        // the note: "3|1,-,-,-,-|65535,1,2,1,0" for each finger count; "-" is a value that is not there
        private void WriteNote(Dictionary<int, (int?[] Own, int?[] Held)> plans)
        {
            static string Text(int?[] values) => string.Join(",", values.Select(v => v?.ToString() ?? "-"));
            Directory.CreateDirectory(Path.GetDirectoryName(_notePath));
            using (var file = new StreamWriter(_notePath + ".new"))
            {
                foreach (var plan in plans) file.WriteLine($"{plan.Key}|{Text(plan.Value.Own)}|{Text(plan.Value.Held)}");
                file.Flush();
                ((FileStream)file.BaseStream).Flush(flushToDisk: true);
            }
            File.Move(_notePath + ".new", _notePath, overwrite: true);   // never half a note, not even after a power cut
        }

        private Dictionary<int, (int?[] Own, int?[] Held)> ReadNote()
        {
            static int?[] Values(string text) => text.Split(',').Select(v => v == "-" ? (int?)null : int.Parse(v)).ToArray();
            return File.ReadAllLines(_notePath).Select(line => line.Split('|')).ToDictionary(p => int.Parse(p[0]), p => (Values(p[1]), Values(p[2])));
        }
    }
}
