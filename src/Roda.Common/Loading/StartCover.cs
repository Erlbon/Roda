// Roda addition (25 Dec 2026, 4323A): the theme's colour over every screen while Roda starts as the shell. The wheel and the
// name lie on it in the start screen's own window: that one is see-through and goes through main memory at each of its
// 30 frames a second, which whole screens are too large for. This one is painted once, by Windows.
// 28 Dec 2026: the same cover, with the wallpaper on it, is the curtain while the screens change (4410A, ScreenCurtain), and both
// open in the same way, from the middle outwards (4411A).
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using System.Windows.Media;
using System.Xml;
using Color = System.Windows.Media.Color;
using ColorConverter = System.Windows.Media.ColorConverter;

namespace Roda.Common.Loading
{
    internal sealed class StartCover : IDisposable
    {
        private const int WS_POPUP = unchecked((int)0x80000000);
        private const int WS_EX_LAYERED = 0x80000, LWA_ALPHA = 2;
        internal const int SW_SHOWNOACTIVATE = 4;
        private const int HWND_TOPMOST = -1, SWP_NOSIZE = 1, SWP_NOMOVE = 2, SWP_NOACTIVATE = 0x10;

        private readonly IntPtr _module = GetModuleHandleW(null);
        private readonly IntPtr _window;
        private readonly string _class;
        private readonly Rectangle _place;

        /// <summary>Over all screens at once; clicks go through it and it never becomes the window in use.</summary>
        internal StartCover(Color colour) : this("Roda start cover", CreateSolidBrush(colour.R | colour.G << 8 | colour.B << 16), SystemInformation.VirtualScreen) { }

        /// <param name="kind">The window's class; Windows keeps the first brush of two that are there at once with one name.</param>
        /// <param name="brush">Windows' brush; it frees it with the class.</param>
        internal StartCover(string kind, IntPtr brush, Rectangle place)
        {
            _class = kind;
            _place = place;
            var windows = new WNDCLASSW
            {
                lpfnWndProc = NativeLibrary.GetExport(NativeLibrary.Load("user32.dll"), "DefWindowProcW"),
                hInstance = _module,
                hbrBackground = brush,
                lpszClassName = kind,
            };
            RegisterClassW(ref windows);
            _window = CreateWindowExW(StartScreen.ExStyle | WS_EX_LAYERED, kind, "Roda start", WS_POPUP,
                place.X, place.Y, place.Width, place.Height, IntPtr.Zero, IntPtr.Zero, _module, IntPtr.Zero);
            if (_window == IntPtr.Zero) throw new Win32Exception();
            SetPropW(_window, "NonRudeHWND", 1);   // it fills a screen and is no full-screen program
            Opacity(1);
        }

        internal void Show()
        {
            ShowWindow(_window, SW_SHOWNOACTIVATE);
            UpdateWindow(_window);
        }

        internal IntPtr Handle => _window;

        /// <summary>Over Roda's bars again, right under the wheel.</summary>
        internal void ToTop(IntPtr wheel)
        {
            SetWindowPos(wheel, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOSIZE | SWP_NOMOVE | SWP_NOACTIVATE);
            SetWindowPos(_window, wheel, 0, 0, 0, 0, SWP_NOSIZE | SWP_NOMOVE | SWP_NOACTIVATE);
        }

        internal void Opacity(double value) => SetLayeredWindowAttributes(_window, 0, (byte)(255 * value), LWA_ALPHA);

        public void Dispose()
        {
            DestroyWindow(_window);
            UnregisterClassW(_class, _module);
        }

        /// <summary>How long the opening takes.</summary>
        internal const int OpeningMs = 560;

        /// <summary>Covers only what is still to come at this time of the opening (0: all of it) on these screens.</summary>
        /// <returns>The opacity: the middle, which goes last, fades.</returns>
        internal double Open(double ms, IEnumerable<ScreenNow> screens)
        {
            IntPtr all = CreateRectRgn(0, 0, 0, 0);
            foreach (Rectangle part in screens.SelectMany(s => Covered(ms, s.Bounds, s.Work)))
            {
                IntPtr one = CreateRectRgn(part.Left - _place.X, part.Top - _place.Y, part.Right - _place.X, part.Bottom - _place.Y);
                CombineRgn(all, all, one, RGN_OR);
                DeleteObject(one);
            }
            SetWindowRgn(_window, all, false);   // Windows owns it from here
            double opacity = 1 - Part(ms, 420, OpeningMs);
            Opacity(opacity);
            return opacity;
        }

