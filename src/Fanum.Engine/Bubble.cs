// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// Moved to Spoke-Fanum on 11 Dec 2026 from Roda (src/Roda.ScreenGrab/Bubble.cs); the dates and cards below are Roda's.
// A small dark label that never takes focus and lets clicks through: the delay's countdown (925B) and the note after
// a grab ("Copied to the clipboard"). Not taking focus is what lets a delay grab an open menu: a countdown window that
// takes focus closes the menu it was meant to catch.

using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace Fanum.Engine
{
    internal sealed class Bubble : Window
    {
        private readonly TextBlock _text = new TextBlock();

        public Bubble(double fontSize)
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = true;
            Focusable = false;
            SizeToContent = SizeToContent.WidthAndHeight;
            WindowStartupLocation = WindowStartupLocation.Manual;

            _text.FontSize = fontSize;
            _text.Foreground = Brushes.White;
            Content = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(0xD8, 0x20, 0x20, 0x20)),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(14, 6, 14, 6),
                Child = _text
            };

            SourceInitialized += (s, e) => Native.MakeNoActivate(new WindowInteropHelper(this).Handle, clickThrough: true);
        }

        public string Text
        {
            get => _text.Text;
            set => _text.Text = value;
        }

        /// <summary>Shows the bubble with its top-left corner near a point given in screen pixels.</summary>
        public void ShowNear(System.Drawing.Point screenPoint, int offsetX, int offsetY)
        {
            Left = -10000;
            Top = -10000;
            Show();
            UpdateLayout();
            var hwnd = new WindowInteropHelper(this).Handle;
            // Placed in screen pixels, so the bubble lands right on any screen whatever its scale.
            var src = PresentationSource.FromVisual(this);
            double sx = src?.CompositionTarget?.TransformToDevice.M11 ?? 1.0;
            double sy = src?.CompositionTarget?.TransformToDevice.M22 ?? 1.0;
            Native.SetWindowPos(hwnd, IntPtr.Zero, screenPoint.X + offsetX, screenPoint.Y + offsetY,
                                (int)Math.Ceiling(ActualWidth * sx), (int)Math.Ceiling(ActualHeight * sy),
                                Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);
        }
    }
}
