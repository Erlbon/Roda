// Roda addition (new file, 17 Dec 2026, cards 3680B-3689A). Licensed under the Apache License 2.0.
// The Data kind on the host's side: a Data room is one window (DataRoomWindow) that fills the room's screen and is laid
// out like a Web page room's window. It opens when the screen is a Data room and Roda runs, closes when the screen
// stops being one, and is hidden while its monitor is away (1969B). Not in RodaPE.

#if !RODAPE
using System;
using System.Collections.Generic;
using System.Linq;
using ManagedShell.Common.Logging;

namespace Roda.FeatureDesktops
{
    public sealed partial class FeatureDesktopHost
    {
        private readonly Dictionary<FeatureDesktop, DataRoomWindow> _dataWindows = new Dictionary<FeatureDesktop, DataRoomWindow>();

        private static bool IsData(FeatureDesktop d) => d != null && string.Equals(d.Kind, FeatureKinds.Data, StringComparison.OrdinalIgnoreCase);

        /// <summary>Opens the window of every Data room on a connected screen and closes the windows of rooms that are gone.</summary>
        private void SyncDataRooms()
        {
            List<FeatureDesktop> present = Present();
            foreach (FeatureDesktop d in _dataWindows.Keys.ToList())
                if (!_set.Desktops.Contains(d) || !IsData(d)) CloseData(d);
            foreach (FeatureDesktop d in present.Where(IsData))
            {
                if (_dataWindows.ContainsKey(d)) continue;
                try
                {
                    var w = new DataRoomWindow(d, Save);
                    _dataWindows[d] = w;
                    w.Closed += (s, e) => { if (_dataWindows.TryGetValue(d, out DataRoomWindow now) && now == w) _dataWindows.Remove(d); ArrangeSoon(); };
                    new System.Windows.Interop.WindowInteropHelper(w).EnsureHandle();
                    PlaceOnScreen(w, d);
                    w.Show();
                    PlaceOnScreen(w, d);
                    ArrangeSoon();
                }
                catch (Exception ex)
                {
                    ShellLogger.Warning("Feature desktops: the Data room: " + ex.Message);
                    _dataWindows.Remove(d);
                }
            }
        }

        private void CloseData(FeatureDesktop d)
        {
            if (!_dataWindows.Remove(d, out DataRoomWindow w)) return;
            try { w.Close(); } catch (Exception ex) { ShellLogger.Warning("Feature desktops: closing the Data room: " + ex.Message); }
        }

        private void CloseAllData()
        {
            foreach (FeatureDesktop d in _dataWindows.Keys.ToList()) CloseData(d);
        }

        private void DataScreenGone(FeatureDesktop d)
        {
            if (_dataWindows.TryGetValue(d, out DataRoomWindow w)) w.Hide();   // Windows would move it to another screen
        }

        private void DataScreenBack(FeatureDesktop d)
        {
            if (!_dataWindows.TryGetValue(d, out DataRoomWindow w)) return;
            PlaceOnScreen(w, d);
            w.Show();
        }

        /// <summary>The Data room's window handles that are on this room's screen, for the layout.</summary>
        private IEnumerable<IntPtr> DataHandles(FeatureDesktop d) =>
            _dataWindows.TryGetValue(d, out DataRoomWindow w) && w.IsVisible ? new[] { w.Handle } : Array.Empty<IntPtr>();
    }
}
#endif
