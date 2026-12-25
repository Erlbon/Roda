using Roda.Application.Interfaces;
using ManagedShell;
using ManagedShell.AppBar;
using ManagedShell.Interop;
using System;
using System.Linq;
using System.Runtime.InteropServices;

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

        // Roda addition (25 Dec 2026, 4276A): Windows 11 does not tell a tool window, which every bar is, that its screen has
        // got another scale (dotnet/wpf#10422). So the screen is asked, and the bar is sent the message Windows left out:
        // WPF and ManagedShell both take the scale from it.
        internal bool HasOldScale => ScreenDpi() is uint dpi && dpi / 96d != DpiScale;

        internal void FollowScale()
        {
            if (!HasOldScale) return;

            uint dpi = ScreenDpi().Value;
            NativeMethods.Rect asItIs = WindowRect;   // UpdatePosition gives it its new size afterwards
            SendMessage(Handle, (int)NativeMethods.WM.DPICHANGED, (IntPtr)(dpi | dpi << 16), ref asItIs);
        }

        private uint? ScreenDpi() => GetDpiForMonitor(Screen.HMonitor, MDT_EFFECTIVE_DPI, out uint dpi, out _) == 0 ? dpi : null;

        private const int MDT_EFFECTIVE_DPI = 0;

        [DllImport("shcore.dll")]
        private static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint dpiX, out uint dpiY);

        [DllImport("user32.dll", EntryPoint = "SendMessageW")]
        private static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr wParam, ref NativeMethods.Rect lParam);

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
