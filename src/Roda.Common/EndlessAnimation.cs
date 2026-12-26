// Roda addition (26 Dec 2026, card 2698A). Licensed under the Apache License 2.0.
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media.Animation;

namespace Roda.Common
{
    /// <summary>An animation without an end (a blink, a rolling wheel) that stops when it is taken off. BeginAnimation with null only
    /// takes it off the element: its clock goes on, and WPF draws for it 10 to 60 times a second until the next garbage collection.
    /// In an idle Roda that was minutes. One for each element. Elements with the same animation share its clock: two of their own
    /// are out of step, and WPF draws for each.</summary>
    public static class EndlessAnimation
    {
        private sealed class Running
        {
            public AnimationTimeline Animation;
            public AnimationClock Clock;
            public int Elements;
        }

        [ThreadStatic] private static List<Running> _running;
        private static readonly DependencyProperty RunningProperty = DependencyProperty.RegisterAttached("Running", typeof(Running), typeof(EndlessAnimation));

        /// <param name="animation">Null takes the one that runs off again.</param>
        public static void Run(DependencyObject target, DependencyProperty property, AnimationTimeline animation)
        {
            _running ??= new List<Running>();
            var old = (Running)target.GetValue(RunningProperty);
            Running now = null;
            if (animation != null)
            {
                now = _running.Find(r => r.Animation == animation);
                if (now == null) _running.Add(now = new Running { Animation = animation, Clock = animation.CreateClock() });
                now.Elements++;
            }
            ((IAnimatable)target).ApplyAnimationClock(property, now?.Clock);
            target.SetValue(RunningProperty, now);
            if (old == null || --old.Elements > 0) return;
            old.Clock.Controller.Remove();
            _running.Remove(old);
        }
    }
}
