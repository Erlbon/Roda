// Roda addition (new file, 7 Dec 2026, 1977A, 1985C). Licensed under the Apache License 2.0.
// The one place the running Roda keeps the client profiles and the AI sessions, so the menu bar, the action centre
// and the settings page all see the same. Touched on Roda's window thread only.

using System;
using System.IO;
using System.Threading;

namespace Roda.Ai
{
    public static class AiHub
    {
        /// <summary>%LOCALAPPDATA%\Roda\AiClients: the user's own profiles (made when first needed, not at start).</summary>
        public static string UserProfilesFolder =>
            Roda.Places.RodaFolder.InLocalData(ProfileStore.FolderName);

        /// <summary>For an "Open the profiles folder" button: the folder, made and watched from now on.</summary>
        public static string ReadyUserProfilesFolder()
        {
            Directory.CreateDirectory(UserProfilesFolder);
            WatchProfiles();
            return UserProfilesFolder;
        }

        /// <summary>AiClients beside Roda.exe: the profiles Roda ships.</summary>
        public static string ShippedProfilesFolder => Path.Combine(AppContext.BaseDirectory, ProfileStore.FolderName);

        private static ProfileStore _profiles;

        public static ProfileStore Profiles
        {
            get
            {
                if (_profiles == null)
                {
                    _profiles = ProfileStore.Load(ShippedProfilesFolder, UserProfilesFolder);
                    WatchProfiles();
                }
                return _profiles;
            }
        }

        /// <summary>Handled in code with 3as (13 Dec 2026): the profiles are read again when a file in the user's
        /// profiles folder changes, on the thread that first read them (no "Read the profiles again" button).</summary>
        public static event Action ProfilesChanged;

        private static FileSystemWatcher _watcher;

        /// <summary>Watches the user's profiles folder once it exists (ReadyUserProfilesFolder makes it).</summary>
        public static void WatchProfiles()
        {
            if (_watcher != null || !Directory.Exists(UserProfilesFolder)) return;
            var thread = SynchronizationContext.Current;
            if (thread == null) return;
            _watcher = new FileSystemWatcher(UserProfilesFolder)
            {
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite,
                EnableRaisingEvents = true,
            };
            void Changed(object s, FileSystemEventArgs e) => thread.Post(_ =>
            {
                _profiles = ProfileStore.Load(ShippedProfilesFolder, UserProfilesFolder);
                ProfilesChanged?.Invoke();
            }, null);
            _watcher.Changed += Changed;
            _watcher.Created += Changed;
            _watcher.Deleted += Changed;
            _watcher.Renamed += (s, e) => Changed(s, e);
        }

        public static AiSessions Sessions { get; } = new AiSessions(id => Profiles.Find(id)?.Name);
    }
}
