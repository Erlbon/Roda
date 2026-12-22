// Roda addition (22 Dec 2026, card 3983A; idea from Vela's store list, MIT, no code copied). Licensed under the Apache
// License 2.0, like the rest of this tree.
// The games installed through the Epic Games Launcher and GOG Galaxy, read from the files each leaves on the PC: Epic's
// manifests folder and GOG's registry entries. Nothing is sent anywhere and neither launcher needs to be running to
// list them. The games show in the library as the shortcut games of Steam's list do (a name, a folder, a program).
// The file formats are written from what the launchers are known to leave; no Epic or GOG game was on the PC they were
// built on, so a field that differs in practice shows up as a missing game.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Microsoft.Win32;

namespace Roda.FeatureDesktops.Games
{
    public static class StoreLibraries
    {
        public static string EpicManifests => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "Epic", "EpicGamesLauncher", "Data", "Manifests");

        /// <summary>The installed games in Epic's manifests folder; empty when there is none.</summary>
        public static List<SteamGame> ReadEpic(string folder)
        {
            var games = new List<SteamGame>();
            if (!Directory.Exists(folder)) return games;
            foreach (string file in Directory.EnumerateFiles(folder, "*.item"))
            {
                try { AddEpic(games, File.ReadAllText(file)); }
                catch (JsonException) { }   // a manifest being written, or not one of the games
            }
            return games;
        }

        /// <summary>One manifest's game, added unless it is an add-on, a tool or an install that did not finish.</summary>
        public static void AddEpic(List<SteamGame> games, string manifestJson)
        {
            using JsonDocument doc = JsonDocument.Parse(manifestJson);
            JsonElement m = doc.RootElement;
            string app = Str(m, "AppName"), main = Str(m, "MainGameAppName"), dir = Str(m, "InstallLocation"), name = Str(m, "DisplayName");
            if (app == "" || dir == "" || name == "" || Bool(m, "bIsIncompleteInstall")) return;
            if (main != "" && main != app) return;   // an add-on of another game
            if (m.TryGetProperty("AppCategories", out JsonElement cats) && cats.ValueKind == JsonValueKind.Array
                && !cats.EnumerateArray().Any(c => c.ValueKind == JsonValueKind.String && c.GetString() == "games")) return;
            string exe = Str(m, "LaunchExecutable");
            games.Add(new SteamGame
            {
                AppId = IdOf("epic:" + app),
                Name = name,
                Store = "Epic",
                IsShortcut = true,
                InstallPath = dir,
                LibraryPath = dir,
                Exe = exe == "" ? null : Path.Combine(dir, exe),
                SizeOnDisk = m.TryGetProperty("InstallSize", out JsonElement size) && size.ValueKind == JsonValueKind.Number ? size.GetInt64() : 0,
                LaunchLink = "com.epicgames.launcher://apps/" + Str(m, "CatalogNamespace") + "%3A" + Str(m, "CatalogItemId") + "%3A" + app + "?action=launch&silent=true",
            });
        }

        /// <summary>The games in GOG's registry entries (HKLM, Wow6432Node); empty when GOG has none.</summary>
        public static List<SteamGame> ReadGog()
        {
            var games = new List<SteamGame>();
            using RegistryKey root = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\GOG.com\Games");
            if (root == null) return games;
            foreach (string id in root.GetSubKeyNames())
            {
                using RegistryKey key = root.OpenSubKey(id);
                var values = key.GetValueNames().ToDictionary(n => n, n => key.GetValue(n)?.ToString() ?? "", StringComparer.OrdinalIgnoreCase);
                SteamGame g = GogGame(values);
                if (g != null) games.Add(g);
            }
            return games;
        }

        /// <summary>One GOG registry entry's game; null for an add-on (it names the game it depends on) or an entry with no program.</summary>
        public static SteamGame GogGame(IReadOnlyDictionary<string, string> v)
        {
            string Get(string name) => v.TryGetValue(name, out string s) ? s : "";
            if (Get("dependsOn") != "" || Get("gameName") == "" || Get("exe") == "" || Get("path") == "") return null;
            return new SteamGame
            {
                AppId = IdOf("gog:" + Get("gameID")),
                Name = Get("gameName"),
                Store = "GOG",
                IsShortcut = true,
                InstallPath = Get("path"),
                LibraryPath = Get("path"),
                Exe = Get("exe"),
                LaunchArgs = Get("launchParam"),
            };
        }

        /// <summary>A stable number for a game of another store: the library tells games apart by it (FNV-1a).</summary>
        public static uint IdOf(string key)
        {
            uint hash = 2166136261;
            foreach (char c in key) hash = (hash ^ c) * 16777619;
            return hash;
        }

        private static string Str(JsonElement e, string name) => e.TryGetProperty(name, out JsonElement v) && v.ValueKind == JsonValueKind.String ? v.GetString() : "";

        private static bool Bool(JsonElement e, string name) => e.TryGetProperty(name, out JsonElement v) && v.ValueKind == JsonValueKind.True;
    }
}
