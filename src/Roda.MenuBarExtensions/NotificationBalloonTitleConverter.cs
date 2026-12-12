using ManagedShell.WindowsTray;
using System;
using System.Windows.Data;

namespace Roda.MenuBarExtensions
{
    [ValueConversion(typeof(NotificationBalloon), typeof(string))]
    public class NotificationBalloonTitleConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            // 12 Dec 2026, card 2833 (B3): any of the three texts may be missing (they come from another program),
            // and each is cut to the length Windows gives it (TrayText)
            if (value is NotificationBalloon balloon)
            {
                return TrayText.BalloonLine(balloon.Info, balloon.Title, balloon.NotifyIcon?.Title);
            }

            return string.Empty;
        }

        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            return Binding.DoNothing;
        }
    }
}
