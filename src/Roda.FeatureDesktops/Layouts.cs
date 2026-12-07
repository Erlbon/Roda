// Roda addition (new file, 7 Dec 2026, 1976D, 1987A, 2153B, 1938D). Licensed under the Apache License 2.0.
// Where each program's window goes on a feature desktop, in screen pixels. Pure, so it is tested without a screen.

using System;
using System.Collections.Generic;

namespace Roda.FeatureDesktops
{
    /// <summary>A rectangle in screen pixels.</summary>
    public readonly struct Box : IEquatable<Box>
    {
        public Box(int left, int top, int width, int height)
        {
            Left = left; Top = top; Width = Math.Max(0, width); Height = Math.Max(0, height);
        }

        public int Left { get; }
        public int Top { get; }
        public int Width { get; }
        public int Height { get; }
        public int Right => Left + Width;
        public int Bottom => Top + Height;

        public bool Equals(Box o) => Left == o.Left && Top == o.Top && Width == o.Width && Height == o.Height;
        public override bool Equals(object obj) => obj is Box b && Equals(b);
        public override int GetHashCode() => HashCode.Combine(Left, Top, Width, Height);
        public override string ToString() => $"{Left},{Top} {Width}x{Height}";
    }

    public static class Layouts
    {
        /// <summary>The strip down the right side takes a sixth of the width (2153B).</summary>
        public const int StripFraction = 6;

        /// <summary>The space the programs get: the screen less Roda's bars at the top (the menu bar and the feature
        /// desktop's own bar, 2152B), or the whole screen with "Hide Roda's bars here" (1938D).</summary>
        public static Box ProgramArea(Box screen, int barsHeight, bool hideBars)
        {
            if (hideBars || barsHeight <= 0) return screen;
            int h = Math.Min(barsHeight, screen.Height);
            return new Box(screen.Left, screen.Top + h, screen.Width, screen.Height - h);
        }

        /// <summary>One box per window, in the order given; index <paramref name="large"/> is the one in front (the
        /// large one in the strip layout). Front: every window fills the area, the one in front on top.</summary>
        public static IReadOnlyList<Box> Arrange(FeatureLayout layout, Box area, int count, int large = 0)
        {
            var boxes = new List<Box>();
            if (count <= 0) return boxes;
            if (large < 0 || large >= count) large = 0;

            switch (layout)
            {
                case FeatureLayout.Grid:
                    return Grid(area, count);
                case FeatureLayout.LargeWithStrip when count > 1:
                    return Strip(area, count, large);
                default:
                    for (int i = 0; i < count; i++) boxes.Add(area);
                    return boxes;
            }
        }

        private static IReadOnlyList<Box> Grid(Box area, int count)
        {
            int cols = (int)Math.Ceiling(Math.Sqrt(count));
            int rows = (int)Math.Ceiling(count / (double)cols);
            var boxes = new List<Box>(count);
            for (int i = 0; i < count; i++)
            {
                int c = i % cols, r = i / cols;
                int x0 = area.Left + area.Width * c / cols, x1 = area.Left + area.Width * (c + 1) / cols;
                int y0 = area.Top + area.Height * r / rows, y1 = area.Top + area.Height * (r + 1) / rows;
                boxes.Add(new Box(x0, y0, x1 - x0, y1 - y0));
            }
            return boxes;
        }

        private static IReadOnlyList<Box> Strip(Box area, int count, int large)
        {
            int stripWidth = area.Width / StripFraction;
            var boxes = new Box[count];
            boxes[large] = new Box(area.Left, area.Top, area.Width - stripWidth, area.Height);

            // the small ones are 16:9 like most video, from the top; when there are too many to fit, they share the
            // height equally
            int small = count - 1;
            int tile = stripWidth * 9 / 16;
            if (tile * small > area.Height) tile = area.Height / small;
            int x = area.Right - stripWidth, n = 0;
            for (int i = 0; i < count; i++)
            {
                if (i == large) continue;
                boxes[i] = new Box(x, area.Top + n * tile, stripWidth, tile);
                n++;
            }
            return boxes;
        }

        /// <summary>The size of a picture of the given shape fitted inside a box (for the video size the decision
        /// page showed: 1592 x 896 for a 16:9 video in the large window of a 1920 x 1080 screen).</summary>
        public static (int Width, int Height) Fit(Box box, int aspectW, int aspectH)
        {
            if (box.Width * aspectH <= box.Height * aspectW) return (box.Width, box.Width * aspectH / aspectW);
            return (box.Height * aspectW / aspectH, box.Height);
        }
    }
}
