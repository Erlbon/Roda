using Roda.Common;
using System;
using System.Collections.Generic;
using System.Threading;
using Xunit;

namespace Roda.Settings.Tests
{
    // 19 Dec 2026, the start-up deadlock: SystemEvents keeps the context a handler was added with and calls Send on it.
    public class SystemEventsSubscribeTests
    {
        private sealed class UiThread : SynchronizationContext
        {
            public readonly List<SendOrPostCallback> Posted = new();
            public override void Post(SendOrPostCallback d, object state) => Posted.Add(d);
            public override void Send(SendOrPostCallback d, object state) => throw new InvalidOperationException("waited for the UI thread");
        }

        [Fact]
        public void AHandlerIsPostedToTheSubscribersThreadAndNeverWaitedFor()
        {
            SynchronizationContext before = SynchronizationContext.Current;
            var ui = new UiThread();
            SynchronizationContext.SetSynchronizationContext(ui);
            try
            {
                SynchronizationContext kept = null;
                SystemEventsSubscribe.Posted(() => kept = SynchronizationContext.Current);

                kept.Send(_ => { }, null);

                Assert.Single(ui.Posted);
                Assert.Same(ui, SynchronizationContext.Current);
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(before);
            }
        }
    }
}
