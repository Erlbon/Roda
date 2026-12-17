// Roda addition (16 Dec 2026, card 900). Licensed under the Apache License 2.0, like the rest of this tree. The Recycle
// Bin: its place in the desktop's list, whether it holds anything (for the full / empty picture and for the typed
// "empty recycle bin"), and emptying it the way Explorer does (Windows' own question and progress box).
using System;
using System.Runtime.InteropServices;

namespace Roda.Common
{
    public static class RecycleBin
    {
        public const string DesktopPath = "::{645FF040-5081-101B-9F08-00AA002F954E}";

        public static bool IsBin(string path) => string.Equals(path, DesktopPath, StringComparison.OrdinalIgnoreCase);

        // natural packing: with Pack = 1 the call answers E_INVALIDARG (checked on this PC)
        [StructLayout(LayoutKind.Sequential)]
        private struct SHQUERYRBINFO
        {
            public int cbSize;
            public long i64Size;
            public long i64NumItems;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SHQueryRecycleBin(string rootPath, ref SHQUERYRBINFO info);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SHEmptyRecycleBin(IntPtr hwnd, string rootPath, uint flags);

        /// <summary>True when no drive's bin holds anything. A failed query counts as not empty: the picture then stays
        /// "full" and the typed command still shows, so nothing is hidden by a read that did not work.</summary>
        public static bool IsEmpty()
        {
            var info = new SHQUERYRBINFO { cbSize = Marshal.SizeOf(typeof(SHQUERYRBINFO)) };
            return SHQueryRecycleBin(null, ref info) == 0 && info.i64NumItems == 0;
        }

        /// <summary>Empties every drive's bin with Windows' own confirmation and progress box. Returns the HRESULT.</summary>
        public static int Empty() => SHEmptyRecycleBin(IntPtr.Zero, null, 0);
    }
}
