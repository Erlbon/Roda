// Roda addition (28 Dec 2026). Licensed under the Apache License 2.0.
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace Roda.Common
{
    /// <summary>A press beside a slider's knob moves the knob there (IsMoveToPointEnabled) and takes hold of it, so the pointer can be dragged on.
    /// WPF by itself only moves it.</summary>
    public static class SliderDrag
    {
        public static readonly DependencyProperty FromAnywhereProperty = DependencyProperty.RegisterAttached("FromAnywhere", typeof(bool), typeof(SliderDrag),
            new PropertyMetadata(false, (d, e) =>
            {
                var slider = (Slider)d;
                // the slider has handled the press by the time this is asked
                if ((bool)e.NewValue) slider.AddHandler(UIElement.PreviewMouseLeftButtonDownEvent, new MouseButtonEventHandler(Press), true);
                else slider.RemoveHandler(UIElement.PreviewMouseLeftButtonDownEvent, new MouseButtonEventHandler(Press));
            }));

        public static bool GetFromAnywhere(Slider slider) => (bool)slider.GetValue(FromAnywhereProperty);
        public static void SetFromAnywhere(Slider slider, bool value) => slider.SetValue(FromAnywhereProperty, value);

        private static void Press(object sender, MouseButtonEventArgs e)
        {
            var slider = (Slider)sender;
            Thumb thumb = (slider.Template?.FindName("PART_Track", slider) as Track)?.Thumb;
            if (thumb == null || thumb.IsMouseOver) return;   // on the knob itself it takes the press as ever
            slider.UpdateLayout();   // the knob is under the pointer before it measures the drag from there
            thumb.RaiseEvent(new MouseButtonEventArgs(e.MouseDevice, e.Timestamp, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonDownEvent });
        }
    }
}
