// Roda addition (26 Dec 2026, card 2698A). Licensed under the Apache License 2.0.
using System.Windows;
using System.Windows.Media.Animation;

namespace Roda.Common
{
    /// <summary>An animation without an end (a blink, a rolling wheel) that stops when it is taken off. BeginAnimation with null only
    /// takes it off the element: its clock goes on, and WPF draws for it 10 to 60 times a second until the next garbage collection.
    /// In an idle Roda that was minutes. One for each element.</summary>
    public static class EndlessAnimation
    {
        private static readonly DependencyProperty ClockProperty = DependencyProperty.RegisterAttached("Clock", typeof(AnimationClock), typeof(EndlessAnimation));

        /// <param name="animation">Null takes the one that runs off again.</param>
        public static void Run(DependencyObject target, DependencyProperty property, AnimationTimeline animation)
        {
            var old = (AnimationClock)target.GetValue(ClockProperty);
            AnimationClock clock = animation?.CreateClock();
            ((IAnimatable)target).ApplyAnimationClock(property, clock);
            old?.Controller.Remove();
            target.SetValue(ClockProperty, clock);
        }
    }
}
