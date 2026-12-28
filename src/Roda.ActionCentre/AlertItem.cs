using System;
using System.Windows;
using System.Windows.Media;

namespace Roda.ActionCentre
{
    /// <summary>What the panel's list shows for one alert or one history entry.</summary>
    public sealed class AlertItem
    {
        public Guid Id { get; set; }
        public string Source { get; set; }
        public string Title { get; set; }
        public string Message { get; set; }
        public Visibility MessageVisibility => string.IsNullOrEmpty(Message) ? Visibility.Collapsed : Visibility.Visible;
        public Brush Stripe { get; set; }
        public string Badge { get; set; }
        /// <summary>The time on the card's top line (3140B, 16 Dec 2026).</summary>
        public string Time { get; set; }
        /// <summary>The date line the card stands under (25 Dec 2026).</summary>
        public string Day { get; set; }
        /// <summary>When it expires, or ended: under the message, only when there is something to say.</summary>
        public string Detail { get; set; }
        public Visibility DetailVisibility => string.IsNullOrEmpty(Detail) ? Visibility.Collapsed : Visibility.Visible;
        /// <summary>Open: the message, the category and the buttons show under the top line. Folded: only the top line, the headline cut to fit.</summary>
        public bool IsOpen { get; set; } = true;
        public Visibility OpenVisibility => IsOpen ? Visibility.Visible : Visibility.Collapsed;
        public TextWrapping TitleWrapping => IsOpen ? TextWrapping.Wrap : TextWrapping.NoWrap;

        /// <summary>3140B: an urgent alert (or a red one) starts open, the others start folded; the history is shown open.</summary>
        public static bool StartsOpen(Alert a) => a.Urgency == AlertUrgency.Urgent || a.Colour == AlertColour.Red;

        public double Opacity { get; set; } = 1;
        public Visibility DismissVisibility { get; set; } = Visibility.Visible;
        /// <summary>The alert's own button (1877B: "Restart Roda"), active alerts only.</summary>
        public string ActionText { get; set; }
        public Visibility ActionVisibility => string.IsNullOrEmpty(ActionText) ? Visibility.Collapsed : Visibility.Visible;
        /// <summary>The second button (2744A: "Not now"), active alerts only.</summary>
        public string SecondText { get; set; }
        public Visibility SecondVisibility => string.IsNullOrEmpty(SecondText) ? Visibility.Collapsed : Visibility.Visible;
        /// <summary>The row of buttons shows when either does.</summary>
        public Visibility ButtonsVisibility => ActionVisibility == Visibility.Visible || SecondVisibility == Visibility.Visible ? Visibility.Visible : Visibility.Collapsed;

        private static readonly Brush Neutral = Frozen("#FF9AA4B5");
        private static readonly Brush Green = Frozen("#FF4FBF8A");
        private static readonly Brush Yellow = Frozen("#FFF2D14B");
        internal static readonly Brush Red = Frozen("#FFE5534B");
        private static readonly Brush Blue = Frozen("#FF4DA3FF");

        private static Brush Frozen(string hex)
        {
            var b = (SolidColorBrush)new BrushConverter().ConvertFromString(hex);
            b.Freeze();
            return b;
        }

        public static Brush ColourBrush(AlertColour c)
        {
            (string key, Brush fallback) = c switch
            {
                AlertColour.Green => ("RodaAlertGreen", Green),
                AlertColour.Yellow => ("RodaAlertYellow", Yellow),
                AlertColour.Red => ("RodaAlertRed", Red),
                AlertColour.Blue => ("RodaAlertBlue", Blue),
                _ => ("RodaAlertNeutral", Neutral),
            };
            return Application.Current?.TryFindResource(key) as Brush ?? fallback;
        }

        public static string FormatTime(DateTime t, DateTime now)
        {
            if (t.Date == now.Date) return t.ToString("HH:mm");
            if (t.Date == now.Date.AddDays(-1)) return T("yesterday") + " " + t.ToString("HH:mm");
            return t.ToString("d MMM HH:mm");
        }

        private static string DayLine(DateTime t, DateTime now) =>
            t.ToString(t.Year == now.Year ? "dddd d MMMM" : "dddd d MMMM yyyy", Roda.Clock.StatusClock.Culture);

        /// <summary>10 Dec 2026 (W1): the list is bound, so the item puts its own words in the chosen language. Roda sets
        /// this to its text tables when it starts; tests and anything else keep the English.</summary>
        public static Func<string, string> Translate { get; set; } = english => english;

        private static string T(string english) => string.IsNullOrEmpty(english) ? english : (Translate?.Invoke(english) ?? english);

        /// <param name="open">The reader's own choice for this alert while the panel has been open (3141A: forgotten when
        /// it closes); null = the starting rule.</param>
        /// <param name="count">More than 1: the row stands for that many active alerts of <paramref name="a"/>'s stack;
        /// <paramref name="a"/> is the newest of them.</param>
        public static AlertItem FromActive(Alert a, DateTime now, bool? open = null, int count = 1)
        {
            string badge = a.Held ? "Held (do not disturb)" : (a.Urgency == AlertUrgency.Urgent ? "Urgent" : null);
            bool bundled = count > 1 && !string.IsNullOrEmpty(a.Group);
            return new AlertItem
            {
                Id = a.Id, Source = T(a.Source),
                Title = bundled ? $"{T(a.Group)} ({count})" : Repeated(a, count),
                Message = bundled ? T("Latest:") + " " + T(a.Title) : T(a.Message),
                IsOpen = open ?? StartsOpen(a),
                Detail = a.ExpiresAt.HasValue ? $"{T("expires")} {FormatTime(a.ExpiresAt.Value, now)}" : null,
                Stripe = ColourBrush(a.Colour), Badge = T(badge), Time = a.Created.ToString("HH:mm"), Day = DayLine(a.Created, now), Opacity = a.Held ? 0.55 : 1,
                ActionText = a.Act != null ? T(a.ActionText) : null,
                SecondText = a.SecondAct != null ? T(a.SecondText) : null
            };
        }

        // The count stands first: a folded card cuts the end of its headline.
        private static string Repeated(Alert a, int count) => count > 1 ? $"{count}× {T(a.Title)}" : T(a.Title);

        public static AlertItem FromHistory(HistoryEntry h, DateTime now)
        {
            bool grouped = h.Count > 1 && !string.IsNullOrEmpty(h.Alert.Group);
            return new AlertItem
            {
                Id = h.Alert.Id, Source = T(h.Alert.Source),
                Title = grouped ? $"{T(h.Alert.Group)} ({h.Count})" : Repeated(h.Alert, h.Count),
                Message = grouped ? T("Latest:") + " " + T(h.Alert.Title) : T(h.Alert.Message),
                Stripe = ColourBrush(h.Alert.Colour),
                Badge = h.Alert.WaitingSince != null ? null : T(h.Reason == AlertEndReason.Expired ? "Expired" : "Dismissed"),   // 4262A: it was answered, or stopped asking
                Time = h.Alert.Created.ToString("HH:mm"), Day = DayLine(h.Alert.Created, now), Detail = $"{T("ended")} {FormatTime(h.Ended, now)}",
                Opacity = 0.8, DismissVisibility = Visibility.Collapsed
            };
        }
    }
}