        private static double Part(double ms, double from, double to) => 1 - Math.Pow(1 - Math.Clamp((ms - from) / (to - from), 0, 1), 3);

        /// <summary>4411A: the desktop button in the middle of the top bar comes first and the bar opens to both sides from it, then the
        /// sides run down, then the bottom bar opens from the right, and the programs come last. The bars are what the screen's work
        /// area leaves out.</summary>
        internal static IEnumerable<Rectangle> Covered(double ms, Rectangle screen, Rectangle work)
        {
            int half = (int)(screen.Width / 2.0 * Part(ms, 0, 220));
            int middle = screen.Left + screen.Width / 2;
            yield return Rectangle.FromLTRB(screen.Left, screen.Top, middle - half, work.Top);
            yield return Rectangle.FromLTRB(middle + half, screen.Top, screen.Right, work.Top);

            int down = work.Top + (int)((screen.Bottom - work.Top) * Part(ms, 180, 370));
            yield return Rectangle.FromLTRB(screen.Left, down, work.Left, screen.Bottom);
            yield return Rectangle.FromLTRB(work.Right, down, screen.Right, screen.Bottom);

            yield return Rectangle.FromLTRB(work.Left, work.Bottom, work.Right - (int)(work.Width * Part(ms, 320, 480)), screen.Bottom);
            yield return work;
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
        [DllImport("user32.dll")] internal static extern bool ShowWindow(IntPtr window, int how);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, int flags);
        [DllImport("user32.dll")] private static extern bool UpdateWindow(IntPtr window);
        [DllImport("user32.dll")] private static extern bool SetLayeredWindowAttributes(IntPtr window, int key, byte alpha, int flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool SetPropW(IntPtr window, string name, IntPtr value);
        [DllImport("user32.dll")] private static extern int SetWindowRgn(IntPtr window, IntPtr region, bool redraw);
        private const int RGN_OR = 2;
        [DllImport("gdi32.dll")] private static extern IntPtr CreateRectRgn(int left, int top, int right, int bottom);
        [DllImport("gdi32.dll")] private static extern int CombineRgn(IntPtr into, IntPtr one, IntPtr other, int how);
        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr thing);
    }

    /// <summary>The windows that end the cover: every window of another program but Windows' host for its own apps, and every one
    /// of Roda's that is no tool window and can become the window in use. Roda's bars and its desktop are tool windows before they
    /// show; the sign for the keyboard's language that Windows may put up in Roda's name can never be in use.</summary>
    internal sealed class WindowsToSee
    {
        private const int GWL_EXSTYLE = -20, WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000, DWMWA_CLOAKED = 14;
        private readonly HashSet<IntPtr> _seen = new HashSet<IntPtr>();
        private readonly bool _onlyNew;

        /// <param name="onlyNew">For the change of screens: the windows there are now stay behind the curtain, also those that Windows
        /// moves or shows again meanwhile, and so do other programs' tool windows (Explorer makes its taskbars again).</param>
        internal WindowsToSee(bool onlyNew = false)
        {
            _onlyNew = onlyNew;
            if (!onlyNew) return;
            EnumWindows((window, _) =>
            {
                GetWindowThreadProcessId(window, out int process);
                if (process != Environment.ProcessId || !IsTool(window)) _seen.Add(window);
                return true;
            }, IntPtr.Zero);
        }

        private static bool IsTool(IntPtr window) => (GetWindowLongW(window, GWL_EXSTYLE) & (WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE)) != 0;

        /// <summary>One that was not there at the last look ("program, kind of window"), or null.</summary>
        /// <param name="barOver">One of Roda's bars lies over the cover.</param>
        internal string New(IntPtr cover, IntPtr wheel, out bool barOver)
        {
            string found = null;
            bool over = true, bar = false;
            EnumWindows((window, _) =>   // from the top down
            {
                if (window == cover) over = false;
                else if (window != wheel && IsWindowVisible(window) && !_seen.Contains(window) && IsOnScreen(window))
                {
                    GetWindowThreadProcessId(window, out int process);
                    var name = new StringBuilder(256);
                    GetClassNameW(window, name, name.Capacity);
                    if (process != Environment.ProcessId)
                    {
                        if (_onlyNew && IsTool(window)) return true;
                        _seen.Add(window);
                        string program = ProgramOf(process);
                        if (WindowsAppsHost.IsAnotherShell(program)) found = program + ", " + name;
                    }
                    else if (!IsTool(window))
                    {
                        _seen.Add(window);
                        found = "Roda, " + name;
                    }
                    else if (over) bar = true;
                }
                return true;
            }, IntPtr.Zero);
            barOver = bar;
            return found;
        }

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
