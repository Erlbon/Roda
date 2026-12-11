// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// Moved to Spoke-Fanum on 11 Dec 2026 from Roda (src/Roda.ScreenGrab/RegionPickerWindow.cs); the dates and cards below are Roda's.
// The crop picker (921A): the frozen screen, dimmed; drag a rectangle (its size in pixels shown in it), or click a
// window to take it whole; Enter takes the whole screen the mouse is on; Esc cancels.
//
// Ported from Captura's RegionPickerWindow (src/Captura/Windows/RegionPickerWindow.xaml.cs,
// Copyright (c) 2020 Mathew Sachin, MIT licence; see THIRD-PARTY-NOTICES.md): the drag and click-a-window logic, the
// size label and the punched-out highlight. Changed for Roda: built in code instead of XAML (no Xceed magnifier, no
// Captura view models); the window is placed in screen pixels and every point goes through PointToScreen, so the
// result is right on scaled screens without Captura's single system-DPI factor; the picked area is cut from the
// frozen picture instead of being taken again.

using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using DPoint = System.Drawing.Point;
using DRect = System.Drawing.Rectangle;

namespace Fanum.Engine
{
    internal sealed class RegionPickerWindow : Window
    {
        private const double BorderSize = 1.5;
        private const double CornerRadius = 6;

        private readonly ScreenSnapshot _snap;
        private readonly Grid _grid = new Grid();
        private readonly Path _dim = new Path();
        private readonly Rectangle _border = new Rectangle();
        private readonly TextBlock _size = new TextBlock();
        private readonly TextBlock _hint = new TextBlock();

        private bool _dragging;
        private DPoint _start, _end;
        private WindowInfo _hover;

        /// <summary>The picked area in screen pixels, or null when cancelled.</summary>
        public DRect? Picked { get; private set; }

        public RegionPickerWindow(ScreenSnapshot snap)
        {
            _snap = snap;

            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            Cursor = Cursors.Cross;
            Title = "Roda screen grabber";
            Background = Brushes.Black;
            WindowStartupLocation = WindowStartupLocation.Manual;
            // A first size in DIPs; SourceInitialized moves it onto all screens in screen pixels.
            Left = SystemParameters.VirtualScreenLeft;
            Top = SystemParameters.VirtualScreenTop;
            Width = SystemParameters.VirtualScreenWidth;
            Height = SystemParameters.VirtualScreenHeight;

            var img = new Image { Source = ToBitmapSource(snap.Picture), Stretch = Stretch.Fill };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.NearestNeighbor);
            _grid.Children.Add(img);

            // 70 % black outside (Captura: 47 %) and a faint blue wash inside: on a dark theme the screen is near black
            // already, so dimming alone hardly shows which part is picked (Erlend, 4 Dec 2026). The wash is only on
            // screen; the grab is cut from the frozen picture without it.
            _dim.Fill = new SolidColorBrush(Color.FromArgb(0xB3, 0, 0, 0));
            _dim.IsHitTestVisible = false;
            _grid.Children.Add(_dim);

            // Rounded corners and a see-through blue (Erlend, 4 Dec 2026). Only the frame is rounded: the grab itself
            // is always the full rectangle.
            _border.Stroke = new SolidColorBrush(Color.FromArgb(0x59, 0x8C, 0xC8, 0xFF));
            _border.Fill = new SolidColorBrush(Color.FromArgb(0x1F, 0x8C, 0xC8, 0xFF));
            _border.StrokeThickness = BorderSize;
            _border.RadiusX = CornerRadius;
            _border.RadiusY = CornerRadius;
            _border.HorizontalAlignment = HorizontalAlignment.Left;
            _border.VerticalAlignment = VerticalAlignment.Top;
            _border.Visibility = Visibility.Collapsed;
            _border.IsHitTestVisible = false;
            _grid.Children.Add(_border);

            _size.Padding = new Thickness(5, 2, 5, 2);
            _size.FontSize = 14;
            _size.Foreground = Brushes.White;
            _size.Background = new SolidColorBrush(Color.FromArgb(0xB7, 0, 0, 0));
            _size.HorizontalAlignment = HorizontalAlignment.Left;
            _size.VerticalAlignment = VerticalAlignment.Top;
            _size.Visibility = Visibility.Collapsed;
            _size.IsHitTestVisible = false;
            _grid.Children.Add(_size);

            _hint.Text = "Drag to crop  ·  click a window to take it whole  ·  Enter: the whole screen  ·  Esc: cancel";
            _hint.Padding = new Thickness(10, 5, 10, 5);
            _hint.FontSize = 14;
            _hint.Foreground = Brushes.White;
            _hint.Background = new SolidColorBrush(Color.FromArgb(0xB7, 0, 0, 0));
            _hint.HorizontalAlignment = HorizontalAlignment.Left;
            _hint.VerticalAlignment = VerticalAlignment.Top;
            _hint.IsHitTestVisible = false;
            _grid.Children.Add(_hint);

            Content = _grid;

