// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// 12 Dec 2026, card 2833 (finding B3 in docs/shell-robustness.md): any program can hand the tray an icon's tooltip
// and a balloon's title and text. Roda shows them as plain text, cut to the lengths Windows itself gives those
// fields, so an honest text is never shortened and a made-up one cannot fill the screen.
using System;
using System.Reflection;
using System.Windows.Data;
using ManagedShell.Interop;
using ManagedShell.WindowsTray;

namespace Roda.MenuBarExtensions
{
    public static class TrayText
    {
        /// <summary>The sizes of the fields in Windows' own tray message (NOTIFYICONDATA: szTip, szInfoTitle, szInfo).</summary>
        public const int TooltipMax = 128;
        public const int BalloonTitleMax = 64;
        public const int BalloonTextMax = 256;

        /// <summary>The text, never null, cut to at most <paramref name="max"/> characters (no half of a pair of
        /// surrogates left at the end).</summary>
        public static string Cut(string text, int max)
        {
            if (string.IsNullOrEmpty(text) || max <= 0) return string.Empty;
            if (text.Length <= max) return text;
            int length = char.IsHighSurrogate(text[max - 1]) ? max - 1 : max;
            return text.Substring(0, length);
        }

        /// <summary>The one line a balloon shows beside its icon: its text, else its title, else the icon's
        /// tooltip; line breaks become spaces. Any of the three may be missing.</summary>
        public static string BalloonLine(string info, string title, string iconTitle)
        {
            string line = !string.IsNullOrEmpty(info) ? Cut(info, BalloonTextMax)
                : !string.IsNullOrEmpty(title) ? Cut(title, BalloonTitleMax)
                : Cut(iconTitle, TooltipMax);
            return line.Replace('\n', ' ').Replace('\r', ' ');
        }

        // ManagedShell 0.0.374 drops a balloon without a title, which Windows allows. Its tray window hands each
        // message on through a private delegate, so a blank title is put in on the way.
        public static void AllowUntitledBalloons(NotificationArea area)
        {
            const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
            object service = typeof(NotificationArea).GetField("_trayService", Private).GetValue(area);
            FieldInfo callback = typeof(TrayService).GetField("trayDelegate", Private);
            if (callback.GetValue(service) is not SystrayDelegate next) return;   // the tray did not start

            callback.SetValue(service, new SystrayDelegate((message, data) =>
            {
                if (data.uFlags.HasFlag(NativeMethods.NIF.INFO) && string.IsNullOrEmpty(data.szInfoTitle) && !string.IsNullOrEmpty(data.szInfo))
                    data.szInfoTitle = " ";
                return next(message, data);
            }));
        }
    }

    /// <summary>Cuts a bound text to the length given as the converter's parameter (a number).</summary>
    [ValueConversion(typeof(string), typeof(string))]
    public class TrayTextConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            int max = TrayText.TooltipMax;
            if (parameter != null && int.TryParse(parameter.ToString(), out int given) && given > 0) max = given;
            string text = TrayText.Cut(value as string, max);
            return text.Length == 0 ? null : text;   // no text: no empty tooltip box
        }

        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            return Binding.DoNothing;
        }
    }
}
