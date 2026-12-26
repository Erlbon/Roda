// Roda addition (16 Dec 2026, Dossier's Explorer mode: 121B, 123A). Licensed under the Apache License 2.0, like the rest
// of this tree. Which program opens a folder in a window (Settings.FileManager) and what Roda hands it.
//
// 121B: Windows' Explorer stays the default. Dossier is a pick in Settings, offered when Dossier is on this PC. When it is
// the pick, Roda starts it as `dossier.exe --explorer "<folder>"`, so the window opens as Explorer whatever mode Dossier
// was left in. 123A: Dossier takes This PC (its Home page) and the Recycle Bin (its Trash); every other Windows-only
// folder (Control Panel, Network...) is not a folder to it, so those still go to Explorer.
using System;
using System.IO;

namespace Roda.Common
{
    public static class FileManagerChoice
    {
        public const string Explorer = "%WINDIR%\\explorer.exe";

        private const string ThisPcId = "20D04FE0-3AEA-1069-A2D8-08002B30309D";
        private const string RecycleBinId = "645FF040-5081-101B-9F08-00AA002F954E";

        /// <summary>Whether the file manager setting names Dossier (its program is dossier.exe).</summary>
        public static bool IsDossier(string fileManager)
        {
            if (string.IsNullOrWhiteSpace(fileManager)) return false;
            return string.Equals(Path.GetFileName(fileManager.Trim().Trim('"')), "dossier.exe", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>What Dossier is given for a place Roda was asked to open: a folder path as it is, This PC as its Home page
        /// (home://), the Recycle Bin as its Trash (trash://). Null when Dossier cannot show it (Control Panel, a Windows
        /// setting...): the caller hands those to Explorer.</summary>
        public static string DossierTarget(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return null;
            if (path.IndexOf(ThisPcId, StringComparison.OrdinalIgnoreCase) >= 0) return "home://";
            if (path.IndexOf(RecycleBinId, StringComparison.OrdinalIgnoreCase) >= 0) return "trash://";
            if (path.StartsWith("::", StringComparison.Ordinal) || path.StartsWith("shell:", StringComparison.OrdinalIgnoreCase)) return null;
            return path;
        }

        /// <summary>The command line for Dossier opening <paramref name="target"/> as Explorer.</summary>
        public static string DossierArguments(string target) => $"--explorer {QuotedPath(target)}";

        /// <summary>A path in quotes for a command line. Backslashes before the closing quote are doubled, else the last one
        /// escapes the quote (D:\ would swallow the rest of the line).</summary>
        public static string QuotedPath(string path)
        {
            int slashes = path.Length - path.TrimEnd('\\').Length;
            return "\"" + path + new string('\\', slashes) + "\"";
        }

        /// <summary>The command line for <paramref name="program"/> opening <paramref name="path"/>. File Explorer reads its command
        /// line by rules of its own: with the backslash doubled, "D:\\" opens Documents.</summary>
        public static string Arguments(string program, string path) =>
            string.Equals(Path.GetFileName(program.Trim('"')), "explorer.exe", StringComparison.OrdinalIgnoreCase) ? "\"" + path + "\"" : QuotedPath(path);
    }
}
