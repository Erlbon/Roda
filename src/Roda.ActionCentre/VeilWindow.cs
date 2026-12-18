// Roda addition (18 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
// A black veil over one screen with a Roda card in its middle: a line of words, the seconds left in large type, a line that
// runs down with them, and a foot (how to stop it: a hint, or an Abort button). Shared by the warning before the screens sleep
// and by the countdown before Sleep, Sign out, Restart and Shut down (look B of the mockup, Erlend, 18 Dec 2026).

using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Roda.Common;

namespace Roda.ActionCentre
{
    internal sealed class VeilWindow : Window
    {
        /// <summary>The window title, which <see cref="Native.PlaceTopmost"/> looks for: the rail does not come in front of a veil.</summary>
        public const string VeilTitle = "Roda veil";

        private const double TrackWidth = 260;
        private readonly TextBlock _seconds = new TextBlock { FontSize = 72, FontWeight = FontWeights.Medium, HorizontalAlignment = HorizontalAlignment.Center, LineHeight = 80 };
        private readonly Border _left = new Border { HorizontalAlignment = HorizontalAlignment.Left };

        public VeilWindow(System.Drawing.Rectangle bounds, string line, UIElement foot)
        {
            Title = VeilTitle;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = true;
            AllowsTransparency = true;
            Background = new SolidColorBrush(Color.FromArgb(0x99, 0, 0, 0));
            Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/Roda.ActionCentre;component/EdgePanelStyles.xaml", UriKind.Relative) });
            SetResourceReference(FontFamilyProperty, "GlobalFontFamily");

            _seconds.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarAmber");
            _left.SetResourceReference(Border.BackgroundProperty, "RodaBarAmber");
            _left.Height = 4;
            var track = new Border { Width = TrackWidth, Height = 4, Margin = new Thickness(0, 10, 0, 10), Child = _left };
            track.SetResourceReference(Border.BackgroundProperty, "RodaBarLine");

            var words = new StackPanel { Margin = new Thickness(48, 26, 48, 26) };
            words.Children.Add(Line(line));
            words.Children.Add(_seconds);
            words.Children.Add(track);
            words.Children.Add(foot);

            var card = new DecoBorder { BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), RuleEdge = Dock.Top, Child = words,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            card.SetResourceReference(Border.BackgroundProperty, "RodaBarPanel");
            card.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            card.SetResourceReference(DecoBorder.RuleProperty, "RodaBarLine");
            Content = card;

            Show();
            Native.CoverTitleBarPins(Native.MakeNoActivate(this));
            Native.PlaceTopmost(new System.Windows.Interop.WindowInteropHelper(this).Handle, bounds.X, bounds.Y, bounds.Width, bounds.Height);
        }

        /// <summary>A muted line under the seconds, for how to stop it.</summary>
        public static UIElement Hint(string text) => Line(text);

        /// <summary>An outlined button under the seconds.</summary>
        public static UIElement AbortButton(string text, Action onClick)
        {
            var button = new Button { Content = text, Width = 140, Height = 36, FontSize = 16, HorizontalAlignment = HorizontalAlignment.Center, BorderThickness = new Thickness(1) };
            button.SetResourceReference(StyleProperty, "StripButton");
            button.SetResourceReference(Control.BorderBrushProperty, "RodaBarLine");
            button.Click += (s, e) => onClick();
            return button;
        }

        private static TextBlock Line(string text)
        {
            var line = new TextBlock { Text = text, FontSize = 16, HorizontalAlignment = HorizontalAlignment.Center };
            line.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarMuted");
            return line;
        }

        /// <param name="fraction">How much of the time is left, 1 to 0.</param>
        public void Say(int seconds, double fraction)
        {
            _seconds.Text = seconds.ToString(System.Globalization.CultureInfo.CurrentCulture);
            _left.Width = TrackWidth * Math.Min(1, Math.Max(0, fraction));
        }
    }
}
