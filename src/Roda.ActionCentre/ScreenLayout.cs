// Roda addition (25 Dec 2026, 4276A). Licensed under the Apache License 2.0, like the rest of this tree.
// The Screens window's rules, with nothing of Windows in them: how a screen stands, where it can go, and the saved sets.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Roda.ActionCentre
{
    public sealed record ScreenMode(int Width, int Height, int Hz);

    /// <summary>How one screen stands, or should stand. Id is the monitor's own identity, which stays the same from day to day.
    /// Scale is in percent, 0 when Windows does not say. Hdr is null when the screen has none.</summary>
    public sealed record ScreenState(string Id, string Name, int X, int Y, int Width, int Height, int Hz, int Scale, bool? Hdr)
    {
        /// <summary>Windows' own rule: the main screen is the one whose corner is the desktop's zero point.</summary>
        [JsonIgnore] public bool IsMain => X == 0 && Y == 0;
        [JsonIgnore] public int Right => X + Width;
        [JsonIgnore] public int Bottom => Y + Height;
    }

    /// <summary>A screen as it is now, with what can be chosen for it.</summary>
    public sealed record LiveScreen(ScreenState State, IReadOnlyList<ScreenMode> Modes, IReadOnlyList<int> Scales);

    /// <summary>Where screens can stand. Windows wants them edge to edge, neither apart nor over each other, so every move ends
    /// at the nearest place that is.</summary>
    public static class ScreenLayout
    {
        private const int KeyStep = 20;

        /// <summary>The screen was dropped at x, y (its corner). <paramref name="magnet"/>: how far off, in pixels, it is still drawn
        /// in line with a neighbour's edge.</summary>
        public static List<ScreenState> Drop(IReadOnlyList<ScreenState> screens, string id, int x, int y, int magnet) =>
            Move(screens, id, (screen, others) => Places(screen with { X = x, Y = y }, others)
                .MinBy(p => Math.Sqrt(Math.Pow((double)p.At.X - x, 2) + Math.Pow((double)p.At.Y - y, 2)) + (p.InLine ? 0 : magnet)).At);

        /// <summary>One press of an arrow key: a small step along the neighbour's edge, stopping where they are in line, or
        /// to the neighbour's other side.</summary>
        public static List<ScreenState> Nudge(IReadOnlyList<ScreenState> screens, string id, int right, int down) =>
            Move(screens, id, (screen, others) =>
            {
                int Onward(ScreenState at) => (at.X - screen.X) * right + (at.Y - screen.Y) * down;
                int Aside(ScreenState at) => Math.Abs((at.X - screen.X) * down) + Math.Abs((at.Y - screen.Y) * right);
                return Places(screen with { X = screen.X + right * KeyStep, Y = screen.Y + down * KeyStep }, others)
                    .Select(p => p.At).Where(at => Onward(at) > 0).MinBy(at => Onward(at) + 10 * Aside(at)) ?? screen;
            });

        /// <summary>Another resolution for one screen: what stands to the right of it and below it follows its edge.</summary>
        public static List<ScreenState> Resize(IReadOnlyList<ScreenState> screens, string id, ScreenMode mode)
        {
            ScreenState old = screens.First(s => s.Id == id);
            return Finish(screens, Together(screens.Select(s =>
                s.Id == id ? s with { Width = mode.Width, Height = mode.Height, Hz = mode.Hz }
                : s with { X = s.X >= old.Right ? s.X + mode.Width - old.Width : s.X, Y = s.Y >= old.Bottom ? s.Y + mode.Height - old.Height : s.Y })), MainOf(screens));
        }

        public static List<ScreenState> MakeMain(IReadOnlyList<ScreenState> screens, string id) => Finish(screens, screens, id);

        private static List<ScreenState> Move(IReadOnlyList<ScreenState> screens, string id, Func<ScreenState, List<ScreenState>, ScreenState> place)
        {
            if (screens.Count < 2) return screens.ToList();
            List<ScreenState> others = Together(screens.Where(s => s.Id != id));   // the moved one may have been what held them together
            return Finish(screens, others.Append(place(screens.First(s => s.Id == id), others)), MainOf(screens));
        }

        private static string MainOf(IReadOnlyList<ScreenState> screens) => (screens.FirstOrDefault(s => s.IsMain) ?? screens[0]).Id;

        /// <summary>In the order they had, with the main screen's corner at zero.</summary>
        private static List<ScreenState> Finish(IReadOnlyList<ScreenState> order, IEnumerable<ScreenState> placed, string main)
        {
            Dictionary<string, ScreenState> by = placed.ToDictionary(s => s.Id);
            ScreenState zero = by[main];
            return order.Select(s => by[s.Id] with { X = by[s.Id].X - zero.X, Y = by[s.Id].Y - zero.Y }).ToList();
        }

        /// <summary>The same screens with no gap and no overlap; one that stands right already is not moved.</summary>
        private static List<ScreenState> Together(IEnumerable<ScreenState> screens)
        {
            List<ScreenState> left = screens.OrderByDescending(s => s.IsMain).ToList();
            var placed = new List<ScreenState> { left[0] };
            left.RemoveAt(0);
            while (left.Count > 0)
            {
                ScreenState next = left.Find(s => !placed.Exists(p => Overlap(s, p)) && placed.Exists(p => Touch(s, p)));
                ScreenState at = next;
                if (next == null)
                {
                    next = left.MinBy(s => placed.Min(p => Apart(s, p)));
                    at = Places(next, placed).MinBy(p => Math.Abs(p.At.X - next.X) + Math.Abs(p.At.Y - next.Y)).At;
                }
                left.Remove(next);
                placed.Add(at);
            }
            return placed;
        }

        /// <summary>Every place beside, above or below one of the others where the screen lies over none of them: in line with an
        /// edge, or as far along it as it stands now.</summary>
        private static IEnumerable<(ScreenState At, bool InLine)> Places(ScreenState screen, List<ScreenState> others)
        {
            var xs = others.SelectMany(o => new[] { o.X - screen.Width, o.Right, o.X, o.Right - screen.Width }).ToHashSet();
            var ys = others.SelectMany(o => new[] { o.Y - screen.Height, o.Bottom, o.Y, o.Bottom - screen.Height }).ToHashSet();
            return from x in xs.Append(screen.X)
                   from y in ys.Append(screen.Y)
                   let at = screen with { X = x, Y = y }
                   where !others.Exists(o => Overlap(at, o)) && others.Exists(o => ShareEdge(at, o))
                   select (at, xs.Contains(x) && ys.Contains(y));
        }

        // how much of the two lies side by side: negative is the gap between them
        private static int Across(ScreenState a, ScreenState b) => Math.Min(a.Right, b.Right) - Math.Max(a.X, b.X);
        private static int Down(ScreenState a, ScreenState b) => Math.Min(a.Bottom, b.Bottom) - Math.Max(a.Y, b.Y);

        private static bool Overlap(ScreenState a, ScreenState b) => Across(a, b) > 0 && Down(a, b) > 0;
        private static bool Touch(ScreenState a, ScreenState b) => Across(a, b) >= 0 && Down(a, b) >= 0;
        private static bool ShareEdge(ScreenState a, ScreenState b) => Touch(a, b) && (Across(a, b) > 0 || Down(a, b) > 0);
        private static int Apart(ScreenState a, ScreenState b) => Math.Max(0, -Across(a, b)) + Math.Max(0, -Down(a, b));
    }

    /// <summary>The saved sets. A set belongs to the screens it was made with.</summary>
    public static class ScreenSets
    {
        public static readonly string[] Names = { "Desk", "TV", "Docked" };

        public static Dictionary<string, List<ScreenState>> Read(string saved)
        {
            try { return string.IsNullOrEmpty(saved) ? new() : JsonSerializer.Deserialize<Dictionary<string, List<ScreenState>>>(saved); }
            catch (JsonException) { return new(); }   // settings.json was changed by hand
        }

        public static string Text(Dictionary<string, List<ScreenState>> sets) => JsonSerializer.Serialize(sets);

        public static bool SameScreens(IEnumerable<ScreenState> a, IEnumerable<ScreenState> b) => a.Select(s => s.Id).ToHashSet().SetEquals(b.Select(s => s.Id));

        public static bool SameSetup(IEnumerable<ScreenState> a, IEnumerable<ScreenState> b) => a.ToHashSet().SetEquals(b);
    }
}
