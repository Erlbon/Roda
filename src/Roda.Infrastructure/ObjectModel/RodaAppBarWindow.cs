using Roda.Application.Interfaces;
using ManagedShell;
using ManagedShell.AppBar;
using ManagedShell.Interop;
using System;
using System.Linq;

namespace Roda.Infrastructure.ObjectModel
{
    public class RodaAppBarWindow : AppBarWindow
    {
        protected readonly IRodaApplication _rodaApplication;
        protected readonly IWindowManager _windowManager;
        
        public RodaAppBarWindow() : base(null, null, null, AppBarScreen.FromPrimaryScreen(), AppBarEdge.Bottom, AppBarMode.Normal, 0)
        { }

        public RodaAppBarWindow(IRodaApplication rodaApplication, ShellManager shellManager, IWindowManager windowManager, AppBarScreen screen, AppBarEdge edge, int modeSetting, double height) : base(
            shellManager.AppBarManager, shellManager.ExplorerHelper, shellManager.FullScreenHelper, screen, edge, SettingToAppBarMode(modeSetting), height)
        {
            _rodaApplication = rodaApplication;
            _windowManager = windowManager;
        }

        public RodaAppBarWindow(IRodaApplication rodaApplication, ShellManager shellManager, IWindowManager windowManager, AppBarScreen screen, AppBarEdge edge, AppBarMode mode, double height) : base(
            shellManager.AppBarManager, shellManager.ExplorerHelper, shellManager.FullScreenHelper, screen, edge, mode, height)
        {
            _rodaApplication = rodaApplication;
            _windowManager = windowManager;
            
            AllowsTransparency = true;
        }

        // Beside Windows, Explorer gives the screen's edge to whichever bar registered there first: a bar that comes to
        // an edge later is pushed in above the others, which have already moved up to make room for it, and the strip at
        // the edge stays empty. As the shell, the others are not told to move at all, also when this bar leaves their edge
        // or starts to auto-hide. So they register again, after it.
        protected void DockOthersAgain()
        {
            foreach (RodaAppBarWindow bar in _appBarManager.AppBars.OfType<RodaAppBarWindow>().ToList())
            {
                if (bar == this || bar.RequiresScreenEdge || bar.Screen.DeviceName != Screen.DeviceName) continue;

                bar.UnregisterAppBar();
                bar.RegisterAppBar();
                bar.UpdatePosition();   // as the shell, registering alone does not move it
            }
        }

        // Roda addition (25 Dec 2026, 4276A)
        internal bool HasOldScale => ScreenScale.IsOld(DpiScale, Screen.HMonitor);

        internal void FollowScale() => ScreenScale.Follow(Handle, DpiScale, Screen.HMonitor);

        protected override void SetScreenProperties(ScreenSetupReason reason)
        {
            WindowManagerEventReason rodaReason;

            // Manually map enum values so that we don't need to maintain order.
            switch (reason)
            {
                case ScreenSetupReason.DeviceChange:
                    rodaReason = WindowManagerEventReason.DeviceChange;
                    break;
                case ScreenSetupReason.DpiChange:
                    rodaReason = WindowManagerEventReason.DpiChange;
                    break;
                default:
                    rodaReason = WindowManagerEventReason.DisplayChange;
                    break;
            }

            _windowManager.NotifyDisplayChange(rodaReason); // update the Roda window list based on new screen setup
        }

        protected override IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (Screen.Primary && ProcessScreenChanges && !AllowClose)
            {
                if (msg == (int)NativeMethods.WM.SETTINGCHANGE && wParam == (IntPtr)NativeMethods.SPI.SETWORKAREA)
                {
                    _windowManager.NotifyDisplayChange(WindowManagerEventReason.WorkArea);
                }
                else if (msg == (int)NativeMethods.WM.DWMCOMPOSITIONCHANGED)
                {
                    _windowManager.NotifyDisplayChange(WindowManagerEventReason.DwmChange);
                }
            }

            return base.WndProc(hwnd, msg, wParam, lParam, ref handled);
        }

        protected static AppBarMode SettingToAppBarMode(int setting)
        {
            switch (setting)
            {
                case 0:
                    return AppBarMode.Normal;
                case 1:
                    return AppBarMode.None;
                case 2:
                    return AppBarMode.AutoHide;
                default:
                    return AppBarMode.Normal;
            }
        }
    }
}
