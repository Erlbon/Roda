using Roda.Clock;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace Roda.MenuBarExtensions
{
    // Roda addition (6 Dec 2026): what the clock reads besides the time: when this session signed in (1908A), the .ics
    // files (1909B) and the copy formats (1912A).
    internal static class ClockSupport
    {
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

        public static string Ago(TimeSpan t)
        {
            if (t.TotalDays >= 1) return $"{(int)t.TotalDays} d {t.Hours} h ago";
            if (t.TotalHours >= 1) return $"{(int)t.TotalHours} h {t.Minutes} min ago";
            return $"{Math.Max(0, t.Minutes)} min ago";
        }

        #endregion

        #region .ics files (1909B)

        private static readonly Dictionary<string, (DateTime Written, List<IcsEvent> Events)> _ics =
            new Dictionary<string, (DateTime, List<IcsEvent>)>(StringComparer.OrdinalIgnoreCase);

        /// <summary>The events of the files, read again when a file changes on disk. A file that cannot be read gives none.</summary>
        public static List<IcsEvent> Events(IEnumerable<string> files)
        {
            var all = new List<IcsEvent>();
            foreach (string f in files ?? Enumerable.Empty<string>())
            {
                try
                {
                    DateTime written = File.GetLastWriteTimeUtc(f);
                    if (!_ics.TryGetValue(f, out var cached) || cached.Written != written)
                    {
                        cached = (written, File.Exists(f) ? IcsReader.Parse(File.ReadAllText(f)) : new List<IcsEvent>());
                        _ics[f] = cached;
                    }
                    all.AddRange(cached.Events);
                }
                catch (Exception)
                {
                    // unreadable or gone: nothing from this file
                }
            }
            return all;
        }

        public static IReadOnlyList<string> EventsOn(List<IcsEvent> events, DateTime day)
            => events.Where(e => e.IsOn(day))
                     .Select(e => e.AllDay ? e.Summary : e.Start.ToString("HH:mm", CultureInfo.InvariantCulture) + " " + e.Summary)
                     .ToList();

        #endregion

        #region Copy formats (1912A)

        /// <summary>The four ways to copy the date and time, (label, text); the first is the middle click's.</summary>
        public static IReadOnlyList<(string Label, string Text)> CopyFormats(DateTime now)
        {
            var offset = new DateTimeOffset(now);
            return new List<(string, string)>
            {
                ("Local", now.ToString("d", CultureInfo.CurrentCulture) + " " + now.ToString("T", CultureInfo.CurrentCulture)),
                ("ISO 8601", offset.ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture)),
                ("Long date", now.ToString("D", CultureInfo.CurrentCulture)),
                ("Unix time", offset.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture)),
            };
        }

        #endregion
    }
}
