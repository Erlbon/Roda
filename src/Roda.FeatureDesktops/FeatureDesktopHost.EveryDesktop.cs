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
            DesktopService desktops = DesktopService.Instance;
            if (desktops == null || !desktops.CanManage) return;
            foreach (IntPtr w in here)
            {
                if (_everyDesktop.Contains(w)) continue;
                try
                {
                    if (desktops.IsWindowOnEveryDesktop(w) == true) continue;   // already so: not Roda's to undo
                    if (desktops.SetWindowOnEveryDesktop(w, true)) _everyDesktop.Add(w);
                }
                catch (Exception ex) { ShellLogger.Warning("Feature desktops: on every desktop: " + ex.Message); }
            }
            foreach (IntPtr w in _everyDesktop.Where(w => !here.Contains(w)).ToList()) GiveDesktopBack(w);
        }

        private void GiveDesktopBack(IntPtr w)
        {
            _everyDesktop.Remove(w);
            if (!IsWindow(w)) return;
            try { DesktopService.Instance?.SetWindowOnEveryDesktop(w, false); }
            catch (Exception ex) { ShellLogger.Warning("Feature desktops: giving a desktop back: " + ex.Message); }
        }

        private void GiveAllDesktopsBack()
        {
            foreach (IntPtr w in _everyDesktop.ToList()) GiveDesktopBack(w);
        }
    }
}
