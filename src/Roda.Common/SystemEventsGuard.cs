using Microsoft.Win32;
using System;
using System.Collections;
using System.Reflection;
using System.Threading;

namespace Roda.Common
{
    /// <summary>
    /// 19 Dec 2026, the start-up deadlock. .NET raises SystemEvents on a thread of its own and waits (Send) for the thread
    /// that added each handler. As the shell, Roda's UI thread waits for that thread's window while it sets the work area,
    /// and the two stopped each other. Windows Forms adds a handler of its own whenever the screen list is read again, so
    /// wrapping the places that subscribe cannot cover them: the guard runs first on each event and turns every wait into
    /// a post.
    /// </summary>
    public static class SystemEventsGuard
    {
        private const BindingFlags Hidden = BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic;

        /// <summary>Call before anything else subscribes: handlers run in the order they were added.</summary>
        public static void Install()
        {
            SynchronizationContext here = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null);   // the guard itself runs on the events thread
            try
            {
                SystemEvents.DisplaySettingsChanging += PostAll;
                SystemEvents.DisplaySettingsChanged += PostAll;
                SystemEvents.UserPreferenceChanging += PostAll;
                SystemEvents.UserPreferenceChanged += PostAll;
                SystemEvents.TimeChanged += PostAll;
                SystemEvents.PowerModeChanged += PostAll;
            }
            finally { SynchronizationContext.SetSynchronizationContext(here); }
        }

        private static void PostAll(object sender, EventArgs e)
        {
            Type events = typeof(SystemEvents);
            lock (events.GetField("s_eventLockObject", Hidden).GetValue(null))
            {
                var handlers = (IDictionary)events.GetField("s_handlers", Hidden).GetValue(null);
                foreach (IEnumerable list in handlers.Values)
                {
                    foreach (object handler in list)
                    {
                        FieldInfo field = handler.GetType().GetField("_syncContext", Hidden);
                        var context = (SynchronizationContext)field.GetValue(handler);
                        // the plain base context calls straight away on the events thread: nothing to wait for
                        if (context != null && context.GetType() != typeof(SynchronizationContext) && context is not PostOnly)
                        {
                            field.SetValue(handler, new PostOnly(context));
                        }
                    }
                }
            }
        }

        private sealed class PostOnly : SynchronizationContext
        {
            private readonly SynchronizationContext _target;

            public PostOnly(SynchronizationContext target) { _target = target; }

            public override void Send(SendOrPostCallback d, object state) => _target.Post(d, state);
        }
    }
}
