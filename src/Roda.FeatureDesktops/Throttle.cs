// Roda addition (7 Dec 2026, 1991B). Licensed under the Apache License 2.0.
using System.Collections.Generic;
using System.Linq;

namespace Roda.FeatureDesktops
{
    public static class Throttle
    {
        /// <summary>1991B: the processes to put in efficiency mode: those whose every visible top-level window is one
        /// of the windows waiting behind (never a process with a window anyone can see, such as a browser that also
        /// runs a site app, and never Roda itself).</summary>
        public static HashSet<int> Plan(IEnumerable<(int Pid, long Hwnd)> visibleWindows, ICollection<long> behind, int self)
        {
            var result = new HashSet<int>();
            foreach (var g in visibleWindows.GroupBy(w => w.Pid))
            {
                if (g.Key == self || g.Key <= 4) continue;
                if (g.All(w => behind.Contains(w.Hwnd))) result.Add(g.Key);
            }
            return result;
        }
    }
}
