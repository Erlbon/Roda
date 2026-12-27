// Roda addition (new file, 27 Dec 2026, 2531A, 4386A). Licensed under the Apache License 2.0.
// A room in a window: the room's bar is its title bar, with the launcher page under it. The room's programs are other
// programs' windows and stay so: the host lays them over the page and moves them along (FeatureDesktopHost.RoomWindows).

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Shell;

namespace Roda.FeatureDesktops
{
    public sealed class RoomWindow : Window
    {
        /// <summary>The edge the window is resized by; the programs keep off it.</summary>
        private const double EdgeDip = 6;

        private readonly DockPanel _all = new DockPanel();
        private readonly Border _page = new Border { Margin = new Thickness(EdgeDip, 0, EdgeDip, EdgeDip) };

        public RoomBar Bar { get; }

        public FeatureDesktop Desktop => Bar.Desktop;

        public IntPtr Handle { get; private set; }

        /// <summary>Its corner at the last <see cref="PlaceChanged"/>, kept by the host.</summary>
        internal System.Drawing.Point LastAt { get; set; }

        /// <summary>The person began to drag the window or one of its edges.</summary>
        public event Action<RoomWindow> DragStarted;

        /// <summary>The window has another place or size; during a drag, for each step of it.</summary>
        public event Action<RoomWindow> PlaceChanged;

        public event Action<RoomWindow> DragEnded;

        /// <summary>The cross, Alt+F4, or Close on the window bar.</summary>
        public event Action<RoomWindow> CloseAsked;

        /// <summary>It came to the front, by a click on it or not (the window bar, Alt+Tab, the window in front closed).</summary>
        public event Action<RoomWindow, bool> CameForward;

        /// <summary>The window is about to go to the top: takes the room's programs there and gives the lowest of them, which it
        /// goes under; zero for none.</summary>
        public Func<IntPtr> RaisePrograms { get; set; }

        public RoomWindow(FeatureDesktop desktop, UIElement page)
        {
            Bar = new RoomBar(desktop, Buttons());
            Title = FeatureKinds.RoomName(desktop.Kind);
            WindowStartupLocation = WindowStartupLocation.Manual;
            MinWidth = 480;
            MinHeight = 300;
            UseLayoutRounding = true;
            SetResourceReference(BackgroundProperty, "RodaBarBack");
            // Roda draws the title bar; Windows still moves, snaps, maximises and resizes the window
            WindowChrome.SetWindowChrome(this, new WindowChrome
            {
                CaptionHeight = RoomBar.HeightDip, ResizeBorderThickness = new Thickness(EdgeDip), GlassFrameThickness = new Thickness(0, 0, 0, 1),
                CornerRadius = new CornerRadius(0), UseAeroCaptionButtons = false,
            });
            DockPanel.SetDock(Bar, Dock.Top);
            _all.Children.Add(Bar);
            _all.Children.Add(_page);
            Content = _all;
            Fill(page);
            SourceInitialized += (s, e) =>
            {
                Handle = new WindowInteropHelper(this).Handle;
                HwndSource.FromHwnd(Handle).AddHook(WndProc);
            };
            // Windows lays a maximised window a little past the work area on every side; the content stays inside it
            StateChanged += (s, e) =>
            {
                if (WindowState == WindowState.Minimized) return;
                double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
                System.Drawing.Rectangle window = WinApi.WindowRect(Handle), room = Room;
                bool full = WindowState == WindowState.Maximized;
                _all.Margin = !full ? new Thickness() : new Thickness((room.Left - window.Left) / scale, (room.Top - window.Top) / scale - RoomBar.HeightDip,
                    (window.Right - room.Right) / scale, (window.Bottom - room.Bottom) / scale);
                _page.Margin = full ? new Thickness() : new Thickness(EdgeDip, 0, EdgeDip, EdgeDip);
            };
        }

        private bool _over;

        /// <summary>The room is over: its window goes.</summary>
        public void End()
        {
            _over = true;
            Close();
        }

        /// <summary>To close the window is to ask for the end of the room. Later, and only if the window is still there: when Roda itself
        /// ends, WPF closes it whatever the answer, and the room is to come back.</summary>
        protected override void OnClosing(CancelEventArgs e)
        {
            base.OnClosing(e);
            if (_over) return;
            e.Cancel = true;
            Dispatcher.BeginInvoke(new Action(() => { if (HwndSource.FromHwnd(Handle) != null) CloseAsked?.Invoke(this); }));
        }

