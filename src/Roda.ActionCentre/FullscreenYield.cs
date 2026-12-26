namespace Roda.ActionCentre
{
    public enum YieldAction { None, Hide, Return }

    /// <summary>
    /// Roda addition (9 Dec 2026, status panel over fullscreen): a pinned panel gets out of the way of a full-screen
    /// program on its screen and comes back when that program leaves the front. The owner, 9 Dec 2026: "The pinned
    /// sidebar panel is overlapping even mstsc in fullscreen. That is not good". Before this only an unpinned panel
    /// was closed for a full-screen program; the pinned one stayed on top of it.
    /// Pure logic: the host feeds it whenever the full-screen programs change (ManagedShell's FullScreenHelper).
    /// The panel's reserved width stays as it is: a full-screen window covers the whole screen anyway, and
    /// releasing it would make every maximised window on that screen resize twice.
    /// </summary>
    public sealed class FullscreenYield
    {
        /// <summary>The pinned panel was hidden for a full-screen program and should come back after it.</summary>
        public bool Yielded { get; private set; }

        /// <param name="pinned">The pin is on.</param>
        /// <param name="shown">The panel is open now.</param>
        /// <param name="fullscreenHere">A full-screen program is in front on the panel's screen.</param>
        public YieldAction Update(bool pinned, bool shown, bool fullscreenHere)
        {
            if (fullscreenHere)
            {
                if (pinned && shown && !Yielded)
                {
                    Yielded = true;
                    return YieldAction.Hide;
                }
                return YieldAction.None;
            }

            if (!Yielded) return YieldAction.None;
            Yielded = false;
            // unpinned meanwhile: it stays shut; opened by hand meanwhile: it is already there
            return pinned && !shown ? YieldAction.Return : YieldAction.None;
        }
    }
}
