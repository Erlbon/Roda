// Roda addition (new file, 7 Dec 2026, 2150B). Licensed under the Apache License 2.0.
// The ready-made Media list, still the one the Media kind uses. The client profiles (Roda.Ai.ClientProfile) have a kind
// "media", but each entry here has not been moved onto a profile file yet. First draft of the fixed list: media-list-draft.md, outside the repo (the owner: "it will only be
// a first draft"). Site apps (1962A) need the window's app id and come with the profiles.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Roda.FeatureDesktops
{
    public sealed class KindProgram : IFeatureProgram
    {
        public KindProgram(string kind, string name, params string[] files)
        {
            Kind = kind;
            Name = name;
            Files = files;
        }

        public string Kind { get; }
        public string Name { get; }
        public IReadOnlyList<string> Files { get; }
        public IReadOnlyList<string> AppIds { get; init; } = Array.Empty<string>();

        public bool Matches(string programPath, string appId)
        {
            string file = string.IsNullOrEmpty(programPath) ? null : Path.GetFileName(programPath);
            if (file != null && Files.Any(f => f.Equals(file, StringComparison.OrdinalIgnoreCase))) return true;
            if (!string.IsNullOrEmpty(appId))
                foreach (string id in AppIds)
                    if (appId.Equals(id, StringComparison.OrdinalIgnoreCase)
                        || (!id.Contains('!') && appId.StartsWith(id + "!", StringComparison.OrdinalIgnoreCase)))
                        return true;
            return false;
        }

        public override string ToString() => Name;
    }

    public static class KindPrograms
    {
        public static readonly IReadOnlyList<KindProgram> Media = new List<KindProgram>
        {
            // music
            new KindProgram(FeatureKinds.Media, "Spotify", "Spotify.exe") { AppIds = new[] { "SpotifyAB.SpotifyMusic_zpdnekdrzrea0" } },
            new KindProgram(FeatureKinds.Media, "Apple Music", "AppleMusic.exe") { AppIds = new[] { "AppleInc.AppleMusicWin_nzyj5cx40ttqa" } },
            new KindProgram(FeatureKinds.Media, "Tidal", "TIDAL.exe"),
            new KindProgram(FeatureKinds.Media, "Deezer", "Deezer.exe"),
            new KindProgram(FeatureKinds.Media, "AIMP", "AIMP.exe"),
            new KindProgram(FeatureKinds.Media, "foobar2000", "foobar2000.exe"),
            new KindProgram(FeatureKinds.Media, "MusicBee", "MusicBee.exe"),
            new KindProgram(FeatureKinds.Media, "Aeri", "ytm-rs.exe"),
            // video and players
            new KindProgram(FeatureKinds.Media, "VLC", "vlc.exe"),
            new KindProgram(FeatureKinds.Media, "Media Player", "Microsoft.Media.Player.exe") { AppIds = new[] { "Microsoft.ZuneMusic_8wekyb3d8bbwe" } },
            new KindProgram(FeatureKinds.Media, "Windows Media Player Legacy", "wmplayer.exe"),
            new KindProgram(FeatureKinds.Media, "Films and TV", "Video.UI.exe") { AppIds = new[] { "Microsoft.ZuneVideo_8wekyb3d8bbwe" } },
            new KindProgram(FeatureKinds.Media, "MPC-HC", "mpc-hc64.exe", "mpc-hc.exe"),
            new KindProgram(FeatureKinds.Media, "MPC-BE", "mpc-be64.exe", "mpc-be.exe"),
            new KindProgram(FeatureKinds.Media, "mpv", "mpv.exe"),
            new KindProgram(FeatureKinds.Media, "PotPlayer", "PotPlayerMini64.exe", "PotPlayerMini.exe"),
            new KindProgram(FeatureKinds.Media, "Plex", "Plex.exe"),
            new KindProgram(FeatureKinds.Media, "Jellyfin Media Player", "JellyfinMediaPlayer.exe"),
            new KindProgram(FeatureKinds.Media, "Kodi", "kodi.exe"),
            new KindProgram(FeatureKinds.Media, "IPTV Smarters Pro", "IPTVSmartersPro.exe"),
            new KindProgram(FeatureKinds.Media, "IPTV Expert") { AppIds = new[] { "30317JulienVermet.IPTVExpertPlayer-Smart4K_fm5hvxqdz8pr8" } },
        };

        /// <summary>The programs of every kind that has a list today.</summary>
        public static IEnumerable<IFeatureProgram> All => Media;
    }
}
