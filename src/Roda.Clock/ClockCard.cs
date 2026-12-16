using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;

namespace Roda.Clock
{
    /// <summary>Roda addition (10 Dec 2026, 2631A-2636A): what the status panel's clock block shows besides the time,
    /// now that the menu bar clock is retired into it: the hover card's lines (full date, week and day of the year,
    /// UTC, signed in, the working day's words, the other calendar), the world clocks' rows, the four copy formats
    /// (1912A) and the folded line's small faces as text (2633A). Moved here from the menu bar clock (ClockSupport,
    /// Clock.Box.cs) so the action centre can use them and they can be tested; no WPF.</summary>
    public static class ClockCard
    {
        private static readonly CultureInfo En = CultureInfo.InvariantCulture;

        #region Signed in (1908A)

        private const int WTSSessionInfo = 24;
        private static readonly IntPtr WtsCurrentServer = IntPtr.Zero;
        private const int WtsCurrentSession = -1;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WTSINFOW
        {
            public int State;
            public int SessionId;
            public int IncomingBytes, OutgoingBytes, IncomingFrames, OutgoingFrames, IncomingCompressedBytes, OutgoingCompressedBytes;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string WinStationName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 17)] public string Domain;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 21)] public string UserName;
            public long ConnectTime, DisconnectTime, LastInputTime, LogonTime, CurrentTime;
        }

        [DllImport("wtsapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool WTSQuerySessionInformationW(IntPtr server, int sessionId, int infoClass, out IntPtr buffer, out int bytes);

        [DllImport("wtsapi32.dll")]
        private static extern void WTSFreeMemory(IntPtr memory);

        private static DateTime? _signedIn;

        /// <summary>When this Windows session signed in (local time); Roda's own start when Windows does not say.</summary>
        public static DateTime SignedIn
        {
            get
            {
                if (_signedIn is DateTime known) return known;
                DateTime? found = null;
                try
                {
                    if (WTSQuerySessionInformationW(WtsCurrentServer, WtsCurrentSession, WTSSessionInfo, out IntPtr buffer, out int bytes) && buffer != IntPtr.Zero)
                    {
                        try
                        {
                            if (bytes >= Marshal.SizeOf<WTSINFOW>())
                            {
                                var info = Marshal.PtrToStructure<WTSINFOW>(buffer);
                                if (info.LogonTime > 0) found = DateTime.FromFileTimeUtc(info.LogonTime).ToLocalTime();
                            }
                        }
                        finally
                        {
                            WTSFreeMemory(buffer);
                        }
                    }
                }
                catch (Exception)
                {
                    // no terminal services (RodaPE): fall back below
                }
                if (found == null)
                {
                    try { found = System.Diagnostics.Process.GetCurrentProcess().StartTime; }
                    catch (Exception) { found = DateTime.Now; }
                }
                _signedIn = found;
                return found.Value;
            }
        }

        /// <summary>"3 h 12 min ago", "2 d 4 h ago", "5 min ago".</summary>
        public static string Ago(TimeSpan t)
        {
            if (t.TotalDays >= 1) return $"{(int)t.TotalDays} d {t.Hours} h ago";
            if (t.TotalHours >= 1) return $"{(int)t.TotalHours} h {t.Minutes} min ago";
            return $"{Math.Max(0, t.Minutes)} min ago";
        }

        #endregion

        #region Copy formats (1912A, 2632A)

        /// <summary>The four ways to copy the date and time, (label, text); the first is the middle click's.</summary>
        public static IReadOnlyList<(string Label, string Text)> CopyFormats(DateTime now, CultureInfo culture = null)
        {
            CultureInfo c = culture ?? CultureInfo.CurrentCulture;
            var offset = new DateTimeOffset(now);
            return new List<(string, string)>
            {
                ("Local", now.ToString("d", c) + " " + now.ToString("T", c)),
                ("ISO 8601", offset.ToString("yyyy-MM-dd'T'HH:mm:sszzz", En)),
                ("Long date", now.ToString("D", c)),
                ("Unix time", offset.ToUnixTimeSeconds().ToString(En)),
            };
        }

        /// <summary>A copy line's menu text: "Copy local:   10.12.2026 14:20:05", "Copy ISO 8601:   ...".</summary>
        public static string CopyLine(string label, string text)
            => label == "ISO 8601" || label == "Unix time" ? $"Copy {label}:   {text}" : $"Copy {label.ToLowerInvariant()}:   {text}";

        #endregion

        #region The hover card (2634A-2636A)

        /// <summary>The hover card's lines under its bold first line (the full date, <see cref="CardTitle"/>): week and
        /// day of the year, UTC, signed in, the working day's words (when given) and today in the other calendar (when
        /// given).</summary>
        public static IReadOnlyList<string> CardLines(DateTime now, DateTime signedIn, bool seconds, string workingWords, string otherCalendar)
        {
            int daysInYear = DateTime.IsLeapYear(now.Year) ? 366 : 365;
            var lines = new List<string>
            {
                $"Week {IsoWeek.Of(now)}, day {now.DayOfYear} of {daysInYear}",
                "UTC " + now.ToUniversalTime().ToString(seconds ? "HH:mm:ss" : "HH:mm", En),
                $"Signed in {signedIn.ToString(signedIn.Date == now.Date ? "HH:mm" : "d MMM HH:mm", StatusClock.Culture)} ({Ago(now - signedIn)})",
            };
            if (!string.IsNullOrEmpty(workingWords)) lines.Add(workingWords);
            if (!string.IsNullOrEmpty(otherCalendar)) lines.Add(otherCalendar);
            return lines;
        }

        /// <summary>The card's bold first line: "Thursday 10 December 2026".</summary>
        public static string CardTitle(DateTime now) => now.ToString("dddd d MMMM yyyy", StatusClock.Culture);

        /// <summary>Today in the other calendar (1918C) as a card line: "27 November 2026  Julian". Null when the
        /// calendar cannot give this day.</summary>
        public static string OtherCalendarLine(ClockCalendar calendar, DateTime now)
            => calendar != null && ClockCalendars.Format(calendar, now) is string other ? other + "  " + calendar.Name : null;

        /// <summary>The world clocks' rows (1910B, 2635A): name, time there (with the weekday when it is another day
        /// there), and the difference from here.</summary>
        public static IReadOnlyList<(string Name, string Time, string Difference)> WorldRows(DateTime now, IEnumerable<WorldClock> clocks)
        {
            var rows = new List<(string, string, string)>();
            DateTime utc = now.ToUniversalTime();
            foreach (WorldClock w in clocks ?? Array.Empty<WorldClock>())
            {
                DateTime? there = w.TimeAt(utc);
                if (there is DateTime t)
                    rows.Add((w.Name, t.ToString("HH:mm", En) + (t.Date != now.Date ? " " + t.ToString("ddd", StatusClock.Culture) : ""), WorldClock.Difference(t, now)));
                else
                    rows.Add((w.Name, "unknown zone", ""));
            }
            return rows;
        }

        #endregion

        #region The folded line's faces (2633A)

        /// <summary>A face that is text, as the folded line shows it: words, .beats, hexadecimal, French decimal; the
        /// clock's own format for Text. Round and Binary are drawn, so they have no text (null).</summary>
        public static string FaceText(ClockFace face, DateTime now, string clockFormat, CultureInfo culture = null)
        {
            bool seconds = (clockFormat ?? "").Contains("s");
            return face switch
            {
                ClockFace.Words => ClockFaces.Words(now),
                ClockFace.Beats => ClockFaces.Beats(now.ToUniversalTime()),
                ClockFace.Hex => ClockFaces.Hexadecimal(now),
                ClockFace.French => ClockFaces.FrenchDecimal(now, seconds),
                ClockFace.Round or ClockFace.Binary => null,
                _ => StatusClock.FoldedLine(now, clockFormat, culture)
            };
        }

        #endregion
    }
}
