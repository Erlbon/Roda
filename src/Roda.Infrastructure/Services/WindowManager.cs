using System;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Windows.Threading;
using Roda.Application.Interfaces;
using Roda.Infrastructure.ObjectModel;
using ManagedShell.AppBar;
using ManagedShell.Interop;
using Microsoft.Extensions.Logging;

namespace Roda.Infrastructure.Services
{
    public sealed class WindowManager : IWindowManager, IDisposable
    {
        private bool _isSettingDisplays;
        private bool hasCompletedInitialDisplaySetup;
        private int pendingDisplayEvents;
        private bool scaleChanged;
        private TaskbarCreatedMonitor _taskbarCreatedMonitor;
        private static readonly object displaySetupLock = new object();

        private readonly IRodaApplication _app;
        private readonly List<IWindowService> _windowServices = new List<IWindowService>();
        private readonly AppBarManager _appBarManager;
        private readonly ILogger<WindowManager> _logger;

        public event EventHandler<WindowManagerEventArgs> DwmChanged;
        public event EventHandler<WindowManagerEventArgs> ScreensChanged;
        public event EventHandler<EventArgs> TaskbarCreated;
        public event EventHandler<EventArgs> WorkAreaChanged;

        public bool IsSettingDisplays
        {
            get => _isSettingDisplays;
            set
            {
                if (value != _isSettingDisplays)
                {
                    _isSettingDisplays = value;

                    // when setting displays, flip AllowClose to true on AppBars so they will close if their screen goes away
                    if (_isSettingDisplays)
                    {
                        _appBarManager.SignalGracefulShutdown();
                    }
                    else
                    {
                        foreach (AppBarWindow window in _appBarManager.AppBars)
                        {
                            window.AllowClose = false;
                        }
                    }
                }
            }
        }

        public List<AppBarScreen> ScreenState { get; set; }

        public WindowManager(IRodaApplication app, ILogger<WindowManager> logger, ShellManagerService shellManagerService)
        {
            ScreenState = new List<AppBarScreen>();

            _app = app;
            _appBarManager = shellManagerService.ShellManager.AppBarManager;
            _logger = logger;

            // a timer to handle orphaned display events
            // RodaPE change (2 Dec 2026, card 447): the timer runs only while a display event is left waiting (it was
            // started here and ticked every 100 ms for the life of the program), and the unused second timer is gone.
            _notificationCheckTimer = new DispatcherTimer(DispatcherPriority.Background, System.Windows.Application.Current.Dispatcher)
            {
                Interval = new TimeSpan(0, 0, 0, 0, 100)
            };

            _notificationCheckTimer.Tick += NotificationCheck_Tick;
        }

        private readonly DispatcherTimer _notificationCheckTimer;

        private void NotificationCheck_Tick(object sender, EventArgs e)
        {
            if (!IsSettingDisplays && pendingDisplayEvents > 0)
            {
                _logger.LogDebug("Processing additional display events");
                ProcessDisplayChanges(WindowManagerEventReason.Reconciliation);
            }

            // RodaPE change (2 Dec 2026, card 447): nothing left waiting, so the timer stops until the next one
            if (pendingDisplayEvents <= 0)
            {
                _notificationCheckTimer.Stop();
            }
        }

        /// <summary>RodaPE change (2 Dec 2026, card 447): starts the check timer for an event that arrived while the
        /// displays were being set up (it is handled once that is done).</summary>
        private void StartNotificationCheck()
        {
            if (_notificationCheckTimer.Dispatcher.CheckAccess())
            {
                _notificationCheckTimer.Start();
            }
            else
            {
                _notificationCheckTimer.Dispatcher.BeginInvoke(new Action(_notificationCheckTimer.Start));
            }
        }
        
        public void RegisterWindowService(IWindowService service)
        {
            _windowServices.Add(service);
        }

        public void InitialSetup()
        {
            IsSettingDisplays = true;

            _taskbarCreatedMonitor = new TaskbarCreatedMonitor(this);
            DisplaySetup(WindowManagerEventReason.FirstRun);
            // Defer handling TaskbarCreated until after we have sent our own TaskbarCreated message
            _taskbarCreatedMonitor.HandleTaskbarCreated = true;

            hasCompletedInitialDisplaySetup = true;
            IsSettingDisplays = false;
        }

        public void NotifyDisplayChange(WindowManagerEventReason reason)
        {
            _logger.LogDebug($"Received {reason} notification");

            if (reason == WindowManagerEventReason.DwmChange)
            {
                lock (displaySetupLock)
                {
                    DwmChanged?.Invoke(this, new WindowManagerEventArgs());
                }
            }
            else
            {
                // Roda change (25 Dec 2026, 4276A): a bar can hear of its new scale while it is being moved for a work area
                // change. That change's reason was used for both, so the bar kept its old height and was cut off.
                if (reason == WindowManagerEventReason.DpiChange) scaleChanged = true;

                System.Threading.Interlocked.Increment(ref pendingDisplayEvents);

                if (!IsSettingDisplays)
                {
                    ProcessDisplayChanges(reason);
                }
                else
                {
                    StartNotificationCheck(); // RodaPE change (2 Dec 2026, card 447)
                }
            }
        }

