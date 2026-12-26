// Roda addition (23 Dec 2026, 4210). Licensed under the Apache License 2.0, like the rest of this tree. Desktop build only.
#if !RODAPE
using System;
using System.Linq;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using Roda.InfoStamp;

namespace Roda.MenuBar
{
    /// <summary>The Tasks button's icon: the CPU, memory and disk load as three bars, in the order of the menu's graphs, each on a
    /// faint track so the icon keeps its shape on an idle PC. The Tasks menu holds the reader (TaskMenu.Hold).</summary>
    internal sealed class LoadBars : FrameworkElement
    {
        private const double BarWidth = 5, Gap = 3, BarHeight = 19;

        public LoadBars()
        {
            Width = 3 * BarWidth + 2 * Gap;
            Height = BarHeight;
            HorizontalAlignment = HorizontalAlignment.Center;
            VerticalAlignment = VerticalAlignment.Center;
            SnapsToDevicePixels = true;
            Loaded += (s, e) => { SystemLoad.Instance.Changed -= Changed; SystemLoad.Instance.Changed += Changed; };
            Unloaded += (s, e) => SystemLoad.Instance.Changed -= Changed;
        }

        private int[] _drawn;

        /// <summary>The load is read every second; the bar is drawn again only when one of the three has another height (2698A).
        /// Called on the reader's own thread, so nothing of the element may be read here.</summary>
        internal void Changed()
        {
            if (_drawn == null || !Heights().SequenceEqual(_drawn)) Dispatcher.BeginInvoke(new Action(InvalidateVisual));
        }

        private int[] Heights() => Now().Select(load => (int)Math.Round(BarHeight * load)).ToArray();

        internal static double[] Now()
        {
            var load = SystemLoad.Instance;
            return new[] { Last(load.CpuHistory()), Last(load.MemoryHistory()), Last(load.DiskHistory()) };
        }

        private static double Last(double[] history) => history.Length == 0 ? 0 : history[history.Length - 1];

        protected override void OnRender(DrawingContext dc)
        {
            var ink = TextElement.GetForeground(this);
            _drawn = Heights();
            for (int i = 0; i < _drawn.Length; i++)
            {
                double x = i * (BarWidth + Gap), fill = _drawn[i];
                dc.PushOpacity(0.25);
                dc.DrawRectangle(ink, null, new Rect(x, 0, BarWidth, BarHeight));
                dc.Pop();
                dc.DrawRectangle(ink, null, new Rect(x, BarHeight - fill, BarWidth, fill));
            }
        }
    }
}
#endif
