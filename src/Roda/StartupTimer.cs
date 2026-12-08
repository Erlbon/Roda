// Roda addition (2 Dec 2026)
// Card 407: start-time measurement. Program.Main starts the clock first thing; the start-up steps take laps;
// RodaApplication.OnStartup writes one Info line: "Roda started in N ms (host N, theme N, services N, desktop N, bars N)".
// Card 449 (2 Dec 2026): the laps are taken where the work happens. The bar windows open in the screen setup
// (WindowManager.InitialSetup), after the desktop; before, they were counted under "desktop" and "bars" held only
// the window services.
using System.Diagnostics;

namespace Roda
{
    internal static class StartupTimer
    {
        private static readonly Stopwatch _watch = new Stopwatch();
        private static long _lastLap;

        /// <summary>Main up to a started host with its extensions and commands loaded (includes the single-instance wait).</summary>
        public static long HostMs { get; set; }

        /// <summary>Loading the theme.</summary>
        public static long ThemeMs { get; set; }

        /// <summary>Making the window services: ManagedShell's window list starts and the Programs list is read.</summary>
        public static long ServicesMs { get; set; }

        /// <summary>The desktop: shell window, desktop icons, desktop window and wallpaper.</summary>
        public static long DesktopMs { get; set; }

        /// <summary>The screen setup: the menu bar and the window bar opened on each screen.</summary>
        public static long BarsMs { get; set; }

        public static long TotalMs => _watch.ElapsedMilliseconds;

        public static void Start()
        {
            _lastLap = 0;
            _watch.Restart();
            Roda.Common.Logging.StartupMarks.Start(); // Roda addition (8 Dec 2026): the fine laps behind these
        }

        /// <summary>Milliseconds since the previous lap (or since Start).</summary>
        public static long Lap()
        {
            long now = _watch.ElapsedMilliseconds;
            long lap = now - _lastLap;
            _lastLap = now;
            return lap;
        }
    }
}
