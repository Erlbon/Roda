// Roda addition (card 874). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Roda.Common
{
    /// <summary>
    /// The order the person gave the program icons (874), kept as the keys of the icons, joined by "|" (TrayRailIcons.KeyOf:
    /// a program is known by its file, so the place survives a restart of the program). Two icons of one program have the
    /// same key and keep their order among themselves. A program that is not running keeps its place in the list.
    /// </summary>
    public static class TrayIconOrder
    {
        private const char Separator = '|';

        /// <summary>The icons' indexes in the order to show them: those with a saved place by it, the others after them as they were.</summary>
        public static int[] Arrange(IReadOnlyList<string> keys, string saved)
        {
            List<(string, int)> places = Places(Keys(saved));
            var seen = new Dictionary<string, int>();
            var rank = new int[keys.Count];
            for (int i = 0; i < keys.Count; i++)
            {
                seen.TryGetValue(keys[i], out int n);
                seen[keys[i]] = n + 1;
                int at = places.IndexOf((keys[i], n));
                rank[i] = at < 0 ? int.MaxValue : at;
            }
            return Enumerable.Range(0, keys.Count).OrderBy(i => rank[i]).ToArray();
        }

        /// <summary>The saved order once the icons now showing stand in the order of <paramref name="keys"/>.</summary>
        public static string With(string saved, IReadOnlyList<string> keys)
        {
            List<(string Key, int N)> now = Places(keys);
            List<(string Key, int N)> result = now.ToList();
            int after = -1;
            foreach ((string, int) old in Places(Keys(saved)))
            {
                int at = result.IndexOf(old);
                if (now.Contains(old)) after = at;
                else result.Insert(++after, old);
            }
            return string.Join(Separator.ToString(), result.Select(p => p.Key));
        }

        private static List<(string, int)> Places(IEnumerable<string> keys)
        {
            var seen = new Dictionary<string, int>();
            return keys.Select(k => { seen.TryGetValue(k, out int n); seen[k] = n + 1; return (k, n); }).ToList();
        }

        private static IEnumerable<string> Keys(string list) =>
            (list ?? "").Split(new[] { Separator }, StringSplitOptions.RemoveEmptyEntries);
    }
}
