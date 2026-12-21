// Roda addition (new file, 21 Dec 2026). Licensed under the Apache License 2.0.
// LiberNT's RegisterHotKey rejects MOD_NOREPEAT (ERROR_INVALID_FLAGS), so a key registered without it fires again for as
// long as it is held. This lets the first press through and ignores the rest until the key has been let go.
using System;

namespace Roda.Common
{
    public sealed class RepeatGuard
    {
        private readonly Func<bool> _isHeld;
        private bool _down;

        public RepeatGuard(Func<bool> isHeld) => _isHeld = isHeld;

        /// <summary>True while the key is being held after a press that was let through: a timer calls <see cref="Poll"/> until it is false.</summary>
        public bool Waiting => _down;

        /// <summary>True for a press to act on, false for an auto-repeat of the press already acted on.</summary>
        public bool Accept()
        {
            if (_down) return false;
            _down = true;
            return true;
        }

        /// <summary>Called by a timer while <see cref="Waiting"/>: ends the wait once the key is up.</summary>
        public void Poll()
        {
            if (_down && !_isHeld()) _down = false;
        }
    }
}
