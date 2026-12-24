// Roda addition (24 Dec 2026, 4273A). Licensed under the Apache License 2.0, like the rest of this tree.
// Night light: the rules, with no Windows, window or timer in them, so the tests can give them any clock time and any
// ramp. When it is warm follows Roda's own day (DayCycle: evening from 16, night from 22 to 04) or hours the person set
// (2032, 2035A: plain clock times, no sun, no town). How warm is a colour for each of the three colour channels, set
// as a gamma ramp on each screen (NightLightService, ScreenColours).

using System;
using Roda.Common;

namespace Roda.ActionCentre
{
    /// <summary>What each colour channel is multiplied by, 0 to 1.</summary>
    public readonly record struct Tint(double Red, double Green, double Blue)
    {
        public static readonly Tint None = new Tint(1, 1, 1);
    }

    public static class NightLight
    {
        /// <summary>A gamma ramp is 256 steps each for red, green and blue, in that order.</summary>
        public const int RampLength = 768;

        /// <summary>
        /// Windows takes a ramp only while no step is lower than half of the normal one (measured 24 Dec 2026 on Windows 11
        /// 26200 with its default setting, GdiICMGammaRange not set: a ramp ending at 32768 of 65535 was taken, one ending
        /// at 29491 was refused). Every colour keeps at least this share of its normal level, so Roda never asks for more.
        /// Warmest is a screen with blue at half, near 3250 K; darkest is every colour at half, about a fifth of the light.
        /// </summary>
        public const double LowestShare = 0.5;

        // Warmth 100 is green at 0.72 and blue at 0.50: on the way from 6500 K (nothing changed) to 3250 K (blue at half).
        private const double GreenLoss = 0.28, BlueLoss = 0.5;

        // ---- when ----

        /// <summary>"20-6" is from 20 to 06 o'clock; "" or anything else is Roda's own day (null).</summary>
        public static (int From, int To)? ParseHours(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            string[] part = text.Split('-');
            if (part.Length == 2 && int.TryParse(part[0], out int from) && int.TryParse(part[1], out int to)
                && from is >= 0 and <= 23 && to is >= 0 and <= 23)
                return (from, to);
            return null;
        }

        public static string HoursText(int from, int to) => from + "-" + to;

        /// <summary>
        /// Warm at this time? Roda's own day (no hours given) is the evening and night shares, 16 to 04. Hours the person set
        /// are from the first hour up to the second, over midnight when the second is smaller; the same hour twice is all day.
        /// </summary>
        public static bool IsWarm(DateTime time, (int From, int To)? hours)
        {
            if (hours is not { } h) return DayCycle.ShareAt(time) is DayShare.Evening or DayShare.Night;
            if (h.From == h.To) return true;
            int hour = time.Hour;
            return h.From < h.To ? hour >= h.From && hour < h.To : hour >= h.From || hour < h.To;
        }

        /// <summary>The next full hour at which warm turns on or off, or null when it never does (all day).</summary>
        public static DateTime? NextChange(DateTime time, (int From, int To)? hours)
        {
            bool now = IsWarm(time, hours);
            DateTime at = time.Date.AddHours(time.Hour + 1);
            for (int i = 0; i < 24; i++, at = at.AddHours(1))
                if (IsWarm(at, hours) != now) return at;
            return null;
        }

        // ---- how warm ----

        /// <summary>
        /// The channels' factors for a warmth and a dim, each 0 to 100. Warmth takes green and blue down, dim takes all three
        /// down; no channel goes under <see cref="LowestShare"/>, so at the warmest there is no room left for dimming blue.
        /// </summary>
        public static Tint TintFor(int warmth, int dim)
        {
            double w = Math.Clamp(warmth, 0, 100) / 100.0;
            double d = Math.Clamp(dim, 0, 100) / 100.0;
            double level = 1 - (1 - LowestShare) * d;
            return new Tint(Math.Max(level, LowestShare),
                            Math.Max(level * (1 - GreenLoss * w), LowestShare),
                            Math.Max(level * (1 - BlueLoss * w), LowestShare));
        }

        // ---- the ramp ----

        /// <summary>
        /// The ramp to set: the screen's own colours, each channel times its factor. Never lower than half of the plain
        /// ramp at any step, whatever the screen's own ramp is (a calibration profile keeps it a little under plain), because
        /// Windows refuses a ramp that goes lower. <paramref name="nudge"/> (0 to 3) moves the top step a hair, for a driver
        /// that ignores the same ramp twice in a row.
        /// </summary>
        public static ushort[] Ramp(ushort[] normal, Tint tint, int nudge = 0)
        {
            var ramp = new ushort[RampLength];
            double[] factor = { tint.Red, tint.Green, tint.Blue };
            for (int channel = 0; channel < 3; channel++)
            {
                for (int step = 0; step < 256; step++)
                {
                    int at = channel * 256 + step;
                    int lowest = (step * 257 + 1) / 2;
                    ramp[at] = (ushort)Math.Max(Math.Round(normal[at] * factor[channel]), lowest);
                }
                int top = channel * 256 + 255;
                ramp[top] = (ushort)(ramp[top] + nudge <= ushort.MaxValue ? ramp[top] + nudge : ramp[top] - nudge);
            }
            return ramp;
        }

        /// <summary>True when two ramps are the same to within what a driver rounds (about half a percent).</summary>
        public static bool Same(ushort[] a, ushort[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
                if (Math.Abs(a[i] - b[i]) > 320) return false;
            return true;
        }
    }
}
