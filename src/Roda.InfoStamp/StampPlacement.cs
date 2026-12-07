using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Roda.InfoStamp
{
    /// <summary>
    /// Where the stamp sits on a screen (2017D). Auto: the picture's own best spot when it is one of Roda's pictures
    /// (the wheel pictures: the right edge in the middle, over the plain wall between the torch and the jugs), else the
    /// right middle too.
    /// </summary>
    public enum StampSpot { Auto, RightMiddle, TopRight, BottomRight, LeftMiddle, TopLeft, BottomLeft }

    /// <summary>A rectangle in the desktop window's units, without WPF.</summary>
    public readonly struct StampRect
    {
        public StampRect(double x, double y, double width, double height)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }

        public double X { get; }
        public double Y { get; }
        public double Width { get; }
        public double Height { get; }

        public override string ToString() => $"{X},{Y} {Width}x{Height}";
    }

    public static class StampPlacement
    {
        /// <summary>The space kept between the stamp and the edge of the work area (clear of the menu bar and the app bar).</summary>
        public const double Margin = 24;

        // Roda's own pictures and their best spot. A new picture (2001A) adds its line here.
        private static readonly Dictionary<string, StampSpot> PictureSpots = new Dictionary<string, StampSpot>(StringComparer.OrdinalIgnoreCase)
        {
            { "Roda_desktop_dark", StampSpot.RightMiddle },
            { "Roda_desktop_bright", StampSpot.RightMiddle },
            { "Roda_desktop_black", StampSpot.RightMiddle },
            { "Roda_desktop_dawn", StampSpot.RightMiddle },    // 2032: the day cycle's two more barn pictures
            { "Roda_desktop_night", StampSpot.RightMiddle },
        };

        /// <summary>The spot to use: the setting's, or for Auto the picture's own (right middle when it has none).</summary>
        public static StampSpot Resolve(StampSpot setting, string wallpaperPath)
        {
            if (setting != StampSpot.Auto) return setting;
            string name = string.IsNullOrEmpty(wallpaperPath) ? "" : Path.GetFileNameWithoutExtension(wallpaperPath);
            return PictureSpots.TryGetValue(name, out StampSpot spot) ? spot : StampSpot.RightMiddle;
        }

        /// <summary>The stamp's place inside a screen's work area, the margin kept on every side; never outside the area.</summary>
        public static StampRect Place(StampSpot spot, StampRect workArea, double width, double height)
        {
            double left = workArea.X + Margin;
            double right = workArea.X + workArea.Width - Margin - width;
            double top = workArea.Y + Margin;
            double bottom = workArea.Y + workArea.Height - Margin - height;
            double middle = workArea.Y + (workArea.Height - height) / 2;

            double x, y;
            switch (spot)
            {
                case StampSpot.TopRight: x = right; y = top; break;
                case StampSpot.BottomRight: x = right; y = bottom; break;
                case StampSpot.LeftMiddle: x = left; y = middle; break;
                case StampSpot.TopLeft: x = left; y = top; break;
                case StampSpot.BottomLeft: x = left; y = bottom; break;
                default: x = right; y = middle; break;   // RightMiddle, and Auto not resolved
            }
            // a stamp larger than the area starts at its top left corner
            x = Math.Max(workArea.X, x);
            y = Math.Max(workArea.Y, y);
            return new StampRect(x, y, width, height);
        }

        /// <summary>The setting's text as a spot; empty or unknown is Auto.</summary>
        public static StampSpot ParseSpot(string setting)
            => Enum.TryParse(setting ?? "", true, out StampSpot s) && Enum.IsDefined(typeof(StampSpot), s) ? s : StampSpot.Auto;

        /// <summary>The settings page's words for each spot.</summary>
        public static string SpotName(StampSpot spot)
        {
            switch (spot)
            {
                case StampSpot.RightMiddle: return "Right edge, middle";
                case StampSpot.TopRight: return "Top right";
                case StampSpot.BottomRight: return "Bottom right";
                case StampSpot.LeftMiddle: return "Left edge, middle";
                case StampSpot.TopLeft: return "Top left";
                case StampSpot.BottomLeft: return "Bottom left";
                default: return "The picture's own spot (right edge, middle)";
            }
        }

        // ------------------------------------------------------------------ screens (2020C)

        /// <summary>
        /// True when the stamp shows on this screen. The setting lists screens by Windows' device name
        /// ("\\.\DISPLAY2;\\.\DISPLAY3"); empty = the main screen only.
        /// </summary>
        public static bool ShowOn(string deviceName, bool isPrimary, string setting)
        {
            List<string> list = Screens(setting);
            if (list.Count == 0) return isPrimary;
            return list.Contains(deviceName ?? "", StringComparer.OrdinalIgnoreCase);
        }

        public static List<string> Screens(string setting)
            => string.IsNullOrWhiteSpace(setting) ? new List<string>()
               : setting.Split(';').Select(s => s.Trim()).Where(s => s.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        /// <summary>
        /// The setting with one screen ticked on or off. <paramref name="all"/> are the screens there now (device name,
        /// main or not): the first change from "main only" writes the main screen out, so it stays ticked.
        /// </summary>
        public static string WithScreen(string setting, IEnumerable<(string Device, bool Primary)> all, string device, bool on)
        {
            List<string> list = Screens(setting);
            if (list.Count == 0)
            {
                string main = all?.FirstOrDefault(s => s.Primary).Device;
                if (!string.IsNullOrEmpty(main)) list.Add(main);
            }
            list.RemoveAll(s => string.Equals(s, device, StringComparison.OrdinalIgnoreCase));
            if (on) list.Add(device);
            return string.Join(";", list);
        }
    }
}
