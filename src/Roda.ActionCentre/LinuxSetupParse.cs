// Roda addition (26 Dec 2026): what "Set up Linux programs" would download, read from Microsoft's own lists. Pure (the tests use it).
// Sources, checked with gh api on 26 Dec 2026: microsoft/WSL, src/windows/common/Distribution.cpp names
// https://raw.githubusercontent.com/microsoft/WSL/master/distributions/DistributionInfo.json as the list "wsl --install" reads; its
// "ModernDistributions" hold, per flavour, entries with Name, Default and Amd64Url / Arm64Url, each with Url. WSL itself is the
// x64 or arm64 .msi among the assets of the latest release at https://api.github.com/repos/microsoft/WSL/releases/latest.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Roda.ActionCentre
{
    public static class LinuxSetupParse
    {
        public const string DistributionListUrl = "https://raw.githubusercontent.com/microsoft/WSL/master/distributions/DistributionInfo.json";
        public const string WslReleaseUrl = "https://api.github.com/repos/microsoft/WSL/releases/latest";

        /// <summary>The system that is set up. Never a name read from the list: it goes on a command line with administrator rights.</summary>
        public const string Distribution = "Ubuntu";

        /// <summary>The address of the file "wsl --install -d Ubuntu" downloads, or null.</summary>
        public static string FileUrl(string json, bool arm64)
        {
            try
            {
                using JsonDocument doc = JsonDocument.Parse(json);
                if (!doc.RootElement.GetProperty("ModernDistributions").TryGetProperty(Distribution, out JsonElement entries)) return null;
                foreach (JsonElement e in entries.EnumerateArray())
                {
                    if (e.GetProperty("Name").GetString() != Distribution) continue;
                    return e.GetProperty(arm64 ? "Arm64Url" : "Amd64Url").GetProperty("Url").GetString();
                }
            }
            catch (Exception ex) when (ex is JsonException || ex is KeyNotFoundException || ex is InvalidOperationException) { }
            return null;
        }

        /// <summary>The size of the .msi that carries WSL, from the latest release's assets; null when there is none.</summary>
        public static long? WslMsiBytes(string releaseJson, bool arm64)
        {
            try
            {
                using JsonDocument doc = JsonDocument.Parse(releaseJson);
                string ending = arm64 ? "arm64.msi" : "x64.msi";
                foreach (JsonElement asset in doc.RootElement.GetProperty("assets").EnumerateArray())
                    if (asset.GetProperty("name").GetString().EndsWith(ending, StringComparison.OrdinalIgnoreCase)) return asset.GetProperty("size").GetInt64();
            }
            catch (Exception ex) when (ex is JsonException || ex is KeyNotFoundException || ex is InvalidOperationException) { }
            return null;
        }
    }
}
