using System.Collections.Generic;
using System.Linq;

namespace Roda.InfoStamp
{
    /// <summary>
    /// 2016B: a kind of row that turns red gives one action-centre alert, once, not on every refresh. When it is no longer
    /// red, it may alert again the next time it turns red. A kind ticked off the stamp gives no alert.
    /// </summary>
    public sealed class RedWatch
    {
        private readonly HashSet<string> _red = new HashSet<string>();

        /// <summary>The first red line of each kind that was not red at the last look.</summary>
        public List<StampRow> NewlyRed(IEnumerable<StampRow> visibleRows)
        {
            List<StampRow> redNow = visibleRows.Where(r => r.Level == StampLevel.Bad).GroupBy(r => r.Key).Select(g => g.First()).ToList();
            var fresh = redNow.Where(r => !_red.Contains(r.Key)).ToList();
            _red.Clear();
            foreach (StampRow r in redNow) _red.Add(r.Key);
            return fresh;
        }

        /// <summary>The kinds that went back from red since the last look are simply forgotten; this is the alert's key.</summary>
        public static string AlertKey(StampRow row) => "stamp:" + row.Key;

        /// <summary>The alert's title: the row's label (the kind's first label) and value.</summary>
        public static string AlertTitle(StampRow row)
        {
            string label = string.IsNullOrEmpty(row.Label) ? (StampRows.Kinds.FirstOrDefault(k => k.Key == row.Key)?.Name ?? "") : row.Label;
            return label + ": " + row.Value;
        }
    }
}
