// Roda addition (16 Dec 2026, decision 3110B). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using Roda.Places;

namespace Roda.Common.Garrio
{
    /// <summary>Where the engine is and how it is started. The engine's libpurple DLLs are not packaged yet, so until
    /// they are, a developer names the program and the variables it needs in garrio-dev.json in Roda's data folder:
    /// { "exe": "...", "pipe": "Garrio.test", "env": { "PATH": "...", "PURPLE_PLUGIN_PATH": "..." } }. Without the file
    /// the engine is the Spoke's own: Spokes\Garrio\garrio-host.exe in the Roda folder.</summary>
    public sealed class GarrioOptions
    {
        public const string DevFileName = "garrio-dev.json";

        public string ExePath { get; init; }
        public string PipeName { get; init; } = DefaultPipeName;
        /// <summary>Set on the engine's process besides GARRIO_PIPE (which is always PipeName). Values may use the
        /// placeholder %PATH% to extend the inherited PATH.</summary>
        public IReadOnlyDictionary<string, string> Environment { get; init; } = new Dictionary<string, string>();
        /// <summary>The history key and account secrets Roda sends the engine (3111B, 3112B).</summary>
        public GarrioSecrets Secrets { get; init; } = new GarrioSecrets();
        /// <summary>How long to look for the pipe of an engine that another program started.</summary>
        public TimeSpan StartTimeout { get; init; } = TimeSpan.FromSeconds(20);

        /// <summary>Roda's own pipes are named Name.SessionId; this one follows (the name is not decided by the owner yet,
        /// so it is this one constant).</summary>
        public static string DefaultPipeName => "Garrio." + Process.GetCurrentProcess().SessionId;

        public static string SpokeExePath => Path.Combine(RodaFolder.Spokes, "Garrio", "garrio-host.exe");

        /// <summary>The options for this PC: the developer file when it exists, else the Spoke's own place.</summary>
        public static GarrioOptions Load(string dataFolder = null)
        {
            string file = Path.Combine(dataFolder ?? RodaPaths.DataFolder, DevFileName);
            if (File.Exists(file))
            {
                try { return Parse(File.ReadAllText(file)); }
                catch (Exception e) when (e is JsonException || e is IOException || e is UnauthorizedAccessException)
                {
                    ManagedShell.Common.Logging.ShellLogger.Warning($"Garrio: {DevFileName} could not be read, the Spoke's own engine is used: {e.Message}");
                }
            }
            return new GarrioOptions { ExePath = SpokeExePath };
        }

        public static GarrioOptions Parse(string json)
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            var env = new Dictionary<string, string>();
            if (root.TryGetProperty("env", out var vars))
            {
                foreach (var v in vars.EnumerateObject())
                {
                    string value = v.Value.GetString() ?? "";
                    env[v.Name] = value.Replace("%PATH%", System.Environment.GetEnvironmentVariable("PATH") ?? "");
                }
            }
            return new GarrioOptions
            {
                ExePath = root.TryGetProperty("exe", out var exe) ? exe.GetString() : SpokeExePath,
                PipeName = root.TryGetProperty("pipe", out var pipe) ? pipe.GetString() : DefaultPipeName,
                Environment = env
            };
        }
    }
}
