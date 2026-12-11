// Roda addition (new file, 7 Dec 2026, card 2218B). Licensed under the Apache License 2.0.
// Moved to Spoke-Fanum on 11 Dec 2026 from Roda (src/Roda.ScreenGrab/CornerPicture.cs); the dates and cards below are Roda's.
// After a grab that is only copied (the default since 2219A), a small picture of the grab sits in the bottom-right
// corner of the screen the mouse is on for 5 seconds, with "Copied" and a "Save..." button (like macOS). It never takes
// focus, so the program you paste into keeps it; it can still be clicked. While the mouse rests on it, it stays.

using System;
using System.Drawing.Imaging;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Fanum.Engine
{
    internal sealed class CornerPicture : Window
    {
        public const int ShowSeconds = 5;
        private static readonly System.Drawing.Size Box = new System.Drawing.Size(220, 124);
        private const int Margin16 = 16;

        private readonly DispatcherTimer _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(ShowSeconds) };
        private readonly System.Drawing.Point _mouse;
        private readonly System.Drawing.Size _thumb;

        public event Action SaveClicked;

        public CornerPicture(System.Drawing.Bitmap picture, System.Drawing.Point mouse)
        {
            _mouse = mouse;
            _thumb = GrabLogic.FitInside(picture.Size, Box);

            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = true;
            SizeToContent = SizeToContent.WidthAndHeight;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Title = "Screen grab copied";

            var image = new Image
            {
                Source = Thumbnail(picture, new System.Drawing.Size(_thumb.Width * 2, _thumb.Height * 2)),
                Width = _thumb.Width,
                Height = _thumb.Height,
                Stretch = Stretch.Uniform,
                SnapsToDevicePixels = true
            };
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);

            var save = new Button
            {
                Content = "Save...",
                Padding = new Thickness(10, 2, 10, 2),
                Margin = new Thickness(12, 0, 0, 0),
                Foreground = new SolidColorBrush(Color.FromRgb(0xE0, 0xA4, 0x3A)),
                Background = Brushes.Transparent,
                BorderBrush = new SolidColorBrush(Color.FromRgb(0xE0, 0xA4, 0x3A)),
                Cursor = Cursors.Hand,
                Focusable = false
            };
            save.Click += (s, e) =>
            {
                _timer.Stop();
                Hide();
                try { SaveClicked?.Invoke(); }
                finally { Close(); }
            };

            var label = new TextBlock
            {
                Text = "Copied",
                Foreground = Brushes.White,
                FontSize = 13,
                VerticalAlignment = VerticalAlignment.Center
            };
            var row = new DockPanel { Margin = new Thickness(0, 8, 0, 0), LastChildFill = false };
            DockPanel.SetDock(label, Dock.Left);
            DockPanel.SetDock(save, Dock.Right);
            row.Children.Add(label);
            row.Children.Add(save);

            var stack = new StackPanel();
            stack.Children.Add(new Border
            {
                BorderBrush = new SolidColorBrush(Color.FromArgb(0x60, 0xFF, 0xFF, 0xFF)),
                BorderThickness = new Thickness(1),
                Child = image,
                HorizontalAlignment = HorizontalAlignment.Left
            });
            stack.Children.Add(row);

            Content = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(0xEE, 0x1D, 0x27, 0x40)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x3A, 0x47, 0x63)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(10),
                Child = stack
            };

            _timer.Tick += (s, e) => { _timer.Stop(); Close(); };
            MouseEnter += (s, e) => _timer.Stop();
            MouseLeave += (s, e) => { _timer.Stop(); _timer.Start(); };
            Closed += (s, e) => _timer.Stop();
            SourceInitialized += (s, e) => Native.MakeNoActivate(new WindowInteropHelper(this).Handle, clickThrough: false);
        }

        /// <summary>Shows it in the bottom-right corner of the work area of the screen the mouse is on.</summary>
        public void ShowInCorner()
        {
            Left = -10000;
            Top = -10000;
            Show();
            UpdateLayout();
            var hwnd = new WindowInteropHelper(this).Handle;
            var src = PresentationSource.FromVisual(this);
            double sx = src?.CompositionTarget?.TransformToDevice.M11 ?? 1.0;
            double sy = src?.CompositionTarget?.TransformToDevice.M22 ?? 1.0;
            var size = new System.Drawing.Size((int)Math.Ceiling(ActualWidth * sx), (int)Math.Ceiling(ActualHeight * sy));
            var work = System.Windows.Forms.Screen.FromPoint(_mouse).WorkingArea;
            var at = GrabLogic.CornerFor(work, size, (int)Math.Round(Margin16 * sx));
            Native.SetWindowPos(hwnd, IntPtr.Zero, at.X, at.Y, size.Width, size.Height,
                                Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);
            _timer.Start();
        }

        // A scaled-down frozen copy for the picture, so the window does not hold a full four-screen grab twice. Also the
        // status panel's thumbnail (9 Dec 2026).
        internal static ImageSource Thumbnail(System.Drawing.Bitmap picture, System.Drawing.Size box)
        {
            var size = GrabLogic.FitInside(picture.Size, box);
            using var small = new System.Drawing.Bitmap(picture, size);
            using var ms = new MemoryStream();
            small.Save(ms, ImageFormat.Png);
            ms.Position = 0;
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.StreamSource = ms;
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
    }
}
