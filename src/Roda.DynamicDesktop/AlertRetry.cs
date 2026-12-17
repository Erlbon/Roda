using System;
using System.Windows.Threading;

namespace Roda.DynamicDesktop
{
    internal static class AlertRetry
    {
        /// <summary>Posts with <paramref name="post"/>, which says false while the action centre is not there yet (Roda is
        /// still starting); tries again every five seconds, <paramref name="triesLeft"/> more times (a minute).</summary>
        public static void Post(Func<bool> post, int triesLeft = 12)
        {
            if (post() || triesLeft <= 0) return;
            var retry = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
            retry.Tick += (s, e) =>
            {
                retry.Stop();
                Post(post, triesLeft - 1);
            };
            retry.Start();
        }
    }
}
