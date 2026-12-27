using System;
using System.Collections.Generic;
using System.Linq;

namespace Roda.Common
{
    public enum SwipeDirection { Left, Up, Right, Down }

    /// <summary>What a swipe does. Windows = Roda leaves it alone.</summary>
    public enum SwipeDoes { Windows, NextDesktop, PreviousDesktop, WindowList, ShowDesktop, StatusPanel }

    public readonly record struct TouchpadSwipe(int Fingers, SwipeDirection Direction);

    /// <summary>
    /// Roda addition (27 Dec 2026, 4279A): what each swipe with three or four fingers on a touchpad does, as Roda's settings keep it:
    /// "3Up=WindowList;4Left=NextDesktop". A swipe that is not named is Windows' own.
    /// </summary>
    public static class TouchpadSwipes
    {
        public static readonly IReadOnlyList<int> FingerCounts = new[] { 3, 4 };

        public static readonly IReadOnlyList<SwipeDirection> Directions = Enum.GetValues<SwipeDirection>();

        public static IReadOnlyDictionary<TouchpadSwipe, SwipeDoes> Read(string text)
        {
            var chosen = new Dictionary<TouchpadSwipe, SwipeDoes>();
            foreach (string part in (text ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                string[] pair = part.Split('=');
                if (pair.Length != 2 || pair[0].Length < 2) continue;
                int fingers = pair[0][0] - '0';
                if (FingerCounts.Contains(fingers) && Enum.TryParse(pair[0].Substring(1), out SwipeDirection direction)
                    && Enum.TryParse(pair[1], out SwipeDoes does) && Enum.IsDefined(direction) && Enum.IsDefined(does) && does != SwipeDoes.Windows)
                    chosen[new TouchpadSwipe(fingers, direction)] = does;
            }
            return chosen;
        }

        /// <summary>The settings' text with one swipe changed; null when every swipe is Windows' own.</summary>
        public static string With(string text, TouchpadSwipe swipe, SwipeDoes does)
        {
            var chosen = new Dictionary<TouchpadSwipe, SwipeDoes>(Read(text)) { [swipe] = does };
            string all = string.Join(";", chosen.Where(c => c.Value != SwipeDoes.Windows).OrderBy(c => c.Key.Fingers).ThenBy(c => c.Key.Direction)
                .Select(c => $"{c.Key.Fingers}{c.Key.Direction}={c.Value}"));
            return all.Length == 0 ? null : all;
        }
    }

    /// <summary>
    /// The swipe the fingers make. A frame is the touching fingers at one moment, each in millimetres from the pad's top left corner. The
    /// fingers never land together: each new one starts the measuring again, so four fingers are not taken for three.
    /// </summary>
    public sealed class SwipeTracker
    {
        /// <summary>How far the fingers travel together before it is a swipe.</summary>
        public const double SwipeMillimetres = 10;

        private int _fingers;
        private double _x, _y;
        private bool _done;

        /// <summary>Fingers are on the pad, so a frame without any must still come.</summary>
        public bool Busy => _fingers > 0;

        public TouchpadSwipe? Frame(IReadOnlyList<(double X, double Y)> touching)
        {
            if (touching.Count == 0)
            {
                _fingers = 0;
                _done = false;
                return null;
            }
            // fewer than before: a finger the pad lost for a moment, or the hand on its way up
            if (_done || touching.Count < _fingers) return null;

            double x = touching.Average(t => t.X), y = touching.Average(t => t.Y);
            if (touching.Count > _fingers)
            {
                (_fingers, _x, _y) = (touching.Count, x, y);
                return null;
            }
            if (!TouchpadSwipes.FingerCounts.Contains(_fingers)) return null;

            double across = x - _x, down = y - _y;
            if (Math.Max(Math.Abs(across), Math.Abs(down)) < SwipeMillimetres) return null;
            _done = true;   // one swipe until every finger is up
            SwipeDirection direction = Math.Abs(across) > Math.Abs(down)
                ? across < 0 ? SwipeDirection.Left : SwipeDirection.Right
                : down < 0 ? SwipeDirection.Up : SwipeDirection.Down;
            return new TouchpadSwipe(_fingers, direction);
        }
    }

    /// <summary>
    /// Puts a touchpad's reports together to frames. Some pads send every finger in one report, others one finger (or a few) in each and
    /// the number of fingers only in the first.
    /// </summary>
    public sealed class TouchFrames
    {
        private readonly List<(double X, double Y)> _touching = new();
        private int _expected, _seen;

        /// <summary>One report: the number of fingers it names (0 when it goes on with the frame before) and the fingers in it. Returns the
        /// touching fingers when the frame is whole, else null.</summary>
        public IReadOnlyList<(double X, double Y)> Report(int count, IEnumerable<(bool Touching, double X, double Y)> fingers)
        {
            if (count > 0)
            {
                _expected = count;
                _seen = 0;
                _touching.Clear();
            }
            if (_expected == 0) return null;
            foreach (var finger in fingers.Take(_expected - _seen))   // the places after the last finger hold nothing
            {
                _seen++;
                if (finger.Touching) _touching.Add((finger.X, finger.Y));
            }
            if (_seen < _expected) return null;
            _expected = 0;
            return _touching.ToArray();
        }

        /// <summary>Millimetres for each of the pad's own units, from how it describes one axis (HID 1.11, 6.2.2.7). Null when it does not
        /// say how large it is.</summary>
        public static double? MillimetresPerUnit(int logicalMin, int logicalMax, int physicalMin, int physicalMax, uint unit, uint unitExponent)
        {
            double unitMillimetres = (unit & 0xFF) switch { 0x11 => 10, 0x13 => 25.4, _ => 0 };   // centimetres, inches
            int exponent = (int)(unitExponent & 0xF);
            if (exponent > 7) exponent -= 16;   // four bits with a sign
            double units = (double)logicalMax - logicalMin, size = ((double)physicalMax - physicalMin) * unitMillimetres * Math.Pow(10, exponent);
            return units > 0 && size > 0 ? size / units : null;
        }
    }
}
