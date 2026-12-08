// Roda addition (new file, 7 Dec 2026, 1977A, 1985C). Licensed under the Apache License 2.0.
// The one place the running Roda keeps the client profiles and the AI sessions, so the menu bar, the action centre
// and the settings page all see the same. Touched on Roda's window thread only.

using System;
using System.IO;

namespace Roda.Ai
{
    public static class AiHub
    {
        /// <summary>%LOCALAPPDATA%\Roda\AiClients: the user's own profiles (made when first needed, not at start).</summary>
        public static string UserProfilesFolder =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Roda", ProfileStore.FolderName);

        /// <summary>AiClients beside Roda.exe: the profiles Roda ships.</summary>
        public static string ShippedProfilesFolder => Path.Combine(AppContext.BaseDirectory, ProfileStore.FolderName);

        private static ProfileStore _profiles;

        public static ProfileStore Profiles => _profiles ??= ProfileStore.Load(ShippedProfilesFolder, UserProfilesFolder);

        /// <summary>Reads the profiles again (after the user adds or changes one).</summary>
        public static ProfileStore ReloadProfiles() => _profiles = ProfileStore.Load(ShippedProfilesFolder, UserProfilesFolder);

        public static AiSessions Sessions { get; } = new AiSessions(id => Profiles.Find(id)?.Name);
    }
}
