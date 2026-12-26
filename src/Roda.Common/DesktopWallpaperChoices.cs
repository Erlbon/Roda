// Roda addition (26 Dec 2026, 1852A). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Roda.Common
{
    /// <summary>What one virtual desktop shows as its wallpaper: a kind, and its picture (a path) or colour ("#RRGGBB"); the wheel and the slideshow have none.</summary>
    public sealed record DesktopWallpaper(string Kind, string Value = null)
    {
        public const string Picture = "picture", Colour = "colour", Wheel = "wheel", Slideshow = Settings.SlideshowType;
    }

    /// <summary>The choices of the desktops that have one of their own, kept as one text in the settings: a line "id|kind|value" for each.
    /// A desktop with no line uses the main wallpaper.</summary>
    public static class DesktopWallpaperChoices
    {
        public static DesktopWallpaper Get(string text, Guid? desktop)
        {
            if (desktop == null) return null;
            return Read(text).FirstOrDefault(l => l.Id == desktop.Value).Choice;
        }

        /// <summary>The text with the desktop's choice set, or taken away when <paramref name="choice"/> is null.</summary>
        public static string With(string text, Guid desktop, DesktopWallpaper choice)
        {
            var lines = Read(text).Where(l => l.Id != desktop).Select(l => Line(l.Id, l.Choice)).ToList();
            if (choice != null) lines.Add(Line(desktop, choice));
            return lines.Count == 0 ? null : string.Join("\n", lines);
        }

        private static string Line(Guid id, DesktopWallpaper choice) => $"{id:D}|{choice.Kind}|{choice.Value}";

        private static IEnumerable<(Guid Id, DesktopWallpaper Choice)> Read(string text)
        {
            foreach (string line in (text ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                string[] part = line.Split('|', 3);
                if (part.Length == 3 && Guid.TryParse(part[0], out Guid id) && part[1] is DesktopWallpaper.Picture or DesktopWallpaper.Colour or DesktopWallpaper.Wheel or DesktopWallpaper.Slideshow
                    && (part[1] != DesktopWallpaper.Colour || Regex.IsMatch(part[2], "^#[0-9A-Fa-f]{6}$")))
                    yield return (id, new DesktopWallpaper(part[1], part[2] == "" ? null : part[2]));
            }
        }
    }
}
