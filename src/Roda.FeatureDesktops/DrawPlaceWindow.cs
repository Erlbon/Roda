// Roda addition (new file, 25 Dec 2026, 4260A). Licensed under the Apache License 2.0.
// Over a room whose layout is "By hand" while a program is about to start: the pointer is a cross, and the rectangle drawn
// is where the program opens. Esc, "Let Roda choose" or a click on another screen leaves the place to Roda.

using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using Roda.Common.Localization;

namespace Roda.FeatureDesktops
{
    internal sealed class DrawPlaceWindow : Window
    {
        /// <summary>A smaller rectangle is a slip of the hand, in screen pixels.</summary>
        private const int LeastWidth = 160, LeastHeight = 100;

        private readonly Box _area;
        private readonly Action<Box?> _done;
        private readonly Canvas _canvas = new Canvas { Background = Brushes.Transparent };
        private readonly Rectangle _frame = new Rectangle { StrokeThickness = 2, Visibility = Visibility.Collapsed };
        private Point? _from;
        private bool _finished;

        /// <param name="done">Called once, after the window is gone, with the place in screen pixels, or null.</param>
        public DrawPlaceWindow(Box area, string program, Action<Box?> done)
        {
            _area = area;
            _done = done;
            Title = "Roda draw a place";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            AllowsTransparency = true;
            Background = null;
            ShowInTaskbar = false;
            Topmost = true;
            Cursor = Cursors.Cross;

            var dim = new Border { Opacity = 0.45 };
            dim.SetResourceReference(Border.BackgroundProperty, "RodaBarBack");
            _frame.SetResourceReference(Shape.StrokeProperty, "RodaBarAmber");
            _canvas.Children.Add(_frame);

            var text = new TextBlock { Text = string.Format(DisplayString.Translate("Draw where {0} opens"), program), FontSize = 15, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
            text.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");
            var choose = new Button { Content = DisplayString.Translate("Let Roda choose"), IsCancel = true, Cursor = Cursors.Arrow, Margin = new Thickness(0) };
            choose.SetResourceReference(StyleProperty, "FlyoutButton");
            choose.Click += (s, e) => Finish(null);
            var line = new StackPanel { Orientation = Orientation.Horizontal, Children = { text, choose } };
            var head = new Border { Child = line, Padding = new Thickness(16, 10, 12, 10), Margin = new Thickness(0, 24, 0, 0), BorderThickness = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top };
            head.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/Roda.Common;component/Flyout.xaml") });
            head.SetResourceReference(Border.BackgroundProperty, "RodaBarPanel");
            head.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            Content = new Grid { Children = { dim, _canvas, head } };

            // twice: moving onto a screen of another scale makes WPF resize the window for it
            SourceInitialized += (s, e) => { Place(); Place(); };
            Deactivated += (s, e) => Finish(null);
            _canvas.MouseLeftButtonDown += (s, e) => { _from = e.GetPosition(_canvas); _canvas.CaptureMouse(); };
            _canvas.MouseMove += (s, e) => { if (_from != null) Frame(new Rect(_from.Value, e.GetPosition(_canvas))); };
            _canvas.MouseLeftButtonUp += (s, e) => Drawn(e.GetPosition(_canvas));
        }

        private void Place() =>
            Native.SetWindowPos(new WindowInteropHelper(this).Handle, IntPtr.Zero, _area.Left, _area.Top, _area.Width, _area.Height, Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);

        private void Frame(Rect r)
        {
            Canvas.SetLeft(_frame, r.X);
            Canvas.SetTop(_frame, r.Y);
            _frame.Width = r.Width;
            _frame.Height = r.Height;
            _frame.Visibility = Visibility.Visible;
        }

        private void Drawn(Point to)
        {
            if (_from == null) return;
            double scale = PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice.M11;
            var r = Rect.Intersect(new Rect(_from.Value, to), new Rect(_canvas.RenderSize));
            _from = null;
            _canvas.ReleaseMouseCapture();
            _frame.Visibility = Visibility.Collapsed;
            if (r.IsEmpty) return;
            var box = new Box(_area.Left + (int)(r.X * scale), _area.Top + (int)(r.Y * scale), (int)(r.Width * scale), (int)(r.Height * scale));
            if (box.Width >= LeastWidth && box.Height >= LeastHeight) Finish(box);
        }

        private void Finish(Box? place)
        {
            if (_finished) return;
            _finished = true;
            Closed += (s, e) => _done(place);
            Dispatcher.BeginInvoke(new Action(Close));   // not from inside Deactivated, where closing is refused
        }
    }
}
