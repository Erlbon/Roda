// Roda addition (new file, 7 Dec 2026, 1985C). Licensed under the Apache License 2.0.
// Reads the client profiles: first the ones Roda ships (AiClients beside Roda.exe), then the user's own
// (%LOCALAPPDATA%\Roda\AiClients). A user's profile with the same id replaces the shipped one, so anyone can add or
// change a client without touching Roda's folder.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Roda.Ai
{
    public sealed class ProfileStore
    {
        public const string FolderName = "AiClients";

        private readonly Dictionary<string, ClientProfile> _byId = new Dictionary<string, ClientProfile>(StringComparer.OrdinalIgnoreCase);
        private readonly List<string> _problems = new List<string>();

        public IReadOnlyList<ClientProfile> Profiles => _byId.Values.OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToList();

        /// <summary>Files that could not be read, with the reason (shown in Roda's log).</summary>
        public IReadOnlyList<string> Problems => _problems;

        public ClientProfile Find(string id) => id != null && _byId.TryGetValue(id, out var p) ? p : null;

        /// <summary>Reads every *.json in the folders, in order; a later folder's profile replaces an earlier one with
        /// the same id. Missing folders are skipped. Never throws.</summary>
        public static ProfileStore Load(params string[] folders)
        {
            var store = new ProfileStore();
            foreach (string folder in folders)
            {
                if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) continue;
                string[] files;
                try { files = Directory.GetFiles(folder, "*.json"); }
                catch (Exception ex) { store._problems.Add($"{folder}: {ex.Message}"); continue; }
                foreach (string file in files.OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
                {
                    try
                    {
                        var p = ClientProfile.Parse(File.ReadAllText(file));
                        p.SourcePath = file;
                        store._byId[p.Id] = p;
                    }
                    catch (Exception ex) when (ex is FormatException || ex is IOException || ex is UnauthorizedAccessException)
                    {
                        store._problems.Add($"{file}: {ex.Message}");
                    }
                }
            }
            return store;
        }

        /// <summary>The client a window belongs to, or null. With a kind, only the profiles of that kind count.</summary>
        public ClientProfile ForWindow(string programPath, string appId, string kind = null) =>
            _byId.Values.FirstOrDefault(p => (kind == null || string.Equals(p.Kind ?? "ai", kind, StringComparison.OrdinalIgnoreCase))
                && p.Matches(programPath, appId));
    }
}
