using System;
using System.Collections.Generic;
using System.ComponentModel;
using Roda.Application.Interfaces;
using Roda.Common;
using Roda.Infrastructure.Services;
using ManagedShell;
using ManagedShell.AppBar;

namespace Roda.Infrastructure.ObjectModel
{
    public abstract class AppBarWindowService : IWindowService
    {
        public bool EnableMultiMon { get; protected set; }
        public bool EnableService { get; protected set; }

        public List<RodaAppBarWindow> Windows { get; } = new List<RodaAppBarWindow>();

        protected readonly AppBarEventService _appBarEventService;
        protected readonly IRodaApplication _rodaApplication;
        protected readonly ShellManager _shellManager;
        protected readonly IWindowManager _windowManager;
        protected readonly Settings _settings;

        protected AppBarWindowService(IRodaApplication rodaApplication, AppBarEventService appBarEventService, ShellManagerService shellManagerService, IWindowManager windowManager, Settings settings)
        {
            _appBarEventService = appBarEventService;
            _rodaApplication = rodaApplication;
            _shellManager = shellManagerService.ShellManager;
            _windowManager = windowManager;
            _settings = settings;

            _settings.PropertyChanged += Settings_PropertyChanged;
            _windowManager.TaskbarCreated += WindowManager_TaskbarCreated;
        }

        public void Register()
        {
            _windowManager?.RegisterWindowService(this);
        }

        public virtual void Dispose()
        {
            _settings.PropertyChanged -= Settings_PropertyChanged;
            if (_windowManager != null)
            {
                _windowManager.TaskbarCreated -= WindowManager_TaskbarCreated;
            }
        }

        private void Settings_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e == null || string.IsNullOrWhiteSpace(e.PropertyName)) return;

            HandleSettingChange(e.PropertyName);
        }

        private void WindowManager_TaskbarCreated(object sender, EventArgs e) => MakeWindowsAgain();

        protected void MakeWindowsAgain()
        {
            if (!EnableService) return;
            HandleEnableServiceChanged(false);
            HandleEnableServiceChanged(true);
        }

        public void HandleScreenAdded(AppBarScreen screen)
        {
            if (EnableService && WantsScreen(screen))
            {
                try
                {
                    OpenWindow(screen);
                }
                catch (Exception ex) when (screen != null && !screen.Primary)
                {
                    // 12 Dec 2026, card 2824: a bar that cannot open on a screen other than the main one (the screen
                    // went away mid-start, say) is left off there; the main screen's bars still come up. A failure on
                    // the main screen is not caught here: that bar is core, and the start's guard deals with it.
                    ManagedShell.Common.Logging.ShellLogger.Error($"{GetType().Name}: could not open on {screen.DeviceName}; left off there: {ex}");
                    try { CloseScreenWindow(screen.DeviceName); }
                    catch (Exception tidy) { ManagedShell.Common.Logging.ShellLogger.Warning($"{GetType().Name}: could not tidy up on {screen.DeviceName}: {tidy.Message}"); }
                }
            }
        }

        // Roda addition (6 Dec 2026, 1905C): whether a screen gets a window. The default is the old rule (every screen
        // with multi-monitor on, else the main screen once); the menu bar asks its screen modes instead.
        protected virtual bool WantsScreen(AppBarScreen screen)
        {
            return EnableMultiMon || (screen.Primary && Windows.Count < 1);
        }

        // Roda addition (6 Dec 2026, 1905C): true when windows sit on more than the main screen, so each keeps its own
        // screen when the screens change (RefreshWindows).
        protected virtual bool HasWindowsPerScreen => EnableMultiMon;

        public void HandleScreenRemoved(string screenDeviceName)
        {
            if (EnableService)
            {
                CloseScreenWindow(screenDeviceName);
            }
        }

        public void RefreshWindows(WindowManagerEventArgs args)
        {
            // update screens of stale windows
            if (!EnableService)
            {
                return;
            }

            if (HasWindowsPerScreen && !args.IsFastSetup)
            {
                foreach (AppBarScreen screen in _windowManager.ScreenState)
                {
                    RodaAppBarWindow window = _windowManager.GetScreenWindow(Windows, screen);

                    if (window != null)
                    {
                        window.Screen = screen;
                        window.UpdatePosition();
                    }
                }
            }
            else if (Windows.Count > 0)
            {
                // Windows can for a moment have a screen and no main one, when all of them go away together
                Windows[0].Screen = _windowManager.ScreenState.Find(s => s.Primary) ?? _windowManager.ScreenState[0];
                Windows[0].UpdatePosition();
            }
        }

        protected void HandleEnableMultiMonChanged(bool newValue)
        {
            EnableMultiMon = newValue;
            
            if (!EnableService)
            {
                return;
            }

            if (EnableMultiMon)
            {
                foreach (var screen in _windowManager.ScreenState)
                {
                    bool exists = false;

                    foreach (var window in Windows)
                    {
                        if (window.Screen != null && window.Screen.DeviceName == screen.DeviceName)
                        {
                            exists = true;
                            break;
                        }
                    }

                    if (exists)
                    {
                        continue;
                    }

                    HandleScreenAdded(screen);
                }
            }
            else
            {
                foreach (var screen in _windowManager.ScreenState)
                {
                    if (screen.Primary)
                    {
                        continue;
                    }

                    CloseScreenWindow(screen.DeviceName);
                }
            }
        }

        protected void HandleEnableServiceChanged(bool newValue)
        {
            EnableService = newValue;
            
            if (EnableService)
            {
                foreach (var screen in _windowManager.ScreenState)
                {
                    HandleScreenAdded(screen);
                }
            }
            else
            {
                foreach (var window in Windows)
                {
                    CloseWindow(window);
                }

                Windows.Clear();
            }
        }

        protected void CloseScreenWindow(string screenDeviceName)
        {
            RodaAppBarWindow windowToClose = null;

            foreach (var window in Windows)
            {
                if (window.Screen != null && window.Screen.DeviceName == screenDeviceName)
                {
                    windowToClose = window;
                    break;
                }
            }

            if (windowToClose != null)
            {
                CloseWindow(windowToClose);

                Windows.Remove(windowToClose);
            }
        }

        protected void CloseWindow(RodaAppBarWindow window)
        {
            if (!window.IsClosing)
            {
                window.AllowClose = true;
                window.Close();
            }
        }

        protected abstract void OpenWindow(AppBarScreen screen);

        protected abstract void HandleSettingChange(string setting);
    }
}
