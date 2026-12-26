// Roda addition (11 Dec 2026, the UX review's W8, the rest of card 2594A). Licensed under the Apache License 2.0, like the
// rest of this tree. The volume and search icons on the menu bar's right side as drawn paths (they were small bitmaps,
// grey on dark, that only grew a little in PR 77). Drawn on a 24 grid in the outline style of the action centre's
// objects, stroked in the menu bar's text colour like the other icons, so they follow the theme and the contrast.
// Free of WPF so the choice of drawing can be tested.

namespace Roda.Common
{
    /// <summary>Which drawing the volume item shows.</summary>
    public enum VolumeState
    {
        /// <summary>Muted: the speaker with a cross.</summary>
        Mute,
        /// <summary>Level zero, not muted: the speaker alone.</summary>
        Off,
        /// <summary>Below half: the speaker and one wave.</summary>
        Low,
        /// <summary>Half or more: the speaker and two waves.</summary>
        Full,
    }

    public static class StatusIcons
    {
        /// <summary>The side of the drawing grid.</summary>
        public const double Grid = 24;

        /// <summary>The size the icon takes on the bar, in DIP: the grid as it is, one to one. The old bitmaps drew a glyph
        /// about 16 DIP high (a bitmap slot of 24); the other bar icons are 16. Drawn outline strokes look lighter than a
        /// filled bitmap, so the icon is a step larger and the stroke a little thicker.</summary>
        public const double BarSize = 24;

        /// <summary>The thin set (12 Dec 2026): 1.1 in the desktop build; RodaPE keeps 1.9.</summary>
        public static double StrokeThickness => IconLine.For(1.9);

        private const string Speaker = "M6 15H3V9h3l5-4v14l-5-4z";
        private const string WaveLow = "M15.5 8.5a5 5 0 0 1 0 7";
        private const string WaveHigh = "M18.5 5.5a9 9 0 0 1 0 13";
        private const string MuteCross = "M16 9.5l5 5 M21 9.5l-5 5";

        /// <summary>A terminal window with its prompt: the developer channel is on.</summary>
        public const string Terminal = "M4 5h16v14H4z M8 9l3 3-3 3 M13 15h3";

        /// <summary>4363A: a microphone on its foot, and the same with a stroke across it.</summary>
        public static string MicrophonePath(bool muted) => Microphone + (muted ? " M4 4l16 16" : "");
        private const string Microphone = "M12 3.5a3 3 0 0 0-3 3v5a3 3 0 0 0 6 0v-5a3 3 0 0 0-3-3z M5.5 11.5a6.5 6.5 0 0 0 13 0 M12 18v3 M8.5 21h7";

        /// <summary>A magnifying glass: a ring and a handle.</summary>
        public const string Search = "M11.1 4.6a6.5 6.5 0 1 0 0 13 6.5 6.5 0 0 0 0-13z M16.1 16.1l5 5";

        /// <summary>1927A: two notes under one beam.</summary>
        public const string NowPlaying = "M9 17.5a2.8 2.8 0 1 1 -5.6 0a2.8 2.8 0 1 1 5.6 0V5.5l11.5 -2.5v12.5a2.8 2.8 0 1 1 -5.6 0a2.8 2.8 0 1 1 5.6 0 M9 9.5l11.5 -2.5";

        /// <summary>Muted wins; then level zero; then below half (the same cut-offs the bitmaps used).</summary>
        public static VolumeState StateFor(bool muted, double level)
        {
            if (muted) return VolumeState.Mute;
            if (level <= 0) return VolumeState.Off;
            return level < 0.5 ? VolumeState.Low : VolumeState.Full;
        }

        public static string VolumePath(VolumeState state)
        {
            switch (state)
            {
                case VolumeState.Mute: return Speaker + " " + MuteCross;
                case VolumeState.Off: return Speaker;
                case VolumeState.Low: return Speaker + " " + WaveLow;
                default: return Speaker + " " + WaveLow + " " + WaveHigh;
            }
        }
    }
}
