// Roda addition (24 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using ManagedShell.Interop;

namespace Roda.Common
{
    /// <summary>
    /// One screen under a veil, with a Roda card in its middle that counts seconds down: a line of words, the seconds
    /// left, a bar that runs out and a foot, which is a button or a hint (look B of the mockup, the owner, 18 Dec 2026).
    /// The power countdown and the warning before the screens sleep put one on every screen.
    /// </summary>
    public sealed class VeilWindow : Window
    {
        /// <summary>The seconds left, in DIP: the card's one type size that is not the theme's (docs/design.md, section 4).</summary>
        private const double CountSize = 72;
        private const double TrackWidth = 260;
        private const uint MOUSEEVENTF_MOVE = 0x0001;

        [DllImport("user32.dll")]
        private static extern void mouse_event(uint flags, int dx, int dy, int data, IntPtr extra);

        private readonly TextBlock _count = new TextBlock { FontSize = CountSize, FontWeight = FontWeights.Medium, HorizontalAlignment = HorizontalAlignment.Center, LineHeight = 80 };
        private readonly Border _left = new Border { Height = 4, HorizontalAlignment = HorizontalAlignment.Left };

        /// <param name="bounds">The screen, in device pixels.</param>
        /// <param name="line">The words over the count; also the window's title, which a screen reader says.</param>
        /// <param name="foot">What <see cref="FootButton"/> or <see cref="Hint"/> made.</param>
        /// <param name="takesKeys">True gives this veil the keyboard, so Esc, Enter and Space reach its button. False
        /// leaves the focus with the program in front, also on a click.</param>
        public VeilWindow(System.Drawing.Rectangle bounds, string line, UIElement foot, bool takesKeys)
        {
            Title = line;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            ShowActivated = takesKeys;
            Topmost = true;
            AllowsTransparency = true;
            SetResourceReference(BackgroundProperty, "RodaVeil");
            SetResourceReference(FontFamilyProperty, "GlobalFontFamily");

            _count.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarAmber");
            _left.SetResourceReference(Border.BackgroundProperty, "RodaBarAmber");
            var track = new Border { Width = TrackWidth, Height = 4, Margin = new Thickness(0, 10, 0, 10), Child = _left };
            track.SetResourceReference(Border.BackgroundProperty, "RodaBarLine");

            var words = new StackPanel { Margin = new Thickness(48, 26, 48, 26) };
            words.Children.Add(Line(line));
            words.Children.Add(_count);
            words.Children.Add(track);
            words.Children.Add(foot);

            var card = new DecoBorder
            {
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), RuleEdge = Dock.Top, Child = words,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            };
            card.SetResourceReference(Border.BackgroundProperty, "RodaBarPanel");
            card.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            card.SetResourceReference(DecoBorder.RuleProperty, "RodaBarLine");
            Content = card;

            IntPtr hwnd = new WindowInteropHelper(this).EnsureHandle();
            if (!takesKeys)
                NativeMethods.SetWindowLong(hwnd, NativeMethods.WindowLongFlags.GWL_EXSTYLE,
                    NativeMethods.GetWindowLong(hwnd, NativeMethods.WindowLongFlags.GWL_EXSTYLE) | (int)NativeMethods.ExtendedWindowStyles.WS_EX_NOACTIVATE);
            TitleBarPinCover.Mark(hwnd);
            // Placed before it is shown, so it never flashes on another screen, and again after: moving onto a screen
            // of another scale makes WPF resize the window for it (WM_DPICHANGED), as in CentreSearchWindow.
            Place(hwnd, bounds);
            Show();
            Place(hwnd, bounds);
            if (takesKeys)
            {
                // Windows lets a program take the keyboard only when it had the last input, and a click on the status
                // panel, which never takes the keyboard, did not always count: Esc then went to the program behind the
                // veil (seen in the test VM, 24 Dec 2026). A mouse movement of nothing is input from this program.
                mouse_event(MOUSEEVENTF_MOVE, 0, 0, 0, IntPtr.Zero);
                NativeMethods.SetForegroundWindow(hwnd);
                foot.Focus();
            }
        }

        private static void Place(IntPtr hwnd, System.Drawing.Rectangle bounds) =>
            NativeMethods.SetWindowPos(hwnd, (IntPtr)NativeMethods.WindowZOrder.HWND_TOPMOST, bounds.X, bounds.Y, bounds.Width, bounds.Height,
                (int)NativeMethods.SetWindowPosFlags.SWP_NOACTIVATE);

        /// <summary>A foot that only says something.</summary>
        public static UIElement Hint(string text) => Line(text);

        /// <summary>A foot to press. It is the veil's cancel button, so Esc presses it on the veil that has the keyboard.</summary>
        public static UIElement FootButton(string text, Action onClick)
        {
            var button = new Button { Content = text, IsCancel = true, MinWidth = 140, MinHeight = 36, HorizontalAlignment = HorizontalAlignment.Center };
            button.SetResourceReference(StyleProperty, "RodaButton");
            button.SetResourceReference(Control.FontSizeProperty, "LargeFontSize");
            button.Click += (s, e) => onClick();
            return button;
        }

        private static TextBlock Line(string text)
        {
            var line = new TextBlock { Text = text, HorizontalAlignment = HorizontalAlignment.Center };
            line.SetResourceReference(TextBlock.FontSizeProperty, "LargeFontSize");
            line.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarMuted");
            return line;
        }

        /// <summary>Shows the time left: whole seconds, rounded up so the last second reads 1, and the bar at its share
        /// of <paramref name="of"/>.</summary>
        public void Say(double left, double of)
        {
            _count.Text = ((int)Math.Ceiling(left)).ToString(CultureInfo.CurrentCulture);
            _left.Width = TrackWidth * left / of;
        }
    }
}
