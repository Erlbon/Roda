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
using ManagedShell.Common.Logging;
using ManagedShell;
using ManagedShell.WindowsTasks;
using Roda.Common;

namespace Roda.ActionCentre
{
    /// <summary>
    /// The open windows for the search fields (OpenWindows, 1629B): ManagedShell's window list plus a sweep of our own by
    /// the classic taskbar rule, so a window ManagedShell skipped still shows (the same two sources as RodaBar; the rule is
    /// RodaBarNative's, our own code). Keeps the order windows first appeared. UI thread only.
    /// </summary>
    internal sealed class WindowWatcher
    {
        private readonly ShellManager _shell;
        private readonly Dictionary<IntPtr, long> _firstSeen = new Dictionary<IntPtr, long>();
        private long _counter;

        // Program names and file icons by program file, fetched once (file icons off the UI thread).
        private readonly Dictionary<string, string> _names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly ConcurrentDictionary<string, ImageSource> _fileIcons = new ConcurrentDictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _iconsAsked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public WindowWatcher(ShellManager shell)
        {
            _shell = shell;
        }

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
            catch (Exception ex) { ShellLogger.Warning("App bar: reading ManagedShell's windows: " + ex.Message); }

            var handles = new List<IntPtr>(managed.Keys);
            foreach (IntPtr h in FindTaskbarWindows())
            {
                if (!managed.ContainsKey(h)) handles.Add(h);
            }

            var alive = new HashSet<IntPtr>(handles);
            foreach (IntPtr gone in _firstSeen.Keys.Where(h => !alive.Contains(h)).ToList()) _firstSeen.Remove(gone);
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
                bool linux = LinuxWindows.Is(exe);
                list.Add(new OpenWindow
                {
                    Handle = h,
                    Title = title,
                    ExePath = exe,
                    AppId = string.IsNullOrEmpty(appId) ? null : appId,
                    ProgramName = linux ? LinuxWindows.NameOf(h) : ProgramName(exe, appId, mw),
                    Icon = linux ? LinuxIcon(LinuxWindows.IconFileOf(h)) : (object)SafeIcon(mw) ?? FileIcon(exe),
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
                    name = Roda.Common.ProgramNames.OfAesopFenestra(exe) ?? FileVersionInfo.GetVersionInfo(exe).FileDescription;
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
                });
            }
            return null;
        }

        /// <summary>A Linux window's small icon file, read at once: the search asks for its list a single time, so an icon that came
        /// later would not show.</summary>
        private ImageSource LinuxIcon(string file)
        {
            if (file == null) return null;
            if (_fileIcons.TryGetValue(file, out ImageSource icon)) return icon;
            icon = GetFileIcon(file);
            if (icon != null) _fileIcons[file] = icon;
            return icon;
        }

        /// <summary>The program file's icon.</summary>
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
            if (Roda.Interop.DockedWindows.Show(h)) return;   // an Android app docked in the panel: the panel opens on it (2664C)
            // A window with a modal dialog open: bring the dialog, as Windows' own taskbar does.
            IntPtr target = GetLastActivePopup(h);
            if (target == IntPtr.Zero || !IsWindowVisible(target)) target = h;
            if (IsIconic(h)) ShowWindow(h, SW_RESTORE);
            AllowSetForegroundWindow(-1);
            if (!SetForegroundWindow(target)) SwitchToThisWindow(target, true);
        }

        // ---- The classic taskbar rule (shared in Roda.Interop.WindowInterop) ----

        private static List<IntPtr> FindTaskbarWindows() =>
            Roda.Interop.WindowInterop.FindTaskbarWindows(h => Roda.VirtualDesktops.DesktopService.Instance?.IsCloakedOnOtherDesktop(h) ?? false);


        private static string GetTitle(IntPtr h) => Roda.Interop.WindowInterop.GetWindowTitle(h);

        private static string GetExePath(IntPtr h) => Roda.Interop.WindowInterop.GetWindowProcessImagePath(h);

        [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        [DllImport("user32.dll")] private static extern IntPtr GetLastActivePopup(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
        [DllImport("user32.dll")] private static extern bool AllowSetForegroundWindow(int dwProcessId);
        [DllImport("user32.dll")] private static extern void SwitchToThisWindow(IntPtr hWnd, bool fAltTab);
        [DllImport("kernel32.dll")] private static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern int GetApplicationUserModelId(IntPtr hProcess, ref uint length, StringBuilder id);

        private const int SW_RESTORE = 9;
        private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
    }
}
