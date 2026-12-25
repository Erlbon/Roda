// Roda addition (new file, 7 Dec 2026, 1969B, 2152B, 2155A, 2163A). Licensed under the Apache License 2.0.
// The media desktop and Windows' media controls: the playing title on the bar of the screen whose player it is (and on
// no other screen), one player sounding at a time on the media screen (2155A), and the media screen's players paused
// when that screen is unplugged (1969B). Players elsewhere are left alone.

using System;
using System.Collections.Generic;
using System.Linq;
using ManagedShell.Common.Logging;
using Roda.Common;

namespace Roda.FeatureDesktops
{
    public sealed partial class FeatureDesktopHost
    {
        private MediaSessions _media;
        private readonly Dictionary<string, bool> _wasPlaying = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        private bool _mediaSeen;   // the first read only records what plays: nothing has just started

        /// <summary>Starts reading Windows' media controls while a media desktop is set up; stops when none is.</summary>
        private void MediaWhenNeeded(bool mediaSetUp)
        {
            if (mediaSetUp && _media == null)
            {
                _media = new MediaSessions();
                _media.Changed += list => _dispatcher.BeginInvoke(new Action(() => OnMedia(list)));
            }
            else if (!mediaSetUp && _media != null)
                StopMedia();
        }

        private void StopMedia()
        {
            _media?.Dispose();
            _media = null;
            _wasPlaying.Clear();
            _mediaSeen = false;
        }

        /// <summary>The program paths of the kind's windows on a desktop's screen, minimised ones included (a
        /// minimised window still belongs to the screen it was on).</summary>
        private List<string> PathsOn(FeatureDesktop d) =>
            WindowsOfDesktopAnywhere(d)
                .Where(w => string.Equals(MonitorIdOf(Native.ScreenOf(w).Device), d.MonitorId, StringComparison.OrdinalIgnoreCase))
                .Select(w => Native.ProgramPath(w, out _)).Where(p => p != null).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        private bool BelongsTo(MediaSession s, List<string> paths) => paths.Any(p => OnePlayer.Belongs(s.AppId, p, _programs));

        private void OnMedia(IReadOnlyList<MediaSession> sessions)
        {
            if (_media == null) return;
            try
            {
                List<FeatureDesktop> media = Present().Where(d => string.Equals(d.Kind, FeatureKinds.Media, StringComparison.OrdinalIgnoreCase)).ToList();
                var paths = media.ToDictionary(d => d, PathsOn);
                List<string> all = paths.Values.SelectMany(p => p).ToList();

                // 2155A: one player sounding on the media screen; the one that just started wins. "Started" means
                // playing on the media screen now and not before: a new player is often heard before its window is
                // moved there (live test, 7 Dec 2026), and then its arrival on the screen is the start.
                var facts = sessions.Select(s => new PlayerFacts { SourceAppId = s.AppId, Playing = s.Playing, OnMediaScreen = BelongsTo(s, all) }).ToList();
                PlayerFacts started = !_mediaSeen ? null
                    : facts.FirstOrDefault(f => f.Playing && f.OnMediaScreen && !(_wasPlaying.TryGetValue(f.SourceAppId ?? "", out bool was) && was));
                foreach (PlayerFacts p in OnePlayer.ToPause(started, facts))
                    _media.Send(p.SourceAppId, MediaCommand.Pause);
                if (started != null) PlayerToLarge(started.SourceAppId, media);
                _mediaSeen = true;
                _wasPlaying.Clear();
                foreach (PlayerFacts f in facts) if (f.SourceAppId != null) _wasPlaying[f.SourceAppId] = f.Playing && f.OnMediaScreen;

                ShowPlaying(sessions, paths);
            }
            catch (Exception ex) { ShellLogger.Warning("Feature desktops: media: " + ex.Message); }
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

        /// <summary>2163A: the player that just started takes the large place (and the front in Front), so the one
        /// heard is the one seen and runs at full speed; the paused ones go to the strip. Focus is not taken, and a
        /// minimised player stays minimised.</summary>
        private void PlayerToLarge(string appId, List<FeatureDesktop> media)
        {
            foreach (FeatureDesktop d in media)
            {
                IntPtr w = WindowsOfDesktopAnywhere(d).FirstOrDefault(x => !Native.IsIconic(x)
                    && string.Equals(MonitorIdOf(Native.ScreenOf(x).Device), d.MonitorId, StringComparison.OrdinalIgnoreCase)
                    && OnePlayer.Belongs(appId, Native.ProgramPath(x, out _), _programs));
                if (w == IntPtr.Zero) continue;
                ToLarge(d, w);
                if (d.Layout == FeatureLayout.Front)
                    SetWindowPos(w, IntPtr.Zero /* HWND_TOP */, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010 /* NOSIZE NOMOVE NOACTIVATE */);
                ArrangeSoon();
                return;
            }
        }

        /// <summary>Each media bar shows the player of its own screen: the one playing, else one paused.</summary>
        private void ShowPlaying(IReadOnlyList<MediaSession> sessions, Dictionary<FeatureDesktop, List<string>> paths)
        {
            foreach (FeatureBar bar in _bars)
            {
                if (!paths.TryGetValue(bar.Desktop, out List<string> here)) continue;
                MediaSession s = sessions.FirstOrDefault(x => x.Playing && BelongsTo(x, here))
                                 ?? sessions.FirstOrDefault(x => x.Paused && BelongsTo(x, here));
                bar.SetPlaying(s == null || string.IsNullOrEmpty(s.Title) ? null : s.Text, s != null && s.Playing);
            }
        }

        /// <summary>Called after the bars are rebuilt or the windows moved: the titles follow at once.</summary>
        private void RefreshPlaying()
        {
            if (_media == null) return;
            List<FeatureDesktop> media = Present().Where(d => string.Equals(d.Kind, FeatureKinds.Media, StringComparison.OrdinalIgnoreCase)).ToList();
            ShowPlaying(_media.Snapshot, media.ToDictionary(d => d, PathsOn));
        }

        /// <summary>1969B: pauses the players of a feature desktop's programs (its screen was unplugged).</summary>
        private void PausePlayersOf(IEnumerable<IntPtr> windows)
        {
            if (_media == null) return;
            List<string> paths = windows.Select(w => Native.ProgramPath(w, out _)).Where(p => p != null).ToList();
            foreach (MediaSession s in _media.Snapshot.Where(s => s.Playing && BelongsTo(s, paths)))
                _media.Send(s.AppId, MediaCommand.Pause);
        }
    }
}
