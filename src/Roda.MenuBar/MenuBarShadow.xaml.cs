using ManagedShell.Interop;
using System;
using System.Windows;
using System.Windows.Interop;
using Roda.Application.Interfaces;
using Roda.Common;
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

        private double DpiScale = 1;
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
                // in pixels: right after a change of scale the bar's Left and Top are still in the old one
                NativeMethods.GetWindowRect(_menuBar.Handle, out NativeMethods.Rect place);
                int height = Convert.ToInt32(14 * _menuBar.DpiScale);
                place.Top = _menuBar.AppBarEdge == ManagedShell.AppBar.AppBarEdge.Top ? place.Bottom : place.Top - height;
                place.Bottom = place.Top + height;

                if (DpiScale != _menuBar.DpiScale)
                {
                    // we want to always match the menu bar DPI for correct positioning
                    RodaAppBarWindow.TellScale(Handle, _menuBar.DpiScale, place);
                }
                else
                {
                    NativeMethods.SetWindowPos(Handle, IntPtr.Zero, place.Left, place.Top, place.Width, place.Height, (int)NativeMethods.SetWindowPosFlags.SWP_NOZORDER | (int)NativeMethods.SetWindowPosFlags.SWP_NOACTIVATE);
                }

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
            else if (msg == (int)NativeMethods.WM.SYSCOMMAND && ((int)wparam & 0xFFF0) == NativeMethods.SC_CLOSE)
            {
                MenuKeyboard.AltF4(_menuBar.Handle);
                handled = true;
            }
            else if (msg == (int)NativeMethods.WM.DPICHANGED)
            {
                DpiScale = (wparam.ToInt32() & 0xFFFF) / 96d;
                SetPosition();
            }
            else
            {
                handled = false;
            }
            return IntPtr.Zero;
        }

        // before it shows: any other window of Roda's ends the start screen (WindowsToSee)
        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            Handle = new WindowInteropHelper(this).Handle;

            // Makes click-through by adding transparent style
            // basically same as Shell.HideWindowFromTasks(helper.Handle);
            NativeMethods.SetWindowLong(Handle, NativeMethods.WindowLongFlags.GWL_EXSTYLE, NativeMethods.GetWindowLong(Handle, NativeMethods.WindowLongFlags.GWL_EXSTYLE) | (int)NativeMethods.ExtendedWindowStyles.WS_EX_TOOLWINDOW | (int)NativeMethods.ExtendedWindowStyles.WS_EX_TRANSPARENT);
        }

        private void MenuBarShadow_Loaded(object sender, RoutedEventArgs e)
        {
            HwndSource source = HwndSource.FromHwnd(Handle);

            source.AddHook(WndProc);

            WindowHelper.ExcludeWindowFromPeek(Handle);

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
