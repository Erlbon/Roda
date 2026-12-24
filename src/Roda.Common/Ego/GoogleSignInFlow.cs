// Roda addition (24 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.IO;
using System.Threading.Tasks;

namespace Roda.Common.Ego
{
    /// <summary>The one Google sign-in a panel has under way. Kept apart from the window so it can be tested.</summary>
    public sealed class GoogleSignInFlow
    {
        /// <summary>What <see cref="RunAsync"/> returns when Spoke-Ego could not be reached.</summary>
        public static readonly Exception NotRunning = new InvalidOperationException("Spoke-Ego is not running.");

        private sealed class Wait
        {
            public EgoPipeClient Client;
            public DateTime Started = DateTime.UtcNow;
            public bool Cancelled;
        }

        private Wait _wait;

        public bool Waiting => _wait != null;

        public DateTime Started => _wait.Started;

        /// <summary>Holds its own connection open: Ego answers sign_in_finish only when the person has signed in.
        /// Returns why it failed; null when it worked, was cancelled, or another sign-in is already under way.</summary>
        public async Task<Exception> RunAsync(Func<Task<EgoPipeClient>> connect, Action<string> open, Action waiting)
        {
            if (_wait != null) return null;
            // Taken before the first await: a second click while the connection opens must not start a second sign-in,
            // because Ego ends the first with a refusal and nobody has cancelled that one.
            var wait = _wait = new Wait();
            EgoPipeClient client = null;
            try
            {
                client = await connect();
                if (client == null) return NotRunning;
                wait.Client = client;
                waiting();
                open(await client.SignInStartAsync());
                (string accountId, _) = await client.SignInFinishAsync();
                // the old "Google no longer accepts this login" must not stay on screen after a good sign-in (the clock's
                // next read would clear it, but nothing redraws the panel then)
                if (accountId != null) GoogleAccountProblems.Set(accountId, null);
                return null;
            }
            catch (Exception ex)
            {
                return wait.Cancelled ? null : ex;   // a cancelled wait ends with an error from Ego, not a failure
            }
            finally
            {
                _wait = null;
                if (client != null) await client.DisposeAsync();
            }
        }

        public async Task CancelAsync()
        {
            Wait wait = _wait;
            if (wait?.Client == null) return;
            wait.Cancelled = true;
            try
            {
                await wait.Client.SignInCancelAsync();
            }
            catch (Exception ex) when (ex is IOException || ex is ObjectDisposedException)
            {
                // Ego answers the ended sign-in first, and RunAsync then closes the connection this answer was to come on.
            }
        }
    }
}
