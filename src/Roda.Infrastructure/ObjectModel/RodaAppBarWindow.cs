using Roda.Application.Interfaces;
using Roda.Common;
using ManagedShell;
using ManagedShell.AppBar;
using ManagedShell.Interop;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Controls;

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
        // or starts to auto-hide. So they leave, this one takes its place, and they register again after it.
        protected void DockOthersAgain()
        {
            List<AppBarWindow> others = _appBarManager.AppBars
                .Where(bar => !(bar is RodaAppBarWindow { RequiresScreenEdge: true }) && bar.Orientation == Orientation.Horizontal && bar.Screen.DeviceName == Screen.DeviceName).ToList();

            foreach (AppBarWindow bar in others) _appBarManager.RegisterBar(bar);   // a registered bar is taken off the list
            base.UpdatePosition();
            foreach (AppBarWindow bar in others)
            {
                _appBarManager.RegisterBar(bar);
                bar.UpdatePosition();   // as the shell, registering alone does not move it
            }
        }

        /// <summary>The screen has another scale than the bar (4276A).</summary>
        internal bool HasOldScale => AppBars.ScaleOf(Screen) is double scale && DpiScale != scale;

        // Windows 11 tells a tool window that its screen's scale changed only when the window is next moved or resized.
        // (ManagedShell's EnableWin11DpiWorkaround would show the bars as programs in Task Manager instead.)
        public override bool UpdatePosition()
        {
            if (AppBars.ScaleOf(Screen) is double scale && DpiScale != scale) TellScale(Handle, scale, WindowRect);
            bool moved = base.UpdatePosition();
            // a room's bar can follow a change of screens sooner than the menu bar
            if (RequiresScreenEdge && WindowRect.Top != Screen.Bounds.Top && WindowRect.Bottom != Screen.Bounds.Bottom) DockOthersAgain();
            return moved;
        }

        /// <summary>Tells a WPF window its new scale, as Windows does, with the place it is to have (pixels).</summary>
        public static void TellScale(IntPtr window, double scale, NativeMethods.Rect place)
        {
            int dpi = (int)Math.Round(scale * 96);
            SendMessage(window, (int)NativeMethods.WM.DPICHANGED, (IntPtr)(dpi | dpi << 16), ref place);
        }

        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, ref NativeMethods.Rect lParam);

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

        private bool IsBlurred => !AllowAutoHide && TryFindResource("RodaSurfaceBlur") is true;

        protected override void OnFullScreenEnter(FullScreenApp app) => this.StepAside(_fullScreenHelper, app, IsBlurred, () => base.OnFullScreenEnter(app));

        protected override void OnFullScreenLeave() => this.ComeBack(Handle, IsBlurred);

        protected override IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            AppBars.InsistOnTopmost(msg, lParam);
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
                case Settings.WindowBarHidesWhenNeeded:
                    return AppBarMode.AutoHide;
                default:
                    return AppBarMode.Normal;
            }
        }
    }
}
