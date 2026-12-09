using System;

namespace Roda.Clock
{
    /// <summary>Roda addition (9 Dec 2026): the rates of the Skeleton face's movement, a watch that beats 21 600 times
    /// an hour. Every angle is in degrees, clockwise from the top, and follows from the time of day alone, so the
    /// wheels stand where a real train would stand at that moment. No WPF here, so it can be tested.
    /// The train: the barrel turns the centre wheel (once an hour, it carries the minute hand), which turns the third
    /// wheel (eight times an hour), which turns the fourth wheel (once a minute), which turns the escape wheel (once
    /// in five seconds, in thirty steps). Each wheel turns the other way from the one that drives it.</summary>
    public static class Movement
    {
        /// <summary>The balance swings to and fro three times a second: six beats a second.</summary>
        public const double BalanceHz = 3;
        public const double BeatsPerSecond = 2 * BalanceHz;

        /// <summary>The escape wheel has fifteen teeth and lets half a tooth through at each beat.</summary>
        public const int EscapeTeeth = 15;
        public const double EscapeStep = 360.0 / (2 * EscapeTeeth);

        /// <summary>The share of a beat the escape wheel and the pallet fork take to move; they rest for the remainder.</summary>
        public const double Drop = 0.26;

        /// <summary>Where the balance is in its swing, from -1 to 1. It passes the middle at every beat (six times a
        /// second), going clockwise at the even beats.</summary>
        public static double BalanceSwing(double secondsOfDay)
        {
            double inSecond = secondsOfDay - Math.Floor(secondsOfDay);   // three whole swings a second
            return Math.Sin(2 * Math.PI * BalanceHz * inSecond);
        }

        /// <summary>How far the beat nearest in time has been let through: 0 before the balance reaches the middle,
        /// 1 after it, gliding only for the short drop around the middle. With it, the number of that beat.</summary>
        private static (long Beat, double Through) BeatAt(double seconds)
        {
            double b = seconds * BeatsPerSecond + 0.5;
            double whole = Math.Floor(b);
            double t = (b - whole - 0.5) / Drop + 0.5;
            t = Math.Max(0, Math.Min(1, t));
            return ((long)whole, t * t * (3 - 2 * t));
        }

        /// <summary>The escape wheel: anticlockwise, twelve degrees at each beat, still between the beats. Once round
        /// in five seconds.</summary>
        public static double EscapeAngle(double secondsOfDay)
        {
            double inTurn = secondsOfDay % 5.0;   // a day is a whole number of its turns
            var (beat, through) = BeatAt(inTurn);
            return -EscapeStep * (beat - 0.5 + through) % 360.0;   // straight up at the stroke of the turn
        }

        /// <summary>The pallet fork, from -1 to 1: it rests against one side, and flips to the other as the balance
        /// passes the middle. It turns against the balance.</summary>
        public static double PalletSwing(double secondsOfDay)
        {
            double inSecond = secondsOfDay - Math.Floor(secondsOfDay);
            var (beat, through) = BeatAt(inSecond);
            double way = beat % 2 == 0 ? 1 : -1;   // the balance goes clockwise through the middle at the even beats
            return -way * (2 * through - 1);
        }

        /// <summary>The going train at a moment of the day. The centre wheel stands with the minute hand and the
        /// fourth wheel with a sweeping second hand; the third wheel turns eight times an hour the other way; the
        /// barrel turns once in eight hours.</summary>
        public static (double Barrel, double Centre, double Third, double Fourth) TrainAngles(DateTime now)
        {
            double minutes = now.TimeOfDay.TotalMinutes, seconds = now.TimeOfDay.TotalSeconds;
            return (-(minutes % 480.0) / 480.0 * 360.0,
                    minutes % 60.0 * 6.0,
                    -(minutes % 7.5) / 7.5 * 360.0,
                    seconds % 60.0 * 6.0);
        }
    }
}
