using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ManagedShell;
using ManagedShell.WindowsTasks;

namespace Roda.ActionCentre
{
    /// <summary>
    /// The open windows for the app bar (1798A): ManagedShell's window list plus a sweep of our own by the classic
    /// taskbar rule, so a window ManagedShell skipped still shows (the same two sources as RodaBar; the rule is
    /// RodaBarNative's, our own code). Keeps the order windows first appeared and when each was last in front.
    /// UI thread only.
    /// </summary>
    internal sealed class WindowWatcher
    {
        private readonly ShellManager _shell;
        private readonly Dispatcher _dispatcher;
        private readonly Dictionary<IntPtr, long> _firstSeen = new Dictionary<IntPtr, long>();
        private readonly Dictionary<IntPtr, long> _lastUsed = new Dictionary<IntPtr, long>();
        private long _counter;
        private IntPtr _lastForeground;

        // Program names and file icons by program file, fetched once (file icons off the UI thread).
        private readonly Dictionary<string, string> _names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly ConcurrentDictionary<string, ImageSource> _fileIcons = new ConcurrentDictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _iconsAsked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private static readonly uint OwnPid = (uint)Process.GetCurrentProcess().Id;

        /// <summary>A file icon arrived after the list was built: the list should be read again.</summary>
        public event Action IconsArrived;

        public IReadOnlyDictionary<IntPtr, long> LastUsed => _lastUsed;

        public WindowWatcher(ShellManager shell)
        {
            _shell = shell;
            _dispatcher = Dispatcher.CurrentDispatcher;
        }

        /// <summary>Called a few times a second: notes which window is in front (for 1817A's "the last-used window").</summary>
        public void NoteForeground()
        {
            IntPtr fg = GetForegroundWindow();
            if (fg == IntPtr.Zero || fg == _lastForeground) return;
            GetWindowThreadProcessId(fg, out uint pid);
            if (pid == OwnPid) return;   // clicks in the app bar or the menu bar do not count
            _lastForeground = fg;
            IntPtr root = GetAncestor(fg, GA_ROOTOWNER);
            _lastUsed[root != IntPtr.Zero ? root : fg] = ++_counter;
            if (root != IntPtr.Zero && root != fg) _lastUsed[fg] = _counter;
        }

        /// <summary>The window in front now (its root owner), or zero when it is one of Roda's own.</summary>
        public IntPtr Foreground => _lastForeground;

        /// <summary>Every window a taskbar would show, of every screen (1818A), in the order they first appeared.</summary>
        public List<OpenWindow> Read()
        {
            var managed = new Dictionary<IntPtr, ApplicationWindow>();
            try
            {
                var source = _shell?.Tasks?.GroupedWindows?.SourceCollection;
                if (source != null)
                {
                    foreach (ApplicationWindow w in source.OfType<ApplicationWindow>().ToList())
                    {
                        if (w != null && w.ShowInTaskbar && IsWindow(w.Handle)) managed[w.Handle] = w;
                    }
                }
            }
            catch (Exception ex) { Debug.WriteLine("App bar: reading ManagedShell's windows: " + ex.Message); }

            var handles = new List<IntPtr>(managed.Keys);
            foreach (IntPtr h in FindTaskbarWindows())
            {
                if (!managed.ContainsKey(h)) handles.Add(h);
            }

            var alive = new HashSet<IntPtr>(handles);
            foreach (IntPtr gone in _firstSeen.Keys.Where(h => !alive.Contains(h)).ToList()) _firstSeen.Remove(gone);
            foreach (IntPtr gone in _lastUsed.Keys.Where(h => !alive.Contains(h) && !IsWindow(h)).ToList()) _lastUsed.Remove(gone);
            foreach (IntPtr h in handles)
            {
                if (!_firstSeen.ContainsKey(h)) _firstSeen[h] = ++_counter;
            }

            var list = new List<OpenWindow>();
            var desktops = Roda.VirtualDesktops.DesktopService.Instance;
            foreach (IntPtr h in handles.OrderBy(h => _firstSeen[h]))
            {
                managed.TryGetValue(h, out ApplicationWindow mw);
                string exe = GetExePath(h);
                string appId = PackagedAppId(mw) ?? ProcessAppId(h, exe);
                string title = GetTitle(h);
                if (string.IsNullOrEmpty(title) && mw != null) title = mw.Title ?? "";
                list.Add(new OpenWindow
                {
                    Handle = h,
                    Title = title,
                    ExePath = exe,
                    AppId = string.IsNullOrEmpty(appId) ? null : appId,
                    ProgramName = ProgramName(exe, appId, mw),
                    Icon = (object)SafeIcon(mw) ?? FileIcon(exe),
                    DesktopId = desktops?.DesktopOf(h),                     // 2195A
                    OnEveryDesktop = desktops?.IsOnEveryDesktop(h) ?? false, // 2200A
                });
            }
            return list;
        }

