using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Roda.ActionCentre
{
    /// <summary>
    /// A small toast for an urgent alert that arrives while a fullscreen app runs (1774). It never takes focus,
    /// goes away by itself after a few seconds, and a click closes it. The alert itself stays in the panel.
    /// </summary>
    public sealed class ToastWindow : Window
    {
        private const double WidthDip = 340;
        private readonly DispatcherTimer _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(8) };

        public ToastWindow(Alert alert)
        {
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            ShowActivated = false;
            Focusable = false;
            Width = WidthDip;
            SizeToContent = SizeToContent.Height;
            SetResourceReference(BackgroundProperty, "RodaBarBack");

            var stripe = new Border { Width = 6, Background = AlertItem.ColourBrush(alert.Colour) };
            var text = new StackPanel { Margin = new Thickness(12, 10, 12, 10) };
            text.Children.Add(Line(alert.Source, Roda.Common.RodaFonts.SmallSize, "RodaBarMuted"));
            text.Children.Add(Line(alert.Title, Roda.Common.RodaFonts.LargeSize, "RodaBarText"));
            if (!string.IsNullOrEmpty(alert.Message)) text.Children.Add(Line(alert.Message, Roda.Common.RodaFonts.NoteSize, "RodaBarMuted"));

            var row = new DockPanel();
            DockPanel.SetDock(stripe, Dock.Left);
            row.Children.Add(stripe);
            row.Children.Add(text);

            var frame = new Border { BorderThickness = new Thickness(1), Child = row };
            frame.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            Content = frame;

            MouseLeftButtonUp += (s, e) => Close();
            _timer.Tick += (s, e) => { _timer.Stop(); Close(); };
            Roda.Common.TitleBarPinCover.Mark(Native.MakeNoActivate(this));
        }

        private TextBlock Line(string s, double size, string brushKey)
        {
            var tb = new TextBlock { Text = s ?? "", FontSize = size, TextWrapping = TextWrapping.Wrap };
            tb.SetResourceReference(TextBlock.ForegroundProperty, brushKey);
            return tb;
        }

        public void ShowToast()
        {
            Roda.Common.Loading.StartScreen.EndFor(nameof(ToastWindow));
            Show();
            UpdateLayout();
            System.Drawing.Rectangle wa = System.Windows.Forms.Screen.PrimaryScreen.WorkingArea;
            double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
            int w = (int)Math.Round(WidthDip * scale);
            int h = (int)Math.Round(ActualHeight * scale);
            int margin = (int)Math.Round(12 * scale);
            Native.PlaceTopmost(new System.Windows.Interop.WindowInteropHelper(this).Handle, wa.Right - w - margin, wa.Top + margin, w, h);
            _timer.Start();
        }
    }
}
