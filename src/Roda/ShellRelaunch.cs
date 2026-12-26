// Roda addition (new file, 9 Dec 2026). Licensed under the Apache License 2.0. Desktop build only.
// The owner, 9 Dec 2026 ("Both, B and A"): an AI thread started Roda from its own shell, the thread was archived, the app
// ended the thread's processes and Roda with them, and Explorer's taskbar was left on auto-hide (1807A puts it back only
// at the next Roda start; a Roda a thread starts has no watchdog). So a Roda whose parent is not the shell's Explorer
// asks the running Explorer desktop to start it again (ShellRelaunchRule says when) and ends. The new copy is then
// Explorer's child, outside the thread's job and process tree, and survives the thread.
// It also leaves the AI app's container: a process the Claude desktop app starts has its %LOCALAPPDATA% writes sent to
// the app's private copy (Packages\Claude_...\LocalCache\Local\Roda, tested 9 Dec 2026), so a Roda started by a thread
// kept its settings, logs and its taskbar note (TaskbarNote) where the user's own Roda never sees them.
//
// "explorer.exe <path>" is not enough: that starts a short-lived explorer.exe copy in the caller's job, and the program
// becomes its child (tested 9 Dec 2026). The desktop's own shell view is used instead: ShellWindows.FindWindowSW
// (desktop) -> IShellBrowser -> IShellView -> its background object -> Application.ShellExecute, which runs in the
// Explorer that owns the desktop (the method Microsoft documents for starting a program "as the desktop user").

#if !RODAPE
using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using Roda.Common;

namespace Roda
{
    internal static class ShellRelaunch
    {
        /// <summary>True when Explorer was asked to start a new copy: this one then ends at once.</summary>
        internal static bool TryRelaunchViaShell(string[] args)
        {
            try
            {
                int shellPid = ShellProcessId();
                string shellName = NameOf(shellPid);
                int parentPid = ParentProcessId();
                string parentName = NameOf(parentPid);
                if (!ShellRelaunchRule.ShouldRelaunch(args, Debugger.IsAttached, shellPid, shellName, parentPid, parentName))
                {
                    return false;
                }

                string exe = Environment.ProcessPath;
                if (string.IsNullOrEmpty(exe)) return false;
                string arguments = ShellRelaunchRule.BuildArguments(args);
                ShellExecuteInExplorer(exe, arguments, Path.GetDirectoryName(exe));
                Log($"Started by {parentName ?? "an ended process"} ({parentPid}), not by Explorer ({shellPid}): " +
                    "asked Explorer to start Roda again, so it does not end with its starter.");
                return true;
            }
            catch (Exception ex)
            {
                Log($"Could not have Explorer start Roda ({ex.GetType().Name}: {ex.Message}); this copy goes on.");
                return false;
            }
        }

        private static void ShellExecuteInExplorer(string file, string arguments, string folder)
        {
            var windows = (IShellWindows)Activator.CreateInstance(Type.GetTypeFromCLSID(CLSID_ShellWindows, true));
            try
            {
                object location = CSIDL_DESKTOP;
                object root = null;
                object desktop = windows.FindWindowSW(ref location, ref root, SWC_DESKTOP, out _, SWFO_NEEDDISPATCH);
                if (desktop == null) throw new InvalidOperationException("no desktop window found");
                var services = (IServiceProvider)desktop;
                Guid sid = SID_STopLevelBrowser, iid = typeof(IShellBrowser).GUID;
                var browser = (IShellBrowser)services.QueryService(ref sid, ref iid);
                IShellView view = browser.QueryActiveShellView();
                Guid dispatch = IID_IDispatch;
                object background = view.GetItemObject(SVGIO_BACKGROUND, ref dispatch);
                object application = background.GetType().InvokeMember("Application", BindingFlags.GetProperty, null, background, null);
                application.GetType().InvokeMember("ShellExecute", BindingFlags.InvokeMethod, null, application,
                    new object[] { file, arguments, folder, "open", SW_SHOWNORMAL });
            }
            finally
            {
                Marshal.ReleaseComObject(windows);
            }
        }

        private static int ShellProcessId()
        {
            IntPtr shell = GetShellWindow();
            if (shell == IntPtr.Zero) return 0;
            GetWindowThreadProcessId(shell, out uint pid);
            return (int)pid;
        }

        private static int ParentProcessId()
        {
            var info = new PROCESS_BASIC_INFORMATION();
            int status = NtQueryInformationProcess(Process.GetCurrentProcess().Handle, 0, ref info,
                Marshal.SizeOf<PROCESS_BASIC_INFORMATION>(), out _);
            return status == 0 ? (int)info.InheritedFromUniqueProcessId : 0;
        }

        private static string NameOf(int pid)
        {
            if (pid == 0) return null;
            try
            {
                using var p = Process.GetProcessById(pid);
                return p.ProcessName;
            }
            catch { return null; }   // already ended
        }

