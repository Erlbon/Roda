// Roda addition (24 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Runtime.InteropServices;

namespace Roda.Common
{
    /// <summary>The window property RodaBar's title-bar pins look for (Roda.Taskbar\TitleBarPins.cs): a pin that would
    /// land under a window carrying it hides instead of floating on top. The name is here, in the one project both the
    /// pins and the windows that cover them know, so the two cannot drift apart.</summary>
    public static class TitleBarPinCover
    {
        public const string Property = "Roda.CoversTitleBarPins";

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool SetProp(IntPtr hWnd, string name, IntPtr data);

        /// <summary>Title-bar pins hide under this window while it is shown.</summary>
        public static void Mark(IntPtr hwnd) => SetProp(hwnd, Property, new IntPtr(1));
    }
}
