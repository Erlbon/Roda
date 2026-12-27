// Roda addition (10 Dec 2026, 2651A, 2652B, 2658A). Licensed under the Apache License 2.0, like the rest of this tree.
// The Android room's marks outside Roda:
//   - a real shortcut per app in the user's own Start menu, folder "Android apps" (2651A), so the Programs menu, its
//     categories, pins, search and Windows' own search find it. It starts Aesop Fenestra directly, so an app starts with
//     Roda closed or removed. It carries the app's icon and Windows app ID, Roda.Android.<package> (2658A), the same
//     ID our Aesop Fenestra gives the app's window, so a pin and its running window are one button.
//   - Roda as the program for .apk files, for this account only (2652B).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace Roda.Machines
{
    public static class AndroidShortcuts
    {
        /// <summary>The Start menu folder's name (2651A).</summary>
        public const string FolderName = "Android apps";

        /// <summary>The user's own Start menu folder for Android apps.</summary>
        public static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), FolderName);

        /// <summary>The Windows app ID of an app's window and shortcut (2658A).</summary>
        public static string AppId(string package) => "Roda.Android." + package;

        /// <summary>A file name from the app's name: characters Windows refuses become spaces, no trailing dots.</summary>
        public static string FileNameFor(string label, string package)
        {
            string name = (label ?? "").Trim();
            char[] bad = Path.GetInvalidFileNameChars();
            var sb = new StringBuilder();
            foreach (char c in name) sb.Append(bad.Contains(c) ? ' ' : c);
            name = string.Join(" ", sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries)).TrimEnd('.', ' ');
            if (name.Length == 0) name = package ?? "Android app";
            if (name.Length > 80) name = name.Substring(0, 80).TrimEnd('.', ' ');
            return name + ".lnk";
        }

        /// <summary>The path for an app's shortcut: its name, or "name (package)" when another app has that name.</summary>
        public static string PathFor(string folder, string label, string package, Func<string, string> packageOf)
        {
            string plain = Path.Combine(folder, FileNameFor(label, package));
            string owner = packageOf(plain);
            if (owner == null || owner == package) return plain;
            return Path.Combine(folder, FileNameFor((label ?? package) + " (" + package + ")", package));
        }

        /// <summary>Which package a shortcut of ours starts, from its arguments; null when it is not one of ours.</summary>
        public static string PackageFromArguments(string arguments)
        {
            if (string.IsNullOrEmpty(arguments)) return null;
            int i = arguments.LastIndexOf(" launch ", StringComparison.Ordinal);
            if (i < 0) return null;
            string p = arguments.Substring(i + " launch ".Length).Trim();
            p = p.Substring(p.LastIndexOf(' ') + 1).Trim('"');   // the size stands before it
            return p.Length == 0 ? null : p;
        }

        /// <summary>Makes or replaces the app's shortcut. Returns its path.</summary>
        /// <param name="folder">The Start menu folder; null = the user's own (tests give a folder of their own).</param>
        public static string Write(AndroidApp app, string program, string prefix, AndroidSize? size, string iconPath, string folder = null)
        {
            folder ??= Folder;
            Directory.CreateDirectory(folder);
            string path = Find(app.Package, folder) ?? PathFor(folder, app.DisplayName, app.Package, PackageOf);
            ShellLink.Save(path, program, AesopFenestraArgs.ShortcutArguments(prefix, app.Package, size), Path.GetDirectoryName(program),
                iconPath, app.DisplayName, AppId(app.Package));
            return path;
        }

        /// <summary>Removes the app's shortcut, if any.</summary>
        public static void Remove(string package, string folder = null)
        {
            string path = Find(package, folder);
            if (path == null) return;
            // Windows (search indexer, antivirus, Explorer) briefly holds a shortcut it has just seen; it lets go within about 30 ms.
            for (int attempt = 1; ; attempt++)
            {
                try { File.Delete(path); return; }
                catch (IOException) when (attempt < 5) { Thread.Sleep(20); }
            }
        }

        /// <summary>2772A: every Android app's shortcut points into the moved Roda folder. Returns how many changed.</summary>
        public static int Rebase(string from, string to, string folder = null)
        {
            folder ??= Folder;
            if (!Directory.Exists(folder)) return 0;
            return Directory.GetFiles(folder, "*.lnk").Count(f => ShellLink.Rebase(f, from, to));
        }

        /// <summary>The shortcut that starts this package, or null.</summary>
        public static string Find(string package, string folder = null)
        {
            folder ??= Folder;
            if (!Directory.Exists(folder)) return null;
            return Directory.GetFiles(folder, "*.lnk").FirstOrDefault(f => PackageOf(f) == package);
        }

        /// <summary>The arguments of every shortcut in the folder.</summary>
        public static List<string> Arguments(string folder = null)
        {
            folder ??= Folder;
            if (!Directory.Exists(folder)) return new List<string>();
            return Directory.GetFiles(folder, "*.lnk").Select(ArgumentsOf).Where(a => a != null).ToList();
        }

        public static string PackageOf(string lnk) => PackageFromArguments(ArgumentsOf(lnk));

        private static string ArgumentsOf(string lnk)
        {
            if (!File.Exists(lnk)) return null;
            try { return ShellLink.ReadArguments(lnk); }
            catch { return null; }
        }

        // ---- Icons: Windows shortcuts take .ico; an .ico may hold a PNG as it is (Windows Vista and later) ----

        /// <summary>An .ico file holding one PNG image. Pure.</summary>
        public static byte[] IcoFromPng(byte[] png)
        {
            if (png == null || png.Length < 24) throw new ArgumentException("not a PNG");
            int width = (png[16] << 24) | (png[17] << 16) | (png[18] << 8) | png[19];
            int height = (png[20] << 24) | (png[21] << 16) | (png[22] << 8) | png[23];
            using var ms = new MemoryStream();
            using var w = new BinaryWriter(ms);
            w.Write((ushort)0);            // reserved
            w.Write((ushort)1);            // icon
            w.Write((ushort)1);            // one image
            w.Write((byte)(width >= 256 ? 0 : width));
            w.Write((byte)(height >= 256 ? 0 : height));
            w.Write((byte)0);              // no palette
            w.Write((byte)0);
            w.Write((ushort)1);            // planes
            w.Write((ushort)32);           // bits per pixel
            w.Write((uint)png.Length);
            w.Write((uint)22);             // the image starts after this 22-byte header
            w.Write(png);
            w.Flush();
            return ms.ToArray();
        }

        // ---- .apk files open in Roda (2652B), this account only ----

        public const string ApkProgId = "Roda.ApkFile";

        /// <summary>Makes Roda the program for .apk files for this account: a double-click runs
        /// "Roda.exe /add-apk &lt;file&gt;", which asks before anything is added.</summary>
        public static void RegisterApk(string rodaExe)
        {
            using (RegistryKey prog = Registry.CurrentUser.CreateSubKey(@"Software\Classes\" + ApkProgId))
            {
                prog.SetValue("", MachinesText.L("Android app"));
                using (RegistryKey icon = prog.CreateSubKey("DefaultIcon")) icon.SetValue("", "\"" + rodaExe + "\",0");
                using (RegistryKey cmd = prog.CreateSubKey(@"shell\open\command")) cmd.SetValue("", ApkCommand(rodaExe));
            }
            using (RegistryKey ext = Registry.CurrentUser.CreateSubKey(@"Software\Classes\.apk"))
            {
                ext.SetValue("", ApkProgId);
                using RegistryKey with = ext.CreateSubKey("OpenWithProgids");
                with.SetValue(ApkProgId, Array.Empty<byte>(), RegistryValueKind.None);
            }
            SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);   // SHCNE_ASSOCCHANGED
        }

        /// <summary>True when .apk files already open in this Roda.</summary>
        public static bool ApkRegistered(string rodaExe)
        {
            using RegistryKey cmd = Registry.CurrentUser.OpenSubKey(@"Software\Classes\" + ApkProgId + @"\shell\open\command");
            return cmd?.GetValue("") is string s && string.Equals(s, ApkCommand(rodaExe), StringComparison.OrdinalIgnoreCase);
        }

        public static string ApkCommand(string rodaExe) => "\"" + rodaExe + "\" /add-apk \"%1\"";

        /// <summary>The APK named by "/add-apk &lt;file&gt;" on Roda's command line, or null.</summary>
        public static string ApkFromCommandLine(IReadOnlyList<string> args)
        {
            if (args == null) return null;
            for (int i = 0; i < args.Count - 1; i++)
                if (string.Equals(args[i], "/add-apk", StringComparison.OrdinalIgnoreCase)) return args[i + 1];
            return null;
        }

        [DllImport("shell32.dll")]
        private static extern void SHChangeNotify(int eventId, uint flags, IntPtr item1, IntPtr item2);
    }

    /// <summary>Writes and reads .lnk files through Windows' own ShellLink object.</summary>
    internal static class ShellLink
    {
        public static void Save(string path, string target, string arguments, string workingDir, string iconPath, string description, string appId)
        {
            var link = (IShellLinkW)new CShellLink();
            try
            {
                link.SetPath(target);
                link.SetArguments(arguments ?? "");
                if (!string.IsNullOrEmpty(workingDir)) link.SetWorkingDirectory(workingDir);
                if (!string.IsNullOrEmpty(iconPath)) link.SetIconLocation(iconPath, 0);
                if (!string.IsNullOrEmpty(description)) link.SetDescription(description);
                if (!string.IsNullOrEmpty(appId))
                {
                    var store = (IPropertyStore)link;
                    PROPERTYKEY key = AppUserModelId;
                    var pv = new PROPVARIANT { vt = 31, p = Marshal.StringToCoTaskMemUni(appId) };   // VT_LPWSTR
                    try
                    {
                        store.SetValue(ref key, ref pv);
                        store.Commit();
                    }
                    finally { PropVariantClear(ref pv); }
                }
                ((IPersistFile)link).Save(path, true);
            }
            finally { Marshal.FinalReleaseComObject(link); }
        }

        /// <summary>2772A: the shortcut's program, folder, icon and arguments in <paramref name="to"/> instead of
        /// <paramref name="from"/>; saved only when something changed. The app ID stays.</summary>
        public static bool Rebase(string path, string from, string to)
        {
            var link = (IShellLinkW)new CShellLink();
            try
            {
                ((IPersistFile)link).Load(path, 2);   // STGM_READWRITE
                var sb = new StringBuilder(2048);
                link.GetPath(sb, sb.Capacity, IntPtr.Zero, 0);
                string target = sb.ToString();
                sb.Clear();
                link.GetWorkingDirectory(sb, sb.Capacity);
                string dir = sb.ToString();
                sb.Clear();
                link.GetIconLocation(sb, sb.Capacity, out int icon);
                string iconPath = sb.ToString();
                sb.Clear();
                link.GetArguments(sb, sb.Capacity);
                string args = sb.ToString();

                string newTarget = Roda.Places.RodaFolderMove.Rebase(target, from, to);
                string newDir = Roda.Places.RodaFolderMove.Rebase(dir, from, to);
                string newIcon = Roda.Places.RodaFolderMove.Rebase(iconPath, from, to);
                string newArgs = Roda.Places.RodaFolderMove.RebaseText(args, from, to);
                if (newTarget == target && newDir == dir && newIcon == iconPath && newArgs == args) return false;
                if (newTarget != target) link.SetPath(newTarget);
                if (newDir != dir) link.SetWorkingDirectory(newDir);
                if (newIcon != iconPath) link.SetIconLocation(newIcon, icon);
                if (newArgs != args) link.SetArguments(newArgs);
                ((IPersistFile)link).Save(path, true);
                return true;
            }
            finally { Marshal.FinalReleaseComObject(link); }
        }

        /// <summary>New arguments for a shortcut; everything else in it stays.</summary>
        public static void WriteArguments(string path, string arguments)
        {
            var link = (IShellLinkW)new CShellLink();
            try
            {
                ((IPersistFile)link).Load(path, 2);   // STGM_READWRITE
                link.SetArguments(arguments);
                ((IPersistFile)link).Save(path, true);
            }
            finally { Marshal.FinalReleaseComObject(link); }
        }

        public static string ReadTarget(string path)
        {
            var link = (IShellLinkW)new CShellLink();
            try
            {
                ((IPersistFile)link).Load(path, 0);
                var sb = new StringBuilder(2048);
                link.GetPath(sb, sb.Capacity, IntPtr.Zero, 0);
                return sb.ToString();
            }
            finally { Marshal.FinalReleaseComObject(link); }
        }

        public static string ReadArguments(string path)
        {
            var link = (IShellLinkW)new CShellLink();
            try
            {
                ((IPersistFile)link).Load(path, 0);
                var sb = new StringBuilder(2048);
                link.GetArguments(sb, sb.Capacity);
                return sb.ToString();
            }
            finally { Marshal.FinalReleaseComObject(link); }
        }

        private static readonly PROPERTYKEY AppUserModelId = new PROPERTYKEY
        {
            fmtid = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"),
            pid = 5,
        };

        [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
        private class CShellLink { }

        [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
        private interface IShellLinkW
        {
            void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder file, int cch, IntPtr findData, uint flags);
            void GetIDList(out IntPtr pidl);
            void SetIDList(IntPtr pidl);
            void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder name, int cch);
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string name);
            void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder dir, int cch);
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string dir);
            void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder args, int cch);
            void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string args);
            void GetHotkey(out short hotkey);
            void SetHotkey(short hotkey);
            void GetShowCmd(out int showCmd);
            void SetShowCmd(int showCmd);
            void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder iconPath, int cch, out int icon);
            void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string iconPath, int icon);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string pathRel, uint reserved);
            void Resolve(IntPtr hwnd, uint flags);
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string file);
        }

        [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99")]
        private interface IPropertyStore
        {
            void GetCount(out uint count);
            void GetAt(uint index, out PROPERTYKEY key);
            void GetValue(ref PROPERTYKEY key, out PROPVARIANT value);
            void SetValue(ref PROPERTYKEY key, ref PROPVARIANT value);
            void Commit();
        }

        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        private struct PROPERTYKEY
        {
            public Guid fmtid;
            public uint pid;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PROPVARIANT
        {
            public ushort vt;
            public ushort r1, r2, r3;
            public IntPtr p;
            public IntPtr p2;
        }

        [DllImport("ole32.dll")]
        private static extern int PropVariantClear(ref PROPVARIANT pv);
    }
}
