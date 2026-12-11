// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// Moved to Spoke-Fanum on 11 Dec 2026 from Roda (src/Roda.ScreenGrab/ScreenSnapshot.cs); the dates and cards below are Roda's.
// One frozen moment of all screens: the picture, the windows on it in Z order, the screens, the mouse and the window
// in front. Every grab (crop, window, whole screen) is cut from this one picture, so what was on screen at the key
// press (or at the end of the delay) is what is saved, open menus included.
//
// The capture is one GDI+ call, Graphics.CopyFromScreen, as in PowerToys Text Extractor
// (src/modules/PowerOCR/PowerOCR/Services/ScreenCaptureService.cs, Copyright (c) Microsoft Corporation, MIT licence;
// see THIRD-PARTY-NOTICES.md). Roda runs per-monitor DPI aware (app.manifest), so all values here are screen pixels.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace Fanum.Engine
{
    public sealed class ScreenSnapshot : IDisposable
    {
        /// <summary>The picture of all screens; pixel (0,0) is <see cref="Virtual"/>'s top-left corner.</summary>
        public Bitmap Picture { get; private set; }

        /// <summary>The bounding box of all screens, in screen pixels (may start left of or above 0,0).</summary>
        public Rectangle Virtual { get; private set; }

        public List<Rectangle> Screens { get; private set; }

        /// <summary>Visible top-level windows, top first.</summary>
        public List<WindowInfo> Windows { get; private set; }

        public Point Mouse { get; private set; }

        /// <summary>The window in front when the grab started (920A: Alt+Print Screen), or null.</summary>
        public WindowInfo Front { get; private set; }

        public static ScreenSnapshot Take(bool includePointer, bool skipOwnWindowsForFront)
        {
            var snap = new ScreenSnapshot();
            snap.Screens = Screen.AllScreens.Select(s => s.Bounds).ToList();
            snap.Virtual = snap.Screens.Aggregate(Rectangle.Union);
            Native.GetCursorPos(out var p);
            snap.Mouse = new Point(p.X, p.Y);
            snap.Windows = ListWindows();
            snap.Front = FindFront(snap.Windows, skipOwnWindowsForFront);

            var v = snap.Virtual;
            var bmp = new Bitmap(v.Width, v.Height, PixelFormat.Format32bppRgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.CopyFromScreen(v.X, v.Y, 0, 0, bmp.Size, CopyPixelOperation.SourceCopy);
                if (includePointer) DrawPointer(g, v.Location);
            }
            snap.Picture = bmp;
            return snap;
        }

        /// <summary>A copy of one part of the picture; the area is in screen pixels and is clipped to the screens.</summary>
        public Bitmap Cut(Rectangle area)
        {
            var r = GrabLogic.Clip(area, Virtual);
            if (r.IsEmpty) return null;
            r.Offset(-Virtual.X, -Virtual.Y);
            return Picture.Clone(r, PixelFormat.Format24bppRgb);
        }

        public void Dispose()
        {
            Picture?.Dispose();
            Picture = null;
        }

        // The mouse pointer, drawn where it was, minus its hot spot (925B "include the mouse pointer").
        private static void DrawPointer(Graphics g, Point origin)
        {
            var ci = new Native.CURSORINFO { cbSize = System.Runtime.InteropServices.Marshal.SizeOf<Native.CURSORINFO>() };
            if (!Native.GetCursorInfo(ref ci) || (ci.flags & Native.CURSOR_SHOWING) == 0 || ci.hCursor == IntPtr.Zero) return;

            int hx = 0, hy = 0;
            if (Native.GetIconInfo(ci.hCursor, out var ii))
            {
                hx = ii.xHotspot;
                hy = ii.yHotspot;
                if (ii.hbmMask != IntPtr.Zero) Native.DeleteObject(ii.hbmMask);
                if (ii.hbmColor != IntPtr.Zero) Native.DeleteObject(ii.hbmColor);
            }

            IntPtr hdc = g.GetHdc();
            try
            {
                Native.DrawIconEx(hdc, ci.ptScreenPos.X - hx - origin.X, ci.ptScreenPos.Y - hy - origin.Y,
                                  ci.hCursor, 0, 0, 0, IntPtr.Zero, Native.DI_NORMAL);
            }
            finally
            {
                g.ReleaseHdc(hdc);
            }
        }

        private static List<WindowInfo> ListWindows()
        {
            var list = new List<WindowInfo>();
            var programs = new Dictionary<uint, string>();
            Native.EnumWindows((h, _) =>
            {
                if (!Native.IsWindowVisible(h) || Native.IsIconic(h)) return true;
                if (Native.DwmGetWindowAttribute(h, Native.DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0) return true;

                Rectangle bounds;
                if (Native.DwmGetWindowAttribute(h, Native.DWMWA_EXTENDED_FRAME_BOUNDS, out Native.RECT r, System.Runtime.InteropServices.Marshal.SizeOf<Native.RECT>()) != 0
                    && !Native.GetWindowRect(h, out r)) return true;
                bounds = Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
                if (bounds.Width <= 1 || bounds.Height <= 1) return true;

                Native.GetWindowThreadProcessId(h, out uint pid);
                if (!programs.TryGetValue(pid, out string program))
                {
                    program = ProgramName(pid);
                    programs[pid] = program;
                }

                long ex = Native.GetWindowLongPtr(h, Native.GWL_EXSTYLE).ToInt64();
                list.Add(new WindowInfo
                {
                    Handle = h,
                    Bounds = bounds,
                    Title = WindowTitle(h),
                    Program = program,
                    ProcessId = pid,
                    IsToolWindow = (ex & Native.WS_EX_TOOLWINDOW) != 0
                });
                return true;
            }, IntPtr.Zero);
            return list;
        }

        // The window in front. From the menu-bar camera item Roda's own menu is in front, so then the first ordinary
        // window of another program is taken instead.
        private static WindowInfo FindFront(List<WindowInfo> windows, bool skipOwnWindows)
        {
            uint own = (uint)Environment.ProcessId;
            IntPtr fg = Native.GetAncestor(Native.GetForegroundWindow(), Native.GA_ROOT);
            var front = windows.FirstOrDefault(w => w.Handle == fg);
            if (front != null && !(skipOwnWindows && front.ProcessId == own)) return front;

            return windows.FirstOrDefault(w => w.ProcessId != own && !w.IsToolWindow && !string.IsNullOrWhiteSpace(w.Title));
        }

        private static string WindowTitle(IntPtr h)
        {
            int n = Native.GetWindowTextLength(h);
            if (n <= 0) return "";
            var sb = new StringBuilder(n + 1);
            Native.GetWindowText(h, sb, sb.Capacity);
            return sb.ToString();
        }

        // The program's own description ("Google Chrome"), else its file name without .exe.
        private static string ProgramName(uint pid)
        {
            IntPtr hp = Native.OpenProcess(Native.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (hp == IntPtr.Zero) return "";
            try
            {
                var sb = new StringBuilder(1024);
                int size = sb.Capacity;
                if (!Native.QueryFullProcessImageName(hp, 0, sb, ref size)) return "";
                string path = sb.ToString();
                try
                {
                    string desc = FileVersionInfo.GetVersionInfo(path).FileDescription;
                    if (!string.IsNullOrWhiteSpace(desc)) return desc.Trim();
                }
                catch (Exception) { }
                return Path.GetFileNameWithoutExtension(path);
            }
            finally
            {
                Native.CloseHandle(hp);
            }
        }
    }
}
