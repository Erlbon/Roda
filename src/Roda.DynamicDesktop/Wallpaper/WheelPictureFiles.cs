using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using ManagedShell.Common.Logging;
using Roda.Common;

namespace Roda.DynamicDesktop.Wallpaper
{
    /// <summary>
    /// Roda addition (7 Dec 2026, 1999A 2001A): where Roda's wheel pictures are. They are in the Wallpapers folder next
    /// to Roda.exe (put there by the Spoke Manager since 10 Dec 2026, 2672C; by the setup before), with a list
    /// (wallpapers.json) naming the file for each key
    /// ({"dark": "Roda_desktop_dark.jpg", ...}). The code knows only the keys: new pictures (the 4K versions) replace the
    /// files and the list, nothing else.
    /// </summary>
    public static class WheelPictureFiles
    {
        public const string FolderName = "Wallpapers";
        public const string ListName = "wallpapers.json";

        public static string Folder => Path.Combine(AppContext.BaseDirectory, FolderName);

        private static Dictionary<string, string> _list;

        /// <summary>The full path for a choice: a key's file from the list, or a picture of one's own as it is. Null when
        /// the file is not there.</summary>
        public static string PathFor(string keyOrPath)
        {
            if (string.IsNullOrWhiteSpace(keyOrPath)) return null;
            if (DayCycle.IsOwnPicture(keyOrPath)) return File.Exists(keyOrPath) ? keyOrPath : null;
            if (!List().TryGetValue(keyOrPath, out string file)) return null;
            string path = Path.Combine(Folder, file);
            return File.Exists(path) ? path : null;
        }

        /// <summary>True when the path is one of Roda's own pictures (in the Wallpapers folder).</summary>
        public static bool IsWheelPicture(string path) => DayCycle.IsUnder(path, Folder);

        /// <summary>True when Roda's wallpapers are here (2672C: since 10 Dec 2026 a part of their own, fetched on the Spokes
        /// page or the setup page, no longer in the setup).</summary>
        public static bool AreThere => File.Exists(Path.Combine(Folder, ListName));

        /// <summary>Reads the list again at the next look (after the Spokes page added, updated or removed the pictures).</summary>
        public static void Reset() => _list = null;

        private static Dictionary<string, string> List()
        {
            if (_list != null) return _list;
            _list = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string listPath = Path.Combine(Folder, ListName);
            try
            {
                if (File.Exists(listPath))
                {
                    var read = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(listPath));
                    if (read != null)
                    {
                        foreach (var pair in read)
                        {
                            // a file name only: the list cannot point outside the folder
                            if (!string.IsNullOrWhiteSpace(pair.Value) && pair.Value == Path.GetFileName(pair.Value))
                                _list[pair.Key] = pair.Value;
                        }
                    }
                }
                else
                {
                    ShellLogger.Warning($"WheelWallpaper: no picture list at {listPath}");
                }
            }
            catch (Exception e)
            {
                ShellLogger.Error($"WheelWallpaper: could not read {listPath}: {e.Message}");
            }
            return _list;
        }
    }
}
