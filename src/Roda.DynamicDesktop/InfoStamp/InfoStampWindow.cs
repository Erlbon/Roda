using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using ManagedShell.AppBar;
using ManagedShell.Common.Helpers;
using Roda.InfoStamp;
using Roda.Infrastructure.ObjectModel;
using NativeMethods = ManagedShell.Interop.NativeMethods;
using WinForms = System.Windows.Forms;

namespace Roda.DynamicDesktop.InfoStamp
{
    /// <summary>
    /// The stamp's own window, used when Roda's desktop is off (beside Explorer). It is made a child of Windows' desktop
    /// layer, as Roda's desktop window is (WindowHelper.GetLowestDesktopChildHwnd), so it stays behind every other window
    /// and never takes the focus. Here it lies over Explorer's own desktop icons where they meet; a right-click opens the
    /// stamp's menu (2023B).
    /// </summary>
    internal sealed class InfoStampWindow : Window
    {
        private readonly InfoStampService _service;
        private readonly InfoStampView _view = new InfoStampView();
        private IntPtr _handle;
        private bool _closing;

        public InfoStampWindow(InfoStampService service)
        {
            _service = service;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ShowActivated = false;
            Focusable = false;
            SizeToContent = SizeToContent.WidthAndHeight;
            Content = _view;
            Title = "Roda info stamp";
            SourceInitialized += OnSourceInitialized;
            MouseRightButtonUp += (s, e) =>
            {
                _service.OpenMenu(_view, e.GetPosition(_view));
                e.Handled = true;
            };
        }

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            _handle = new WindowInteropHelper(this).Handle;
            WindowHelper.HideWindowFromTasks(_handle);
            IntPtr parent = WindowHelper.GetLowestDesktopChildHwnd();
            if (parent != IntPtr.Zero)
            {
                int style = NativeMethods.GetWindowLong(_handle, NativeMethods.WindowLongFlags.GWL_STYLE);
                NativeMethods.SetWindowLong(_handle, NativeMethods.WindowLongFlags.GWL_STYLE,
                    (style | (int)NativeMethods.WindowStyles.WS_CHILD) & ~unchecked((int)NativeMethods.WindowStyles.WS_OVERLAPPED));
                NativeMethods.SetParent(_handle, parent);
            }
        }

        public void ShowStamp(string title, IList<StampRow> rows, WinForms.Screen screen, StampSpot spot)
        {
            _view.Show(title, rows);
            if (!IsVisible) Show();
            ScreenScale.Follow(_handle, VisualTreeHelper.GetDpi(this).DpiScaleX, AppBarScreen.FromScreen(screen).HMonitor);   // 4276A
            UpdateLayout();

            // in physical pixels, relative to the desktop layer, which starts at the virtual screen's corner
            double dpi = PresentationSource.FromVisual(this)?.CompositionTarget?.TransformToDevice.M11 ?? 1.0;
            var vs = WinForms.SystemInformation.VirtualScreen;
            var wa = screen.WorkingArea;
            StampRect at = StampPlacement.Place(spot, new StampRect(wa.X, wa.Y, wa.Width, wa.Height),
                ActualWidth * dpi, ActualHeight * dpi);
            int x = (int)Math.Round(at.X), y = (int)Math.Round(at.Y);
            bool child = NativeMethods.GetParent(_handle) != IntPtr.Zero;
            if (child)
            {
                x -= vs.X;
                y -= vs.Y;
            }
            NativeMethods.SetWindowPos(_handle, IntPtr.Zero, x, y, 0, 0,
                (int)(NativeMethods.SetWindowPosFlags.SWP_NOSIZE | NativeMethods.SetWindowPosFlags.SWP_NOZORDER | NativeMethods.SetWindowPosFlags.SWP_NOACTIVATE));
        }

        public void CloseNow()
        {
            if (_closing) return;
            _closing = true;
            Close();
        }
    }
}
