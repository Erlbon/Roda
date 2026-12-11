// Roda addition (11 Dec 2026): how far Roda's start has come, from its start-up laps (StartupMarks). Each lap has the
// milliseconds it usually takes (median of measured starts); within a lap the wheel creeps towards the next one.
using System;

namespace Roda.Common.Loading
{
    internal static class StartProgress
    {
        internal const string LastLap = "queued work";

        private static readonly (string Lap, int Ms)[] Laps =
        {
            ("single-instance", 10), ("host build", 150), ("app object", 98), ("channels", 72), ("host start", 22),
            ("extensions", 11), ("commands: window list", 59), ("commands: hide Explorer's taskbar", 152), ("theme", 40),
            ("desktop", 430), ("menu bar made", 150), ("menu bar shown", 461), ("window bar made", 23),
            ("window bar shown", 230), ("bars (rest)", 14), ("queued before action centre", 100), ("action centre", 260),
            ("app bar", 72), ("feature desktops", 19), (LastLap, 700),
        };

        /// <summary>The lap's place in the list, or -1 for one that is not in it.</summary>
        internal static int IndexOf(string lap) => Array.FindIndex(Laps, l => l.Lap == lap);

        /// <summary>0-1, with <paramref name="index"/> the last lap that ended, <paramref name="sinceMs"/> ago.</summary>
        internal static double At(int index, double sinceMs)
        {
            double done = 0, total = 0;
            for (int i = 0; i < Laps.Length; i++)
            {
                total += Laps[i].Ms;
                if (i <= index) done += Laps[i].Ms;
            }
            if (index + 1 < Laps.Length)
            {
                double next = Laps[index + 1].Ms;
                done += next * 0.95 * (1 - Math.Exp(-Math.Max(0, sinceMs) / next));
            }
            return done / total;
        }
    }
}
