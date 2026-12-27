// Roda addition (new file, 7 Dec 2026, 1938D). Licensed under the Apache License 2.0.
// The programs laid out on a feature screen lose their title bars and edges; they get them back when they leave that
// screen, when the screen stops being a feature desktop, when it is unplugged, and when Roda stops. Store apps keep
// theirs. Windows Terminal draws its own tab row with its own buttons, so taking the title bar leaves it: it is clipped
// away with a window region instead (the owner's A for the AI desktop, 7 Dec 2026; folded into every kind, 2295A) and the
// whole window given back with the frame.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using ManagedShell.Common.Logging;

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
                if (!_cuts.ContainsKey(w) && Native.ClassOf(w) == WinApi.TerminalClass)
                {
                    _cuts[w] = WinApi.TabRowCut(w);
                    ShellLogger.Debug("Feature desktops: tab row of a terminal clipped: " + _cuts[w] + " px");
                }
                if (_framesTaken.ContainsKey(w) || KeepFrameClasses.Contains(Native.ClassOf(w))) continue;
                long style = Native.Style(w);
                long without = style & ~(Native.WS_CAPTION | Native.WS_THICKFRAME);
                if (without == style) continue;   // draws its own frame (Spotify, browsers): nothing to take
                if (!WinApi.Answers(w)) continue;
                _framesTaken[w] = style;
                Native.SetWindowLongPtr(w, Native.GWL_STYLE, new IntPtr(without));
                Native.SetWindowPos(w, IntPtr.Zero, 0, 0, 0, 0, SWP_FRAMEONLY);
            }
        }

        /// <summary>Gives the frame back to every window Roda took it from that is not in <paramref name="keep"/>
        /// (the kind's windows on a feature screen now, minimised ones included).</summary>
        private void GiveFramesBackExcept(ISet<IntPtr> keep)
        {
            foreach (IntPtr w in _cuts.Keys.Where(w => !keep.Contains(w)).ToList()) GiveTabRowBack(w);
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
            catch (Exception ex) { ShellLogger.Warning("Feature desktops: giving a frame back: " + ex.Message); }
        }

        /// <summary>Windows Terminal windows: how much of the top (the tab row) is clipped away; 0 when it was not found.</summary>
        private readonly Dictionary<IntPtr, int> _cuts = new Dictionary<IntPtr, int>();

        /// <summary>How much of a window's top is clipped away (the strip's picture leaves it out too).</summary>
        internal int TabRowCutOf(long hwnd) => _cuts.TryGetValue(new IntPtr(hwnd), out int cut) ? cut : 0;

        private void GiveTabRowBack(IntPtr w)
        {
            if (!_cuts.Remove(w, out int cut) || cut <= 0 || !IsWindow(w)) return;
            try { WinApi.ClipTop(w, 0); }
            catch (Exception ex) { ShellLogger.Warning("Feature desktops: giving a tab row back: " + ex.Message); }
        }

        private void GiveAllFramesBack()
        {
            foreach (IntPtr w in _cuts.Keys.ToList()) GiveTabRowBack(w);
            foreach (IntPtr w in _framesTaken.Keys.ToList()) GiveFrameBack(w);
        }
    }
}
