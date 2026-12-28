// Roda addition (new file, 7 Dec 2026, 2202A). Licensed under the Apache License 2.0.
// A feature screen stays the same on every virtual desktop: Windows switches every screen at once, so the programs
// on a feature screen are shown on every desktop while they are there. Roda gives that back when a window leaves the
// screen, when the screen stops being a feature desktop or is unplugged, and when Roda stops. A window that was on
// every desktop before Roda touched it is left as it is.

using System;
using System.Collections.Generic;
using System.Linq;
using ManagedShell.Common.Logging;
using Roda.VirtualDesktops;

namespace Roda.FeatureDesktops
{
    public sealed partial class FeatureDesktopHost
    {
        /// <summary>The windows Roda put on every desktop.</summary>
        private readonly HashSet<IntPtr> _everyDesktop = new HashSet<IntPtr>();

        private void KeepOnEveryDesktop(ISet<IntPtr> here)
        {
            if (DesktopService.Instance is { CanManage: true } desktops) KeepOnEveryDesktop(_everyDesktop, here, desktops);
        }

        internal static void KeepOnEveryDesktop(ISet<IntPtr> kept, ISet<IntPtr> here, IEveryDesktopPins desktops)
        {
            foreach (IntPtr w in here)
            {
                if (kept.Contains(w)) continue;
                try
                {
                    if (desktops.IsWindowOnEveryDesktop(w) == true) continue;   // already so: not Roda's to undo
                    Native.SetProp(w, EveryDesktopNote, new IntPtr(1));
                    if (desktops.SetWindowOnEveryDesktop(w, true)) kept.Add(w);
                    else Native.RemoveProp(w, EveryDesktopNote);
                }
                catch (Exception ex) { ShellLogger.Warning("Feature desktops: on every desktop: " + ex.Message); }
            }
            foreach (IntPtr w in kept.Where(w => !here.Contains(w)).ToList())
            {
                kept.Remove(w);
                PutDesktopBack(w, desktops);
            }
        }

        internal static void TakeOverEveryDesktop(IntPtr w, ISet<IntPtr> kept)
        {
            if (Native.GetProp(w, EveryDesktopNote) != IntPtr.Zero) kept.Add(w);
        }

        // Windows refuses for a hidden window (closed to the tray), which it has taken off every desktop itself by then
        private static void PutDesktopBack(IntPtr w, IEveryDesktopPins desktops)
        {
            if (!IsWindow(w)) return;
            try { desktops.SetWindowOnEveryDesktop(w, false); }
            catch (Exception ex) { ShellLogger.Warning("Feature desktops: giving a desktop back: " + ex.Message); }
            Native.RemoveProp(w, EveryDesktopNote);
        }

        private void GiveAllDesktopsBack() => KeepOnEveryDesktop(new HashSet<IntPtr>());
    }
}
