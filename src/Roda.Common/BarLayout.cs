// Roda addition (10 Dec 2026, cards 2612B, 2616A). Licensed under the Apache License 2.0, like the rest of this tree.
// The menu bar's layout rules, free of WPF so they can be tested: where the desktop button sits and how much room an
// icon button has.
using System;
using System.Collections.Generic;
using System.IO;

namespace Roda.Common
{
    public static class BarLayout
    {
        /// <summary>The width of one icon button on the menu bar's left side (36 DIP since 12 Dec 2026, was 30). A minimum: flat buttons
        /// need room. Erlend, 11 Dec 2026: "the first flat version had no distance between the icons. It gave me the
        /// choice of box or bad. There needs to be a minimum width". A button is never made narrower and the gap never smaller.</summary>
        public const double IconButtonWidth = 36;
        /// <summary>Space between two buttons: at least 10 DIP (the first build had 2, which Erlend found too tight).</summary>
        public const double IconButtonGap = 10;

        /// <summary>2612B: where the desktop button starts so that it sits in the bar's middle and never moves: half of
        /// what is left after it. Does not go below 0.</summary>
        public static double CentreLeft(double barWidth, double buttonWidth) => Math.Max(0, (barWidth - buttonWidth) / 2);
    }
}
