// Roda addition (new file, 7 Dec 2026, 2150B). Licensed under the Apache License 2.0.
// The ready-made Media list, still the one the Media kind uses. The client profiles (Roda.Ai.ClientProfile) have a kind
// "media", but each entry here has not been moved onto a profile file yet. First draft of the fixed list: media-list-draft.md, outside the repo (the owner: "it will only be
// a first draft"). Site apps (1962A) are known by the address they were made from (Roda.Common.SiteApps).

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Roda.Common;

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

        /// <summary>The addresses a site app of this program can have been made from (SiteApps): the web app manifest's id,
        /// else its start address, else the page it was installed from.</summary>
        public IReadOnlyList<string> Sites { get; init; } = Array.Empty<string>();

        public bool Matches(string programPath, string appId)
        {
            string file = string.IsNullOrEmpty(programPath) ? null : Path.GetFileName(programPath);
            if (file != null && Files.Any(f => f.Equals(file, StringComparison.OrdinalIgnoreCase))) return true;
            if (SiteApps.Matches(appId, Sites)) return true;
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
            // streaming sites as site apps (1962A); the addresses are each site's web app manifest read on 26 Dec 2026
            new KindProgram(FeatureKinds.Media, "YouTube") { Sites = new[] { "https://www.youtube.com/?feature=ytca" } },   // manifest: no id, start_url "/?feature=ytca"
            new KindProgram(FeatureKinds.Media, "NRK TV") { Sites = new[] { "https://tv.nrk.no/?utm_source=web_app_manifest" } },   // manifest: no id, start_url "/?utm_source=web_app_manifest"
            // no manifest found on the page: the browser then takes the page it was installed from. Assumed: the front page and the page after sign-in (not read from any installed copy)
            new KindProgram(FeatureKinds.Media, "Netflix") { Sites = new[] { "https://www.netflix.com/", "https://www.netflix.com/browse" } },
        };

        /// <summary>The programs of every kind that has a list today.</summary>
        public static IEnumerable<IFeatureProgram> All => Media;
    }

    /// <summary>
    /// The room a program's icon belongs to (3700A): the one chosen in the tray list, else the one Roda starts it in
    /// (4322A, the owner 25 Dec 2026). A program on the list is known by its own file, whatever folder that is in: a
    /// Store app gets a new folder with each update, and the choice made for it has to last.
    /// </summary>
    public static class IconRooms
    {
        /// <summary>The programs whose icon starts in a room; every other icon starts in the main tray. A program the rooms
        /// know already is taken from their lists; a file is named here only where the icon comes from another one.</summary>
        private static readonly IReadOnlyList<IFeatureProgram> StartInRoom = new List<IFeatureProgram>
        {
            new KindProgram(FeatureKinds.Games, "Steam", "steam.exe"),
            new KindProgram(FeatureKinds.Games, "Epic Games Launcher", "EpicGamesLauncher.exe"),
            new KindProgram(FeatureKinds.Games, "GOG Galaxy", "GalaxyClient.exe"),
            KindPrograms.Media.First(p => p.Name == "AIMP"),
            KindPrograms.Media.First(p => p.Name == "Spotify"),
#if !RODAPE
            new AiProgram("claude-app"),
            new AiProgram("chatgpt"),
            new AiProgram("copilot", "copilotapp.exe"),
            new AiProgram("gemini", "GeminiAppLauncher.exe"),
            new AiProgram("ollama"),
            new AiProgram("cursor"),
#endif
        };

        /// <param name="choices">Settings.TrayRoomIcons.</param>
        /// <param name="key">The icon's key (TrayRailIcons.KeyOf).</param>
        /// <param name="trayList">Whether there is a tray list now. Without one an icon Roda put in a room would be nowhere
        /// while that room is closed, so only the user's own choices count.</param>
        /// <returns>The room's kind; null or empty for the main tray.</returns>
        public static string RoomOf(string choices, string key, bool trayList)
        {
            IFeatureProgram listed = Listed(key);
            return TrayRoomIcons.RoomOf(choices, key, k => listed?.Matches(k, null) == true) ?? (trayList ? listed?.Kind : null);
        }

        /// <summary>The choices with this icon given a room, or (room empty) the main tray.</summary>
        public static string With(string choices, string key, string room)
        {
            IFeatureProgram listed = Listed(key);
            return TrayRoomIcons.With(choices, key, room, k => listed?.Matches(k, null) == true);
        }

        private static IFeatureProgram Listed(string key) => StartInRoom.FirstOrDefault(p => p.Matches(key, null));
    }
}
