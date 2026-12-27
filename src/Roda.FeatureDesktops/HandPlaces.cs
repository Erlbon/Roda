// Roda addition (new file, 25 Dec 2026, 4260A). Licensed under the Apache License 2.0.
// The places in a room whose layout is "By hand": drawn by the person, or chosen by Roda. Plain C#, tested.

using System;
using System.Collections.Generic;
using System.Linq;

namespace Roda.FeatureDesktops
{
    public sealed class HandPlaces
    {
        /// <summary>How long a drawn place waits for the program's window.</summary>
        public static readonly TimeSpan Wait = TimeSpan.FromMinutes(1);

        private readonly Dictionary<long, Box> _places = new Dictionary<long, Box>();
        private Box? _drawn;
        private DateTime _drawnAt;
        private bool _started;

        /// <summary>The place for the next new window; null: Roda chooses.</summary>
        public void Draw(Box? place, DateTime now)
        {
            _drawn = place;
            _drawnAt = now;
        }

        /// <summary>A new place for a window that is in the room already (4311A).</summary>
        public void Move(long window, Box place) => _places[window] = place;

        /// <summary>The room itself moved (a room in a window): its places go along.</summary>
        public void Shift(int x, int y)
        {
            Box Moved(Box b) => new Box(b.Left + x, b.Top + y, b.Width, b.Height);
            foreach (long w in _places.Keys.ToList()) _places[w] = Moved(_places[w]);
            if (_drawn != null) _drawn = Moved(_drawn.Value);
        }

        /// <summary>Each window's place, in the order given. What is in the room when the layout is chosen stays where it is; a
        /// new window takes the drawn place, or else the whole room; after that only Move changes it, until its window is gone.</summary>
        public List<Box> For(IReadOnlyList<long> windows, Box area, Func<long, Box> whereItIs, Func<long, bool> exists, DateTime now)
        {
            foreach (long gone in _places.Keys.Where(w => !exists(w)).ToList()) _places.Remove(gone);
            foreach (long w in windows.Where(w => !_places.ContainsKey(w)))
            {
                if (!_started) _places[w] = whereItIs(w);
                else if (_drawn != null && now - _drawnAt < Wait) { _places[w] = _drawn.Value; _drawn = null; }
                else _places[w] = area;
            }
            _started = true;
            return windows.Select(w => Inside(_places[w], area)).ToList();
        }

        /// <summary>The place moved, and made smaller when it must be, to lie inside the area (the screen may have changed).</summary>
        private static Box Inside(Box b, Box area)
        {
            int w = Math.Min(b.Width, area.Width), h = Math.Min(b.Height, area.Height);
            return new Box(Math.Clamp(b.Left, area.Left, area.Right - w), Math.Clamp(b.Top, area.Top, area.Bottom - h), w, h);
        }
    }
}
