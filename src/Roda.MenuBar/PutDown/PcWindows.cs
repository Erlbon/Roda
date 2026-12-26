// Roda addition (new file, 25 Dec 2026, card 4253A). Licensed under the Apache License 2.0, like the rest of this tree.
// The real windows, for putting a job down and picking it up. This is the only place that asks a window to close, starts a
// program or moves a window. A window is only ever asked, with the ordinary close messages; nothing here ends a program.
// Call it off the UI thread, on one with COM started.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Windows;
using ManagedShell.Common.Helpers;
using Roda.AppGrabber;
using Roda.Common;
using Roda.Interop;
using Roda.Machines;

namespace Roda.MenuBar.PutDown
{
    /// <summary>What putting down and picking up need of the PC's windows. The tests bring made-up ones.</summary>
    public interface IJobWindows
    {
        /// <summary>Every open window, on any desktop.</summary>
        List<JobWindow> Open();

        List<PlannedWindow> Plan(IEnumerable<JobWindow> windows);

        /// <summary>The window is still there, or a question of its program's is.</summary>
        bool IsOpen(WindowMark window);

        /// <summary>It is hidden, and its program goes on.</summary>
        bool IsHidden(WindowMark window);

        /// <summary>Asks it to close, after another look whether it may be; returns why it was not asked, in English, or null.</summary>
        string Ask(WindowMark window);

        /// <summary>Starts the item's program with its file or folder; returns why it did not, in English, or null.</summary>
        string Start(JobItem item);

        void Place(WindowMark window, JobPlace place);
    }

    internal sealed class PcWindows : IJobWindows
    {
        private readonly Func<List<IntPtr>> _handles, _withProgress;

        /// <param name="handles">The windows on every desktop.</param>
        /// <param name="withProgress">Those that show their progress on the taskbar.</param>
        public PcWindows(Func<List<IntPtr>> handles, Func<List<IntPtr>> withProgress)
        {
            _handles = handles;
            _withProgress = withProgress;
        }

        public List<JobWindow> Open()
        {
            Dictionary<long, List<string>> explorer = null;
            List<JobWindow> open = _handles().Select(Look).Where(w => w != null).ToList();
            bool oneDossier = open.Count(w => w.IsFolderWindow && !w.IsExplorer) == 1;   // Dossier's settings file knows one folder
            return open.Select(w =>
            {
                if (!w.IsFolderWindow) return w;
                if (w.IsExplorer) return w with { Folders = (explorer ??= ExplorerFolders()).TryGetValue(w.Mark.Handle, out List<string> tabs) ? tabs : new List<string>() };
                string folder = oneDossier ? DialogFolders.NowInDossier(DialogFolders.DossierSettings) : null;
                return IsFolder(folder) ? w with { Folders = new[] { folder } } : w;
            }).ToList();
        }

