using System;
using System.Collections.Generic;
using System.Linq;

namespace Roda.Common
{
    /// <summary>The order of the window bar's buttons: as the windows came, until one is dragged to another place (4381A).</summary>
    public sealed class WindowOrder
    {
        // one memory for every bar, so a window keeps its place on another bar or back from another desktop
        private readonly List<IntPtr> _order = new List<IntPtr>();

        /// <summary>One bar's windows in their order; a new one stands last.</summary>
        public List<IntPtr> For(IReadOnlyCollection<IntPtr> windows, Func<IntPtr, bool> isOpen)
        {
            _order.RemoveAll(h => !isOpen(h));
            _order.AddRange(windows.Where(isOpen).Except(_order).ToList());
            return _order.Where(windows.Contains).ToList();
        }

        /// <summary>Puts a window in another one's place; those between make room.</summary>
        public void Move(IntPtr window, IntPtr place)
        {
            int to = _order.IndexOf(place);
            if (to < 0 || !_order.Remove(window)) return;   // closed a moment ago: its button is still there until the next sweep
            _order.Insert(to, window);
        }
    }
}
