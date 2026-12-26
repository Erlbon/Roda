// Roda addition (new file, 25 Dec 2026, card 4256A). Licensed under the Apache License 2.0, like the rest of this tree.
// The searches kept in Find files, one line each in the Files menu. Find files (Spoke-Aliquid) writes the file and knows
// what a search holds; Roda only needs the names, so it changes those and leaves the rest of each entry as it is.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Roda.Common.Helpers;

namespace Roda.Common
{
    public static class KeptSearches
    {
        private static readonly JsonSerializerOptions Indented = new JsonSerializerOptions { WriteIndented = true };

        public static string FilePath => Path.Combine(RodaPaths.DataFolder, "kept-searches.json");

        /// <summary>In the order they were kept; none when there is no file yet.</summary>
        public static List<string> Names(string file) => Read(file).Select(NameOf).ToList();

        public static void Rename(string file, string name, string to) => Change(file, name, (all, at) => all[at]["name"] = to);

        public static void Remove(string file, string name) => Change(file, name, (all, at) => all.RemoveAt(at));

        private static void Change(string file, string name, Action<JsonArray, int> change)
        {
            JsonArray all = Read(file);
            int at = all.Select(NameOf).ToList().IndexOf(name);
            if (at < 0) return;   // gone since the menu was opened
            change(all, at);
            AtomicFile.WriteAllText(file, all.ToJsonString(Indented));
        }

        private static string NameOf(JsonNode search) => (string)search["name"];

        private static JsonArray Read(string file) => File.Exists(file) ? JsonNode.Parse(File.ReadAllText(file)).AsArray() : new JsonArray();
    }
}
