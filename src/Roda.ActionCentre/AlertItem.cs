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
        public string When { get; set; }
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
        private static readonly Brush Red = Frozen("#FFE5534B");
        private static readonly Brush Blue = Frozen("#FF4DA3FF");

        private static Brush Frozen(string hex)
        {
            var b = (SolidColorBrush)new BrushConverter().ConvertFromString(hex);
            b.Freeze();
            return b;
        }

        public static Brush ColourBrush(AlertColour c)
        {
            switch (c)
            {
                case AlertColour.Green: return Green;
                case AlertColour.Yellow: return Yellow;
                case AlertColour.Red: return Red;
                case AlertColour.Blue: return Blue;
                default: return Neutral;
            }
        }

        public static string FormatTime(DateTime t, DateTime now)
        {
            if (t.Date == now.Date) return t.ToString("HH:mm");
            if (t.Date == now.Date.AddDays(-1)) return T("yesterday") + " " + t.ToString("HH:mm");
            return t.ToString("d MMM HH:mm");
        }

        /// <summary>10 Dec 2026 (W1): the list is bound, so the item puts its own words in the chosen language. Roda sets
        /// this to its text tables when it starts; tests and anything else keep the English.</summary>
        public static Func<string, string> Translate { get; set; } = english => english;

        private static string T(string english) => string.IsNullOrEmpty(english) ? english : (Translate?.Invoke(english) ?? english);

        public static AlertItem FromActive(Alert a, DateTime now)
        {
            string badge = a.Held ? "Held (do not disturb)" : (a.Urgency == AlertUrgency.Urgent ? "Urgent" : null);
            string when = FormatTime(a.Created, now);
            if (a.ExpiresAt.HasValue) when += $"   {T("expires")} {FormatTime(a.ExpiresAt.Value, now)}";
            return new AlertItem
            {
                Id = a.Id, Source = T(a.Source), Title = T(a.Title), Message = T(a.Message),
                Stripe = ColourBrush(a.Colour), Badge = T(badge), When = when, Opacity = a.Held ? 0.55 : 1,
                ActionText = a.Act != null ? T(a.ActionText) : null,
                SecondText = a.SecondAct != null ? T(a.SecondText) : null
            };
        }

        public static AlertItem FromHistory(HistoryEntry h, DateTime now)
        {
            return new AlertItem
            {
                Id = h.Alert.Id, Source = T(h.Alert.Source), Title = T(h.Alert.Title), Message = T(h.Alert.Message),
                Stripe = ColourBrush(h.Alert.Colour),
                Badge = T(h.Reason == AlertEndReason.Expired ? "Expired" : "Dismissed"),
                When = $"{FormatTime(h.Alert.Created, now)}   {T("ended")} {FormatTime(h.Ended, now)}",
                Opacity = 0.8, DismissVisibility = Visibility.Collapsed
            };
        }
    }
}
