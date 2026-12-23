// Roda addition (22 Dec 2026; the file it keeps since 16 Dec 2026). Licensed under the Apache License 2.0.
// What the person chose for the console games, in one JSON file in the Roda folder (2770A). Roda alone writes it;
// Spoke-Otium reads it. Never in RodaPE.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Roda.FeatureDesktops.Games
{
    public sealed class ConsoleLibrary
    {
        /// <summary>The folders searched for games (2801A: asked once, more can be added).</summary>
        [JsonPropertyName("folders")] public List<string> Folders { get; set; } = new List<string>();

        /// <summary>The console the person named for a file Otium could not tell: path to console id.</summary>
        [JsonPropertyName("named")] public Dictionary<string, string> Named { get; set; } = new Dictionary<string, string>();

        /// <summary>Emulators the person pointed at, where they were not found: emulator id to its program.</summary>
        [JsonPropertyName("emulators")] public Dictionary<string, string> Emulators { get; set; } = new Dictionary<string, string>();

        /// <summary>The consoles' own system files the person pointed at, kept in the Roda folder (2804A).</summary>
        [JsonPropertyName("systemFiles")] public List<string> SystemFiles { get; set; } = new List<string>();

        /// <summary>The answer about fetching covers: null not asked yet, true yes, false no (E1: fetched on a yes).</summary>
        [JsonPropertyName("covers")] public bool? Covers { get; set; }

        /// <summary>When each game was last started from Roda.</summary>
        [JsonPropertyName("lastPlayed")] public Dictionary<string, DateTime> LastPlayed { get; set; } = new Dictionary<string, DateTime>();

        /// <summary>The program the person chose to start a DOS game (3671A): its folder to the program.</summary>
        [JsonPropertyName("dosPrograms")] public Dictionary<string, string> DosPrograms { get; set; } = new Dictionary<string, string>();

        /// <summary>The DOS games the person switched to MT-32 music (3672A), by folder or floppy image.</summary>
        [JsonPropertyName("dosMt32")] public HashSet<string> DosMt32 { get; set; } = new HashSet<string>();

        /// <summary>The person's own names for a game's music and sounds (4224A): the game's folder, then the sound's id.</summary>
        [JsonPropertyName("soundNames")] public Dictionary<string, Dictionary<string, string>> SoundNames { get; set; } = new Dictionary<string, Dictionary<string, string>>();

        /// <summary>The tracks the person took the tick off (4226A), by the game's folder.</summary>
        [JsonPropertyName("soundsSkipped")] public Dictionary<string, HashSet<string>> SoundsSkipped { get; set; } = new Dictionary<string, HashSet<string>>();

        private static readonly JsonSerializerOptions Json = new JsonSerializerOptions { WriteIndented = true };

        /// <summary>The library in this file; an empty one when the file is missing.</summary>
        public static ConsoleLibrary Load(string file)
        {
            var library = File.Exists(file) ? JsonSerializer.Deserialize<ConsoleLibrary>(File.ReadAllText(file), Json) : new ConsoleLibrary();
            // paths on Windows are the same in any case
            library.Named = new Dictionary<string, string>(library.Named, StringComparer.OrdinalIgnoreCase);
            library.Emulators = new Dictionary<string, string>(library.Emulators, StringComparer.OrdinalIgnoreCase);
            library.LastPlayed = new Dictionary<string, DateTime>(library.LastPlayed, StringComparer.OrdinalIgnoreCase);
            library.DosPrograms = new Dictionary<string, string>(library.DosPrograms, StringComparer.OrdinalIgnoreCase);
            library.SoundNames = new Dictionary<string, Dictionary<string, string>>(library.SoundNames, StringComparer.OrdinalIgnoreCase);
            library.SoundsSkipped = new Dictionary<string, HashSet<string>>(library.SoundsSkipped, StringComparer.OrdinalIgnoreCase);
            library.DosMt32 = new HashSet<string>(library.DosMt32, StringComparer.OrdinalIgnoreCase);
            return library;
        }

        /// <summary>Writes the library, by way of a second file, so a crash never leaves half a file.</summary>
        public void Save(string file)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            string temporary = file + ".new";
            File.WriteAllText(temporary, JsonSerializer.Serialize(this, Json));
            File.Move(temporary, file, true);
        }

        /// <summary>Adds a folder unless it, or a folder it is in, is there already; folders inside it are dropped.</summary>
        public bool AddFolder(string folder)
        {
            string full = Normalise(folder);
            if (Folders.Any(f => IsInside(full, Normalise(f)))) return false;
            Folders.RemoveAll(f => IsInside(Normalise(f), full));
            Folders.Add(full);
            return true;
        }

        private static string Normalise(string folder) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));

        private static bool IsInside(string path, string folder) =>
            string.Equals(path, folder, StringComparison.OrdinalIgnoreCase)
            || path.StartsWith(Path.EndsInDirectorySeparator(folder) ? folder : folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }
}
#endif
