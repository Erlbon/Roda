// Roda addition (20 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using Microsoft.Win32;

namespace Roda.Common.Ego
{
    public sealed record PasswordManagerInfo(
        string Id,
        string Name,
        string WingetId,
        string ExecutablePath,
        bool IsInstalled);

    /// <summary>
    /// Detects supported external website password managers (KeePassXC first, then Bitwarden)
    /// and generates strong random passwords for the You / Spoke-Ego panel (Option 1).
    /// </summary>
    public static class PasswordManagers
    {
        public const string KeePassXcWingetId = "KeePassXCTeam.KeePassXC";
        public const string BitwardenWingetId = "Bitwarden.Bitwarden";

        private const string UpperChars = "ABCDEFGHJKLMNPQRSTUVWXYZ";
        private const string LowerChars = "abcdefghijkmnopqrstuvwxyz";
        private const string DigitChars = "23456789";
        private const string SymbolChars = "!@#$%&*-_+=?";
        private const string AllChars = UpperChars + LowerChars + DigitChars + SymbolChars;

        public static PasswordManagerInfo[] DetectAll()
            => DetectAll(File.Exists, FindExeInUninstallRegistry);

        public static PasswordManagerInfo[] DetectAll(
            Func<string, bool> fileExists,
            Func<string, string, string> registryLookup = null)
        {
            if (fileExists == null) throw new ArgumentNullException(nameof(fileExists));

            string kpxc = FindExecutable(
                KeePassXcCandidatePaths(),
                "KeePassXC",
                "KeePassXC.exe",
                fileExists,
                registryLookup);

            string bw = FindExecutable(
                BitwardenCandidatePaths(),
                "Bitwarden",
                "Bitwarden.exe",
                fileExists,
                registryLookup);

            return new[]
            {
                new PasswordManagerInfo("keepassxc", "KeePassXC", KeePassXcWingetId, kpxc, kpxc != null),
                new PasswordManagerInfo("bitwarden", "Bitwarden", BitwardenWingetId, bw, bw != null)
            };
        }

        public static string GeneratePassword(int length = 20)
        {
            if (length < 12) length = 12;
            if (length > 128) length = 128;

            char[] chars = new char[length];
            chars[0] = Pick(UpperChars);
            chars[1] = Pick(LowerChars);
            chars[2] = Pick(DigitChars);
            chars[3] = Pick(SymbolChars);

            for (int i = 4; i < length; i++)
                chars[i] = Pick(AllChars);

            // Fisher-Yates shuffle using CSPRNG
            for (int i = chars.Length - 1; i > 0; i--)
            {
                int j = RandomNumberGenerator.GetInt32(i + 1);
                (chars[i], chars[j]) = (chars[j], chars[i]);
            }

            return new string(chars);
        }

        private static char Pick(string alphabet)
            => alphabet[RandomNumberGenerator.GetInt32(alphabet.Length)];

        private static string FindExecutable(
            IEnumerable<string> candidates,
            string displayPrefix,
            string exeName,
            Func<string, bool> fileExists,
            Func<string, string, string> registryLookup)
        {
            foreach (string path in candidates)
            {
                if (!string.IsNullOrWhiteSpace(path) && fileExists(path))
                    return path;
            }

            if (registryLookup != null)
            {
                string regExe = registryLookup(displayPrefix, exeName);
                if (!string.IsNullOrWhiteSpace(regExe) && fileExists(regExe))
                    return regExe;
            }

            return null;
        }

        private static IEnumerable<string> KeePassXcCandidatePaths()
        {
            string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (!string.IsNullOrEmpty(pf)) yield return Path.Combine(pf, "KeePassXC", "KeePassXC.exe");
            if (!string.IsNullOrEmpty(pf86)) yield return Path.Combine(pf86, "KeePassXC", "KeePassXC.exe");
            if (!string.IsNullOrEmpty(local)) yield return Path.Combine(local, "Programs", "KeePassXC", "KeePassXC.exe");
        }

        private static IEnumerable<string> BitwardenCandidatePaths()
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            if (!string.IsNullOrEmpty(local)) yield return Path.Combine(local, "Programs", "Bitwarden", "Bitwarden.exe");
            if (!string.IsNullOrEmpty(pf)) yield return Path.Combine(pf, "Bitwarden", "Bitwarden.exe");
            if (!string.IsNullOrEmpty(pf86)) yield return Path.Combine(pf86, "Bitwarden", "Bitwarden.exe");
        }

        private static string FindExeInUninstallRegistry(string displayNamePrefix, string exeName)
        {
            string[] uninstallPaths =
            {
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall",
                @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"
            };
            RegistryKey[] roots = { Registry.CurrentUser, Registry.LocalMachine };

            foreach (RegistryKey root in roots)
            {
                foreach (string subPath in uninstallPaths)
                {
                    try
                    {
                        using RegistryKey key = root.OpenSubKey(subPath);
                        if (key == null) continue;
                        foreach (string name in key.GetSubKeyNames())
                        {
                            using RegistryKey app = key.OpenSubKey(name);
                            if (app == null) continue;
                            string display = app.GetValue("DisplayName") as string;
                            if (string.IsNullOrEmpty(display) ||
                                !display.StartsWith(displayNamePrefix, StringComparison.OrdinalIgnoreCase))
                                continue;

                            string loc = app.GetValue("InstallLocation") as string;
                            if (!string.IsNullOrWhiteSpace(loc))
                            {
                                string candidate = Path.Combine(loc.Trim().Trim('"'), exeName);
                                if (File.Exists(candidate)) return candidate;
                            }

                            string icon = app.GetValue("DisplayIcon") as string;
                            if (!string.IsNullOrWhiteSpace(icon))
                            {
                                int comma = icon.IndexOf(',');
                                string iconPath = (comma >= 0 ? icon.Substring(0, comma) : icon).Trim().Trim('"');
                                if (iconPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(iconPath))
                                    return iconPath;
                            }
                        }
                    }
                    catch
                    {
                        // Ignore inaccessible uninstall subkeys.
                    }
                }
            }

            return null;
        }
    }
}