            SourceInitialized += OnSourceInitialized;
            Loaded += (s, e) => { Activate(); Keyboard.Focus(this); };
            // The first highlight waits until the window is on screen at its final place and scale; drawn at Loaded,
            // PointFromScreen still used the first (DIP) placement and put the label in the wrong spot.
            ContentRendered += (s, e) => { PlaceHint(); if (!_dragging) Update(MouseNow()); };
            SizeChanged += (s, e) => { if (IsLoaded) { PlaceHint(); Update(_dragging ? _end : MouseNow()); } };
            MouseLeftButtonDown += OnDown;
            MouseMove += OnMove;
            MouseLeftButtonUp += OnUp;
            MouseRightButtonUp += (s, e) => Cancel();
            KeyDown += OnKey;
            Deactivated += (s, e) => { if (IsVisible && Picked == null) Cancel(); };
        }

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            var v = _snap.Virtual;
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            Native.SetWindowPos(hwnd, IntPtr.Zero, v.X, v.Y, v.Width, v.Height, Native.SWP_NOZORDER);
        }

        private void OnKey(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                Cancel();
            }
            else if (e.Key == Key.Enter)
            {
                Picked = GrabLogic.ScreenAt(_snap.Screens, MouseNow());
                Close();
            }
        }

        private void Cancel()
        {
            Picked = null;
            _dragging = false;
            if (IsVisible) Close();
        }

        private void OnDown(object sender, MouseButtonEventArgs e)
        {
            _dragging = true;
            _start = _end = ToScreen(e.GetPosition(_grid));
            CaptureMouse();
        }

        private void OnMove(object sender, MouseEventArgs e)
        {
            var p = ToScreen(e.GetPosition(_grid));
            if (_dragging) _end = p;
            Update(p);
        }

        private void OnUp(object sender, MouseButtonEventArgs e)
        {
            if (!_dragging) return;
            _dragging = false;
            ReleaseMouseCapture();

            _end = ToScreen(e.GetPosition(_grid));
            var area = GrabLogic.Span(_start, _end);

            // A click (or a drag of a few pixels) takes the window under the mouse, as in Captura.
            if (area.Width < 4 || area.Height < 4)
            {
                var w = GrabLogic.WindowAt(_snap.Windows, _end);
                if (w == null) return;
                area = w.Bounds;
            }

            Picked = GrabLogic.Clip(area, _snap.Virtual);
            if (Picked.Value.IsEmpty) Picked = null;
            Close();
        }

        private void Update(DPoint mouse)
        {
            DRect? area;
            if (_dragging)
            {
                var r = GrabLogic.Span(_start, _end);
                area = r.Width > 0 && r.Height > 0 ? r : (DRect?)null;
            }
            else
            {
                _hover = GrabLogic.WindowAt(_snap.Windows, mouse);
                area = _hover == null ? (DRect?)null : GrabLogic.Clip(_hover.Bounds, _snap.Virtual);
            }

            if (area == null || area.Value.IsEmpty)
            {
                _border.Visibility = Visibility.Collapsed;
                _size.Visibility = Visibility.Collapsed;
                _dim.Data = new RectangleGeometry(new Rect(0, 0, _grid.ActualWidth, _grid.ActualHeight));
                return;
            }

            Rect local = ToLocal(area.Value);
            var outer = new Rect(local.X - BorderSize, local.Y - BorderSize, local.Width + 2 * BorderSize, local.Height + 2 * BorderSize);

            _border.Margin = new Thickness(outer.X, outer.Y, 0, 0);
            _border.Width = outer.Width;
            _border.Height = outer.Height;
            _border.Visibility = Visibility.Visible;

            _dim.Data = new CombinedGeometry(GeometryCombineMode.Exclude,
                new RectangleGeometry(new Rect(0, 0, _grid.ActualWidth, _grid.ActualHeight)),
                new RectangleGeometry(outer, CornerRadius, CornerRadius));

            _size.Text = $"{area.Value.Width} × {area.Value.Height}";
            // Measured without its old margin: DesiredSize includes the margin, which pushed the label off centre.
            _size.Margin = new Thickness(0);
            _size.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var s = _size.DesiredSize;
            _size.Margin = new Thickness(local.X + local.Width / 2 - s.Width / 2, local.Y + local.Height / 2 - s.Height / 2, 0, 0);
            _size.Visibility = Visibility.Visible;
        }

        // The hint sits at the top centre of the screen the mouse is on.
        private void PlaceHint()
        {
            var screen = GrabLogic.ScreenAt(_snap.Screens, _snap.Mouse) ?? _snap.Virtual;
            Rect local = ToLocal(screen);
            _hint.Margin = new Thickness(0);
            _hint.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            _hint.Margin = new Thickness(local.X + local.Width / 2 - _hint.DesiredSize.Width / 2, local.Y + 12, 0, 0);
        }

        private DPoint MouseNow()
        {
            Native.GetCursorPos(out var p);
            return new DPoint(p.X, p.Y);
        }

        private DPoint ToScreen(Point local)
        {
            var p = _grid.PointToScreen(local);
            return new DPoint((int)Math.Round(p.X), (int)Math.Round(p.Y));
        }

        private Rect ToLocal(DRect screen)
        {
            var a = _grid.PointFromScreen(new Point(screen.Left, screen.Top));
            var b = _grid.PointFromScreen(new Point(screen.Right, screen.Bottom));
            return new Rect(a, b);
        }

        private static BitmapSource ToBitmapSource(System.Drawing.Bitmap bmp)
        {
            var data = bmp.LockBits(new System.Drawing.Rectangle(0, 0, bmp.Width, bmp.Height),
                                    System.Drawing.Imaging.ImageLockMode.ReadOnly, bmp.PixelFormat);
            try
            {
                var src = BitmapSource.Create(bmp.Width, bmp.Height, 96, 96, PixelFormats.Bgr32, null,
                                              data.Scan0, data.Stride * bmp.Height, data.Stride);
                src.Freeze();
                return src;
            }
            finally
            {
                bmp.UnlockBits(data);
            }
        }
    }
}
