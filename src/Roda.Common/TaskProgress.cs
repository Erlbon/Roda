// Roda addition (new file, 16 Dec 2026, card 870). Licensed under the Apache License 2.0.
using System;

namespace Roda.Common
{
    /// <summary>What a program told the taskbar about its progress (ITaskbarList3.SetProgressState).</summary>
    public enum ProgressKind
    {
        None,
        Indeterminate,
        Normal,
        Paused,
        Error
    }

    /// <summary>The progress strip on a bar button (card 870): green while it goes on, yellow paused, red on an error.</summary>
    public static class TaskProgress
    {
        /// <summary>From the TBPF_ flags the program set (0 none, 1 indeterminate, 2 normal, 4 error, 8 paused). Error and
        /// paused win if a program sets several.</summary>
        public static ProgressKind KindOf(int flags)
        {
            if ((flags & 4) != 0) return ProgressKind.Error;
            if ((flags & 8) != 0) return ProgressKind.Paused;
            if ((flags & 2) != 0) return ProgressKind.Normal;
            if ((flags & 1) != 0) return ProgressKind.Indeterminate;
            return ProgressKind.None;
        }

        /// <summary>How much of the strip is filled, 0 to 1. A program that cannot say how far it is (indeterminate)
        /// gets a full strip; a value outside 0 to 100 is held to it.</summary>
        public static double Fraction(ProgressKind kind, int percent)
        {
            if (kind == ProgressKind.None) return 0;
            if (kind == ProgressKind.Indeterminate) return 1;
            return Math.Clamp(percent, 0, 100) / 100.0;
        }
    }
}
