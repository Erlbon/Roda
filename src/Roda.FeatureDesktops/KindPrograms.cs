// Roda addition (new file, 7 Dec 2026, 2150B). Licensed under the Apache License 2.0.
// A kind's list of programs is its client profiles (Roda.Ai.ClientProfile, 1988A): one small file each in AiClients,
// shipped beside Roda.exe and the person's own in their profiles folder. The Media list was first a fixed list in this
// file (2150B, "it will only be a first draft"). Site apps (1962A) are known by the address they were made from
// (Roda.Common.SiteApps).

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ManagedShell.Common.Logging;
using Roda.Ai;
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

    /// <summary>
    /// A kind's list: the client profiles of that kind (1988A), read live, so a profile file added or changed counts at
    /// once. Media and AI (which also holds the Code room's tools, 4324A) use it. A tool that runs in a terminal is not on
    /// it: its window is found from its session.
    /// </summary>
    public sealed class ProfilePrograms : IFeatureProgram
    {
        private readonly Func<ProfileStore> _store;
        private static ProfileStore _logged;

        /// <param name="store">The profiles; the running Roda's by default.</param>
        public ProfilePrograms(string kind, Func<ProfileStore> store = null)
        {
            Kind = kind;
            _store = store ?? (() => AiHub.Profiles);
        }

        public string Kind { get; }

        public bool Matches(string programPath, string appId)
        {
            try
            {
                ClientProfile p = Store().ForWindow(programPath, appId, Kind);
                return p != null && !p.Windows.Terminal;
            }
            catch (Exception ex) { ShellLogger.Warning("Feature desktops: " + Kind + " profiles: " + ex.Message); return false; }
        }

        /// <summary>True when this app id is of the same program as the file (one profile), not of another program on the list.</summary>
        public bool SameProgram(string programPath, string appId) =>
            Store().ForWindow(programPath, null, Kind)?.Matches(null, appId) == true;

        /// <summary>The kind's programs as a list for the wallpaper and the installed programs (2302A).</summary>
        public IReadOnlyList<KindProgram> List() =>
            Store().Profiles.Where(p => !p.Windows.Terminal && string.Equals(p.Kind ?? "ai", Kind, StringComparison.OrdinalIgnoreCase))
                .Select(p => new KindProgram(Kind, p.Name, p.Windows.Programs.ToArray()) { AppIds = p.Windows.AppIds.ToArray(), Sites = p.Windows.Sites.ToArray() })
                .ToList();

        /// <summary>A file that could not be read is skipped, and said once in the log (the others work).</summary>
        private ProfileStore Store()
        {
            ProfileStore store = _store();
            if (!ReferenceEquals(store, _logged))
            {
                _logged = store;
                foreach (string problem in store.Problems) ShellLogger.Warning("Feature desktops: profile not read: " + problem);
            }
            return store;
        }
    }

    /// <summary>One program of a list, by its profile's id, with the files its tray icon comes from when the profile, which is
    /// about windows, does not name them (4322A).</summary>
    internal sealed class ProfileProgram : IFeatureProgram
    {
        private readonly string _id;
        private readonly string[] _iconFiles;

        public ProfileProgram(string kind, string id, params string[] iconFiles)
        {
            Kind = kind;
            _id = id;
            _iconFiles = iconFiles;
        }

        public string Kind { get; }

        public bool Matches(string programPath, string appId) =>
            _iconFiles.Contains(System.IO.Path.GetFileName(programPath), StringComparer.OrdinalIgnoreCase)
            || AiHub.Profiles.Find(_id)?.Matches(programPath, appId) == true;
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
            new ProfileProgram(FeatureKinds.Media, "media-aimp"),
            new ProfileProgram(FeatureKinds.Media, "media-spotify"),
#if !RODAPE
            new ProfileProgram(FeatureKinds.Ai, "claude-app"),
            new ProfileProgram(FeatureKinds.Ai, "chatgpt"),
            new ProfileProgram(FeatureKinds.Ai, "copilot", "copilotapp.exe"),
            new ProfileProgram(FeatureKinds.Ai, "gemini", "GeminiAppLauncher.exe"),
            new ProfileProgram(FeatureKinds.Ai, "ollama"),
            new ProfileProgram(FeatureKinds.Ai, "cursor"),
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
