// Roda addition (new file, 7 Dec 2026, 2150B, 2165A, 2194B). Licensed under the Apache License 2.0.
// Which programs of a kind's list are installed on this PC, and how to start one: the feature wallpaper's row of players
// (2194B) and the settings page's list, where a program that is not installed is greyed (2150B). Found in Windows' App
// Paths, in the Start menu's shortcuts, and for Store apps in the user's package list. Read when asked, kept a minute.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ManagedShell.Common.Logging;
using Microsoft.Win32;
using Roda.Common;

namespace Roda.FeatureDesktops
{
    /// <summary>A program of a kind's list found on this PC: a program file, or a Store app's id.</summary>
    public sealed class InstalledProgram
    {
        public KindProgram Program { get; set; }
        public string Path { get; set; }
        public string AppUserModelId { get; set; }

        /// <summary>The shell's name for it: the file's path, or the Store app in the Apps folder.</summary>
        public string ShellName => Path ?? "shell:AppsFolder\\" + AppUserModelId;
    }

    public static class ProgramFinder
    {
        /// <summary>What was found on the PC, and when. Its parts are those of <see cref="Find"/>.</summary>
        internal sealed record OnThisPc(Dictionary<string, string> Links, Dictionary<string, string> Packages, Dictionary<string, string> SiteLinks, DateTime At);

        internal static Func<OnThisPc> Look = LookNow;   // a test puts its own in its place
        internal static volatile OnThisPc Last;
        private static readonly StaReader<OnThisPc> Reader = new StaReader<OnThisPc>(() => Look(), "ProgramFinder");

        /// <summary><see cref="Known"/> has something newer; raised on a thread of its own.</summary>
        public static event Action LookedAgain;

        // what is on the PC is kept a minute, and any list is looked up in it (11 Dec 2026: the found programs of the
        // Media list were kept instead, so no AI program was ever found)
        private static bool IsOld(OnThisPc found) => found == null || DateTime.UtcNow - found.At > TimeSpan.FromMinutes(1);

        private static OnThisPc LookNow()
        {
            Dictionary<string, string> links = StartMenuTargets(out Dictionary<string, string> siteLinks);
            return new OnThisPc(links, StorePackages(), siteLinks, DateTime.UtcNow);
        }

        /// <summary>The installed programs of the list, in the list's order.</summary>
        public static IReadOnlyList<InstalledProgram> Installed(IEnumerable<KindProgram> list)
        {
            OnThisPc found = Last;
            if (IsOld(found)) Last = found = Look();
            return Find(list, found.Links, found.Packages, found.SiteLinks);
        }

        /// <summary>The same as last seen, at once; null before the first look. When that is old, a look begins on a thread of its
        /// own (<see cref="LookedAgain"/>): it opens every shortcut of the Start menu, which takes seconds on a busy disk.</summary>
        public static IReadOnlyList<InstalledProgram> Known(IEnumerable<KindProgram> list)
        {
            OnThisPc found = Last;
            if (IsOld(found)) Reader.Start(now => { Last = now; LookedAgain?.Invoke(); }, ex => ShellLogger.Warning("Feature desktops: installed programs: " + ex.Message));
            return found == null ? null : Find(list, found.Links, found.Packages, found.SiteLinks);
        }

        /// <param name="links">Program file name to full path.</param>
        /// <param name="packages">Store package family name to its app's id.</param>
        /// <param name="siteLinks">The browser's app id to the Start menu shortcut of the site app (1962A).</param>
        public static List<InstalledProgram> Find(IEnumerable<KindProgram> list, Dictionary<string, string> links, Dictionary<string, string> packages,
            Dictionary<string, string> siteLinks = null)
        {
            var found = new List<InstalledProgram>();
            foreach (KindProgram p in list)
            {
                string path = null;
                foreach (string file in p.Files)
                {
                    path = AppPath(file) ?? (links.TryGetValue(file, out string t) ? t : null);
                    if (path != null) break;
                }
                // the shortcut starts the site app, and gives its icon
                foreach (string site in p.Sites)
                    if (path == null && siteLinks != null) siteLinks.TryGetValue(SiteApps.AppId(site), out path);
                if (path != null) { found.Add(new InstalledProgram { Program = p, Path = path }); continue; }
                string sitePackage = packages.Keys.FirstOrDefault(family => p.Sites.Any(site => SiteApps.IsPackageOf(family, site)));
                if (sitePackage != null) { found.Add(new InstalledProgram { Program = p, AppUserModelId = sitePackage + "!" + packages[sitePackage] }); continue; }
                foreach (string id in p.AppIds)
                {
                    string family = id.Split('!')[0];
                    if (packages.TryGetValue(family, out string app))
                    {
                        found.Add(new InstalledProgram { Program = p, AppUserModelId = id.Contains('!') ? id : family + "!" + app });
                        break;
                    }
                }
            }
            return found;
        }