        private bool HaveDisplaysChanged()
        {
            ResetScreenCache();

            if (SameScreens(ScreenState, AppBarScreen.FromAllScreens()))
            {
                _logger.LogDebug("No display changes");
                return false;
            }

            return true;
        }

        // a screen can keep its bounds and name and still get another HMONITOR, which the taskbar's per-monitor buttons follow
        internal static bool SameScreens(List<AppBarScreen> known, List<AppBarScreen> current)
        {
            if (known.Count != current.Count)
            {
                return false;
            }

            for (int i = 0; i < current.Count; i++)
            {
                if (!(known[i].Bounds == current[i].Bounds && known[i].DeviceName == current[i].DeviceName && known[i].Primary == current[i].Primary && known[i].HMonitor == current[i].HMonitor))
                {
                    return false;
                }
            }

            return true;
        }

        private void ProcessDisplayChanges(WindowManagerEventReason reason)
        {
            lock (displaySetupLock)
            {
                IsSettingDisplays = true;
                try
                {
                    while (System.Threading.Volatile.Read(ref pendingDisplayEvents) > 0)
                    {
                        bool newScale = scaleChanged;
                        scaleChanged = false;

                        if (HaveDisplaysChanged())
                        {
                            DisplaySetup(reason);
                        }
                        else if (reason != WindowManagerEventReason.WorkArea || newScale)
                        {
                            // if this is only a DPI change, screens will be the same but we still need to reposition
                            RefreshWindows(new WindowManagerEventArgs
                            {
                                DisplaysChanged = false,
                                IsFastSetup = false,
                                Reason = reason
                            });
                        }

                        System.Threading.Interlocked.Decrement(ref pendingDisplayEvents);
                    }
                }
                finally
                {
                    IsSettingDisplays = false;
                }
            }
        }

        private void ResetScreenCache()
        {
            // use reflection to empty screens cache
            // RodaPE change (2 Dec 2026, card 441): null check (the private field may not exist in a later .NET)
            // Roda change (6 Dec 2026, card 908): Windows Forms calls the cached list "screens" up to .NET 7 and
            // "s_screens" from .NET 8 on; try both names, newest first.
            const System.Reflection.BindingFlags staticPrivate = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
            foreach (string fieldName in new[] { "s_screens", "screens" })
            {
                var screensField = typeof(Screen).GetField(fieldName, staticPrivate);
                if (screensField != null)
                {
                    screensField.SetValue(null, null);
                    return;
                }
            }

            _logger.LogDebug("Screen list cache field not found (s_screens, screens); screen cache not reset");
        }

        /// <summary>
        /// Compares the system screen list to the screens associated with Roda windows, then creates or destroys windows as necessary.
        /// Runs at startup and when a WM_DEVICECHANGE, WM_DISPLAYCHANGE, or WM_DPICHANGED message is received by the MenuBar window on the primary display.
        /// </summary>
        private void DisplaySetup(WindowManagerEventReason reason)
        {
            if (reason != WindowManagerEventReason.FirstRun && !hasCompletedInitialDisplaySetup)
            {
                _logger.LogDebug("Display setup ran before startup completed, aborting");
                return;
            }

            _logger.LogDebug("Beginning display setup");

            List<string> sysScreens = new List<string>();
            List<string> openScreens = new List<string>();
            List<string> addedScreens = new List<string>();
            List<string> removedScreens = new List<string>();

            // update our knowledge of the displays present
            ScreenState = AppBarScreen.FromAllScreens();

            // enumerate screens based on currently open windows
            openScreens = GetOpenScreens();

            sysScreens = GetScreenDeviceNames();

            // if we have 1 display before and after, skip setup and just refresh with new primary screen information
            if (openScreens.Count == 1 && sysScreens.Count == 1)
            {
                RefreshWindows(new WindowManagerEventArgs
                {
                    DisplaysChanged = true,
                    IsFastSetup = true,
                    Reason = reason
                });

                _logger.LogDebug("Completed fast display setup");
                return;
            }

            // figure out which screens have been added
            foreach (string name in sysScreens)
            {
                if (!openScreens.Contains(name))
                {
                    addedScreens.Add(name);
                }
            }

            if (reason != WindowManagerEventReason.FirstRun)
            {
                // figure out which screens have been removed
                foreach (string name in openScreens)
                {
                    if (!sysScreens.Contains(name))
                    {
                        removedScreens.Add(name);
                    }
                }

                // abort if we have no screens or if we are removing all screens without adding new ones
                if (sysScreens.Count == 0 || (removedScreens.Count >= openScreens.Count && addedScreens.Count == 0))
                {
                    _logger.LogDebug("Aborted due to no displays present");
                    return;
                }

                // close windows associated with removed screens
                ProcessRemovedScreens(removedScreens);

                // refresh existing window screen properties with updated screen information
                RefreshWindows(new WindowManagerEventArgs
                {
                    DisplaysChanged = true,
                    IsFastSetup = false,
                    Reason = reason
                });
            }

            // open windows on newly added screens
            ProcessAddedScreens(addedScreens);

            _logger.LogDebug("Completed display setup");
        }

