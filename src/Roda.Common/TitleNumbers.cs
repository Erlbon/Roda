using System;
using System.Collections.Generic;
using System.Linq;

namespace Roda.Common
{
    /// <summary>The window bar's number badge for windows with the same title (21 Dec 2026 review, item 11).</summary>
    public sealed class TitleNumbers
    {
        // one memory for every bar, so a window keeps its number on another bar or back from another desktop
        private readonly Dictionary<IntPtr, (string Title, int Number)> _given = new Dictionary<IntPtr, (string, int)>();

        /// <summary>The badge for each of one bar's windows, in bar order: 0 while the bar has no other window with that
        /// title. A window keeps its number as long as it keeps its title; a new one gets the lowest free number.</summary>
        public int[] For(IReadOnlyList<(IntPtr Window, string Title)> windows, Func<IntPtr, bool> isOpen)
        {
            foreach (IntPtr closed in _given.Keys.Where(h => !isOpen(h)).ToList()) _given.Remove(closed);

            foreach (var (window, title) in windows)
                if (_given.TryGetValue(window, out var old) && old.Title != title) _given.Remove(window);

            foreach (var (window, title) in windows)
            {
                if (_given.ContainsKey(window)) continue;
                var taken = new HashSet<int>(_given.Values.Where(g => g.Title == title).Select(g => g.Number));
                int number = 1;
                while (taken.Contains(number)) number++;
                _given[window] = (title, number);
            }

            var shared = new HashSet<string>(windows.GroupBy(w => w.Title).Where(g => g.Count() > 1).Select(g => g.Key));
            return windows.Select(w => shared.Contains(w.Title) ? _given[w.Window].Number : 0).ToArray();
        }
    }
}
