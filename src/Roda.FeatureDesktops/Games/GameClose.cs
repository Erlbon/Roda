// Roda addition (22 Dec 2026, card 3980A). Licensed under the Apache License 2.0, like the rest of this tree.
// Close game: the game is asked to close the way its own close button does, and only if it is still running after a
// short wait is it ended. Apart from Windows so it can be tested.

using System;
using System.Threading.Tasks;

namespace Roda.FeatureDesktops.Games
{
    public static class GameClose
    {
        public static readonly TimeSpan Grace = TimeSpan.FromSeconds(8);
        private static readonly TimeSpan Step = TimeSpan.FromMilliseconds(250);

        /// <summary>True when the game ended after being asked; false when it had to be ended (or was gone already).</summary>
        public static async Task<bool> CloseAsync(Func<bool> isRunning, Action askToClose, Action end, Func<TimeSpan, Task> wait)
        {
            if (!isRunning()) return false;
            askToClose();
            for (TimeSpan waited = TimeSpan.Zero; waited < Grace; waited += Step)
            {
                await wait(Step);
                if (!isRunning()) return true;
            }
            end();
            return false;
        }
    }
}
