namespace Roda.ActionCentre
{
    /// <summary>The reasons do not disturb can be on (1763, 1768), and the Presenting switch (3055A).</summary>
    public struct DndState
    {
        /// <summary>The switch in the panel.</summary>
        public bool Manual;
        /// <summary>A fullscreen app is running (automatic).</summary>
        public bool Fullscreen;
        /// <summary>
        /// 3055A (14 Dec 2026): presenting, by the panel's switch or because Windows reports a presentation. An alert
        /// then shows only as the mark on the arrow, never as text, so nothing toasts, whatever its urgency.
        /// </summary>
        public bool Presenting;
        /// <summary>16 Dec 2026: Full Alert, the rail bell's top level. A new alert toasts as well as listing; off is Quiet
        /// Alert, the list, the count and the arrow's mark only (how it was before).</summary>
        public bool Full;

        public bool Automatic => Fullscreen;
        public bool Any => Manual || Automatic;
    }

    /// <summary>The do-not-disturb rules, as the owner decided them (1763, 1767, 1768, 1772-1774).</summary>
    public static class DndPolicy
    {
        /// <summary>Held alerts wait in the list, marked held; Show and ShowAndToast are listed as normal.</summary>
        public static bool Holds(AlertDecision decision) => decision == AlertDecision.Hold || decision == AlertDecision.Toast;

        public static AlertDecision Decide(Alert alert, DndState state)
        {
            if (state.Presenting)
                return AlertDecision.Hold;

            if (!state.Any)
                return state.Full ? AlertDecision.ShowAndToast : AlertDecision.Show;

            // Over a fullscreen app every red alert may show as a small toast (1785B),
            // whatever its urgency and its own rule.
            if (state.Automatic && alert.Colour == AlertColour.Red)
                return AlertDecision.Toast;

            // Normal alerts always wait.
            if (alert.Urgency != AlertUrgency.Urgent)
                return AlertDecision.Hold;

            // Urgent alerts break through the manual switch (1767, 1769, 1770).
            if (!state.Automatic)
                return AlertDecision.Show;

            // Fullscreen: urgent ones show as a small toast instead of being held (1774),
            // but only if this alert is allowed to (the per-alert rule).
            return alert.MayToastOverFullscreen ? AlertDecision.Toast : AlertDecision.Hold;
        }
    }
}
