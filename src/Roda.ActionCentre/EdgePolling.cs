namespace Roda.ActionCentre
{
    /// <summary>
    /// When the 100 ms edge check (the pointer against the strips) has to run (2690A, 11 Dec 2026). It used to run all
    /// the time: about 9 wake-ups a second for each panel, on an idle Roda. Now it runs only while it has work:
    /// the pointer is in a strip (the strip's MouseEnter starts it), or a panel is open and not pinned (it closes
    /// when the pointer has left). Without strips (the preview rig) there is no mouse-enter, so it runs all the time.
    /// Pure logic, so the rules are tested.
    /// </summary>
    public static class EdgePolling
    {
        /// <summary>True when the fast check has nothing left to do and can be stopped.</summary>
        /// <param name="haveStrips">The reserved strips exist (their mouse-enter starts the check).</param>
        /// <param name="panelShown">The panel is open.</param>
        /// <param name="pinned">The pin is on.</param>
        /// <param name="triggerOpen">The edge trigger thinks the panel is open or about to be.</param>
        /// <param name="nearEdge">The pointer is in the strip of the panel's screen.</param>
        public static bool CanStop(bool haveStrips, bool panelShown, bool pinned, bool triggerOpen, bool nearEdge)
        {
            if (!haveStrips) return false;                          // no mouse-enter to start it again
            if (panelShown) return pinned;                          // a pinned, open panel never closes by the pointer
            return !triggerOpen && !nearEdge;                       // closed, and the pointer is not in the strip
        }

        /// <summary>True when the 1 s safety check should start the fast check: strips are missing, or the pointer sits
        /// in a strip while the panel is shut (a mouse-enter that was missed), or an unpinned panel is open.</summary>
        public static bool NeedsFast(bool haveStrips, bool panelShown, bool pinned, bool pointerInStrip)
        {
            if (!haveStrips) return true;
            return panelShown ? !pinned : pointerInStrip;
        }
    }
}
