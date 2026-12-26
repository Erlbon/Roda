// Roda addition (new file, 14 Dec 2026). Licensed under the Apache License 2.0.
// Windows' live pictures of windows (DWM thumbnails, as in Alt+Tab): the room strip (2146B) and the desktop list's
// picture of a screen (2871A), the window bar's picture above a button (3260A) and the overview on Win+Tab (4321A).

using System;
using System.Drawing;
using System.Runtime.InteropServices;

namespace Roda.VirtualDesktops
{
    public static class DwmThumbnail
    {
        public static IntPtr Register(IntPtr destination, IntPtr source) =>
            DwmRegisterThumbnail(destination, source, out IntPtr thumb) == 0 ? thumb : IntPtr.Zero;

        public static void Unregister(IntPtr thumb)
        {
            if (thumb != IntPtr.Zero) DwmUnregisterThumbnail(thumb);
        }

        public static Size SourceSize(IntPtr thumb) =>
            DwmQueryThumbnailSourceSize(thumb, out SIZE s) == 0 ? new Size(s.cx, s.cy) : Size.Empty;

        public static Rectangle Pixels(System.Windows.Rect r) => Rectangle.FromLTRB(
            (int)Math.Round(r.Left), (int)Math.Round(r.Top), (int)Math.Round(r.Right), (int)Math.Round(r.Bottom));

        /// <summary>source: the part of the window to show (in the window's own pixels), or empty for all of it.</summary>
        public static void Show(IntPtr thumb, Rectangle dest, bool visible, Rectangle source = default)
        {
            var props = new DWM_THUMBNAIL_PROPERTIES
            {
                dwFlags = DWM_TNP_RECTDESTINATION | DWM_TNP_VISIBLE | DWM_TNP_OPACITY | DWM_TNP_SOURCECLIENTAREAONLY
                          | (source.IsEmpty ? 0 : DWM_TNP_RECTSOURCE),
                rcDestination = new RECT { Left = dest.Left, Top = dest.Top, Right = dest.Right, Bottom = dest.Bottom },
                rcSource = new RECT { Left = source.Left, Top = source.Top, Right = source.Right, Bottom = source.Bottom },
                opacity = 255,
                fVisible = visible,
                fSourceClientAreaOnly = false,
            };
            DwmUpdateThumbnailProperties(thumb, ref props);
        }

        private const int DWM_TNP_RECTDESTINATION = 0x1, DWM_TNP_RECTSOURCE = 0x2, DWM_TNP_OPACITY = 0x4,
            DWM_TNP_VISIBLE = 0x8, DWM_TNP_SOURCECLIENTAREAONLY = 0x10;

        [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] private struct SIZE { public int cx, cy; }

        [StructLayout(LayoutKind.Sequential)]
        private struct DWM_THUMBNAIL_PROPERTIES
        {
            public int dwFlags;
            public RECT rcDestination;
            public RECT rcSource;
            public byte opacity;
            [MarshalAs(UnmanagedType.Bool)] public bool fVisible;
            [MarshalAs(UnmanagedType.Bool)] public bool fSourceClientAreaOnly;
        }

        [DllImport("dwmapi.dll")] private static extern int DwmRegisterThumbnail(IntPtr dest, IntPtr src, out IntPtr thumb);
        [DllImport("dwmapi.dll")] private static extern int DwmUnregisterThumbnail(IntPtr thumb);
        [DllImport("dwmapi.dll")] private static extern int DwmQueryThumbnailSourceSize(IntPtr thumb, out SIZE size);
        [DllImport("dwmapi.dll")] private static extern int DwmUpdateThumbnailProperties(IntPtr thumb, ref DWM_THUMBNAIL_PROPERTIES props);
    }
}
