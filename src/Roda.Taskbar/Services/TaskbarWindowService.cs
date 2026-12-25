// RodaPE: changed file (Cairo Shell v0.4.434, Apache-2.0); changes marked "RodaPE change".
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using Roda.AppGrabber;
using Roda.Application.Interfaces;
using Roda.Common;
using Roda.Infrastructure.ObjectModel;
using Roda.Infrastructure.Services;
using Roda.Taskbar.SupportingClasses;
using ManagedShell.AppBar;
using ManagedShell.Common.Helpers;
using ManagedShell.Common.Logging;
using ManagedShell.WindowsTasks;
using static ManagedShell.Interop.NativeMethods;

namespace Roda.Taskbar.Services
{
    public class TaskbarWindowService : AppBarWindowService
    {
        private readonly IAppGrabber _appGrabber;
        private readonly IDesktopManager _desktopManager;
        private readonly ICommandService _commandService;

        private bool tasksInitialized;

        private readonly DispatcherTimer _looks = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        private int _looksLeft;
        private bool _letOut;

        public TaskbarWindowService(IRodaApplication rodaApplication,
            AppBarEventService appBarEventService,
            ShellManagerService shellManagerService,
            IWindowManager windowManager,
            IDesktopManager desktopManager, 
            IAppGrabber appGrabber,
            ICommandService commandService,
            Settings settings) 
            : base(rodaApplication, appBarEventService, shellManagerService, windowManager, settings)
        {
            // RodaPE change (2 Dec 2026, card 413): Cairo's old Taskbar is deleted. desktopManager and commandService
            // are kept in the constructor so the DI container resolves services in the same order as before.
            _appGrabber = appGrabber;
            _desktopManager = desktopManager;
            _commandService = commandService;

            EnableMultiMon = _settings.EnableTaskbarMultiMon;
            EnableService = _settings.EnableTaskbar;

            _looks.Tick += (s, e) => LookAtExplorersTaskbars();
            _windowManager.ScreensChanged += SeeThatExplorerHides;

            if (EnableService)
            {
                initTasks();
                // Roda addition (8 Dec 2026): fine start-up laps. Hiding Explorer's taskbar takes 1-1.6 s while Explorer
                // runs beside Roda (Windows moves every window's work area); with Roda as the shell there is none to hide.
                Roda.Common.Logging.StartupMarks.Mark("commands: window list");
                _shellManager.ExplorerHelper.HideExplorerTaskbar = true;
                Roda.Common.Logging.StartupMarks.Mark("commands: hide Explorer's taskbar");
                SeeThatExplorerHides(null, null);
            }
        }

        protected override void HandleSettingChange(string setting)
        {
            switch (setting)
            {
                case "EnableTaskbar":
                    if (_settings.EnableTaskbar)
                    {
                        initTasks();
                    }
                    _shellManager.ExplorerHelper.HideExplorerTaskbar = _settings.EnableTaskbar;

                    HandleEnableServiceChanged(_settings.EnableTaskbar);
                    break;
                case "EnableTaskbarMultiMon":
                    HandleEnableMultiMonChanged(_settings.EnableTaskbarMultiMon);
                    break;
                case "TaskbarMode":
                    MakeWindowsAgain();   // a bar that hides needs a see-through window, and an open window cannot become one
                    break;
                case "TaskbarGroupingStyle":
                    _shellManager.Tasks.SetTaskCategoryProvider(getTaskCategoryProvider());
                    break;
            }
        }

        protected override void OpenWindow(AppBarScreen screen)
        {
            // RodaPE change: the RodaPE window bar (RodaBar) in place of Cairo's dock (the owner, 1 Dec 2026, question 110B).
            // RodaPE change (2 Dec 2026, card 413): Cairo's Taskbar class and its dock parts are deleted (git history keeps them),
            // as is the auto-hide hand-off between bars.
            // Roda change (5 Dec 2026, 1621B): no Programs list for RodaBar any more; its pinned programs (card 489) are gone
            Roda.Common.Logging.StartupMarks.Mark("before window bar");   // Roda addition (8 Dec 2026): fine start-up laps
            RodaAppBarWindow newTaskbar = new RodaBar(_rodaApplication, _shellManager, _windowManager, _settings, screen, _settings.TaskbarMode)
            {
                OpenSettings = () => _commandService.InvokeCommand("OpenRodaSettings", ("TabIdentifier", "windowbar"))   // 3010A
            };
            Roda.Common.Logging.StartupMarks.Mark("window bar made");
            Windows.Add(newTaskbar);
            newTaskbar.Show();
            Roda.Common.Logging.StartupMarks.Mark("window bar shown");
        }

        private void SeeThatExplorerHides(object sender, WindowManagerEventArgs e)
        {
            _looksLeft = 16;
            _looks.Start();
        }

