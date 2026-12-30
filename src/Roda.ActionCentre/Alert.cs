using System;

namespace Roda.ActionCentre
{
    /// <summary>The colour of an alert. Colour is only what the user sees; urgency is a separate setting (1771).</summary>
    public enum AlertColour { Neutral, Green, Yellow, Red, Blue }

    /// <summary>Urgent alerts break through the manual do-not-disturb switch (1767); normal ones wait.</summary>
    public enum AlertUrgency { Normal, Urgent }

    /// <summary>3054A: the dot on the status panel button's arrow. Red = an urgent alert waits, blue = another one does.</summary>
    public enum AlertMark { None, Waiting, Urgent }

    /// <summary>Why an alert left the active list and went to the history.</summary>
    public enum AlertEndReason { Dismissed, Expired }

    /// <summary>What to do with an alert right now, given the do-not-disturb state.</summary>
    public enum AlertDecision
    {
        /// <summary>It sits in the panel as normal.</summary>
        Show,
        /// <summary>It sits in the panel as normal, and a small toast is shown (Full Alert).</summary>
        ShowAndToast,
        /// <summary>It is held back (in the list, marked held, until do not disturb ends).</summary>
        Hold,
        /// <summary>It is held in the panel, and a small toast is shown (urgent alert over a fullscreen app, 1774).</summary>
        Toast
    }

    public sealed class Alert
    {
        public Guid Id { get; } = Guid.NewGuid();

        /// <summary>
        /// Optional. A new alert with the same key replaces the active one (for example disk C: going from yellow to red).
        /// </summary>
        public string Key { get; set; }

        /// <summary>
        /// Optional: the program's name. Alerts with the same group and day share one row, with a count.
        /// </summary>
        public string Group { get; set; }

        /// <summary>What shares a row: the group, else the very same words (a VM made again has a new key).</summary>
        internal string Stack => string.IsNullOrEmpty(Group) ? Source + "\n" + Title + "\n" + Message : Group;

        /// <summary>Where it came from: "Disk", "CPU", "Windows Update", a program name.</summary>
        public string Source { get; set; }

        public string Title { get; set; }
        public string Message { get; set; }
        public AlertColour Colour { get; set; } = AlertColour.Neutral;
        public AlertUrgency Urgency { get; set; } = AlertUrgency.Normal;

        /// <summary>
        /// Optional (6 Dec 2026, 1877B): a button on the alert, such as "Restart Roda". Its text; no text, no button.
        /// </summary>
        public string ActionText { get; set; }

        /// <summary>What the button does (run on the UI thread). The alert is dismissed first, unless it <see cref="StaysUntilSolved"/>.</summary>
        public Action Act { get; set; }

        /// <summary>
        /// Optional (11 Dec 2026, 2744A): a second button beside the first, for an offer's other answer ("Not now").
        /// Its text; no text, no button.
        /// </summary>
        public string SecondText { get; set; }

        /// <summary>What the second button does (run on the UI thread). Dismisses as the first does.</summary>
        public Action SecondAct { get; set; }

        /// <summary>30 Dec 2026: a button only opens a window that can be cancelled, so the sender takes the alert away when the
        /// problem is over.</summary>
        public bool StaysUntilSolved { get; set; }

        /// <summary>
        /// 25 Dec 2026 (4262A): set on an alert that asks something and waits for an answer: since when. It stands under
        /// "Waiting for you" instead of among the alerts, Title says who asks and Message what it would do, and Act and
        /// SecondAct are its Allow and Deny.
        /// </summary>
        public DateTime? WaitingSince { get; set; }

        /// <summary>4262A: shows the whole question, or the window that waits. The alert stays until it is answered.</summary>
        public Action Open { get; set; }

        /// <summary>4262A: what Allow gives, when the question has more answers than two.</summary>
        public string AllowHelp { get; set; }

        /// <summary>Set by the centre when the alert is posted, unless the sender says when it happened.</summary>
        public DateTime Created { get; internal set; }

        /// <summary>Some alerts carry an expiry time (1762). Null = stays until dismissed.</summary>
        public DateTime? ExpiresAt { get; set; }

        /// <summary>Per-alert rule (1774): may this alert show as a small toast over a fullscreen app?</summary>
        public bool MayToastOverFullscreen { get; set; }

        /// <summary>16 Dec 2026 (3275A): listed only, never a Roda toast, even at Full Alert (the toasts Windows had waiting
        /// when Roda started).</summary>
        public bool NeverToast { get; set; }

        /// <summary>True while do-not-disturb keeps it from interrupting. Set by the centre.</summary>
        public bool Held { get; internal set; }
    }

    public sealed class HistoryEntry
    {
        public Alert Alert { get; set; }
        public DateTime Ended { get; set; }
        public AlertEndReason Reason { get; set; }

        /// <summary>How many ended alerts of the same group this row stands for.</summary>
        public int Count { get; set; } = 1;
    }
}
