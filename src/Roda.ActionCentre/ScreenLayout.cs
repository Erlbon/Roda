// Roda addition (25 Dec 2026, 4276A; screens off and on 4316A). Licensed under the Apache License 2.0, like the rest of this tree.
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
        /// <summary>Connected, and not used. The rest then says how it stood, or would stand, when it is on. A set or a note from
        /// before 4316A has no word for it, and all its screens are on.</summary>
        public bool Off { get; init; }

        /// <summary>How the picture is turned, as Windows counts it (1 is upright). 0 is not known. Kept for when the screen comes on again.</summary>
        public int Turn { get; init; }

        /// <summary>Windows' own rule: the main screen is the one whose corner is the desktop's zero point.</summary>
        [JsonIgnore] public bool IsMain => !Off && X == 0 && Y == 0;
        [JsonIgnore] public int Right => X + Width;
        [JsonIgnore] public int Bottom => Y + Height;
    }

    /// <summary>A screen as it is now, with what can be chosen for it. Shared: two screens that show the same picture.</summary>
    public sealed record LiveScreen(ScreenState State, IReadOnlyList<ScreenMode> Modes, IReadOnlyList<int> Scales, bool Shared = false);

    /// <summary>Where screens can stand. Windows wants them edge to edge, neither apart nor over each other, so every move ends
    /// at the nearest place that is. A screen that is off is nowhere for Windows: here it stands beside the others, out of their way.</summary>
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
            return CloseUp(screens.Select(s =>
                s.Id == id ? s with { Width = mode.Width, Height = mode.Height, Hz = mode.Hz }
                : s with { X = s.X >= old.Right ? s.X + mode.Width - old.Width : s.X, Y = s.Y >= old.Bottom ? s.Y + mode.Height - old.Height : s.Y }).ToList());
        }

        /// <summary>One screen off or on. The others close up, and when it was the main screen the first one left becomes that. The last
        /// screen that is on stays on.</summary>
        public static List<ScreenState> Switch(IReadOnlyList<ScreenState> screens, string id, bool on)
        {
            List<ScreenState> after = screens.Select(s => s.Id == id ? s with { Off = !on } : s).ToList();
            return after.Exists(s => !s.Off) ? CloseUp(after) : screens.ToList();
        }

        /// <summary>The screens that are on with no gap and no overlap, and those that are off beside them.</summary>
        public static List<ScreenState> CloseUp(IReadOnlyList<ScreenState> screens) =>
            Finish(screens, Together(screens.Where(s => !s.Off)).Concat(screens.Where(s => s.Off)), MainOf(screens));

        /// <summary>The screens as Windows says they stand, and those that are off beside them.</summary>
        public static List<ScreenState> Stand(IReadOnlyList<ScreenState> screens) => Finish(screens, screens, MainOf(screens));

        public static List<ScreenState> MakeMain(IReadOnlyList<ScreenState> screens, string id) => Finish(screens, screens, id);

        private static List<ScreenState> Move(IReadOnlyList<ScreenState> screens, string id, Func<ScreenState, List<ScreenState>, ScreenState> place)
        {
            List<ScreenState> others = screens.Where(s => s.Id != id && !s.Off).ToList();
            if (others.Count == 0) return screens.ToList();
            others = Together(others);   // the moved one may have been what held them together
            return Finish(screens, others.Append(place(screens.First(s => s.Id == id), others)).Concat(screens.Where(s => s.Id != id && s.Off)), MainOf(screens));
        }

        private static string MainOf(IReadOnlyList<ScreenState> screens) => (screens.FirstOrDefault(s => s.IsMain) ?? screens.First(s => !s.Off)).Id;

        /// <summary>In the order they had, with the main screen's corner at zero, and each one that is off where it stood or as near
        /// to that as there is room.</summary>
        private static List<ScreenState> Finish(IReadOnlyList<ScreenState> order, IEnumerable<ScreenState> placed, string main)
        {
            var all = new List<ScreenState>();
            foreach (ScreenState s in placed.OrderBy(s => s.Off))
                all.Add(s.Off ? Places(s, all).MinBy(p => Math.Abs(p.At.X - s.X) + Math.Abs(p.At.Y - s.Y)).At : s);
            Dictionary<string, ScreenState> by = all.ToDictionary(s => s.Id);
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

        /// <summary>What Windows shows is the same: a screen that is off counts as one that is not there. The name does not count, since
        /// Windows can give a nameless screen another number when it comes on again.</summary>
        public static bool SameSetup(IEnumerable<ScreenState> a, IEnumerable<ScreenState> b) => Shown(a).SetEquals(Shown(b));

        private static HashSet<ScreenState> Shown(IEnumerable<ScreenState> screens) => screens.Where(s => !s.Off).Select(s => s with { Name = "", Turn = 0 }).ToHashSet();

        /// <summary>The screens a setup needs that are not connected.</summary>
        public static List<ScreenState> Missing(IEnumerable<ScreenState> setup, IReadOnlyList<ScreenState> now) => setup.Where(s => !s.Off && !now.Any(n => n.Id == s.Id)).ToList();

        /// <summary>The screens in use that a setup does not know: it does not say whether they are to be on or off.</summary>
        public static List<ScreenState> Unknown(IReadOnlyList<ScreenState> setup, IEnumerable<ScreenState> now) => now.Where(n => !n.Off && !setup.Any(s => s.Id == n.Id)).ToList();
    }
}
