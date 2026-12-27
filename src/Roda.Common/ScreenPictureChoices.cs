// Roda addition (26 Dec 2026, 1851C). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Roda.Common
{
    /// <summary>The picture of each screen when each has one of its own, kept as one text in the settings: a line "screen|picture" for
    /// each, the screen named as Windows names it (\\.\DISPLAY1). A screen with no line shows the picture of the Windows wallpaper.</summary>
    public static class ScreenPictureChoices
    {
        public static string Get(string text, string screen) =>
            Read(text).FirstOrDefault(l => string.Equals(l.Screen, screen, StringComparison.OrdinalIgnoreCase)).Picture;

        /// <summary>The text with the screen's picture set, or taken away when <paramref name="picture"/> is null.</summary>
        public static string With(string text, string screen, string picture)
        {
            var lines = Read(text).Where(l => !string.Equals(l.Screen, screen, StringComparison.OrdinalIgnoreCase)).Select(l => $"{l.Screen}|{l.Picture}").ToList();
            if (picture != null) lines.Add($"{screen}|{picture}");
            return lines.Count == 0 ? null : string.Join("\n", lines);
        }

        public static IEnumerable<(string Screen, string Picture)> Read(string text)
        {
            foreach (string line in (text ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                string[] part = line.Split('|', 2);
                if (part.Length == 2 && part[0].Length > 0 && part[1].Length > 0) yield return (part[0], part[1]);
            }
        }
    }
}