        // App ids that are (true) or are not (false) installed Store or packaged apps, so each is looked up once.
        private readonly Dictionary<string, bool> _packaged = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

        /// <summary>A Store app's id (its window belongs to ApplicationFrameHost), or a packaged desktop app's id that
        /// Windows lists as an installed app (WhatsApp, Windows Terminal): such a program is named, pinned and started
        /// by its id, not by a file inside WindowsApps (found live, 6 Dec 2026: "WhatsApp.Root"). Else null.</summary>
        private string PackagedAppId(ApplicationWindow mw)
        {
            if (mw == null) return null;
            string id;
            bool uwp;
            try { id = mw.AppUserModelID; uwp = mw.IsUWP; }
            catch { return null; }
            if (string.IsNullOrEmpty(id)) return null;
            if (uwp) return id;
            if (!_packaged.TryGetValue(id, out bool known))
            {
                try { known = ManagedShell.UWPInterop.StoreAppHelper.AppList.GetAppByAumid(id) != null; }
                catch { known = false; }
                _packaged[id] = known;
            }
            return known ? id : null;
        }

        // A packaged program's app id by process, asked once per process.
        private readonly Dictionary<uint, string> _processAppIds = new Dictionary<uint, string>();

        /// <summary>A program that runs from the WindowsApps folder is a packaged app; its process knows its app id
        /// (found live, 6 Dec 2026: WhatsApp's window carried none). Null for every other program.</summary>
        private string ProcessAppId(IntPtr h, string exe)
        {
            if (string.IsNullOrEmpty(exe) || exe.IndexOf(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase) < 0) return null;
            GetWindowThreadProcessId(h, out uint pid);
            if (_processAppIds.TryGetValue(pid, out string known)) return known;
            string id = null;
            IntPtr hp = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (hp != IntPtr.Zero)
            {
                try
                {
                    uint len = 256;
                    var sb = new StringBuilder((int)len);
                    if (GetApplicationUserModelId(hp, ref len, sb) == 0 && sb.Length > 0) id = sb.ToString();
                }
                catch { }   // older Windows without the call
                finally { CloseHandle(hp); }
            }
            if (_processAppIds.Count > 500) _processAppIds.Clear();
            _processAppIds[pid] = id;
            return id;
        }

        private static ImageSource SafeIcon(ApplicationWindow mw)
        {
            try { return mw?.Icon; } catch { return null; }
        }

        private string ProgramName(string exe, string appId, ApplicationWindow mw)
        {
            string key = !string.IsNullOrEmpty(appId) ? "app:" + appId : exe ?? "";
            if (_names.TryGetValue(key, out string known)) return known;
            string name = null;
            try
            {
                if (!string.IsNullOrEmpty(appId))
                    name = ManagedShell.UWPInterop.StoreAppHelper.AppList.GetAppByAumid(appId)?.DisplayName;
                else if (!string.IsNullOrEmpty(exe) && File.Exists(exe))
                    name = FileVersionInfo.GetVersionInfo(exe).FileDescription;
            }
            catch { }
            if (string.IsNullOrWhiteSpace(name))
            {
                try { name = mw?.WinFileDescription; } catch { }
            }
            if (string.IsNullOrWhiteSpace(name)) name = string.IsNullOrEmpty(exe) ? null : Path.GetFileNameWithoutExtension(exe);
            _names[key] = name;
            return name;
        }

        /// <summary>The program file's icon, from the cache; the first ask fetches it in the background.</summary>
        private ImageSource FileIcon(string exe)
        {
            if (string.IsNullOrEmpty(exe)) return null;
            if (_fileIcons.TryGetValue(exe, out ImageSource icon)) return icon;
            if (_iconsAsked.Add(exe))
            {
                System.Threading.Tasks.Task.Run(() =>
                {
                    ImageSource got = GetFileIcon(exe);
                    if (got == null) return;
                    _fileIcons[exe] = got;
                    _dispatcher.BeginInvoke(new Action(() => IconsArrived?.Invoke()), DispatcherPriority.Background);
                });
            }
            return null;
        }

