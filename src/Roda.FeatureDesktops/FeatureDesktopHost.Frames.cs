// Roda addition (new file, 7 Dec 2026, 1938D). Licensed under the Apache License 2.0.
// The programs laid out on a feature screen lose their title bars and edges; they get them back when they leave that
// screen, when the screen stops being a feature desktop, when it is unplugged, and when Roda stops.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;

namespace Roda.FeatureDesktops
{
    public sealed partial class FeatureDesktopHost
    {
        /// <summary>The windows whose title bar and edges were taken off, with the style they had before.</summary>
        private readonly Dictionary<IntPtr, long> _framesTaken = new Dictionary<IntPtr, long>();

        [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr hwnd);

        /// <summary>Classes left alone: their frame is drawn by a host window, and taking it off breaks them.</summary>
        private static readonly HashSet<string> KeepFrameClasses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "ApplicationFrameWindow",   // Store apps
        };

        /// <summary>Takes the title bar and edges off windows laid out on a feature screen (1938D).</summary>
        private void TakeFrames(IEnumerable<IntPtr> laidOut)
        {
            foreach (IntPtr w in laidOut)
            {
                if (_framesTaken.ContainsKey(w) || KeepFrameClasses.Contains(Native.ClassOf(w))) continue;
                long style = Native.Style(w);
                long without = style & ~(Native.WS_CAPTION | Native.WS_THICKFRAME);
                if (without == style) continue;   // draws its own frame (Spotify, browsers): nothing to take
                _framesTaken[w] = style;
                Native.SetWindowLongPtr(w, Native.GWL_STYLE, new IntPtr(without));
                Native.SetWindowPos(w, IntPtr.Zero, 0, 0, 0, 0, SWP_FRAMEONLY);
            }
        }

        /// <summary>Gives the frame back to every window Roda took it from that is not in <paramref name="keep"/>
        /// (the kind's windows on a feature screen now, minimised ones included).</summary>
        private void GiveFramesBackExcept(ISet<IntPtr> keep)
        {
            foreach (IntPtr w in _framesTaken.Keys.Where(w => !keep.Contains(w)).ToList())
                GiveFrameBack(w);
        }

        private const uint SWP_FRAMEONLY = 0x0001 /* nosize */ | 0x0002 /* nomove */ | Native.SWP_NOZORDER | Native.SWP_NOACTIVATE | Native.SWP_FRAMECHANGED;

        private void GiveFrameBack(IntPtr w)
        {
            if (!_framesTaken.TryGetValue(w, out long style)) return;
            _framesTaken.Remove(w);
            if (!IsWindow(w)) return;
            try
            {
                // only the two bits Roda took: the program may have changed others since
                long now = Native.Style(w);
                long back = now | (style & (Native.WS_CAPTION | Native.WS_THICKFRAME));
                Native.SetWindowLongPtr(w, Native.GWL_STYLE, new IntPtr(back));
                Native.SetWindowPos(w, IntPtr.Zero, 0, 0, 0, 0, SWP_FRAMEONLY);
            }
            catch (Exception ex) { Debug.WriteLine("Feature desktops: giving a frame back: " + ex.Message); }
        }

        private void GiveAllFramesBack()
        {
            foreach (IntPtr w in _framesTaken.Keys.ToList()) GiveFrameBack(w);
        }
    }
}