        #region Display setup helpers
        private List<string> GetOpenScreens()
        {
            List<string> openScreens = new List<string>();

            foreach (var windowService in _windowServices)
            {
                foreach (var window in windowService.Windows)
                {
                    if (window.Screen != null && !openScreens.Contains(window.Screen.DeviceName))
                    {
                        openScreens.Add(window.Screen.DeviceName);
                    }
                }
            }

            return openScreens;
        }

        private List<string> GetScreenDeviceNames()
        {
            List<string> sysScreens = new List<string>();

            foreach (var screen in ScreenState)
            {
                _logger.LogDebug($"{screen.DeviceName} found at {screen.Bounds} with area {screen.WorkingArea}; primary? {screen.Primary}");
                sysScreens.Add(screen.DeviceName);
            }

            return sysScreens;
        }

        private void ProcessRemovedScreens(List<string> removedScreens)
        {
            foreach (string name in removedScreens)
            {
                _logger.LogDebug("Removing windows associated with screen " + name);

                foreach (var windowService in _windowServices)
                {
                    windowService.HandleScreenRemoved(name);
                }
            }
        }

        private void RefreshWindows(WindowManagerEventArgs args)
        {
            _logger.LogDebug("Refreshing screen information for existing windows");

            foreach (var windowService in _windowServices)
            {
                windowService.RefreshWindows(args);
            }

            ScreensChanged?.Invoke(this, args);
        }

        private void ProcessAddedScreens(List<string> addedScreens)
        {
            foreach (var screen in ScreenState)
            {
                if (addedScreens.Contains(screen.DeviceName))
                {
                    _logger.LogDebug("Opening windows on screen " + screen.DeviceName);

                    foreach (var windowService in _windowServices)
                    {
                        windowService.HandleScreenAdded(screen);
                    }
                }
            }
        }

        public T GetScreenWindow<T>(List<T> windowList, AppBarScreen screen) where T : AppBarWindow
        {
            foreach (AppBarWindow window in windowList)
            {
                if (window.Screen?.DeviceName == screen.DeviceName)
                {
                    return (T)window;
                }
            }

            return null;
        }
        #endregion

        #region TaskbarCreatedMonitor
        private class TaskbarCreatedMonitor : NativeWindow, IDisposable
        {
            private readonly WindowManager _windowManagerRef;
            private static readonly int WM_TASKBARCREATEDMESSAGE = NativeMethods.RegisterWindowMessage("TaskbarCreated");

            public bool HandleTaskbarCreated;

            public TaskbarCreatedMonitor(WindowManager windowManagerRef)
            {
                _windowManagerRef = windowManagerRef;
                CreateHandle(new CreateParams());
            }

            protected override void WndProc(ref Message m)
            {
                if (m.Msg == WM_TASKBARCREATEDMESSAGE && HandleTaskbarCreated)
                {
                    _windowManagerRef._app.Dispatch(() => {
                        try
                        {
                            _windowManagerRef._logger.LogDebug("TaskbarCreated message received, informing handlers");
                            _windowManagerRef.TaskbarCreated?.Invoke(this, new EventArgs());
                        }
                        catch (Exception ex)
                        {
                            _windowManagerRef._logger.LogWarning($"Error handling TaskbarCreated message on TaskbarCreatedMonitor: {ex.Message}");
                        }
                    });
                }
                else if (m.Msg == (int)NativeMethods.WM.SETTINGCHANGE && m.WParam == (IntPtr)NativeMethods.SPI.SETWORKAREA)
                {
                    _windowManagerRef._app.Dispatch(() =>
                    {
                        _windowManagerRef.WorkAreaChanged?.Invoke(this, EventArgs.Empty);
                    });
                }

                base.WndProc(ref m); // Call the base class to process other messages so we dont accidentally cause crashes or bugs.
            }

            public void Dispose()
            {
                DestroyHandle();
            }
        }

        #endregion

        public void Dispose()
        {
            _taskbarCreatedMonitor?.Dispose();
        }
    }
}