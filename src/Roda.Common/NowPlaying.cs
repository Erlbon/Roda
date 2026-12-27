// Roda addition (new file, 25 Dec 2026, 1927A). Licensed under the Apache License 2.0.
// Which player is shown on which screen: the Now Playing item of the menu bar and the rail, and the media room's bar.
// The idea is MediaFlyout's (MIT); no code of it is used.

using System;
using System.Collections.Generic;
using System.Linq;
using Roda.Interop;

namespace Roda.Common
{
    /// <summary>A program's window, as far as finding the player behind it goes.</summary>
    public sealed record PlayerWindow(string AppId, string ProgramPath, string Title, string Screen, string Program);

    /// <summary>A player that plays or is paused, the screen it belongs to (device name) and what the player is called.</summary>
    public sealed record NowPlaying(MediaSession Media, string Screen, string Program)
    {
        public string Title => string.IsNullOrEmpty(Media.Title) ? Program : Media.Title;

        /// <summary>"Artist - Title", or the player's name when it gives no title.</summary>
        public string Text => string.IsNullOrEmpty(Media.Title) ? Program : Media.Text;

        /// <summary>The player to show on a screen, or null: the one playing, else the one shown last, else one that is
        /// paused. With <paramref name="stay"/> (its flyout is open) the one shown last comes before one that plays.</summary>
        public static NowPlaying On(IEnumerable<NowPlaying> players, string screen, string lastAppId = null, bool stay = false)
        {
            List<NowPlaying> here = players.Where(p => screen == null || p.Screen == screen).OrderByDescending(p => p.Media.Playing).ToList();
            NowPlaying last = here.Find(p => p.Media.AppId == lastAppId);
            return stay && last != null ? last : here.Find(p => p.Media.Playing) ?? last ?? here.FirstOrDefault();
        }

        /// <summary>Each player with its screen: its window's, or <paramref name="screenWithoutWindow"/>. Of several windows
        /// it is the one that has the title in its own, else the topmost (<paramref name="windows"/> has that one first).
        /// <paramref name="app"/> gives an app id's name and program, null where Windows knows none.</summary>
        public static List<NowPlaying> Place(IEnumerable<MediaSession> sessions, IReadOnlyList<PlayerWindow> windows, string screenWithoutWindow,
            Func<string, (string Name, string ProgramPath)> app)
        {
            var placed = new List<NowPlaying>();
            foreach (MediaSession s in sessions.Where(s => (s.Playing || s.Paused) && !string.IsNullOrEmpty(s.AppId)))
            {
                (string name, string path) = app(s.AppId);
                List<PlayerWindow> own = windows.Where(w => s.IsBehind(w.AppId, w.ProgramPath)
                    || path != null && path.Equals(w.ProgramPath, StringComparison.OrdinalIgnoreCase)).ToList();
                PlayerWindow titled = string.IsNullOrEmpty(s.Title) ? null : own.Find(w => w.Title.Contains(s.Title, StringComparison.OrdinalIgnoreCase));
                PlayerWindow window = titled ?? own.FirstOrDefault();
                placed.Add(new NowPlaying(s, window?.Screen ?? screenWithoutWindow, name ?? window?.Program ?? System.IO.Path.GetFileNameWithoutExtension(s.AppId)));
            }
            return placed;
        }

        /// <summary>The players now, by the windows now. A minimised window counts for the screen it comes back on, and one
        /// on another virtual desktop for its screen. No window: the media room's screen, else the main one.</summary>
        public static List<NowPlaying> Find(IReadOnlyList<MediaSession> sessions)
        {
            if (!sessions.Any(s => s.Playing || s.Paused)) return new List<NowPlaying>();
            List<PlayerWindow> windows = WindowInterop.FindTaskbarWindows(_ => true).Select(h =>
            {
                string path = WindowInterop.GetWindowProcessImagePath(h);
                string appId = ManagedShell.Common.Helpers.ShellHelper.GetAppUserModelIdPropertyForHandle(h);
                return new PlayerWindow(string.IsNullOrEmpty(appId) ? ProgramNames.AppIdOf(h, path) : appId, path, WindowInterop.GetWindowTitle(h),
                    System.Windows.Forms.Screen.FromHandle(h).DeviceName, ProgramNames.Resolve(h, path));
            }).ToList();
            return Place(sessions, windows, FeatureScreens.MediaScreen ?? System.Windows.Forms.Screen.PrimaryScreen.DeviceName, ProgramNames.OfAppId);
        }
    }
}