        private static void Log(string line)
        {
            try
            {
                Directory.CreateDirectory(RodaPaths.LogsFolder);
                string path = Path.Combine(RodaPaths.LogsFolder, "roda-start.txt");
                var info = new FileInfo(path);
                if (info.Exists && info.Length > 64 * 1024) File.Move(path, path + ".old", true);
                File.AppendAllText(path, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {line}{Environment.NewLine}");
            }
            catch { }
        }

        private static readonly Guid CLSID_ShellWindows = new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39");
        private static readonly Guid SID_STopLevelBrowser = new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837");
        private static readonly Guid IID_IDispatch = new Guid("00020400-0000-0000-C000-000000000046");
        private const int CSIDL_DESKTOP = 0;
        private const int SWC_DESKTOP = 8;
        private const int SWFO_NEEDDISPATCH = 1;
        private const uint SVGIO_BACKGROUND = 0;
        private const int SW_SHOWNORMAL = 1;

        [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
        [DllImport("ntdll.dll")] private static extern int NtQueryInformationProcess(IntPtr process, int infoClass,
            ref PROCESS_BASIC_INFORMATION info, int length, out int returned);

        [StructLayout(LayoutKind.Sequential)]
        private struct PROCESS_BASIC_INFORMATION
        {
            public IntPtr ExitStatus;
            public IntPtr PebBaseAddress;
            public IntPtr AffinityMask;
            public IntPtr BasePriority;
            public IntPtr UniqueProcessId;
            public IntPtr InheritedFromUniqueProcessId;
        }

        // Only the members up to the ones used are named; the rest keep their places in the interface (vtable order).
        [ComImport, Guid("85CB6900-4D95-11CF-960C-0080C7F4EE85"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
        private interface IShellWindows
        {
            int Count { get; }
            [return: MarshalAs(UnmanagedType.IDispatch)] object Item([In, MarshalAs(UnmanagedType.Struct)] object index);
            [return: MarshalAs(UnmanagedType.IUnknown)] object _NewEnum();
            int Register([MarshalAs(UnmanagedType.IDispatch)] object window, int hwnd, int swClass);
            int RegisterPending(int threadId, [In, MarshalAs(UnmanagedType.Struct)] ref object location,
                [In, MarshalAs(UnmanagedType.Struct)] ref object root, int swClass);
            void Revoke(int cookie);
            void OnNavigate(int cookie, [In, MarshalAs(UnmanagedType.Struct)] ref object location);
            void OnActivated(int cookie, [MarshalAs(UnmanagedType.VariantBool)] bool active);
            [return: MarshalAs(UnmanagedType.IDispatch)]
            object FindWindowSW([In, MarshalAs(UnmanagedType.Struct)] ref object location,
                [In, MarshalAs(UnmanagedType.Struct)] ref object root, int swClass, out int hwnd, int options);
        }

        [ComImport, Guid("6D5140C1-7436-11CE-8034-00AA006009FA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IServiceProvider
        {
            [return: MarshalAs(UnmanagedType.IUnknown)] object QueryService(ref Guid service, ref Guid riid);
        }

        [ComImport, Guid("000214E2-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellBrowser
        {
            void GetWindow(out IntPtr hwnd);
            void ContextSensitiveHelp(int enterMode);
            void InsertMenusSB(IntPtr menu, IntPtr widths);
            void SetMenuSB(IntPtr menu, IntPtr olemenu, IntPtr activeObject);
            void RemoveMenusSB(IntPtr menu);
            void SetStatusTextSB(IntPtr text);
            void EnableModelessSB(int enable);
            void TranslateAcceleratorSB(IntPtr msg, short id);
            void BrowseObject(IntPtr pidl, uint flags);
            void GetViewStateStream(uint mode, out IntPtr stream);
            void GetControlWindow(uint id, out IntPtr hwnd);
            void SendControlMsg(uint id, uint msg, IntPtr wParam, IntPtr lParam, out IntPtr result);
            IShellView QueryActiveShellView();
        }

        [ComImport, Guid("000214E3-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellView
        {
            void GetWindow(out IntPtr hwnd);
            void ContextSensitiveHelp(int enterMode);
            [PreserveSig] int TranslateAccelerator(IntPtr msg);
            void EnableModeless(int enable);
            void UIActivate(uint state);
            void Refresh();
            void CreateViewWindow(IntPtr previous, IntPtr settings, IntPtr browser, IntPtr rect, out IntPtr hwnd);
            void DestroyViewWindow();
            void GetCurrentInfo(IntPtr settings);
            void AddPropertySheetPages(uint reserved, IntPtr callback, IntPtr lParam);
            void SaveViewState();
            void SelectItem(IntPtr pidl, uint flags);
            [return: MarshalAs(UnmanagedType.Interface)] object GetItemObject(uint item, ref Guid riid);
        }
    }
}
#endif
