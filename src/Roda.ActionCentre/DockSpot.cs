// Roda addition (24 Dec 2026, 2664C). Licensed under the Apache License 2.0.
// The dark spot in the program panel that a docked window is kept over, for the Phone room (scrcpy's window) and the
// Android room (an app's window). The panel draws the spot; the window is a borderless one of another program, put
// over it with Native.PlaceTopmost and hidden with Native.HideWindow.
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using Roda.Common;

namespace Roda.ActionCentre
{
    internal sealed class DockSpot
    {
        private readonly Window _panel;
        private readonly Func<double> _height;
        private DecoBorder _spot;

        /// <param name="height">The spot's height in DIP: what the room allows, less what stands under the window.</param>
        public DockSpot(Window panel, Func<double> height)
        {
            _panel = panel;
            _height = height;
        }

        /// <summary>The spot is drawn in the room now.</summary>
        public bool Drawn => _spot != null;

        /// <summary>The room was drawn anew without a spot.</summary>
        public void Forget() => _spot = null;

        /// <summary>A dark spot as tall as the room allows, with <paramref name="wait"/> in it until the window shows.</summary>
        public DecoBorder Draw(FrameworkElement wait, Action sized)
        {
            wait.HorizontalAlignment = HorizontalAlignment.Center;
            wait.VerticalAlignment = VerticalAlignment.Center;
            _spot = new DecoBorder
            {
                Height = _height(), CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1),
                Background = Brushes.Black, Margin = new Thickness(0, 0, 0, 6), Child = wait,
            };
            _spot.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            _spot.SizeChanged += (s, e) => sized();
            return _spot;
        }

        /// <summary>The panel's width that fits a window of this shape to the spot's height (DockRules.Width), at most half the
        /// work area of the panel's screen.</summary>
        public double Width(double aspect, double narrow)
        {
            IntPtr hwnd = new WindowInteropHelper(_panel).Handle;
            double max = System.Windows.Forms.Screen.FromHandle(hwnd).WorkingArea.Width / VisualTreeHelper.GetDpi(_panel).DpiScaleX / 2;
            return DockRules.Width(_height(), aspect, narrow, max);
        }

        /// <summary>The window's place in device pixels: the spot, less its line, fitted to the window's shape; empty while
        /// the spot has no size yet.</summary>
        public (int X, int Y, int Width, int Height) Rect(double aspect)
        {
            if (_spot == null || !_spot.IsVisible || _spot.ActualWidth < 10 || PresentationSource.FromVisual(_spot) == null) return (0, 0, 0, 0);
            Point corner = _spot.PointToScreen(new Point(2, 2));
            double scale = VisualTreeHelper.GetDpi(_panel).DpiScaleX;
            return DockRules.Fit((int)Math.Round(corner.X), (int)Math.Round(corner.Y),
                                 (int)Math.Round((_spot.ActualWidth - 4) * scale), (int)Math.Round((_spot.ActualHeight - 4) * scale), aspect);
        }
    }
}