        /// <summary>The launcher page, seen where no program covers it.</summary>
        public void Fill(UIElement page) => _page.Child = page;

        /// <summary>The part of the screen the programs are laid out in: the window without its bar and edges, in pixels.</summary>
        public System.Drawing.Rectangle Room => RoomOf(WinApi.WindowRect(Handle), System.Windows.Forms.Screen.FromHandle(Handle).WorkingArea,
            WinApi.IsZoomed(Handle), VisualTreeHelper.GetDpi(this).DpiScaleX);

        internal static System.Drawing.Rectangle RoomOf(System.Drawing.Rectangle window, System.Drawing.Rectangle workArea, bool maximised, double scale)
        {
            int bar = (int)Math.Round(RoomBar.HeightDip * scale), edge = (int)Math.Round(EdgeDip * scale);
            System.Drawing.Rectangle seen = maximised ? System.Drawing.Rectangle.Intersect(window, workArea)
                : System.Drawing.Rectangle.FromLTRB(window.Left + edge, window.Top, window.Right - edge, window.Bottom - edge);
            return System.Drawing.Rectangle.FromLTRB(seen.Left, seen.Top + bar, seen.Right, seen.Bottom);
        }

        private StackPanel Buttons()
        {
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
            void Add(string name, UIElement picture, Action act)
            {
                var b = new Button { Content = picture, Width = 34, Height = 26, Focusable = false, ToolTip = name };
                b.SetResourceReference(StyleProperty, "RodaIconButton");
                AutomationProperties.SetName(b, name);
                b.Click += (s, e) => act();
                buttons.Children.Add(b);
            }
            UIElement Mark(string shape)
            {
                var mark = new Path { Data = Geometry.Parse(shape), StrokeThickness = 1.1, Width = 11, Height = 11 };
                mark.SetResourceReference(Shape.StrokeProperty, "RodaBarText");
                return mark;
            }
            Add("Minimise", Mark("M0,9 H10 M0,10 H0"), () => WindowState = WindowState.Minimized);
            Add("Maximise", Mark("M0,0 H10 V10 H0 Z"), () => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized);
            Add("Close", Roda.Common.ButtonLook.Cross(10, 1.1), Close);
            return buttons;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WINDOWPOS { public IntPtr hwnd, hwndInsertAfter; public int x, y, cx, cy; public uint flags; }

        private const int WM_ACTIVATE = 0x0006, WM_WINDOWPOSCHANGING = 0x0046, WM_WINDOWPOSCHANGED = 0x0047, WM_ENTERSIZEMOVE = 0x0231, WM_EXITSIZEMOVE = 0x0232;
        private const int WA_INACTIVE = 0, WA_CLICKACTIVE = 2;

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            switch (msg)
            {
                case WM_WINDOWPOSCHANGING:
                    // to the top with the programs above it, so the page never shows over them
                    var to = Marshal.PtrToStructure<WINDOWPOS>(lParam);
                    if ((to.flags & Native.SWP_NOZORDER) != 0 || to.hwndInsertAfter != IntPtr.Zero) break;
                    IntPtr lowest = RaisePrograms?.Invoke() ?? IntPtr.Zero;
                    if (lowest == IntPtr.Zero) break;
                    to.hwndInsertAfter = lowest;
                    Marshal.StructureToPtr(to, lParam, false);
                    break;
                case WM_WINDOWPOSCHANGED:
                    uint did = Marshal.PtrToStructure<WINDOWPOS>(lParam).flags;
                    if ((did & (Native.SWP_NOMOVE | Native.SWP_NOSIZE)) != (Native.SWP_NOMOVE | Native.SWP_NOSIZE) && !WinApi.IsIconic(hwnd)) PlaceChanged?.Invoke(this);
                    break;
                case WM_ENTERSIZEMOVE: DragStarted?.Invoke(this); break;
                case WM_EXITSIZEMOVE: DragEnded?.Invoke(this); break;
                case WM_ACTIVATE:
                    long how = wParam.ToInt64() & 0xFFFF;
                    if (how != WA_INACTIVE) Dispatcher.BeginInvoke(new Action(() => CameForward?.Invoke(this, how == WA_CLICKACTIVE)));
                    break;
            }
            return IntPtr.Zero;
        }
    }
}