        private static string AppPath(string file)
        {
            foreach (RegistryKey hive in new[] { Registry.CurrentUser, Registry.LocalMachine })
            {
                try
                {
                    using RegistryKey k = hive.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\App Paths\" + file);
                    string p = (k?.GetValue(null) as string)?.Trim('"');
                    if (!string.IsNullOrEmpty(p) && File.Exists(p)) return p;
                }
                catch (Exception ex) { ShellLogger.Warning("Feature desktops: App Paths " + file + ": " + ex.Message); }
            }
            return null;
        }

        private static readonly Regex AppIdArgument = new Regex("--app-id=([a-p]{32})", RegexOptions.CultureInvariant);

        /// <summary>File name (vlc.exe) to the full path, from the Start menu's shortcuts (the user's and everyone's).</summary>
        private static Dictionary<string, string> StartMenuTargets(out Dictionary<string, string> siteApps)
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            siteApps = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null) return map;
            // the Start menu can hold a link folder that nobody may list ("Programmer" on a Norwegian Windows)
            var everyFolder = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true };
            dynamic shell = null;
            try
            {
                shell = Activator.CreateInstance(shellType);
                foreach (string root in new[]
                {
                    Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu),
                })
                {
                    if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) continue;
                    foreach (string lnk in Directory.EnumerateFiles(root, "*.lnk", everyFolder))
                    {
                        try
                        {
                            dynamic link = shell.CreateShortcut(lnk);
                            string target = (string)link.TargetPath;
                            // Edge and Chrome start a site app with --app-id=<id> (the first one found wins)
                            Match appId = AppIdArgument.Match((string)link.Arguments ?? "");
                            if (appId.Success) siteApps.TryAdd(appId.Groups[1].Value, lnk);
                            if (!string.IsNullOrEmpty(target) && target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(target))
                                map.TryAdd(System.IO.Path.GetFileName(target), target);
                        }
                        catch (Exception ex) { ShellLogger.Warning("Feature desktops: shortcut " + lnk + ": " + ex.Message); }
                    }
                }
            }
            catch (Exception ex) { ShellLogger.Warning("Feature desktops: Start menu: " + ex.Message); }
            finally { if (shell != null) Marshal.FinalReleaseComObject(shell); }
            return map;
        }

        /// <summary>Package family name to its first app's id, for the Store apps installed for this user.</summary>
        private static Dictionary<string, string> StorePackages()
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                using RegistryKey repo = Registry.CurrentUser.OpenSubKey(
                    @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages");
                if (repo == null) return map;
                foreach (string full in repo.GetSubKeyNames())
                {
                    // full name: Name_Version_Arch_ResourceId_PublisherId; family name: Name_PublisherId
                    string[] parts = full.Split('_');
                    if (parts.Length < 5) continue;
                    string family = parts[0] + "_" + parts[parts.Length - 1];
                    if (map.ContainsKey(family)) continue;
                    using RegistryKey k = repo.OpenSubKey(full);
                    // the app's id from the package's manifest; the key's subkeys hold it for some apps only (live
                    // test, 7 Dec 2026: IPTV Expert's is "expert" and its key has no subkeys)
                    string app = ManifestAppId(k?.GetValue("PackageRootFolder") as string)
                                 ?? k?.GetSubKeyNames().FirstOrDefault() ?? "App";
                    map[family] = app;
                }
            }
            catch (Exception ex) { ShellLogger.Warning("Feature desktops: Store packages: " + ex.Message); }
            return map;
        }

        private static string ManifestAppId(string packageFolder)
        {
            if (string.IsNullOrEmpty(packageFolder)) return null;
            try
            {
                string manifest = System.IO.Path.Combine(packageFolder, "AppxManifest.xml");
                if (!File.Exists(manifest)) return null;
                System.Xml.Linq.XElement app = System.Xml.Linq.XDocument.Load(manifest).Descendants()
                    .FirstOrDefault(e => e.Name.LocalName == "Application" && e.Attribute("Id") != null);
                return app?.Attribute("Id")?.Value;
            }
            catch (Exception ex)
            {
                ShellLogger.Warning("Feature desktops: manifest in " + packageFolder + ": " + ex.Message);
                return null;
            }
        }

        /// <summary>Starts the program; the guard brings its window to the feature screen (2151A).</summary>
        public static void Start(InstalledProgram p)
        {
            try
            {
                if (p.Path != null)
                    Process.Start(new ProcessStartInfo(p.Path) { UseShellExecute = true, WorkingDirectory = System.IO.Path.GetDirectoryName(p.Path) })?.Dispose();
                else
                    Process.Start(new ProcessStartInfo("explorer.exe", "shell:AppsFolder\\" + p.AppUserModelId) { UseShellExecute = true })?.Dispose();
            }
            catch (Exception ex) { ShellLogger.Warning("Feature desktops: could not start " + p.Program?.Name + ": " + ex.Message); }
        }

        private static readonly Dictionary<string, ImageSource> _icons = new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);

        /// <summary>The program's icon from the shell, at the size asked (Store apps included); null if there is none.</summary>
        public static ImageSource Icon(InstalledProgram p, int size)
        {
            string key = p.ShellName + "|" + size;
            if (_icons.TryGetValue(key, out ImageSource cached)) return cached;
            ImageSource src = null;
            IntPtr bmp = IntPtr.Zero;
            try
            {
                Guid iid = typeof(IShellItemImageFactory).GUID;
                if (SHCreateItemFromParsingName(p.ShellName, IntPtr.Zero, ref iid, out IShellItemImageFactory f) == 0 && f != null)
                {
                    if (f.GetImage(new SIZE { cx = size, cy = size }, 0 /* SIIGBF_RESIZETOFIT */, out bmp) == 0 && bmp != IntPtr.Zero)
                        src = WithAlpha(bmp);
                    Marshal.ReleaseComObject(f);
                }
            }
            catch (Exception ex) { ShellLogger.Warning("Feature desktops: icon of " + p.ShellName + ": " + ex.Message); }
            finally { if (bmp != IntPtr.Zero) DeleteObject(bmp); }
            _icons[key] = src;
            return src;
        }

        /// <summary>The shell gives a 32-bit picture with see-through edges (premultiplied); WPF's own conversion of a
        /// bitmap handle drops the see-through part and draws it black, so the pixels are copied as they are.</summary>
        internal static BitmapSource WithAlpha(IntPtr hbitmap)
        {
            if (GetObject(hbitmap, Marshal.SizeOf<BITMAP>(), out BITMAP b) == 0 || b.bmBitsPixel != 32 || b.bmBits == IntPtr.Zero)
            {
                BitmapSource plain = Imaging.CreateBitmapSourceFromHBitmap(hbitmap, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                plain.Freeze();
                return plain;
            }
            // the shell stores some icons from the top down and some from the bottom up, and GetObject says "bottom up" of both;
            // Windows itself knows, so it is asked for the rows from the top (a height below zero)
            var topDown = new BITMAPINFOHEADER { biSize = Marshal.SizeOf<BITMAPINFOHEADER>(), biWidth = b.bmWidth, biHeight = -b.bmHeight, biPlanes = 1, biBitCount = 32 };
            var pixels = new byte[b.bmWidthBytes * b.bmHeight];
            IntPtr dc = GetDC(IntPtr.Zero);
            GetDIBits(dc, hbitmap, 0, b.bmHeight, pixels, ref topDown, 0);
            ReleaseDC(IntPtr.Zero, dc);
            BitmapSource src = BitmapSource.Create(b.bmWidth, b.bmHeight, 96, 96, PixelFormats.Pbgra32, null, pixels, b.bmWidthBytes);
            src.Freeze();
            return src;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAP
        {
            public int bmType, bmWidth, bmHeight, bmWidthBytes;
            public ushort bmPlanes, bmBitsPixel;
            public IntPtr bmBits;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAPINFOHEADER
        {
            public int biSize, biWidth, biHeight;
            public short biPlanes, biBitCount;
            public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant;
        }

        [DllImport("gdi32.dll")] private static extern int GetObject(IntPtr obj, int size, out BITMAP bitmap);
        [DllImport("gdi32.dll")] private static extern int GetDIBits(IntPtr dc, IntPtr bitmap, int start, int lines, byte[] bits, ref BITMAPINFOHEADER info, int usage);
        [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);

        [StructLayout(LayoutKind.Sequential)] private struct SIZE { public int cx, cy; }

        [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItemImageFactory
        {
            [PreserveSig] int GetImage(SIZE size, int flags, out IntPtr bitmap);
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = true)]
        private static extern int SHCreateItemFromParsingName(string path, IntPtr bindCtx, ref Guid iid, out IShellItemImageFactory item);

        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);
    }
}
