// Roda addition (10 Dec 2026, 2592A). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace Roda.Common
{
    /// <summary>
    /// What a program calls itself, for the second line of a window-bar button (Settings.RodaBarProgramText 3):
    /// "Google Chrome" for chrome.exe (the file description), and for a Windows app the app's own name ("Innstillinger"
    /// instead of "ApplicationFrameHost.exe"). Falls back to the file name without ".exe". Never throws.
    /// </summary>
    public static class ProgramNames
    {
        private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
        private const string FrameHost = "ApplicationFrameHost.exe";
        private const string CoreWindowClass = "Windows.UI.Core.CoreWindow";

        private delegate bool EnumChildProc(IntPtr hWnd, IntPtr lParam);
        [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr hWndParent, EnumChildProc lpEnumFunc, IntPtr lParam);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);
        [DllImport("kernel32.dll")] private static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern bool QueryFullProcessImageName(IntPtr hProcess, int flags, StringBuilder text, ref int size);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern int GetApplicationUserModelId(IntPtr hProcess, ref uint length, StringBuilder id);

        private static readonly ConcurrentDictionary<string, string> _byKey = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>The program's own name for the window <paramref name="h"/> whose process runs
        /// <paramref name="exePath"/>; null when nothing could be found (the caller then shows the file name).</summary>
        public static string Resolve(IntPtr h, string exePath)
        {
            try
            {
                if (string.IsNullOrEmpty(exePath)) return null;
                if (LinuxWindows.Is(exePath)) return LinuxWindows.NameOf(h);
                if (string.Equals(Path.GetFileName(exePath), FrameHost, StringComparison.OrdinalIgnoreCase))
                {
                    // a Windows app: the real program is the CoreWindow inside the frame
                    uint hostPid = PidOf(h);
                    uint appPid = CoreWindowPid(h, hostPid);
                    if (appPid == 0) return null;   // not there yet; asked again later
                    string appExe = ExeOf(appPid);
                    string key = "app:" + appExe;
                    if (_byKey.TryGetValue(key, out string known)) return known;
                    string name = StoreName(appPid) ?? DescriptionSoon(appExe);
                    if (name == null) return null;   // not there yet; asked again later
                    _byKey[key] = name;
                    return name;
                }
                if (_byKey.TryGetValue(exePath, out string cached)) return cached;
                string result = null;
                if (exePath.IndexOf("\\WindowsApps\\", StringComparison.OrdinalIgnoreCase) >= 0)
                    result = StoreName(PidOf(h));
                if (string.IsNullOrWhiteSpace(result)) result = DescriptionSoon(exePath);
                if (result == null) return null;   // not there yet; asked again later
                _byKey[exePath] = result;
                if (_byKey.Count > 1000) _byKey.Clear();
                return result;
            }
            catch { return null; }
        }

        /// <summary>What Windows starts the window's Store app by; null for an ordinary program.</summary>
        public static string AppIdOf(IntPtr h, string exePath)
        {
            uint pid = PidOf(h);
            return AppIdOf(string.Equals(Path.GetFileName(exePath), FrameHost, StringComparison.OrdinalIgnoreCase) ? CoreWindowPid(h, pid) : pid);
        }

        private static readonly ConcurrentDictionary<string, (string Name, string ProgramPath)> _byAppId = new ConcurrentDictionary<string, (string, string)>(StringComparer.OrdinalIgnoreCase);

        /// <summary>1927A: the name and the program file Windows' own list of programs has for an app id, null where it has
        /// none. Firefox gives its player an id that says nothing by itself.</summary>
        public static (string Name, string ProgramPath) OfAppId(string appId) => _byAppId.GetOrAdd(appId, id =>
        {
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application", true));
            dynamic item = shell.NameSpace("shell:AppsFolder").ParseName(id);
            return item == null ? (null, null) : ((string)item.Name, item.ExtendedProperty("System.Link.TargetParsingPath") as string);
        });

        /// <summary>The program file of the window's process, or "" when it cannot be read.</summary>
        public static string ExePathOf(IntPtr h)
        {
            try { return ExeOf(PidOf(h)); }
            catch { return ""; }
        }

        /// <summary>What the program of a task calls itself, for a task that need not have a window. Null while the drive
        /// its file lies on has not answered (2 Jan 2027); asked again later, the name is there when it has.</summary>
        public static string OfTask(int pid, string exe)
        {
            string name = exe.Contains("\\WindowsApps\\", StringComparison.OrdinalIgnoreCase) ? StoreName((uint)pid) : null;
            return string.IsNullOrWhiteSpace(name) ? DescriptionSoon(exe) : name;
        }

        private static uint PidOf(IntPtr h)
        {
            GetWindowThreadProcessId(h, out uint pid);
            return pid;
        }

        private static uint CoreWindowPid(IntPtr frame, uint hostPid)
        {
            uint found = 0;
            EnumChildWindows(frame, (child, _) =>
            {
                uint pid = PidOf(child);
                if (pid == 0 || pid == hostPid) return true;
                var cls = new StringBuilder(64);
                GetClassName(child, cls, cls.Capacity);
                if (!string.Equals(cls.ToString(), CoreWindowClass, StringComparison.Ordinal)) return true;
                found = pid;
                return false;
            }, IntPtr.Zero);
            return found;
        }

        private static string ExeOf(uint pid)
        {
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

        private static string AppIdOf(uint pid)
        {
            if (pid == 0) return null;
            IntPtr hp = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (hp == IntPtr.Zero) return null;
            try
            {
                uint len = 256;
                var sb = new StringBuilder((int)len);
                return GetApplicationUserModelId(hp, ref len, sb) == 0 && sb.Length > 0 ? sb.ToString() : null;
            }
            finally { CloseHandle(hp); }
        }

        /// <summary>The Store app's display name, from the process's app id (null for an ordinary program).</summary>
        private static string StoreName(uint pid)
        {
            string id = AppIdOf(pid);
            if (id == null) return null;
            try { return ManagedShell.UWPInterop.StoreAppHelper.AppList.GetAppByAumid(id)?.DisplayName; }
            catch { return null; }
        }

        /// <summary>Aesop Fenestra's programs have no description of their own, and their windows are Android apps, so the
        /// bars showed "aesopfenestraw" beside the app's name (F6). Null for any other program.</summary>
        public static string OfAesopFenestra(string exe) =>
            Path.GetFileNameWithoutExtension(exe ?? "").StartsWith("aesopfenestra", StringComparison.OrdinalIgnoreCase) ? "Aesop Fenestra" : null;

        /// <summary>How long a caller waits for a program file to be read.</summary>
        private const int DescriptionWaitMs = 300;

        private static readonly ConcurrentDictionary<string, Task<string>> _reading = new ConcurrentDictionary<string, Task<string>>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Reads a program file's name; the tests put a drive that does not answer here.</summary>
        internal static Func<string, string> ReadDescription = DescriptionOrFile;

        /// <summary><see cref="DescriptionOrFile"/> for a caller that must not wait for a drive (2 Jan 2027): the file is
        /// read on another thread, one read per file at a time, and the caller waits a short while for it, once. Null
        /// while a drive that does not answer has not given it; asked again later, the name is there when it has.</summary>
        private static string DescriptionSoon(string exe)
        {
            if (string.IsNullOrEmpty(exe)) return null;
            bool asked = _reading.TryGetValue(exe, out Task<string> read);
            if (!asked) _reading[exe] = read = Task.Run(() => ReadDescription(exe));
            if (asked ? !read.IsCompleted : !read.Wait(DescriptionWaitMs)) return null;
            _reading.TryRemove(exe, out _);
            return read.Result;
        }

        private static string DescriptionOrFile(string exe)
        {
            if (string.IsNullOrEmpty(exe)) return null;
            string own = OfAesopFenestra(exe);
            if (own != null) return own;
            string name = null;
            try
            {
                if (File.Exists(exe)) name = FileVersionInfo.GetVersionInfo(exe).FileDescription;
            }
            catch { }
            if (string.IsNullOrWhiteSpace(name)) name = Path.GetFileNameWithoutExtension(exe);
            return name.Trim();
        }
    }
}
