// Roda addition (new file, 25 Dec 2026, 1927A). Licensed under the Apache License 2.0.
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Roda.Common
{
    /// <summary>Previous, play or pause, next: under the window bar's picture of a player's window (4265A), and in the flyout
    /// of what plays now (1927A).</summary>
    public sealed class PlayerButtons : StackPanel
    {
        private readonly bool _inFlyout;
        private readonly Path _playIcon = Icon(PlayerIcons.Play);
        private readonly Button _previous, _play, _next;
        private MediaSession _media;

        /// <summary>One of the buttons was pressed: the player's app id and what it is to do.</summary>
        public event Action<string, MediaCommand> Pressed;

        /// <param name="inFlyout">In a flyout the buttons take the keyboard and act on release (<see cref="FlyoutFrame.OnRelease"/>).</param>
        public PlayerButtons(bool inFlyout)
        {
            _inFlyout = inFlyout;
            Orientation = Orientation.Horizontal;
            HorizontalAlignment = HorizontalAlignment.Center;
            _previous = Add(Icon(PlayerIcons.Previous), () => MediaCommand.Previous);
            _play = Add(_playIcon, () => _media.Playing ? MediaCommand.Pause : MediaCommand.Play);
            _next = Add(Icon(PlayerIcons.Next), () => MediaCommand.Next);
            _previous.ToolTip = "Previous";
            _next.ToolTip = "Next";
        }

        private static Path Icon(string data)
        {
            var icon = new Path { Data = Geometry.Parse(data), StrokeThickness = IconLine.Width, Width = 16, Height = 16 };
            icon.SetResourceReference(Shape.StrokeProperty, "RodaIconInk");
            return icon;
        }

        private Button Add(Path icon, Func<MediaCommand> command)
        {
            var button = new Button { Content = icon, Width = 34, Height = 26, Margin = new Thickness(3, 0, 3, 0), Focusable = _inFlyout };
            button.SetResourceReference(StyleProperty, "RodaIconButton");
            void Press() => Pressed?.Invoke(_media.AppId, command());
            if (_inFlyout) FlyoutFrame.OnRelease(button, Press);
            else button.Click += (s, e) => Press();
            Children.Add(button);
            return button;
        }

        public void Show(MediaSession media)
        {
            _media = media;
            _playIcon.Data = Geometry.Parse(media.Playing ? PlayerIcons.Pause : PlayerIcons.Play);
            _play.ToolTip = media.Playing ? "Pause" : "Play";
            _previous.IsEnabled = media.CanPrevious;
            _next.IsEnabled = media.CanNext;
            foreach (Button b in new[] { _previous, _next }) b.Opacity = b.IsEnabled ? 1 : 0.5;
        }
    }
}
