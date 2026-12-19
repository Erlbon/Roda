// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// 19 Dec 2026, the start-up deadlock: .NET calls a SystemEvents handler with Send on the SynchronizationContext it was
// added with, so .NET's events thread waits for Roda's UI thread. As the shell, the UI thread sets the work area, which
// tells every window and waits for each, the events thread's own among them: both waited for ever.
using System;
using System.Threading;

namespace Roda.Common
{
    public static class SystemEventsSubscribe
    {
        /// <summary>Runs "SystemEvents.X += handler" so that the handler is posted to this thread, never waited for.
        /// Every SystemEvents handler Roda adds goes through here.</summary>
        public static void Posted(Action subscribe)
        {
            SynchronizationContext here = SynchronizationContext.Current;
            if (here == null)
            {
                subscribe();
                return;
            }

            SynchronizationContext.SetSynchronizationContext(new PostOnly(here));
            try { subscribe(); }
            finally { SynchronizationContext.SetSynchronizationContext(here); }
        }

        private sealed class PostOnly : SynchronizationContext
        {
            private readonly SynchronizationContext _target;

            public PostOnly(SynchronizationContext target) { _target = target; }

            public override void Send(SendOrPostCallback d, object state) => _target.Post(d, state);
        }
    }
}
