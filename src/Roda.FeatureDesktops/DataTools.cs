// Roda addition (new file, 17 Dec 2026, card 3683A). Licensed under the Apache License 2.0.
// The command-line tools a Data room environment uses (Databricks CLI, Snowflake CLI, Azure CLI): finding them, their
// version, the official page for a missing one (nothing downloads), and the profile or connection an environment
// matches, so the Terminal button opens with the right one. Pure apart from Find and VersionOf, so it is tested without windows.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Roda.FeatureDesktops
{
    public sealed class DataTool
    {
        public string Name;
        public string Exe;
        public string DownloadPage;
    }

    public static class DataTools
    {
        public static readonly IReadOnlyList<DataTool> All = new[]
        {
            new DataTool { Name = "Databricks CLI", Exe = "databricks", DownloadPage = "https://docs.databricks.com/aws/en/dev-tools/cli/install" },
            new DataTool { Name = "Snowflake CLI", Exe = "snow", DownloadPage = "https://docs.snowflake.com/en/developer-guide/snowflake-cli/installation/installation" },
            new DataTool { Name = "Azure CLI", Exe = "az", DownloadPage = "https://learn.microsoft.com/cli/azure/install-azure-cli-windows" },
        };

        /// <summary>The program on the PATH, or null.</summary>
        public static string Find(string exe)
        {
            string[] extensions = { ".exe", ".cmd", ".bat" };
            return (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
                .SelectMany(dir => extensions.Select(ext => Path.Combine(dir.Trim(), exe + ext)))
                .FirstOrDefault(File.Exists);
        }

        /// <summary>The first line the program prints for --version, or null when it does not answer in time.</summary>
        public static string VersionOf(string path, int timeoutSeconds = 30)
        {
            bool script = path.EndsWith(".cmd", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".bat", StringComparison.OrdinalIgnoreCase);
            var info = new ProcessStartInfo(script ? Path.Combine(Environment.SystemDirectory, "cmd.exe") : path)
            {
                RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true,
            };
            if (script) { info.ArgumentList.Add("/c"); info.ArgumentList.Add(path); }
            info.ArgumentList.Add("--version");
            using var p = Process.Start(info);
            var output = p.StandardOutput.ReadToEndAsync();
            p.StandardError.ReadToEndAsync();
            if (!p.WaitForExit(timeoutSeconds * 1000)) { try { p.Kill(true); } catch { } return null; }
            return output.Result.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0);
        }

        public static string DatabricksConfigFile() =>
            Environment.GetEnvironmentVariable("DATABRICKS_CONFIG_FILE") is { Length: > 0 } f ? f
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".databrickscfg");

        /// <summary>Found as the Snowflake ODBC driver and Spoke-Quaero find it: $SNOWFLAKE_HOME, else ~/.snowflake when it exists, else %LOCALAPPDATA%\snowflake.</summary>
        public static string SnowflakeConnectionsFile()
        {
            string home = Environment.GetEnvironmentVariable("SNOWFLAKE_HOME");
            string profile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".snowflake");
            string folder = !string.IsNullOrEmpty(home) && Directory.Exists(home) ? home
                : Directory.Exists(profile) ? profile
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "snowflake");
            return Path.Combine(folder, "connections.toml");
        }

        /// <summary>The sections of an INI or TOML text that have the key, as (section, value), in file order. Values lose quotes.</summary>
        private static List<(string Section, string Value)> Sections(string text, string key)
        {
            var found = new List<(string, string)>();
            string section = null;
            foreach (string raw in (text ?? "").Split('\n'))
            {
                string line = raw.Trim();
                Match head = Regex.Match(line, @"^\[\s*""?([^\]""]+?)""?\s*\]");
                if (head.Success) { section = head.Groups[1].Value; continue; }
                Match pair = Regex.Match(line, @"^([A-Za-z0-9_.-]+)\s*=\s*(?:'([^']*)'|""([^""]*)""|([^#\s]+))");
                if (section != null && pair.Success && pair.Groups[1].Value.Equals(key, StringComparison.OrdinalIgnoreCase))
                    found.Add((section, pair.Groups[2].Success ? pair.Groups[2].Value : pair.Groups[3].Success ? pair.Groups[3].Value : pair.Groups[4].Value));
            }
            return found;
        }

        /// <summary>The Databricks profile whose host is the environment's. Several with the same host: the named ones win over
        /// DEFAULT; still several, or none: null (the Terminal then gets the host, not a guessed profile).</summary>
        public static string DatabricksProfile(string configText, string address)
        {
            string host = HostOf(address);
            if (host == null) return null;
            var matches = Sections(configText, "host").Where(s => !s.Section.StartsWith("__") && HostOf(s.Value) == host).Select(s => s.Section).ToList();
            if (matches.Count > 1) matches = matches.Where(m => !m.Equals("DEFAULT", StringComparison.OrdinalIgnoreCase)).ToList();
            return matches.Count == 1 ? matches[0] : null;
        }

        /// <summary>The Snowflake CLI connection whose account is the first part of the environment's address
        /// (account.snowflakecomputing.com), underscores and hyphens counted alike as Snowflake's own addresses do.</summary>
        public static string SnowflakeConnection(string connectionsText, string address)
        {
            string host = HostOf(address);
            const string suffix = ".snowflakecomputing.com";
            if (host == null || !host.EndsWith(suffix, StringComparison.Ordinal)) return null;
            string account = host.Substring(0, host.Length - suffix.Length).Replace('_', '-');
            var matches = Sections(connectionsText, "account").Where(s => s.Value.Trim().ToLowerInvariant().Replace('_', '-') == account).Select(s => s.Section).ToList();
            return matches.Count == 1 ? matches[0] : null;
        }

        private static string HostOf(string address) =>
            Uri.TryCreate(address?.Trim(), UriKind.Absolute, out Uri u) && !string.IsNullOrEmpty(u.Host) ? u.Host.ToLowerInvariant() : null;

        /// <summary>The PowerShell command the Terminal button runs for an environment: the tool's own settings through the
        /// variables the CLIs read (DATABRICKS_CONFIG_PROFILE, DATABRICKS_HOST, SNOWFLAKE_DEFAULT_CONNECTION_NAME).</summary>
        public static string TerminalCommand(string kind, string address, string databricksConfig, string snowflakeConnections)
        {
            string name;
            if (kind == DataKinds.Databricks)
            {
                name = DatabricksProfile(databricksConfig, address);
                if (name != null) return Set("DATABRICKS_CONFIG_PROFILE", name);
                string host = HostOf(address);
                return host == null ? "" : Set("DATABRICKS_HOST", "https://" + host);
            }
            name = kind == DataKinds.Snowflake ? SnowflakeConnection(snowflakeConnections, address) : null;
            return name == null ? "" : Set("SNOWFLAKE_DEFAULT_CONNECTION_NAME", name);
        }

        // a name with a quote cannot be put safely into a command line: it is left out, not escaped
        private static string Set(string variable, string value) =>
            value.IndexOfAny(new[] { '"', '\'', '`', '$', '\r', '\n' }) >= 0 ? "" : "$env:" + variable + " = '" + value + "'";

        /// <summary>The program and arguments that open a PowerShell window with the command run first.</summary>
        public static ProcessStartInfo Terminal(string command)
        {
            string powershell = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");
            return new ProcessStartInfo(powershell, string.IsNullOrEmpty(command) ? "-NoExit" : "-NoExit -Command \"" + command + "\"")
            {
                UseShellExecute = true,
                WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            };
        }
    }
}