        /// <summary>
        /// Explorer keeps a list of which bar hides itself at which edge of which screen. When the main screen or the arrangement
        /// of the screens changes, one of its taskbars can stay on the list for the screen it came from. The taskbar that stands
        /// there now is then not let onto the list: it does not hide, and its height stays empty under Roda's bar. So for 16
        /// seconds after each change such old entries are taken away: mostly before Explorer is done with the change, so the new
        /// taskbar comes onto the list by itself. If one still takes its space after 10 seconds, Explorer's taskbars are let out
        /// and told to hide once more.
        /// </summary>
        private void LookAtExplorersTaskbars()
        {
            if (--_looksLeft <= 0) _looks.Stop();
            ExplorerHelper explorer = _shellManager.ExplorerHelper;
            if (!explorer.HideExplorerTaskbar) return;   // never set with Roda as the shell

            if (_letOut)   // a second ago: its taskbars need about that long to take it in
            {
                explorer.SetTaskbarState(ABState.AutoHide);
                explorer.SetTaskbarVisibility((int)SetWindowPosFlags.SWP_HIDEWINDOW);
                _letOut = false;
                return;
            }

            IntPtr mainTaskbar = WindowHelper.FindWindowsTray(_shellManager.NotificationArea?.Handle ?? IntPtr.Zero);
            var taskbars = new List<IntPtr> { mainTaskbar };
            for (IntPtr h = IntPtr.Zero; (h = FindWindowEx(IntPtr.Zero, h, "Shell_SecondaryTrayWnd", (string)null)) != IntPtr.Zero;) taskbars.Add(h);

            foreach (AppBarScreen screen in _windowManager.ScreenState)
            {
                IntPtr here = taskbars.Find(t => GetProp(t, "TaskbarMonitor") == screen.HMonitor);
                bool hides = here == IntPtr.Zero;
                for (int edge = (int)ABEdge.ABE_LEFT; edge <= (int)ABEdge.ABE_BOTTOM; edge++)
                {
                    if (!AskExplorer(mainTaskbar, (int)ABMsg.ABM_GETAUTOHIDEBAREX, mainTaskbar, edge, screen, out IntPtr listed)) return;   // busy: next time
                    if (listed == IntPtr.Zero) continue;
                    if (listed == here || !taskbars.Contains(listed)) hides = true;   // another program's bar there keeps it out for good
                    else AskExplorer(mainTaskbar, ABM_SETAUTOHIDEBAREX, listed, edge, screen, out _);
                }
                if (hides || _looksLeft is 0 or > 6) continue;

                Rect rodasBars = _shellManager.AppBarManager.GetWorkArea(screen, false, true, IntPtr.Zero);
                System.Drawing.Rectangle free = System.Windows.Forms.Screen.FromRectangle(screen.Bounds).WorkingArea;
                if (Math.Max(rodasBars.Height - free.Height, rodasBars.Width - free.Width) > 8) _letOut = true;   // less is rounding
            }
            if (!_letOut) return;
            ShellLogger.Info("Explorer's taskbar takes its space on one of the screens; it is told to hide once more");
            explorer.SetTaskbarState(ABState.Default);
        }

        /// <summary>An app bar message straight to Explorer. SHAppBarMessage finds Roda's own tray window first, and that answers
        /// for Roda's bars alone. No lParam: ABM_SETAUTOHIDEBAREX then takes the bar off the list.</summary>
        private static bool AskExplorer(IntPtr mainTaskbar, int message, IntPtr bar, int edge, AppBarScreen screen, out IntPtr answer)
        {
            var asked = new APPBARMSGDATAV3
            {
                abd = new APPBARDATAV2
                {
                    cbSize = Marshal.SizeOf<APPBARDATAV2>(),
                    hWnd = (uint)bar,
                    uEdge = (uint)edge,
                    rc = new Rect(screen.Bounds.Left, screen.Bounds.Top, screen.Bounds.Right, screen.Bounds.Bottom),
                },
                dwMessage = message,
                dwSourceProcessId = Environment.ProcessId,
            };
            GCHandle held = GCHandle.Alloc(asked, GCHandleType.Pinned);
            var sent = new COPYDATASTRUCT { cbData = Marshal.SizeOf<APPBARMSGDATAV3>(), lpData = held.AddrOfPinnedObject() };
            bool answered = SendMessageTimeout(mainTaskbar, (int)WM.COPYDATA, bar, ref sent, SMTO_ABORTIFHUNG, 200, out answer) != IntPtr.Zero;
            held.Free();
            return answered;
        }

        private const int ABM_SETAUTOHIDEBAREX = 12, SMTO_ABORTIFHUNG = 2;
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr SendMessageTimeout(IntPtr window, int message, IntPtr wParam, ref COPYDATASTRUCT lParam, int flags, int milliseconds, out IntPtr answer);

        public override void Dispose()
        {
            base.Dispose();
            _windowManager.ScreensChanged -= SeeThatExplorerHides;
            _looks.Stop();

            if (EnableService)
            {
                _shellManager.ExplorerHelper.HideExplorerTaskbar = false;
            }
        }

        private void initTasks()
        {
            if (tasksInitialized)
            {
                return;
            }

            _shellManager.Tasks.Initialize(getTaskCategoryProvider(), true);
            tasksInitialized = true;
        }

        private ITaskCategoryProvider getTaskCategoryProvider()
        {
            if (_settings.TaskbarGroupingStyle == 0)
            {
                return new AppGrabberTaskCategoryProvider(_appGrabber, _shellManager);
            }
            else
            {
                return new ApplicationTaskCategoryProvider();
            }
        }
    }
}
