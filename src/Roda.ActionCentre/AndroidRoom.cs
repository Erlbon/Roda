// Roda addition (10 Dec 2026, 2662A-2669A, ROADMAP 3ad). Licensed under the Apache License 2.0.
// The program panel holds rooms (2662A, 2663A): Programs, and Android, the first room of its own. The Android room
// copies Android's own app drawer (Erlend: "copy the menu system from Android"): a search bar, then a grid of app
// icons with the name in small text beneath each, A to Z. The panel only draws it; the work (WineDroid, shortcuts,
// dialogs) is done by an IAndroidRoom that Roda registers in AndroidRooms.Current, so this library needs no reference
// to the engine's code.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Roda.ActionCentre
{
    /// <summary>The window size an app starts with (2661B): Phone, Large phone, Tablet.</summary>
    public enum AndroidTileSize { Phone = 0, LargePhone = 1, Tablet = 2 }

    /// <summary>One app in the Android room.</summary>
    public sealed class AndroidTile
    {
        public string Package { get; set; }
        public string Name { get; set; }
        public string Version { get; set; }

        /// <summary>The APK's size in bytes.</summary>
        public long AppSize { get; set; }

        /// <summary>The app's data in bytes; -1 = not known.</summary>
        public long DataSize { get; set; } = -1;

        /// <summary>An ImageSource, or null (a lettered circle is drawn instead).</summary>
        public object Icon { get; set; }

        public bool IsRunning { get; set; }
        public AndroidTileSize Size { get; set; }
    }

    /// <summary>What the Android room does; Roda's implementation calls WineDroid (2656A).</summary>
    public interface IAndroidRoom
    {
        /// <summary>The apps, A to Z.</summary>
        IReadOnlyList<AndroidTile> Apps { get; }

        /// <summary>A line above the grid when something is missing ("WineDroid is not set up yet"); null otherwise.</summary>
        string Problem { get; }

        /// <summary>The apps or their state changed (from any thread).</summary>
        event EventHandler Changed;

        /// <summary>Reads the apps again (in the background; Changed follows).</summary>
        void Refresh();

        /// <summary>A click: starts the app, or brings its window forward when it runs.</summary>
        void Open(AndroidTile app);

        /// <summary>"Add APK..." (2652B): a file picker; offers to get WineDroid first when it is missing (2666A).</summary>
        void AddApk();

        /// <summary>APK files dropped on the panel or opened from Explorer (2652B).</summary>
        void AddFiles(IEnumerable<string> apks);

        void Pin(AndroidTile app);
        void Stop(AndroidTile app);
        void OpenFiles(AndroidTile app);
        void SetSize(AndroidTile app, AndroidTileSize size);

        /// <summary>Asks first (2660B): keeps the data unless "Also remove its settings and data" is ticked.</summary>
        void Remove(AndroidTile app);

        bool CanClearCache { get; }
        bool CanClearData { get; }
        bool CanSetSize { get; }
        void ClearCache(AndroidTile app);

        /// <summary>Asks first.</summary>
        void ClearData(AndroidTile app);
    }

    /// <summary>Where Roda registers its Android room. Null = no Android room (RodaPE, or not set up by Roda).</summary>
    public static class AndroidRooms
    {
        private static IAndroidRoom _current;

        public static IAndroidRoom Current
        {
            get => _current;
            set { _current = value; CurrentChanged?.Invoke(null, EventArgs.Empty); }
        }

        public static event EventHandler CurrentChanged;
    }

    /// <summary>The program panel's rooms (2662A), and the Phone room next to them (2740A).</summary>
    public static class PanelRooms
    {
        public const string Programs = "Programs";
        public const string Android = "Android";
        public const string Phone = "Phone";

        /// <summary>The rooms to show as tabs, in this order: none when Programs is the only one (no tab row).</summary>
        public static IReadOnlyList<string> Tabs(bool androidRoom, bool phoneRoom = false)
        {
            var tabs = new List<string> { Programs };
            if (androidRoom) tabs.Add(Android);
            if (phoneRoom) tabs.Add(Phone);
            return tabs.Count > 1 ? tabs : (IReadOnlyList<string>)Array.Empty<string>();
        }

        /// <summary>The room to open: the one remembered, when it is still there; else Programs.</summary>
        public static string Pick(string remembered, bool androidRoom, bool phoneRoom = false) =>
            remembered == Android && androidRoom ? Android :
            remembered == Phone && phoneRoom ? Phone : Programs;
    }

    /// <summary>The Android room's drawer rules, as Android's own app drawer. Pure (the tests use it).</summary>
    public static class AndroidDrawer
    {
        /// <summary>Icon size and cell width in DIP: four columns in the 260 DIP panel (1819A, 2665A).</summary>
        public const double IconDip = 44;
        public const double CellDip = 59;

        /// <summary>The columns that fit the width, at least one.</summary>
        public static int Columns(double widthDip) => Math.Max(1, (int)Math.Floor(widthDip / CellDip));

        /// <summary>The apps whose name or package holds the search words, A to Z by name (as Android's drawer).</summary>
        public static List<AndroidTile> Filter(IEnumerable<AndroidTile> apps, string search)
        {
            string s = (search ?? "").Trim();
            IEnumerable<AndroidTile> list = apps ?? Enumerable.Empty<AndroidTile>();
            if (s.Length > 0)
            {
                CompareInfo ci = CultureInfo.CurrentCulture.CompareInfo;
                list = list.Where(a => ci.IndexOf(a.Name ?? "", s, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0 ||
                                       (a.Package ?? "").IndexOf(s, StringComparison.OrdinalIgnoreCase) >= 0);
            }
            return list.OrderBy(a => a.Name ?? a.Package, StringComparer.CurrentCultureIgnoreCase).ThenBy(a => a.Package, StringComparer.Ordinal).ToList();
        }

        /// <summary>The letter in the circle when an app has no icon (yet).</summary>
        public static string Letter(AndroidTile app)
        {
            string n = (app?.Name ?? app?.Package ?? "").Trim();
            return n.Length == 0 ? "?" : char.ToUpper(n[0], CultureInfo.CurrentCulture).ToString();
        }

        /// <summary>"12.3 MB", "456 kB", "789 bytes"; "unknown" for -1.</summary>
        public static string Bytes(long n)
        {
            if (n < 0) return "unknown";
            if (n < 1024) return n + " bytes";
            if (n < 1024 * 1024) return Math.Round(n / 1024.0).ToString(CultureInfo.CurrentCulture) + " kB";
            if (n < 1024L * 1024 * 1024) return Math.Round(n / 1048576.0, 1).ToString(CultureInfo.CurrentCulture) + " MB";
            return Math.Round(n / 1073741824.0, 2).ToString(CultureInfo.CurrentCulture) + " GB";
        }

        public static string SizeName(AndroidTileSize size) => size switch
        {
            AndroidTileSize.LargePhone => "Large phone",
            AndroidTileSize.Tablet => "Tablet",
            _ => "Phone",
        };

        /// <summary>The Android app files among dropped files: APKs, and split APKs (.apks, .apkm, .xapk), which the
        /// room names and says it cannot add yet.</summary>
        public static List<string> Apks(IEnumerable<string> files) =>
            (files ?? Enumerable.Empty<string>()).Where(f => f != null && AppFileExtensions.Any(x => f.EndsWith(x, StringComparison.OrdinalIgnoreCase))).ToList();

        private static readonly string[] AppFileExtensions = { ".apk", ".apks", ".apkm", ".xapk" };
    }
}
