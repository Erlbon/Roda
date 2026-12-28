// Roda addition (new file, 9 Dec 2026). Licensed under the Apache License 2.0.
// Screen grabs in the status panel (the owner, 9 Dec 2026, in chat: "should the screengrabs post to the side panel when the
// panel is open instead of shown as toasts?"; answers: only while the panel is pinned open on the grab's screen, the
// last 3 kept, newest on top, in a block of their own above the alerts). Otherwise the screen grabber's corner picture
// (2218B) shows as before. The panel knows nothing of the grabber: Roda.MenuBarExtensions hands it a PanelGrab.

using System;
using System.Collections.Generic;
using System.Drawing;

namespace Roda.ActionCentre
{
    /// <summary>One screen grab shown in the status panel.</summary>
    public sealed class PanelGrab
    {
        /// <summary>A small frozen picture of the grab, for the thumbnail.</summary>
        public System.Windows.Media.ImageSource Thumb { get; set; }

        /// <summary>The program or window the grab was taken of (the file name's last part, 924).</summary>
        public string Name { get; set; } = "";

        public DateTime Taken { get; set; } = DateTime.Now;

        /// <summary>Opens the screen grabber's Save As box (923) for this grab.</summary>
        public Action Save { get; set; }

        /// <summary>Opens Save As pre-selected to the given format ("jpg", "png" or "webp").</summary>
        public Action<string> SaveAs { get; set; }

        /// <summary>Reads the text in this grab and copies it (the text extractor); null in the build without a text reader.</summary>
        public Action CopyText { get; set; }

        /// <summary>Copies the uncompressed (lossless) picture to the clipboard.</summary>
        public Action CopyUncompressed { get; set; }

        /// <summary>Called once when the entry leaves the panel (x, Clear, pushed out by a newer grab, Roda ends): the
        /// grabber frees its copy of the picture.</summary>
        public Action Released { get; set; }

        private bool _released;

        /// <summary>Calls Released the first time only.</summary>
        public void Release()
        {
            if (_released) return;
            _released = true;
            try { Released?.Invoke(); } catch (Exception) { }
        }
    }

    /// <summary>The rules for screen grabs in the status panel, kept apart from the window so they can be tested.</summary>
    public static class PanelGrabRules
    {
        /// <summary>How many grabs the panel keeps (the owner, 9 Dec 2026: the last 3).</summary>
        public const int Keep = 3;

        /// <summary>
        /// A grab goes into the panel only while the panel is open and pinned, on the screen the grab was taken on, with
        /// no fullscreen program in front there. In every other case the corner picture shows, as before.
        /// </summary>
        /// <param name="panelBounds">The open panel, in device pixels.</param>
        /// <param name="grabScreen">The bounds of the screen the grab was taken on (the mouse's screen), device pixels.</param>
        public static bool GoesToPanel(bool shown, bool pinned, bool fullscreenOnPanelScreen, Rectangle panelBounds, Rectangle grabScreen) =>
            shown && pinned && !fullscreenOnPanelScreen && !panelBounds.IsEmpty && panelBounds.IntersectsWith(grabScreen);

        /// <summary>
        /// Puts a new grab on top of the list and returns the ones pushed out beyond <paramref name="keep"/> (oldest
        /// last), which the caller releases.
        /// </summary>
        public static List<T> AddNewest<T>(IList<T> list, T item, int keep = Keep)
        {
            if (list == null) throw new ArgumentNullException(nameof(list));
            list.Insert(0, item);
            var dropped = new List<T>();
            int max = Math.Max(1, keep);
            while (list.Count > max)
            {
                dropped.Add(list[list.Count - 1]);
                list.RemoveAt(list.Count - 1);
            }
            return dropped;
        }

        /// <summary>The line under the name: the time it was taken, and the day too when it was not today.</summary>
        public static string WhenText(DateTime taken, DateTime now) =>
            taken.Date == now.Date ? taken.ToString("HH:mm") : taken.ToString("d MMM HH:mm", System.Globalization.CultureInfo.InvariantCulture);
    }
}
