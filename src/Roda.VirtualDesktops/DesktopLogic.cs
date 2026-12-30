// Roda addition (new file, 7 Dec 2026, 2195A-2202A). Licensed under the Apache License 2.0, like the rest of this tree.
// The rules of Roda's virtual desktops, free of Windows and WPF so they can be tested.

using System;
using System.Collections.Generic;
using System.Linq;

namespace Roda.VirtualDesktops
{
    /// <summary>One of Windows' virtual desktops.</summary>
    public sealed class DesktopInfo
    {
        public Guid Id { get; set; }
        /// <summary>1 for the left-most desktop in Task View.</summary>
        public int Number { get; set; }
        /// <summary>The name set in Windows or Roda (1847C), or empty.</summary>
        public string Name { get; set; } = "";
        public bool IsCurrent { get; set; }
        /// <summary>The name to show: its own, or Windows' "Desktop N".</summary>
        public string DisplayName => DesktopLogic.DisplayName(Name, Number);

        public override string ToString() => Number + " " + DisplayName + (IsCurrent ? " (current)" : "");
    }

    /// <summary>How much of Windows' desktops Roda can reach (2196A).</summary>
    public enum DesktopReach
    {
        /// <summary>No virtual desktops: neither Explorer nor Windows' app host is there, or Windows has none.</summary>
        None,
        /// <summary>The published part only: the list, the names and switching by Windows' own keys.</summary>
        Limited,
        /// <summary>Everything: making, renaming, closing, moving windows, on every desktop.</summary>
        Full,
    }

    public static class DesktopLogic
    {
        /// <summary>The ordinary desktop to use (2346A): the one shown, else the one shown last, else the first; null when all are taken.</summary>
        public static DesktopInfo Ordinary(IReadOnlyList<DesktopInfo> desktops, Func<Guid, bool> taken, Guid? last)
        {
            List<DesktopInfo> free = desktops.Where(d => !taken(d.Id)).ToList();
            return free.Find(d => d.IsCurrent) ?? free.Find(d => d.Id == last) ?? free.FirstOrDefault();
        }

        /// <summary>Windows' registry list of desktops (VirtualDesktopIDs): the ids one after the other, 16 bytes each.</summary>
        public static List<Guid> ParseIds(byte[] bytes)
        {
            var ids = new List<Guid>();
            if (bytes == null) return ids;
            for (int i = 0; i + 16 <= bytes.Length; i += 16)
            {
                var b = new byte[16];
                Array.Copy(bytes, i, b, 0, 16);
                var g = new Guid(b);
                if (g != Guid.Empty) ids.Add(g);
            }
            return ids;
        }

        /// <summary>10 Dec 2026 (W1): the name Windows gives a desktop that has none ("Desktop 2") is Roda's own word, so
        /// it goes through the text tables. Roda sets this when it starts; tests and anything else keep the English.</summary>
        public static Func<string, string> Translate { get; set; } = english => english;

        public static string DisplayName(string name, int number) =>
            string.IsNullOrWhiteSpace(name) ? (Translate?.Invoke("Desktop " + number) ?? "Desktop " + number) : name.Trim();

        /// <summary>The name beside the icon on the menu bar, cut short when long (1848A+B); the full name is on hover.</summary>
        public static string ShortName(string name, int max = 18)
        {
            if (string.IsNullOrEmpty(name) || name.Length <= max) return name ?? "";
            return name.Substring(0, Math.Max(1, max - 1)).TrimEnd() + "…";
        }

        /// <summary>"1 window", "3 windows", "no windows" (2197B).</summary>
        public static string WindowCountText(int count) =>
            count == 0 ? "no windows" : count == 1 ? "1 window" : count + " windows";

        /// <summary>The desktop one step to the left (delta -1) or right (+1) of the one at index, or -1 at the end.
        /// Windows does not wrap round, and neither does Roda.</summary>
        public static int Step(int index, int delta, int count)
        {
            if (count <= 0 || index < 0) return -1;
            int target = index + delta;
            return target >= 0 && target < count ? target : -1;
        }

        /// <summary>Where a closed desktop's windows go: the desktop on its left, or on its right for the first one
        /// (Windows' own rule). -1 when it is the only one (it cannot be closed).</summary>
        public static int FallbackFor(int index, int count)
        {
            if (count <= 1 || index < 0 || index >= count) return -1;
            return index > 0 ? index - 1 : 1;
        }

        /// <summary>The question asked before closing a desktop that has windows (2197B), or null to close at once.</summary>
        public static string CloseQuestion(string name, int windows, string fallbackName)
        {
            if (windows <= 0) return null;
            string count = WindowCountText(windows);
            return windows == 1 ? $"Close \"{name}\"? Its {count} moves to \"{fallbackName}\"." : $"Close \"{name}\"? Its {count} move to \"{fallbackName}\".";
        }

        /// <summary>Changes the list in a way worth redrawing?</summary>
        public static string Signature(IEnumerable<DesktopInfo> desktops) =>
            string.Join("|", desktops.Select(d => d.Id.ToString("N") + ":" + d.Number + ":" + d.Name + ":" + (d.IsCurrent ? "1" : "0")));

        /// <summary>Windows builds whose undocumented desktop interface Roda knows (2196A). One layout so far: 26100
        /// and later (24H2, 25H2). An unknown build is tried anyway: the layout is used only if
        /// Windows answers to its interface ids and passes the check in InternalBackend.</summary>
        public static bool KnownBuild(int build) => build >= 26100;

        /// <summary>The line Roda Settings shows about what works on this PC (2196A).</summary>
        public static string ReachText(DesktopReach reach, int build)
        {
            switch (reach)
            {
                case DesktopReach.Full:
                    return $"Virtual desktops: everything works on this Windows (build {build}).";
                case DesktopReach.Limited:
                    return $"Virtual desktops: Windows build {build}: making, renaming and closing desktops and moving windows are not available yet. Switching and the list work.";
                default:
                    return "Virtual desktops: none. Windows keeps them in Explorer, which is not running.";
            }
        }

        /// <summary>The corners of a desktop's shape (1827A): n corners on a circle of the given radius round
        /// (cx, cy). Odd shapes stand on a flat side with a point up (the triangle); even ones have a flat top (the
        /// square). Only for n of 3 and more; 1 is a circle and 2 a line.</summary>
        public static List<(double X, double Y)> ShapePoints(int n, double cx, double cy, double radius)
        {
            var points = new List<(double, double)>();
            if (n < 3) return points;
            double start = -Math.PI / 2 + (n % 2 == 0 ? Math.PI / n : 0);
            for (int i = 0; i < n; i++)
            {
                double a = start + 2 * Math.PI * i / n;
                points.Add((Math.Round(cx + radius * Math.Cos(a), 3), Math.Round(cy + radius * Math.Sin(a), 3)));
            }
            return points;
        }

        /// <summary>The shape a desktop's icon has: its number up to 12 (1823B); 1 is a circle (a one-cornered shape is a
        /// point), and past 12 it is a circle again, because more corners cannot be told apart at icon size (the owner, 21 Dec
        /// 2026).</summary>
        public static int CornersFor(int number) => number < 1 || number > 12 ? 1 : number;
    }
}
