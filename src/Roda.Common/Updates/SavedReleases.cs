// Roda addition (22 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree. GitHub's API lets an
// anonymous PC ask 60 times an hour, and one look asks about 17 repositories. What the API said about a release is kept on
// disk, so a look (also one after a restart) asks again only for a repository whose latest tag has changed.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using ManagedShell.Common.Logging;
using Roda.Common.Helpers;

namespace Roda.Common.Updates
{
    public sealed class SavedRelease
    {
        public GitHubRelease Release { get; init; }
        public DateTime Asked { get; init; }

        /// <summary>A release's files can be added or replaced under the same tag, so an answer holds for a day, and not at
        /// all when it was given within the release's first hour, while files may still have been uploading.</summary>
        public bool HoldsAt(DateTime now) => now - Asked < TimeSpan.FromDays(1) && Asked - Release.Published >= TimeSpan.FromHours(1);
    }

    /// <summary>The last release GitHub's API gave for each repository (releases-seen.json in Roda's data folder).</summary>
    public sealed class SavedReleases
    {

        private readonly string _path;
        private readonly object _lock = new object();
        private Dictionary<string, SavedRelease> _releases;

        public SavedReleases(string path) { _path = path; }

        public SavedRelease Get(string repository)
        {
            lock (_lock) return Read().TryGetValue(repository, out var saved) ? saved : null;
        }

        public void Set(string repository, GitHubRelease release, DateTime asked)
        {
            lock (_lock)
            {
                Read()[repository] = new SavedRelease { Release = release, Asked = asked };
                Save();
            }
        }

        public void Forget(string repository)
        {
            lock (_lock)
            {
                if (repository != null && Read().Remove(repository)) Save();
            }
        }

        private Dictionary<string, SavedRelease> Read()
        {
            if (_releases != null) return _releases;
            _releases = new Dictionary<string, SavedRelease>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (File.Exists(_path))
                {
                    foreach (var (repository, saved) in JsonSerializer.Deserialize<Dictionary<string, SavedRelease>>(File.ReadAllText(_path)))
                        if (saved?.Release?.Tag != null) _releases[repository] = saved;
                }
            }
            catch (Exception e) when (e is JsonException || e is IOException || e is UnauthorizedAccessException)
            {
                ShellLogger.Warning($"Releases: the saved answers could not be read, so GitHub is asked again: {e.Message}");
            }
            return _releases;
        }

        private void Save()
        {
            try { AtomicFile.WriteAllText(_path, JsonSerializer.Serialize(_releases)); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                ShellLogger.Warning($"Releases: the answers could not be saved: {e.Message}");
            }
        }
    }
}
