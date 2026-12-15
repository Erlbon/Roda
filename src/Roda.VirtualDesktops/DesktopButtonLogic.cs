// Roda addition (10 Dec 2026, cards 2610C, 2611A, 2612B). Licensed under the Apache License 2.0, like the rest of this
// tree. What the desktop button in the middle of the menu bar shows, free of Windows and WPF so it can be tested.

using System;
using System.Collections.Generic;
using System.Linq;

namespace Roda.VirtualDesktops
{
    /// <summary>One small dot on the desktop button: another desktop, on the side where it lies.</summary>
    public sealed class DesktopDot
    {
        public Guid Id { get; set; }
        public int Number { get; set; }
        /// <summary>The name for the dot's tooltip.</summary>
        public string DisplayName { get; set; } = "";
    }

    /// <summary>What the button draws: the coin with the number, the name, the dots on each side and the arrows (2610C).</summary>
    public sealed class DesktopButtonModel
    {
        public int Number { get; set; }
        public int Total { get; set; }
        public string DisplayName { get; set; } = "";
        public string ShortName { get; set; } = "";
        /// <summary>The desktops before this one, left to right: the ones nearest the coin when there are many.</summary>
        public List<DesktopDot> Left { get; set; } = new List<DesktopDot>();
        /// <summary>The desktops after this one, left to right: the ones nearest the coin when there are many.</summary>
        public List<DesktopDot> Right { get; set; } = new List<DesktopDot>();
        /// <summary>Desktops on the left that have no dot (past the most a side shows).</summary>
        public int HiddenLeft { get; set; }
        public int HiddenRight { get; set; }
        public bool CanGoPrevious { get; set; }
        public bool CanGoNext { get; set; }
    }

    public static class DesktopButtonLogic
    {
        /// <summary>The most dots one side shows. More desktops than that fold: the nearest ones keep their dots.</summary>
        public const int MaxDotsPerSide = 8;

        /// <summary>The button's model for the desktops in Task View order, or null when there is no current desktop.
        /// A desktop's dot is on the side where it lies: desktops before the current one on its left, after it on its
        /// right (2610C). The current desktop has no dot (it is the coin).</summary>
        public static DesktopButtonModel Build(IReadOnlyList<DesktopInfo> desktops, int maxPerSide = MaxDotsPerSide)
        {
            if (desktops == null) return null;
            int index = -1;
            for (int i = 0; i < desktops.Count; i++) if (desktops[i].IsCurrent) { index = i; break; }
            if (index < 0) return null;
            DesktopInfo current = desktops[index];

            var before = desktops.Take(index).Select(Dot).ToList();
            var after = desktops.Skip(index + 1).Select(Dot).ToList();
            int hiddenLeft = Math.Max(0, before.Count - maxPerSide);
            int hiddenRight = Math.Max(0, after.Count - maxPerSide);
            return new DesktopButtonModel
            {
                Number = current.Number,
                Total = desktops.Count,
                DisplayName = current.DisplayName,
                ShortName = DesktopLogic.ShortName(current.DisplayName),
                Left = before.Skip(hiddenLeft).ToList(),
                Right = after.Take(maxPerSide).ToList(),
                HiddenLeft = hiddenLeft,
                HiddenRight = hiddenRight,
                CanGoPrevious = DesktopLogic.Step(index, -1, desktops.Count) >= 0,
                CanGoNext = DesktopLogic.Step(index, +1, desktops.Count) >= 0,
            };
        }

        /// <summary>3160A: the name part shows the program in front, and the desktop's own name when there is none.</summary>
        public static string NameText(string program, string desktopShortName) =>
            string.IsNullOrWhiteSpace(program) ? desktopShortName : program.Trim();

        private static DesktopDot Dot(DesktopInfo d) => new DesktopDot { Id = d.Id, Number = d.Number, DisplayName = d.DisplayName };

        /// <summary>2611A: the wheel goes to the next desktop when turned down (towards you) and to the previous one when
        /// turned up, one step a notch (the same as the old pill, 2197B).</summary>
        public static int WheelStep(int wheelDelta) => wheelDelta < 0 ? +1 : -1;

        /// <summary>The tooltip of a dot: "Desktop 3" or the name with its number.</summary>
        public static string DotTip(DesktopDot dot) => $"Go to {dot.DisplayName}";
    }
}