        private static JobWindow Look(IntPtr h)
        {
            uint pid = WindowInterop.GetProcessId(h);
            JobPlace place = PlaceOf(h);
            if (pid == 0 || place == null) return null;   // gone meanwhile
            string program = WindowInterop.GetProcessImagePath(pid) ?? "";
            string appId = ProgramNames.AppIdOf(h, program);
            DateTime started = StartOf((int)pid);
            return new JobWindow
            {
                Mark = new WindowMark(h.ToInt64(), (int)pid, started.Ticks), Started = started,
                // the frame of a Store app that does not say which one it is
                Program = appId == null && Path.GetFileName(program).Equals("ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase) ? "" : program,
                AppId = appId, ProgramName = ProgramNames.Resolve(h, program) ?? Path.GetFileNameWithoutExtension(program),
                Class = WindowInterop.GetWindowClassName(h), Title = WindowInterop.GetWindowTitle(h), Place = place,
            };
        }

        public List<PlannedWindow> Plan(IEnumerable<JobWindow> windows)
        {
            List<OpenedItem> opened = OpenedList.Read(OpenedList.WindowsFolder, default);
            List<string> office = null;
            return Judged(windows).Select(w =>
            {
                IEnumerable<string> own = StartedWith(w.Mark.Process);
                if (w.ProgramFile.ToLowerInvariant() is "winword.exe" or "excel.exe" or "powerpnt.exe") own = own.Concat(office ??= OpenInOffice());
                return WindowRules.Plan(w with { OwnFiles = own.ToList() }, opened);
            }).ToList();
        }

        /// <summary>The windows with what decides whether they may be asked to close, as it is now.</summary>
        private List<JobWindow> Judged(IEnumerable<JobWindow> windows)
        {
            WindowsRegistrations registered = WindowsRegistrations.Read();
            HashSet<int> working = _withProgress().Select(h => (int)WindowInterop.GetProcessId(h)).ToHashSet();
            List<JobWindow> known = windows.Select(w => w with
            {
                AboveRoda = !Environment.IsPrivilegedProcess && WindowInterop.IsElevated((uint)w.Mark.Process) != false,
                Browser = registered.For(w.Program)?.Contains("WebBrowser") == true,
                Working = working.Contains(w.Mark.Process),
            }).ToList();
            // last: the progress is read on Roda's own thread, which can keep this waiting while a question comes up
            List<ShownBox> boxes = Boxes();
            return known.Select(w => WindowRules.Among(w with { Blocked = !IsWindowEnabled((IntPtr)w.Mark.Handle), Owned = IsOwned((IntPtr)w.Mark.Handle) }, boxes)).ToList();
        }

        /// <summary>It belongs to a window that is seen, or that takes no input. A program's main window can belong to one that is
        /// hidden or has no size, as in programs made with Visual Basic 6; that says nothing.</summary>
        private static bool IsOwned(IntPtr h)
        {
            IntPtr owner = WindowInterop.GetWindow(h, WindowInterop.GW_OWNER);
            return owner != IntPtr.Zero && (!IsWindowEnabled(owner) || WindowInterop.IsWindowVisible(owner) && GetWindowRect(owner, out RECT r) && r.Right > r.Left && r.Bottom > r.Top);
        }

        /// <summary>The windows of every program that can keep others open, Roda's too, on every desktop, minimised ones too.</summary>
        private static List<ShownBox> Boxes()
        {
            var found = new List<ShownBox>();
            EnumWindows((h, _) =>
            {
                string windowClass = WindowInterop.GetWindowClassName(h);
                if (!WindowInterop.IsWindowVisible(h)) return true;
                long style = WindowInterop.GetWindowLongPtr(h, WindowInterop.GWL_EXSTYLE).ToInt64(), over = WindowInterop.GetWindow(h, WindowInterop.GW_OWNER).ToInt64();
                // a shadow or a glowing edge is a window too, and never takes input
                bool plain = (style & (WindowInterop.WS_EX_TOOLWINDOW | WS_EX_TRANSPARENT)) == 0, takesNoInput = plain && !IsWindowEnabled(h);
                bool ownedWithButton = plain && over != 0 && (style & WindowInterop.WS_EX_APPWINDOW) != 0;
                if (!WindowRules.IsBox(windowClass) && !takesNoInput && !ownedWithButton) return true;
                uint process = WindowInterop.GetProcessId(h);
                found.Add(new ShownBox(windowClass, Path.GetFileName(WindowInterop.GetProcessImagePath(process) ?? ""), (int)process, over, takesNoInput));
                return true;
            }, IntPtr.Zero);
            return found;
        }

        private static DateTime StartOf(int pid)
        {
            try
            {
                using Process p = Process.GetProcessById(pid);
                return p.StartTime;
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception) { return default; }   // gone, or Windows does not say
        }

        // ---- what a window has open ----

        private static bool IsFolder(string path) => Path.IsPathFullyQualified(path ?? "") && Directory.Exists(path);

        /// <summary>The folder of each tab of each Explorer window. A place that is no folder, as This PC, is left out.</summary>
        private static Dictionary<long, List<string>> ExplorerFolders()
        {
            var found = new Dictionary<long, List<string>>();
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application", true));
            dynamic windows = shell.Windows();
            for (int i = 0; i < (int)windows.Count; i++)
            {
                try
                {
                    dynamic window = windows.Item(i);
                    if (window == null) continue;
                    long handle = Convert.ToInt64(window.HWND);
                    string path = window.Document.Folder.Self.Path;
                    if (!IsFolder(path)) continue;
                    if (!found.TryGetValue(handle, out List<string> tabs)) found[handle] = tabs = new List<string>();
                    tabs.Add(path);
                }
                catch (Exception ex) when (ex is COMException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException) { }   // closing, or still opening
            }
            return found;
        }

        /// <summary>The files and folders a program was given when it was started. The rest of its command line can hold a
        /// password, so it goes no further than this.</summary>
        private static List<string> StartedWith(int pid)
        {
            var found = new List<string>();
            string line = Remote.CommandLineOf(pid);
            if (string.IsNullOrWhiteSpace(line)) return found;
            IntPtr parts = CommandLineToArgvW(line, out int count);
            if (parts == IntPtr.Zero) return found;
            try
            {
                for (int i = 1; i < count; i++)
                {
                    string part = Marshal.PtrToStringUni(Marshal.ReadIntPtr(parts, i * IntPtr.Size));
                    if (Path.IsPathFullyQualified(part) && (File.Exists(part) || Directory.Exists(part))) found.Add(Path.GetFullPath(part));
                }
            }
            finally { LocalFree(parts); }
            return found;
        }

        /// <summary>The documents Word, Excel and PowerPoint have told Windows they have open.</summary>
        private static List<string> OpenInOffice()
        {
            var found = new List<string>();
            if (GetRunningObjectTable(0, out IRunningObjectTable table) != 0 || CreateBindCtx(0, out IBindCtx context) != 0) return found;
            table.EnumRunning(out IEnumMoniker each);
            var one = new IMoniker[1];
            while (each.Next(1, one, IntPtr.Zero) == 0)
            {
                try
                {
                    one[0].GetDisplayName(context, null, out string name);
                    if (Path.IsPathFullyQualified(name) && File.Exists(name)) found.Add(name);
                }
                catch (Exception ex) when (ex is COMException or UnauthorizedAccessException or NotImplementedException) { }   // another program's, with no name to give
            }
            return found;
        }

        // ---- closing ----

        public bool IsOpen(WindowMark window)
        {
            var h = (IntPtr)window.Handle;
            if (!IsThere(window)) return false;
            if (WindowInterop.IsWindowVisible(h)) return true;
            // hidden, not closed: a program that goes on by the clock; or one that asks something first
            bool asks = false;
            EnumWindows((other, _) =>
            {
                asks |= WindowInterop.IsWindowVisible(other) && WindowInterop.GetProcessId(other) == window.Process
                    && (WindowInterop.GetWindow(other, WindowInterop.GW_OWNER) == h || WindowInterop.GetWindowClassName(other) == "#32770");
                return !asks;
            }, IntPtr.Zero);
            return asks;
        }

        private static bool IsThere(WindowMark window) =>
            IsWindow((IntPtr)window.Handle) && WindowInterop.GetProcessId((IntPtr)window.Handle) == window.Process && StartOf(window.Process).Ticks == window.Started;

        public bool IsHidden(WindowMark window) => IsThere(window) && !WindowInterop.IsWindowVisible((IntPtr)window.Handle);

        public string Ask(WindowMark window)
        {
            var h = (IntPtr)window.Handle;
            JobWindow now = Look(h);
            if (now?.Mark != window) return null;   // gone meanwhile
            if (WindowRules.StaysOpen(Judged(new[] { now })[0]) is string why) return why;
            // WM_CLOSE closes only one tab of an Explorer window; its cross and Alt+F4 send this, which closes them all
            bool explorer = WindowInterop.GetWindowClassName(h) == "CabinetWClass";
            return PostMessage(h, explorer ? WM_SYSCOMMAND : WM_CLOSE, explorer ? SC_CLOSE : IntPtr.Zero, IntPtr.Zero) ? null : "Windows did not let Roda ask it.";
        }

        // ---- opening ----

        public string Start(JobItem item)
        {
            if (item.Kind != JobKind.Program && !File.Exists(item.Path) && !Directory.Exists(item.Path)) return "It is not there any more, or its drive is away.";
            string given = item.Path == null ? "" : FileManagerChoice.Arguments(item.Program ?? "", item.Path);
            const string didNot = "The program did not start.";
            if (item.AppId != null)
            {
                if (item.Path == null) return ShellHelper.StartProcess("appx:" + item.AppId) ? null : didNot;
                var starter = (IApplicationActivationManager)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("45BA127D-10A8-46EA-8AB7-56EA9078943C"), true));
                return starter.ActivateApplication(item.AppId, given, 0, out _) >= 0 ? null : didNot;
            }
            if (!File.Exists(item.Program)) return "The program is not there any more.";
            // Dossier shows a file in its folder unless it is told to open it
            if (item.Kind == JobKind.File && FileManagerChoice.IsDossier(item.Program)) given = "open " + given;
            return ShellHelper.StartProcess(item.Program, given) ? null : didNot;
        }

