// Roda addition (25 Dec 2026, 4323A): the theme's colour over every screen while Roda starts as the shell. The wheel and the
// name lie on it in the start screen's own window: that one is see-through and goes through main memory at each of its
// 30 frames a second, which whole screens are too large for. This one is painted once, by Windows.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Media;
using System.Xml;

namespace Roda.Common.Loading
{
    internal sealed class StartCover : IDisposable
    {
        private const string Class = "Roda start cover";
        private const int WS_POPUP = unchecked((int)0x80000000);
        private const int WS_EX_LAYERED = 0x80000, SW_SHOWNOACTIVATE = 4, LWA_ALPHA = 2;
        private const int SM_XVIRTUALSCREEN = 76, SM_YVIRTUALSCREEN = 77, SM_CXVIRTUALSCREEN = 78, SM_CYVIRTUALSCREEN = 79;

        private readonly IntPtr _module = GetModuleHandleW(null);
        private readonly IntPtr _window;

        /// <summary>Over all screens at once; clicks go through it and it never becomes the window in use.</summary>
        internal StartCover(Color colour)
        {
            var kind = new WNDCLASSW
            {
                lpfnWndProc = NativeLibrary.GetExport(NativeLibrary.Load("user32.dll"), "DefWindowProcW"),
                hInstance = _module,
                hbrBackground = CreateSolidBrush(colour.R | colour.G << 8 | colour.B << 16),   // Windows frees it with the class
                lpszClassName = Class,
            };
            RegisterClassW(ref kind);
            _window = CreateWindowExW(StartScreen.ExStyle | WS_EX_LAYERED, Class, "Roda start", WS_POPUP,
                GetSystemMetrics(SM_XVIRTUALSCREEN), GetSystemMetrics(SM_YVIRTUALSCREEN), GetSystemMetrics(SM_CXVIRTUALSCREEN), GetSystemMetrics(SM_CYVIRTUALSCREEN),
                IntPtr.Zero, IntPtr.Zero, _module, IntPtr.Zero);
            if (_window == IntPtr.Zero) throw new Win32Exception();
            Opacity(1);
            ShowWindow(_window, SW_SHOWNOACTIVATE);
            UpdateWindow(_window);
        }

        internal void Opacity(double value) => SetLayeredWindowAttributes(_window, 0, (byte)(255 * value), LWA_ALPHA);

        public void Dispose()
        {
            DestroyWindow(_window);
            UnregisterClassW(Class, _module);
        }

        /// <summary>The theme's ground and its text colour, read from the theme's file: the start has not loaded the theme yet.
        /// What the file does not say, or a file nobody can read, is Dark's, the layer under every theme.</summary>
        internal static (Color Ground, Color Text) Colours(string theme, params string[] folders)
        {
            var found = new Dictionary<string, Color>
            {
                ["SettingsWindowBackground"] = Color.FromRgb(0x12, 0x17, 0x1F),   // the bars' colour, in one plain colour in every theme
                ["RodaBarText"] = Color.FromRgb(0xD8, 0xDD, 0xE6),
            };
            string file = folders.Select(f => Path.Combine(f, "Themes", theme + ".xaml")).FirstOrDefault(File.Exists);
            if (file != null)
            {
                try
                {
                    using var stream = File.OpenRead(file);
                    using var xaml = XmlReader.Create(stream);
                    while (xaml.ReadToFollowing("SolidColorBrush"))
                    {
                        string key = xaml.GetAttribute("Key", "http://schemas.microsoft.com/winfx/2006/xaml");
                        if (key != null && found.ContainsKey(key) && xaml.GetAttribute("Color") is string colour)
                            found[key] = (Color)ColorConverter.ConvertFromString(colour);
                    }
                }
                catch (Exception e) when (e is XmlException || e is FormatException || e is IOException || e is UnauthorizedAccessException) { }   // a theme of one's own
            }
            return (found["SettingsWindowBackground"], found["RodaBarText"]);
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WNDCLASSW
        {
            public uint style;
            public IntPtr lpfnWndProc;
            public int cbClsExtra, cbWndExtra;
            public IntPtr hInstance, hIcon, hCursor, hbrBackground;
            public string lpszMenuName, lpszClassName;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandleW(string name);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateSolidBrush(int colour);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern ushort RegisterClassW(ref WNDCLASSW kind);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool UnregisterClassW(string name, IntPtr module);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateWindowExW(int exStyle, string kind, string title, int style, int x, int y, int width, int height,
            IntPtr parent, IntPtr menu, IntPtr module, IntPtr data);
        [DllImport("user32.dll")] private static extern bool DestroyWindow(IntPtr window);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr window, int how);
        [DllImport("user32.dll")] private static extern bool UpdateWindow(IntPtr window);
        [DllImport("user32.dll")] private static extern bool SetLayeredWindowAttributes(IntPtr window, int key, byte alpha, int flags);
        [DllImport("user32.dll")] private static extern int GetSystemMetrics(int index);
    }