        /// <summary>The program file's icon (also used by the panel for a pinned program without one).</summary>
        public static ImageSource GetFileIcon(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
            try
            {
                using (var ico = System.Drawing.Icon.ExtractAssociatedIcon(path))
                {
                    if (ico == null) return null;
                    var src = Imaging.CreateBitmapSourceFromHIcon(ico.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                    src.Freeze();
                    return src;
                }
            }
            catch
            {
                return null;
            }
        }

        // ---- Window commands (as RodaBar's) ----

        public static void BringToFront(IntPtr h)
        {
            // A window with a modal dialog open: bring the dialog, as Windows' own taskbar does.
            IntPtr target = GetLastActivePopup(h);
            if (target == IntPtr.Zero || !IsWindowVisible(target)) target = h;
            if (IsIconic(h)) ShowWindow(h, SW_RESTORE);
            AllowSetForegroundWindow(-1);
            if (!SetForegroundWindow(target)) SwitchToThisWindow(target, true);
        }

        public static void Minimize(IntPtr h) => ShowWindow(h, SW_MINIMIZE);

        public static void Close(IntPtr h) => PostMessage(h, WM_SYSCOMMAND, (IntPtr)SC_CLOSE, IntPtr.Zero);

        // ---- The classic taskbar rule ----

        private static List<IntPtr> FindTaskbarWindows()
        {
            var found = new List<IntPtr>();
            EnumWindows((h, l) =>
            {
                try { if (IsTaskbarWindow(h)) found.Add(h); }
                catch { }
                return true;
            }, IntPtr.Zero);
            return found;
        }

        /// <summary>Visible, has a title, not a tool window, not a child, not owned unless it asks for a button
        /// (WS_EX_APPWINDOW), not cloaked, not Roda's own and not one of Explorer's desktop or taskbar windows.</summary>
        private static bool IsTaskbarWindow(IntPtr h)
        {
            if (!IsWindowVisible(h)) return false;
            if (GetWindowTextLength(h) == 0) return false;
            long style = GetWindowLongPtr(h, GWL_STYLE).ToInt64();
            long ex = GetWindowLongPtr(h, GWL_EXSTYLE).ToInt64();
            if ((style & WS_CHILD) != 0) return false;
            if ((ex & WS_EX_TOOLWINDOW) != 0) return false;
            bool appWindow = (ex & WS_EX_APPWINDOW) != 0;
            if (!appWindow && GetWindow(h, GW_OWNER) != IntPtr.Zero) return false;
            if (!appWindow && (ex & WS_EX_NOACTIVATE) != 0) return false;
            // a window hidden only because it is on another virtual desktop still counts (1845B "Show all desktops")
            if (IsCloaked(h) && !(Roda.VirtualDesktops.DesktopService.Instance?.IsCloakedOnOtherDesktop(h) ?? false)) return false;
            GetWindowThreadProcessId(h, out uint pid);
            if (pid == OwnPid) return false;
            var cls = new StringBuilder(64);
            if (GetClassName(h, cls, cls.Capacity) > 0 && ShellClasses.Contains(cls.ToString())) return false;
            return true;
        }

        private static readonly HashSet<string> ShellClasses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "Progman", "WorkerW", "Shell_TrayWnd" };

        private static bool IsCloaked(IntPtr h)
        {
            try { return DwmGetWindowAttribute(h, DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0; }
            catch { return false; }
        }

        private static string GetTitle(IntPtr h)
        {
            int len = GetWindowTextLength(h);
            if (len <= 0) return "";
            var sb = new StringBuilder(len + 1);
            GetWindowText(h, sb, sb.Capacity);
            return sb.ToString();
        }

        private static string GetExePath(IntPtr h)
        {
            GetWindowThreadProcessId(h, out uint pid);
            IntPtr hp = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (hp == IntPtr.Zero) return "";
            try
            {
                var sb = new StringBuilder(1024);
                int size = sb.Capacity;
                return QueryFullProcessImageName(hp, 0, sb, ref size) ? sb.ToString() : "";
            }
            finally { CloseHandle(hp); }
        }

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
        [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);
        [DllImport("user32.dll")] private static extern IntPtr GetLastActivePopup(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);
        [DllImport("user32.dll")] private static extern int GetWindowTextLength(IntPtr hWnd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);
        // 32-bit user32.dll has no GetWindowLongPtrW (a macro for GetWindowLongW there): the x86 build calls the plain one.
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] private static extern int GetWindowLong32(IntPtr hWnd, int nIndex);
        private static IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex) =>
            IntPtr.Size == 8 ? GetWindowLongPtr64(hWnd, nIndex) : new IntPtr(GetWindowLong32(hWnd, nIndex));
        [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] private static extern bool AllowSetForegroundWindow(int dwProcessId);
        [DllImport("user32.dll")] private static extern void SwitchToThisWindow(IntPtr hWnd, bool fAltTab);
        [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out int pvAttribute, int cbAttribute);
        [DllImport("kernel32.dll")] private static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern int GetApplicationUserModelId(IntPtr hProcess, ref uint length, StringBuilder id);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern bool QueryFullProcessImageName(IntPtr hProcess, int flags, StringBuilder text, ref int size);

        private const int GWL_STYLE = -16, GWL_EXSTYLE = -20;
        private const long WS_EX_TOOLWINDOW = 0x80, WS_EX_APPWINDOW = 0x40000, WS_EX_NOACTIVATE = 0x08000000;
        private const long WS_CHILD = 0x40000000;
        private const uint GW_OWNER = 4, GA_ROOTOWNER = 3;
        private const int SW_MINIMIZE = 6, SW_RESTORE = 9;
        private const uint WM_SYSCOMMAND = 0x0112;
        private const int SC_CLOSE = 0xF060;
        private const int DWMWA_CLOAKED = 14;
        private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
    }
}