        private static JobPlace PlaceOf(IntPtr h)
        {
            var place = new WINDOWPLACEMENT { length = Marshal.SizeOf<WINDOWPLACEMENT>() };
            if (!GetWindowPlacement(h, ref place) || !GetWindowRect(h, out RECT r)) return null;
            JobShown shown = place.showCmd switch { SW_SHOWMINIMIZED => JobShown.Minimised, SW_SHOWMAXIMIZED => JobShown.Maximised, _ => JobShown.Normal };
            if (shown == JobShown.Normal) return new JobPlace(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top, shown);   // a snapped window's normal place is elsewhere
            r = place.normal;
            // Windows counts this place from the work area's corner
            System.Windows.Forms.Screen screen = System.Windows.Forms.Screen.FromRectangle(System.Drawing.Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom));
            return new JobPlace(r.Left + screen.WorkingArea.Left - screen.Bounds.Left, r.Top + screen.WorkingArea.Top - screen.Bounds.Top, r.Right - r.Left, r.Bottom - r.Top, shown);
        }

        // each call only leaves word with the window: a program that hangs must not hold Roda
        public void Place(WindowMark window, JobPlace place)
        {
            var h = (IntPtr)window.Handle;
            Rect at = WindowRules.Fit(place, System.Windows.Forms.Screen.AllScreens.OrderByDescending(s => s.Primary)
                .Select(s => new Rect(s.WorkingArea.X, s.WorkingArea.Y, s.WorkingArea.Width, s.WorkingArea.Height)).ToList());
            if (PlaceOf(h)?.Shown is JobShown.Maximised or JobShown.Minimised) ShowWindowAsync(h, SW_SHOWNOACTIVATE);
            SetWindowPos(h, IntPtr.Zero, (int)at.X, (int)at.Y, (int)at.Width, (int)at.Height, SWP_NOZORDER | SWP_NOACTIVATE | SWP_ASYNCWINDOWPOS);
            if (place.Shown != JobShown.Normal) ShowWindowAsync(h, place.Shown == JobShown.Maximised ? SW_SHOWMAXIMIZED : SW_SHOWMINNOACTIVE);
        }

        private static readonly IntPtr SC_CLOSE = 0xF060;
        private const uint WM_CLOSE = 0x0010, WM_SYSCOMMAND = 0x0112, SWP_NOZORDER = 0x0004, SWP_NOACTIVATE = 0x0010, SWP_ASYNCWINDOWPOS = 0x4000;
        private const long WS_EX_TRANSPARENT = 0x20;
        private const int SW_SHOWMINIMIZED = 2, SW_SHOWMAXIMIZED = 3, SW_SHOWNOACTIVATE = 4, SW_SHOWMINNOACTIVE = 7;

        [ComImport, Guid("2E941141-7F97-4756-BA1D-9DECDE894A3D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IApplicationActivationManager
        {
            [PreserveSig] int ActivateApplication([MarshalAs(UnmanagedType.LPWStr)] string appId, [MarshalAs(UnmanagedType.LPWStr)] string arguments, int options, out uint process);
        }

        private delegate bool EnumWindowsProc(IntPtr window, IntPtr l);
        [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] private struct WINDOWPLACEMENT { public int length, flags, showCmd, minX, minY, maxX, maxY; public RECT normal; }

        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc each, IntPtr l);
        [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr window);
        [DllImport("user32.dll")] private static extern bool IsWindowEnabled(IntPtr window);
        [DllImport("user32.dll", EntryPoint = "PostMessageW")] private static extern bool PostMessage(IntPtr window, uint message, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] private static extern bool ShowWindowAsync(IntPtr window, int how);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out RECT rect);
        [DllImport("user32.dll")] private static extern bool GetWindowPlacement(IntPtr window, ref WINDOWPLACEMENT place);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr CommandLineToArgvW(string line, out int count);
        [DllImport("kernel32.dll")] private static extern IntPtr LocalFree(IntPtr memory);
        [DllImport("ole32.dll")] private static extern int GetRunningObjectTable(int reserved, out IRunningObjectTable table);
        [DllImport("ole32.dll")] private static extern int CreateBindCtx(int reserved, out IBindCtx context);
    }
}