    /// <summary>The windows on the screens that the cover would hide: every window of another program, and those of Roda's that
    /// ask or tell something. Roda's bars and its desktop, which come up under the cover, are none, and neither is Windows' host
    /// for its own apps.</summary>
    internal sealed class WindowsToSee
    {
        private const int GWL_EXSTYLE = -20, WS_EX_TOOLWINDOW = 0x80, WS_EX_APPWINDOW = 0x40000, DWMWA_CLOAKED = 14;
        private readonly HashSet<IntPtr> _seen = new HashSet<IntPtr>();

        /// <summary>One that was not there at the last look ("program, kind of window"), or null.</summary>
        internal string New()
        {
            string found = null;
            EnumWindows((window, _) =>
            {
                if (IsWindowVisible(window) && !_seen.Contains(window) && IsOnScreen(window))
                {
                    GetWindowThreadProcessId(window, out int process);
                    var name = new StringBuilder(256);
                    GetClassNameW(window, name, name.Capacity);
                    if (process != Environment.ProcessId)
                    {
                        _seen.Add(window);
                        string program = ProgramOf(process);
                        if (WindowsAppsHost.IsAnotherShell(program)) found = program + ", " + name;
                    }
                    else if (Asks(window, name.ToString()))
                    {
                        _seen.Add(window);
                        found = "Roda, " + name;
                    }
                }
                return true;
            }, IntPtr.Zero);
            return found;
        }

        // Windows' message box, or a window with a button of its own in the window bar. The bars and the desktop have none from
        // the moment they are made; that they are tool windows is set a little after some of them show.
        private static bool Asks(IntPtr window, string kind) =>
            kind == "#32770" || (GetWindowLongW(window, GWL_EXSTYLE) & (WS_EX_APPWINDOW | WS_EX_TOOLWINDOW)) == WS_EX_APPWINDOW;

        // Windows keeps windows of its own apps ready that are "visible" and cloaked, and programs have ones of no size
        private static bool IsOnScreen(IntPtr window) =>
            (DwmGetWindowAttribute(window, DWMWA_CLOAKED, out int cloaked, sizeof(int)) != 0 || cloaked == 0)
            && GetWindowRect(window, out RECT at) && at.Right - at.Left > 1 && at.Bottom - at.Top > 1
            && MonitorFromRect(ref at, 0) != IntPtr.Zero;

        private static string ProgramOf(int process)
        {
            try
            {
                using var program = Process.GetProcessById(process);
                return program.ProcessName;
            }
            catch (Exception e) when (e is ArgumentException || e is InvalidOperationException) { return null; }   // ended meanwhile
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        private delegate bool EnumWindowsProc(IntPtr window, IntPtr data);
        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr data);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out int process);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassNameW(IntPtr window, StringBuilder name, int max);
        [DllImport("user32.dll")] private static extern int GetWindowLongW(IntPtr window, int index);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out RECT rect);
        [DllImport("user32.dll")] private static extern IntPtr MonitorFromRect(ref RECT rect, int flags);
        [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out int value, int size);
    }
}
