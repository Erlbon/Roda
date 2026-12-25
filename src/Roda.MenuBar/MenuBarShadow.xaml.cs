using ManagedShell.Interop;
using System;
using System.Windows;
using System.Windows.Interop;
using Roda.Application.Interfaces;
using Roda.Infrastructure.ObjectModel;
using ManagedShell.Common.Helpers;
using System.Windows.Media;

namespace Roda.MenuBar
{
    /// <summary>
    /// Interaction logic for MenuBarShadow.xaml
    /// </summary>
    public partial class MenuBarShadow : Window
    {
        private readonly IRodaApplication _rodaApplication;
        private readonly MenuBar _menuBar;
        private readonly IWindowManager _windowManager;

        public bool IsClosing;
        public bool AllowClose;

        private IntPtr Handle;
        private ScaleTransform _verticalFlipTransform = new ScaleTransform(1, -1);

        public MenuBarShadow(IRodaApplication rodaApplication, IWindowManager windowManager, MenuBar bar)
        {
            _rodaApplication = rodaApplication;
            _menuBar = bar;
            _windowManager = windowManager;

            InitializeComponent();
        }

        public void SetPosition()
        {
            if (_menuBar != null)
            {
                // Roda change (25 Dec 2026, 4276A): from the bar's place in pixels; WPF's own numbers for it are still the old
                // ones when the scale has just changed
                ScreenScale.Follow(Handle, VisualTreeHelper.GetDpi(this).DpiScaleX, _menuBar.Screen.HMonitor);
                NativeMethods.Rect bar = _menuBar.WindowRect;
                int height = Convert.ToInt32(14 * _menuBar.DpiScale);
                int top = _menuBar.AppBarEdge == ManagedShell.AppBar.AppBarEdge.Top ? bar.Bottom : bar.Top - height;
                NativeMethods.SetWindowPos(Handle, IntPtr.Zero, bar.Left, top, bar.Width, height, (int)NativeMethods.SetWindowPosFlags.SWP_NOZORDER | (int)NativeMethods.SetWindowPosFlags.SWP_NOACTIVATE);

                if (_menuBar.AppBarEdge == ManagedShell.AppBar.AppBarEdge.Bottom && ShadowImage.RenderTransform != _verticalFlipTransform)
                {
                    ShadowImage.RenderTransform = _verticalFlipTransform;
                }
                else if (_menuBar.AppBarEdge != ManagedShell.AppBar.AppBarEdge.Bottom && ShadowImage.RenderTransform == _verticalFlipTransform)
                {
                    ShadowImage.RenderTransform = null;
                }
            }
        }

        public IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wparam, IntPtr lparam, ref bool handled)
        {
            int HTTRANSPARENT = (-1);
            if (msg == (int)NativeMethods.WM.NCHITTEST)
            {
                handled = true;
                return (IntPtr)HTTRANSPARENT;
            }
            else
            {
                handled = false;
            }
            return IntPtr.Zero;
        }

        private void MenuBarShadow_Loaded(object sender, RoutedEventArgs e)
        {
            WindowInteropHelper helper = new WindowInteropHelper(this);
            Handle = helper.Handle;
            HwndSource source = HwndSource.FromHwnd(Handle);

            source.AddHook(WndProc);

            // Makes click-through by adding transparent style
            // basically same as Shell.HideWindowFromTasks(helper.Handle);
            NativeMethods.SetWindowLong(helper.Handle, NativeMethods.WindowLongFlags.GWL_EXSTYLE, NativeMethods.GetWindowLong(helper.Handle, NativeMethods.WindowLongFlags.GWL_EXSTYLE) | (int)NativeMethods.ExtendedWindowStyles.WS_EX_TOOLWINDOW | (int)NativeMethods.ExtendedWindowStyles.WS_EX_TRANSPARENT);

            WindowHelper.ExcludeWindowFromPeek(helper.Handle);

            SetPosition();
        }

        private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            IsClosing = true;

            if (!_rodaApplication.IsShuttingDown && !_windowManager.IsSettingDisplays && !AllowClose)
            {
                IsClosing = false;
                e.Cancel = true;
            }
        }
    }
}
