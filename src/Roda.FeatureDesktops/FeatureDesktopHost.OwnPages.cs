// Roda addition (new file, 17 Dec 2026, cards 3680B-3689A). Licensed under the Apache License 2.0.
// The kinds with a page of their own, on the host's side: a Data room and a Hardware room (1967B) are one window each
// (DataRoomWindow, HardwareRoomWindow) that fills the room's screen and is laid out like a Web page room's window. It opens
// when the screen is such a room and Roda runs, closes when the screen stops being one, and is hidden while its monitor is
// away (1969B). Not in RodaPE.

#if !RODAPE
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using ManagedShell.Common.Logging;
using Roda.Common;

namespace Roda.FeatureDesktops
{
    public sealed partial class FeatureDesktopHost
    {
        private readonly Dictionary<FeatureDesktop, Window> _ownPages = new Dictionary<FeatureDesktop, Window>();

        private static bool HasOwnPage(FeatureDesktop d) => d?.Kind is FeatureKinds.Data or FeatureKinds.Hardware;

        /// <summary>Opens the window of every such room on a connected screen and closes the windows of rooms that are gone.</summary>
        private void SyncOwnPages()
        {
            List<FeatureDesktop> present = Present();
            foreach (FeatureDesktop d in _ownPages.Keys.ToList())
                if (!_set.Desktops.Contains(d) || !HasOwnPage(d)) CloseOwnPage(d);
            foreach (FeatureDesktop d in present.Where(HasOwnPage))
            {
                if (_ownPages.ContainsKey(d)) continue;
                try
                {
                    Window w = d.Kind == FeatureKinds.Data ? new DataRoomWindow(d, Save) : new HardwareRoomWindow(Settings.Instance);
                    _ownPages[d] = w;
                    w.Closed += (s, e) => { if (_ownPages.TryGetValue(d, out Window now) && now == w) _ownPages.Remove(d); ArrangeSoon(); };
                    new System.Windows.Interop.WindowInteropHelper(w).EnsureHandle();
                    PlaceOnScreen(w, d);
                    w.Show();
                    PlaceOnScreen(w, d);
                    ArrangeSoon();
                }
                catch (Exception ex)
                {
                    ShellLogger.Warning("Feature desktops: the " + d.Kind + " room: " + ex.Message);
                    _ownPages.Remove(d);
                }
            }
        }

        private void CloseOwnPage(FeatureDesktop d)
        {
            if (!_ownPages.Remove(d, out Window w)) return;
            try { w.Close(); } catch (Exception ex) { ShellLogger.Warning("Feature desktops: closing the " + d.Kind + " room: " + ex.Message); }
        }

        private void CloseAllOwnPages()
        {
            foreach (FeatureDesktop d in _ownPages.Keys.ToList()) CloseOwnPage(d);
        }

        private void OwnPageScreenGone(FeatureDesktop d)
        {
            if (_ownPages.TryGetValue(d, out Window w)) w.Hide();   // Windows would move it to another screen
        }

        private void OwnPageScreenBack(FeatureDesktop d)
        {
            if (!_ownPages.TryGetValue(d, out Window w)) return;
            PlaceOnScreen(w, d);
            w.Show();
        }

        /// <summary>The room's own page that are on this room's screen, for the layout.</summary>
        private IEnumerable<IntPtr> OwnPageHandles(FeatureDesktop d) =>
            _ownPages.TryGetValue(d, out Window w) && w.IsVisible ? new[] { new System.Windows.Interop.WindowInteropHelper(w).Handle } : Array.Empty<IntPtr>();
    }
}
#endif
