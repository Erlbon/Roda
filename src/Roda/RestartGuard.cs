// Roda addition (2 Dec 2026, card 421). Licensed under the Apache License 2.0, like the rest of this tree.
// Stops automatic restart loops: a small file in %TEMP% keeps the times of recent automatic restarts; after 3 in
// 60 seconds no further automatic restart is done (the error box is shown and the reason logged instead).

using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Roda
{
    internal static class RestartGuard
    {
        private const int MaxRestarts = 3;
        private static readonly TimeSpan Window = TimeSpan.FromSeconds(60);

        /// <summary>3057A (14 Dec 2026): given to the copy that Roda or the watchdog starts after an error, so it can say so.
        /// Plain restarts (/restart=true alone) do not carry it.</summary>
        public const string AfterErrorArgument = "/after-error=true";

        public static bool AfterError(string[] args) =>
            args.Any(a => a.TrimStart('/', '-').StartsWith("after-error=true", StringComparison.OrdinalIgnoreCase));

        private static string FilePath => Path.Combine(Path.GetTempPath(), "roda-restarts.txt");

        /// <summary>True when another automatic restart is allowed (and records it); false after 3 in 60 seconds.
        /// Never throws: when the file cannot be read or written the restart is allowed.</summary>
        public static bool Allow(ILogger logger)
        {
            try
            {
                DateTime now = DateTime.UtcNow;
                List<DateTime> recent = new List<DateTime>();
                if (File.Exists(FilePath))
                {
                    foreach (string line in File.ReadAllLines(FilePath))
                    {
                        if (DateTime.TryParse(line.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTime t)
                            && now - t < Window && t <= now)
                            recent.Add(t);
                    }
                }

                if (recent.Count >= MaxRestarts)
                {
                    logger?.LogError("Restart loop guard: {Count} automatic restarts in the last {Seconds} s; not restarting again ({File}).",
                        recent.Count, (int)Window.TotalSeconds, FilePath);
                    return false;
                }

                recent.Add(now);
                File.WriteAllLines(FilePath, recent.Select(t => t.ToString("o", CultureInfo.InvariantCulture)));
                return true;
            }
            catch (Exception ex)
            {
                logger?.LogWarning("Restart loop guard: could not use {File}: {Message}", FilePath, ex.Message);
                return true;
            }
        }
    }
}
