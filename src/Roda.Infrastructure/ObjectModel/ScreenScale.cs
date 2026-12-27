// Roda addition (25 Dec 2026, 4276A). Licensed under the Apache License 2.0, like the rest of this tree.
using ManagedShell.AppBar;
using ManagedShell.Interop;
using Roda.Common;
using System;

namespace Roda.Infrastructure.ObjectModel
{
    /// <summary>
    /// The desktop's windows are tool windows, as the bars are, and Windows 11 does not tell those that their screen has got another
    /// scale (dotnet/wpf#10422). The caller gives the window its place and size afterwards.
    /// </summary>
    public static class ScreenScale
    {
        public static void Follow(IntPtr window, double scale, AppBarScreen screen)
        {
            if (AppBars.ScaleOf(screen) is not double now || now == scale) return;
            NativeMethods.GetWindowRect(window, out NativeMethods.Rect asItIs);
            RodaAppBarWindow.TellScale(window, now, asItIs);
        }
    }
}
