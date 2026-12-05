using System;

namespace Roda.ActionCentre
{
    public enum EdgeAction { None, Open, Close }

    /// <summary>
    /// When the panel opens and closes (1760): it opens when the pointer rests at the right edge, closes when the
    /// pointer has left, and stays if pinned. Pure logic: the host feeds it the pointer position a few times a second.
    /// </summary>
    public sealed class EdgeTrigger
    {
        public TimeSpan OpenDelay { get; set; } = TimeSpan.FromMilliseconds(180);
        public TimeSpan CloseDelay { get; set; } = TimeSpan.FromMilliseconds(450);

        /// <summary>After the menu-bar button opened the panel, it does not close for this long unless the pointer entered and left.</summary>
        public TimeSpan ManualGrace { get; set; } = TimeSpan.FromSeconds(5);

        public bool IsOpen { get; private set; }

        private DateTime? _nearSince;
        private DateTime? _awaySince;
        private DateTime _graceUntil = DateTime.MinValue;

        /// <summary>The menu-bar button (or the pin) opens the panel directly.</summary>
        public void OpenManually(DateTime now)
        {
            IsOpen = true;
            _nearSince = null;
            _awaySince = null;
            _graceUntil = now + ManualGrace;
        }

        public void CloseManually()
        {
            IsOpen = false;
            _nearSince = null;
            _awaySince = null;
        }

        /// <param name="nearEdge">The pointer is in the narrow strip at the right edge (inside the work area's height).</param>
        /// <param name="overPanel">The pointer is over the open panel.</param>
        /// <param name="pinned">The pin is on.</param>
        /// <param name="suppressed">Do not open: a fullscreen app runs, or a mouse button is held down (dragging).</param>
        public EdgeAction Update(DateTime now, bool nearEdge, bool overPanel, bool pinned, bool suppressed)
        {
            if (!IsOpen)
            {
                if (nearEdge && !suppressed)
                {
                    if (_nearSince == null) _nearSince = now;
                    if (now - _nearSince.Value >= OpenDelay)
                    {
                        IsOpen = true;
                        _nearSince = null;
                        _awaySince = null;
                        _graceUntil = DateTime.MinValue;
                        return EdgeAction.Open;
                    }
                }
                else
                {
                    _nearSince = null;
                }
                return EdgeAction.None;
            }

            // Open.
            if (overPanel)
                _graceUntil = DateTime.MinValue;   // the pointer entered: the normal rules apply from now on

            if (pinned || nearEdge || overPanel || now < _graceUntil)
            {
                _awaySince = null;
                return EdgeAction.None;
            }

            if (_awaySince == null) _awaySince = now;
            if (now - _awaySince.Value >= CloseDelay)
            {
                IsOpen = false;
                _awaySince = null;
                return EdgeAction.Close;
            }
            return EdgeAction.None;
        }
    }
}
