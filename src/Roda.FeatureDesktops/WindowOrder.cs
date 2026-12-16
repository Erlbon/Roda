// Roda addition (new file, 7 Dec 2026, 1976D, 2146B). Licensed under the Apache License 2.0.
// The AI windows on the AI screen in the order the layouts use: the first is the large one (the one in front), the
// rest go into the strip, the one used most lately first. Plain C#, tested.

using System.Collections.Generic;
using System.Linq;

namespace Roda.FeatureDesktops
{
    public sealed class WindowOrder
    {
        private readonly List<long> _order = new List<long>();

        public IReadOnlyList<long> All => _order;
        public int Count => _order.Count;
        public long Front => _order.Count > 0 ? _order[0] : 0;
        public bool Contains(long hwnd) => _order.Contains(hwnd);

        /// <summary>A new window goes behind the others, unless it is the one in front (it holds the keyboard, and Windows
        /// reported that before it was in the order); true when added.</summary>
        public bool Add(long hwnd, bool inFront = false)
        {
            if (hwnd == 0 || _order.Contains(hwnd)) return false;
            _order.Insert(inFront ? 0 : _order.Count, hwnd);
            return true;
        }

        public bool Remove(long hwnd) => _order.Remove(hwnd);

        /// <summary>Brings a window to the large place (a click in the strip, its icon, or it came to the front);
        /// true when the order changed.</summary>
        public bool Bring(long hwnd)
        {
            int i = _order.IndexOf(hwnd);
            if (i <= 0) return false;
            _order.RemoveAt(i);
            _order.Insert(0, hwnd);
            return true;
        }

        /// <summary>Keeps only the windows still there, in their order; true when any went.</summary>
        public bool Keep(ICollection<long> alive)
        {
            int before = _order.Count;
            _order.RemoveAll(h => !alive.Contains(h));
            return _order.Count != before;
        }

        public List<long> Behind => _order.Skip(1).ToList();
    }
}
