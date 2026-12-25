using System;
using System.Collections.Generic;
using System.Globalization;

namespace Roda.ActionCentre
{
    /// <summary>
    /// The thresholds and colours the owner decided (1769-1771). Pure functions: a reading goes in, an alert (or null =
    /// nothing to say) comes out. Urgency is set separately from colour (1771); red disk and red CPU are urgent and may
    /// toast over a fullscreen app (1774), the others are not and may not.
    /// </summary>
    public static class AlertRules
    {
        public const double DiskYellowBelowPercent = 10;
        public const double DiskRedBelowPercent = 5;

        /// <summary>1769: all drives, under 10 % free yellow, under 5 % red; red is urgent.</summary>
        public static Alert Disk(string driveName, long freeBytes, long totalBytes)
        {
            if (totalBytes <= 0) return null;
            double pct = freeBytes * 100.0 / totalBytes;
            AlertColour colour;
            if (pct < DiskRedBelowPercent) colour = AlertColour.Red;
            else if (pct < DiskYellowBelowPercent) colour = AlertColour.Yellow;
            else return null;

            string drive = driveName.TrimEnd('\\');
            bool red = colour == AlertColour.Red;
            string freePct = pct.ToString("0.#", CultureInfo.InvariantCulture);
            return new Alert
            {
                Key = "disk:" + drive.ToUpperInvariant(),
                Source = "Disk",
                Title = $"{drive} has {freePct} % free",
                Message = $"{Bytes(freeBytes)} free of {Bytes(totalBytes)}",
                Colour = colour,
                Urgency = red ? AlertUrgency.Urgent : AlertUrgency.Normal,
                MayToastOverFullscreen = red
            };
        }

        public const int CpuYellowAbove = 70;   // green up to 70
        public const int CpuRedFrom = 85;       // yellow 71-84, red from 85 (85 itself is a reading of his words, 1770)

        /// <summary>1770: degrees C, rounded to a whole degree. Green gives no alert.</summary>
        public static Alert CpuTemperature(double celsius)
        {
            int t = (int)Math.Round(celsius, MidpointRounding.AwayFromZero);
            AlertColour colour;
            if (t >= CpuRedFrom) colour = AlertColour.Red;
            else if (t > CpuYellowAbove) colour = AlertColour.Yellow;
            else return null;

            bool red = colour == AlertColour.Red;
            return new Alert
            {
                Key = "cpu-temperature",
                Source = "CPU",
                Title = red ? $"CPU is overheating: {t} C" : $"CPU is hot: {t} C",
                Colour = colour,
                Urgency = red ? AlertUrgency.Urgent : AlertUrgency.Normal,
                MayToastOverFullscreen = red
            };
        }

        /// <summary>1771: yellow = updates waiting, blue = restart needed, red = an update failed. Never urgent.</summary>
        public static Alert WindowsUpdate(UpdateFacts f)
        {
            // One alert for the state; the worst one wins.
            if (!string.IsNullOrEmpty(f.FailedTitle))
                return Update(AlertColour.Red, "A Windows update failed", f.FailedTitle);
            if (f.RebootRequired)
                return Update(AlertColour.Blue, "Windows needs a restart", "Restart to finish installing updates");
            if (f.WaitingCount > 0)
                return Update(AlertColour.Yellow, f.WaitingCount == 1 ? "1 Windows update is waiting" : $"{f.WaitingCount} Windows updates are waiting", null);
            return null;
        }

        private static Alert Update(AlertColour c, string title, string message) => new Alert
        {
            Key = "windows-update",
            Source = "Windows Update",
            Title = title,
            Message = message,
            Colour = c,
            Urgency = AlertUrgency.Normal,
            MayToastOverFullscreen = false
        };

        private static string Bytes(long b)
        {
            string[] units = { "B", "KB", "MB", "GB", "TB" };
            double v = b;
            int i = 0;
            while (v >= 1024 && i < units.Length - 1) { v /= 1024; i++; }
            return v.ToString(i >= 3 ? "0.#" : "0", CultureInfo.InvariantCulture) + " " + units[i];
        }
    }

    public struct UpdateFacts
    {
        public int WaitingCount;
        public bool RebootRequired;
        /// <summary>The title of an update that failed recently and has not succeeded since; null if none.</summary>
        public string FailedTitle;
    }

    /// <summary>
    /// A source checks again and again; it must post only when the level changes, or a dismissed alert would come back
    /// at every check. A key whose reading went back to fine is forgotten, so the next drop posts again.
    /// </summary>
    public sealed class LevelTracker
    {
        private readonly Dictionary<string, (AlertColour Colour, string Detail)> _last = new Dictionary<string, (AlertColour, string)>();

        /// <summary>Pass the alert for a reading (null = fine). Returns true when it should be posted. A key whose
        /// <paramref name="detail"/> matters (which update failed) posts again when that changes; the disk and CPU keys pass
        /// none, because their messages carry numbers that change at every check.</summary>
        public bool ShouldPost(string key, Alert alert, string detail = null)
        {
            if (alert == null)
            {
                _last.Remove(key);
                return false;
            }
            if (_last.TryGetValue(key, out var last) && last.Colour == alert.Colour && last.Detail == detail)
                return false;
            _last[key] = (alert.Colour, detail);
            return true;
        }
    }
}
