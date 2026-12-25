using System;
using System.Collections.Generic;

namespace Roda.Clock
{
    /// <summary>The faces (1907C, the owner's picks, 1915B): each a formula from the time of day.</summary>
    public static class ClockFaces
    {
        /// <summary>Swatch Internet Time: Biel Mean Time (UTC+1, no summer time), the day in 1000 beats, "@000"-"@999".</summary>
        public static string Beats(DateTime utc)
        {
            // whole milliseconds, so a beat boundary (86.4 s) is not lost to floating point
            long ms = ((long)utc.ToUniversalTime().TimeOfDay.TotalMilliseconds + 3600000) % 86400000;
            int beats = (int)(ms / 86400);
            return "@" + beats.ToString("000");
        }

        /// <summary>French decimal time: the day in 10 hours of 100 minutes of 100 seconds, "h:mm" or "h:mm:ss".</summary>
        public static string FrenchDecimal(DateTime local, bool seconds = false)
        {
            long decSeconds = (long)Math.Floor(local.TimeOfDay.TotalSeconds / 0.864);   // 100 000 a day
            long h = decSeconds / 10000, m = decSeconds / 100 % 100, s = decSeconds % 100;
            return seconds ? $"{h}:{m:00}:{s:00}" : $"{h}:{m:00}";
        }

        /// <summary>Hexadecimal time: the day in 65536 parts, shown "9_63_F" (one hex digit hour, two minute, one second).</summary>
        public static string Hexadecimal(DateTime local)
        {
            int v = (int)Math.Floor(local.TimeOfDay.TotalSeconds * 65536 / 86400) & 0xFFFF;
            string x = v.ToString("X4");
            return $"{x[0]}_{x.Substring(1, 2)}_{x[3]}";
        }

        /// <summary>Binary clock as digit columns (1917A): one column per digit of hh mm [ss], four bits 8-4-2-1 each,
        /// most significant first.</summary>
        public static IReadOnlyList<bool[]> BinaryColumns(DateTime local, bool seconds = true)
        {
            string digits = local.ToString(seconds ? "HHmmss" : "HHmm");
            var cols = new List<bool[]>();
            foreach (char c in digits)
            {
                int d = c - '0';
                cols.Add(new[] { (d & 8) != 0, (d & 4) != 0, (d & 2) != 0, (d & 1) != 0 });
            }
            return cols;
        }

        private static readonly string[] Numbers =
            { "twelve", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve" };

        /// <summary>The time in words (1907C), to the nearest five minutes: "five past ten", "half past three",
        /// "twenty to four", "ten o'clock". English for now.</summary>
        public static string Words(DateTime local)
        {
            int total = (int)Math.Round(local.TimeOfDay.TotalMinutes / 5.0) * 5;
            int hour = total / 60 % 24, minute = total % 60;
            string Hour(int h) => Numbers[h % 12];
            switch (minute)
            {
                case 0: return $"{Hour(hour)} o'clock";
                case 15: return $"quarter past {Hour(hour)}";
                case 30: return $"half past {Hour(hour)}";
                case 45: return $"quarter to {Hour(hour + 1)}";
            }
            if (minute < 30) return $"{MinuteWords(minute)} past {Hour(hour)}";
            return $"{MinuteWords(60 - minute)} to {Hour(hour + 1)}";
        }

        private static string MinuteWords(int m) => m switch
        {
            5 => "five", 10 => "ten", 20 => "twenty", 25 => "twenty-five", _ => m.ToString()
        };
    }
}
