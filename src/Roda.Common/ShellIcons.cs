// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// 26 Dec 2026: ManagedShell's IconHelper keeps Windows' icon list of each size as a COM object of the thread that asked for
// it first, and every other thread gets no icon of that size for as long as Roda runs. The window bar asks on a thread of
// its own, so the Programs menu's large icons and the search's were grey squares whenever the bar had come first. Here
// Windows is asked for the list each time, as a plain handle, which every thread may use.
using System;
using System.IO;
using System.Runtime.InteropServices;
using ManagedShell.Common.Enums;

namespace Roda.Common
{
    public static class ShellIcons
    {
        /// <summary>Windows' icon for a file, folder, program or shortcut, or zero when there is none. The caller owns it
        /// (IconImageConverter.GetImageFromHIcon destroys it).</summary>
        public static IntPtr ForFile(string path, IconSize size)
        {
            if (path.EndsWith(".settingcontent-ms", StringComparison.OrdinalIgnoreCase))
                path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "ImmersiveControlPanel", "SystemSettings.exe");

            const uint SysIconIndex = 0x4000, UseFileAttributes = 0x10, Normal = 0x80, Folder = 0x10;
            bool onShare = path.StartsWith('\\');   // not looked at: a share that is gone would hold the icon worker
            bool folder = !onShare && Directory.Exists(path);
            if (!onShare && !folder && !File.Exists(path)) return IntPtr.Zero;   // Windows would give a plain one for its type
            var info = new ShFileInfo();
            if (SHGetFileInfo(path, folder ? Normal | Folder : Normal, ref info, (uint)Marshal.SizeOf(info),
                    folder ? SysIconIndex : SysIconIndex | UseFileAttributes) == IntPtr.Zero)
                return IntPtr.Zero;

            Guid imageList = new Guid("46EB5926-582E-4017-9FDF-E8998DAA0950");
            if (SHGetImageList((int)size, ref imageList, out IntPtr list) != 0) return IntPtr.Zero;
            try { return ImageList_GetIcon(list, info.IconIndex, 1); }   // 1 = ILD_TRANSPARENT
            finally { Marshal.Release(list); }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct ShFileInfo
        {
            public IntPtr Icon;
            public int IconIndex;
            public uint Attributes;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string DisplayName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string TypeName;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SHGetFileInfo(string path, uint attributes, ref ShFileInfo info, uint size, uint flags);

        [DllImport("shell32.dll")]
        private static extern int SHGetImageList(int size, ref Guid iid, out IntPtr list);

        [DllImport("comctl32.dll")]
        private static extern IntPtr ImageList_GetIcon(IntPtr list, int index, uint flags);
    }
}
