// Roda addition (20 Dec 2026, cards 3850A-3858A). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using Roda.Common.Ego;
using Roda.Common.Garrio;
using Xunit;

namespace Roda.Settings.Tests
{
    [Collection("Garrio secrets")]
    public sealed class EgoIntegrationTests
    {
        [Fact]
        public async Task AnOutdatedCopyInCredentialManagerIsDroppedWhenEgoHoldsANewerOne()
        {
            string pipeName = "Roda.Ego.RodaTest." + Guid.NewGuid().ToString("N");
            string testPrefix = "Roda/Garrio/ego-old-" + Guid.NewGuid().ToString("N");
            string legacyKeyTarget = testPrefix + "/history-key";
            WindowsCredentials.Write(legacyKeyTarget, "old-key");
            await using var mockDaemon = new MockEgoPipeDaemon(pipeName);
            mockDaemon.Start();
            mockDaemon.Put("garrio/history-key", "new-key", DateTimeOffset.UtcNow.AddMinutes(5));
            try
            {
                await using EgoPipeClient client = await EgoPipeClient.ConnectAsync(pipeName);

                await EgoMigrator.MigrateGarrioAsync(client, testPrefix);

                Assert.Null(WindowsCredentials.Read(legacyKeyTarget));   // not left to be sent while Ego is away
                Assert.Equal("new-key", await client.GetSecretAsync("garrio/history-key"));
            }
            finally { WindowsCredentials.Delete(legacyKeyTarget); }
        }

        [Fact]
        public async Task EgoPipeClient_RoundTrip_Migration_AndLiveRevocation()
        {
            string pipeName = "Roda.Ego.RodaTest." + Guid.NewGuid().ToString("N");
            string testPrefix = "Roda/Garrio/ego-mig-" + Guid.NewGuid().ToString("N");
            string legacyKeyTarget = testPrefix + "/history-key";
            string legacyAccTarget = testPrefix + "/account/irc/alice";

            WindowsCredentials.Write(legacyKeyTarget, "migrated-history-key");
            WindowsCredentials.Write(legacyAccTarget, "alice-pw");

            await using var mockDaemon = new MockEgoPipeDaemon(pipeName);
            mockDaemon.Start();

            try
            {
                await using EgoPipeClient client = await EgoPipeClient.ConnectAsync(pipeName);
                Assert.Equal("roda-shell", await client.PingCallerIdAsync());

                // 1. Automatic one-time migration (3855A): moves secrets into Ego and deletes legacy entries
                EgoMigrationSummary summary = await EgoMigrator.MigrateGarrioAsync(client, testPrefix);
                Assert.Equal(2, summary.MigratedCount);
                Assert.Equal(0, summary.SkippedCount);
                Assert.Null(WindowsCredentials.Read(legacyKeyTarget));
                Assert.Null(WindowsCredentials.Read(legacyAccTarget));
                Assert.Equal("migrated-history-key", await client.GetSecretAsync("garrio/history-key"));
                Assert.Equal("alice-pw", await client.GetSecretAsync("garrio/account/irc/alice"));

                // 2. GarrioSecrets wired to EgoSecretStore reads/writes through Ego
                using var store = new EgoSecretStore(pipeName, allowLegacyFallback: false);
                var secrets = new GarrioSecrets(store);
                Assert.Equal("migrated-history-key", secrets.HistoryKey);
                Assert.Equal(HistoryChoice.Key, secrets.Choice);

                var revokedTcs = new TaskCompletionSource<EgoGrantRevokedEvent>(TaskCreationOptions.RunContinuationsAsynchronously);
                secrets.GrantRevoked += e => revokedTcs.TrySetResult(e);

                // 3. Push grant.revoked from daemon -> EgoSecretStore -> GarrioSecrets
                await mockDaemon.PushGrantRevokedAsync("garrio/history-key", "user_revoked");
                EgoGrantRevokedEvent rev = await revokedTcs.Task.WaitAsync(TimeSpan.FromSeconds(5));
                Assert.Equal("garrio/history-key", rev.Scope);
                Assert.Equal("user_revoked", rev.Reason);
            }
            finally
            {
                WindowsCredentials.Delete(legacyKeyTarget);
                WindowsCredentials.Delete(legacyAccTarget);
            }
        }

        [Theory]
        [InlineData("garrio/history-key", true)]
        [InlineData("garrio/*", true)]
        [InlineData("garrio/account/irc/alice", false)]
        [InlineData("garrio/history-key", true, "secret_deleted")]
        public async Task APermissionTakenBackForTheHistoryKeyClosesGarriosHistory(string scope, bool closes, string reason = "user_revoked")
        {
            string egoPipe = "Roda.Ego.RodaTest." + Guid.NewGuid().ToString("N");
            string garrioPipe = "Garrio.test." + Guid.NewGuid().ToString("N");
            await using var mockDaemon = new MockEgoPipeDaemon(egoPipe);
            mockDaemon.Start();
            mockDaemon.Put(GarrioSecrets.EgoHistoryKeyId, "the key", DateTimeOffset.UtcNow);
            using var store = new EgoSecretStore(egoPipe, allowLegacyFallback: false);
            using var engine = new NamedPipeServerStream(garrioPipe, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
                PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            using var client = new GarrioClient(new GarrioOptions { PipeName = garrioPipe, Secrets = new GarrioSecrets(store) }, TimeSpan.FromMilliseconds(100));
            client.Start();
            await engine.WaitForConnectionAsync().WaitAsync(TimeSpan.FromSeconds(5));
            using var reader = new StreamReader(engine);
            using var writer = new StreamWriter(engine) { AutoFlush = true };
            await writer.WriteLineAsync("{\"event\":\"ready\",\"history_close\":true}");
            Assert.Contains("history_open", await reader.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(5)));

            await writer.WriteLineAsync("{\"event\":\"history_open\",\"ok\":true,\"encrypted\":true}");
            await Until(() => client.HistoryState == GarrioHistoryState.OpenEncrypted);
            if (reason == "secret_deleted") mockDaemon.Remove(scope);
            await mockDaemon.PushGrantRevokedAsync(scope, reason);

            var sent = reader.ReadLineAsync();
            if (closes)
            {
                Assert.Contains("history_close", await sent.WaitAsync(TimeSpan.FromSeconds(5)));
                await writer.WriteLineAsync("{\"event\":\"history_closed\"}");
                // A deleted key is not one that Ego still keeps: the room then offers to make one
                await Until(() => client.HistoryState == (reason == "secret_deleted" ? GarrioHistoryState.KeyNeeded : GarrioHistoryState.KeyRefused));
            }
            else await Assert.ThrowsAsync<TimeoutException>(() => sent.WaitAsync(TimeSpan.FromSeconds(1)));
        }

        [Fact]
        public async Task AForgottenKeyIsLockedBehindWindowsHello_andOpensTheChatsAgain()
        {
            string pipeName = "Roda.Ego.SecondChance." + Guid.NewGuid().ToString("N");
            await using var daemon = new MockEgoPipeDaemon(pipeName);
            daemon.Start();
            using var store = new EgoSecretStore(pipeName, allowLegacyFallback: false);
            var secrets = new GarrioSecrets(store);
            secrets.SetHistoryKey("the first key");
            Assert.True(secrets.ChangeHistoryKey("the first key", "the second key"));   // not finished: chats can have either key

            Assert.True(secrets.ForgetHistoryKeyForNow());

            Assert.Equal(HistoryChoice.None, secrets.Choice);
            Assert.Null(secrets.HistoryKey);
            Assert.Null(secrets.OldHistoryKey);
            Assert.True(secrets.ForgottenKeyHeld);
            Assert.Equal(new[]
            {
                "grant roda-shell garrio/history-key-forgotten WindowsHello",
                "grant spoke-garrio garrio/history-key-forgotten Deny",
                "secret garrio/history-key-forgotten",
            }, daemon.Stored.Where(s => s.Contains("forgotten")));   // the rules are there before the key

            daemon.RefusesReading = true;   // Windows Hello did not pass
            Assert.False(secrets.ReopenWithForgottenKey());
            Assert.True(secrets.ForgottenKeyHeld);
            Assert.Equal(HistoryChoice.None, secrets.Choice);

            daemon.RefusesReading = false;
            Assert.True(secrets.ReopenWithForgottenKey());
            Assert.Equal("the second key", secrets.HistoryKey);
            Assert.Equal("the first key", secrets.OldHistoryKey);
            Assert.False(secrets.HistoryKeyIsNew);
            Assert.False(secrets.ForgottenKeyHeld);

            Assert.True(secrets.ForgetHistoryKeyForNow());
            secrets.SetHistoryKey("a new key");   // chosen in place of the forgotten one
            Assert.False(secrets.ForgottenKeyHeld);
            Assert.True(secrets.HistoryKeyIsNew);
        }

        [Fact]
        public async Task WithoutWindowsHelloNoForgottenKeyIsKept_andNothingIsForgottenUnasked()
        {
            string pipeName = "Roda.Ego.NoHello." + Guid.NewGuid().ToString("N");
            await using var daemon = new MockEgoPipeDaemon(pipeName) { HasWindowsHello = false };
            daemon.Start();
            using var store = new EgoSecretStore(pipeName, allowLegacyFallback: false);
            var secrets = new GarrioSecrets(store);
            secrets.SetHistoryKey("the key");

            Assert.False(secrets.CanKeepForgottenKey);
            Assert.False(secrets.ForgetHistoryKeyForNow());

            Assert.Equal("the key", secrets.HistoryKey);
            Assert.False(secrets.ForgottenKeyHeld);
        }

        [Fact]
        public async Task AForgottenKeyDeletedWhileEgoWasAwayIsGoneWhenItIsBack()
        {
            string pipeName = "Roda.Ego.DeleteAway." + Guid.NewGuid().ToString("N");
            string legacyPrefix = "RodaTestDeleteAway-" + Guid.NewGuid().ToString("N");
            using var store = new EgoSecretStore(pipeName, legacyPrefix);
            var secrets = new GarrioSecrets(store);
            try
            {
                secrets.DeleteForgottenKey();

                await using var daemon = new MockEgoPipeDaemon(pipeName);
                daemon.Put(GarrioSecrets.EgoForgottenHistoryKeyId, "the key", DateTimeOffset.UtcNow.AddDays(-1));
                daemon.Start();

                Assert.False(secrets.ForgottenKeyHeld);
                Assert.True(store.IsEgoConnected);
                Assert.Null(daemon.Get(GarrioSecrets.EgoForgottenHistoryKeyId));
            }
            finally { DeleteAll(legacyPrefix); }
        }

        [Fact]
        public void EgoSecretStore_FallsBackToWindowsCredentials_WhenEgoAbsent()
        {
            string missingPipe = "Roda.Ego.Missing." + Guid.NewGuid().ToString("N");
            string legacyPrefix = "RodaTestFallback-" + Guid.NewGuid().ToString("N");

            using var store = new EgoSecretStore(missingPipe, legacyPrefix, allowLegacyFallback: true);
            var secrets = new GarrioSecrets(store);
            try
            {
                secrets.SetHistoryKey("fallback-key-12345");
                Assert.False(store.IsEgoConnected);
                Assert.Equal("fallback-key-12345", secrets.HistoryKey);
                Assert.Equal("fallback-key-12345", WindowsCredentials.Read(legacyPrefix + "/Garrio/history-key"));
            }
            finally
            {
                secrets.ForgetHistoryKey();
                DeleteAll(legacyPrefix);
            }
        }

        [Fact]
        public void AKeyEgoHoldsStillCountsAsHeldWhenEgoIsNotStarted_asInSafeMode()
        {
            string missingPipe = "Roda.Ego.Missing." + Guid.NewGuid().ToString("N");
            string legacyPrefix = "RodaTestSafeMode-" + Guid.NewGuid().ToString("N");
            string note = EgoMigrator.HeldNote(legacyPrefix + "/Garrio", GarrioSecrets.EgoHistoryKeyId);

            using var store = new EgoSecretStore(missingPipe, legacyPrefix);
            var secrets = new GarrioSecrets(store);
            try
            {
                Assert.Equal(HistoryChoice.None, secrets.Choice);
                WindowsCredentials.Write(note, "1");   // what Roda noted when Ego last held the key
                Assert.False(store.IsEgoConnected);
                Assert.True(secrets.HistoryKeyHeld);
                Assert.Equal(HistoryChoice.Key, secrets.Choice);   // so Settings does not offer "Make a key" over it
            }
            finally { DeleteAll(legacyPrefix); }
        }

        [Fact]
        public void ACalendarAddressIsKeptInTheStore_andTheSettingsLineHoldsOnlyItsHost()
        {
            string legacyPrefix = "RodaTestCalendar-" + Guid.NewGuid().ToString("N");
            using var store = new EgoSecretStore("Roda.Ego.Missing." + Guid.NewGuid().ToString("N"), legacyPrefix);
            const string address = "https://calendar.example.com/ical/me%40example.com/private-0123456789abcdef/basic.ics";
            try
            {
                string line = CalendarAddressStore.Add(store, address);

                Assert.True(CalendarAddressStore.IsEntry(line));
                Assert.Equal("calendar.example.com", CalendarAddressStore.Host(line));
                Assert.DoesNotContain("private-0123456789abcdef", line);
                Assert.Equal(address, CalendarAddressStore.Read(store, line));

                CalendarAddressStore.Forget(store, line);
                Assert.Null(CalendarAddressStore.Read(store, line));
            }
            finally { DeleteAll(legacyPrefix); }
        }

        [Fact]
        public async Task AnAddressSavedWhileEgoWasAwayMovesInWhenEgoIsBack()
        {
            string pipeName = "Roda.Ego.CalendarBack." + Guid.NewGuid().ToString("N");
            string legacyPrefix = "RodaTestCalendarBack-" + Guid.NewGuid().ToString("N");
            using var store = new EgoSecretStore(pipeName, legacyPrefix);
            try
            {
                string line = CalendarAddressStore.Add(store, "webcal://calendar.example.com/private-abc/basic.ics");
                Assert.NotNull(WindowsCredentials.Read(store.ToLegacyTarget(CalendarAddressStore.SecretId(line))));

                await using var daemon = new MockEgoPipeDaemon(pipeName) { RefusesWriting = true };
                daemon.Start();

                Assert.Equal("webcal://calendar.example.com/private-abc/basic.ics", CalendarAddressStore.Read(store, line));
                Assert.True(store.IsEgoConnected);
                Assert.NotNull(WindowsCredentials.Read(store.ToLegacyTarget(CalendarAddressStore.SecretId(line))));   // refused: not lost

                daemon.RefusesWriting = false;
                Assert.Equal("webcal://calendar.example.com/private-abc/basic.ics", CalendarAddressStore.Read(store, line));
                Assert.Null(WindowsCredentials.Read(store.ToLegacyTarget(CalendarAddressStore.SecretId(line))));
                Assert.Equal("webcal://calendar.example.com/private-abc/basic.ics", daemon.Get(CalendarAddressStore.SecretId(line)));
            }
            finally { DeleteAll(legacyPrefix); }
        }

        [Fact]
        public async Task WhatChangedWhileEgoWasAway_WinsWhenItIsBack()
        {
            string pipeName = "Roda.Ego.Away." + Guid.NewGuid().ToString("N");
            string legacyPrefix = "RodaTestAway-" + Guid.NewGuid().ToString("N");
            using var store = new EgoSecretStore(pipeName, legacyPrefix);
            try
            {
                store.Write("garrio/history-key", "Chat history key", "the new key", "spoke-garrio");
                store.Delete("garrio/account/irc/alice");

                await using var daemon = new MockEgoPipeDaemon(pipeName);
                daemon.Put("garrio/history-key", "the old key", DateTimeOffset.UtcNow.AddDays(-1));
                daemon.Put("garrio/account/irc/alice", "forgotten", DateTimeOffset.UtcNow.AddDays(-1));
                daemon.Put("garrio/account/irc/bob", "kept", DateTimeOffset.UtcNow.AddDays(1));
                WindowsCredentials.Write(legacyPrefix + "/Garrio/account/irc/bob", "older than Ego's");
                daemon.Start();

                Assert.Equal("the new key", store.Read("garrio/history-key"));
                Assert.False(store.Exists("garrio/account/irc/alice"));
                Assert.Equal("kept", store.Read("garrio/account/irc/bob"));
                Assert.Null(WindowsCredentials.Read(legacyPrefix + "/Garrio/history-key"));
            }
            finally
            {
                DeleteAll(legacyPrefix);
            }
        }

        [Fact]
        public async Task EgoStartedLateOrRestarted_CanStillAskItsQuestions()
        {
            string pipeName = "Roda.Ego.Reconnect." + Guid.NewGuid().ToString("N");
            using var store = new EgoSecretStore(pipeName, allowLegacyFallback: false);
            store.ApprovalPromptHandler = req => Task.FromResult("AllowOnce");
            _ = store.StayConnectedAsync(TimeSpan.FromMilliseconds(50));
            await Task.Delay(200);
            Assert.False(store.IsEgoConnected);

            for (int start = 0; start < 2; start++)
            {
                await using (var daemon = new MockEgoPipeDaemon(pipeName))
                {
                    daemon.Start();
                    await Until(() => store.IsEgoConnected);
                    // Answered once, so the daemon has the connection as well
                    Assert.False(store.Exists("garrio/history-key"));
                    Assert.Equal("AllowOnce", await daemon.SendApprovalPromptAsync("spoke-garrio", "garrio/history-key", "Chat history key", "Open archive"));
                }
                await Until(() => !store.IsEgoConnected);
            }
        }

        [Fact]
        public async Task TheFirstKeyIsMadeInEgo_AndNeverAgainAfterTheUserForgotIt()
        {
            string pipeName = "Roda.Ego.First." + Guid.NewGuid().ToString("N");
            using var store = new EgoSecretStore(pipeName, allowLegacyFallback: false);
            var secrets = new GarrioSecrets(store);
            Assert.False(secrets.MakeFirstHistoryKey());   // Ego is not there: the user is asked instead

            await using var daemon = new MockEgoPipeDaemon(pipeName);
            daemon.Start();
            Assert.True(store.TryConnect(5000));
            Assert.True(secrets.MakeFirstHistoryKey());
            string key = secrets.HistoryKey;
            Assert.Null(HistoryKeyRules.Problem(key, key));
            Assert.Equal(key, daemon.Get(GarrioSecrets.EgoHistoryKeyId));
            Assert.False(secrets.HistoryKeyIsNew);   // chats locked with another key are not set aside for it
            Assert.True(secrets.KeyNotCopied);
            Assert.False(secrets.MakeFirstHistoryKey());
            Assert.Equal(key, secrets.HistoryKey);

            secrets.KeyCopied();
            Assert.False(secrets.KeyNotCopied);
            secrets.ForgetHistoryKey();
            Assert.False(secrets.MakeFirstHistoryKey());
            Assert.Equal(HistoryChoice.None, secrets.Choice);
        }

        [Fact]
        public async Task TheLoginKeyIsKeptInEgo_AndLockedLoginsNeverGetANewOneByThemselves()
        {
            string egoPipe = "Roda.Ego.Logins." + Guid.NewGuid().ToString("N");
            string garrioPipe = "Garrio.test." + Guid.NewGuid().ToString("N");
            using var store = new EgoSecretStore(egoPipe, allowLegacyFallback: false);
            using var engine = new NamedPipeServerStream(garrioPipe, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
                PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            using var client = new GarrioClient(new GarrioOptions { PipeName = garrioPipe, Secrets = new GarrioSecrets(store) }, TimeSpan.FromMilliseconds(100));
            var states = new System.Collections.Concurrent.ConcurrentQueue<GarrioLogins>();
            client.LoginsChanged += states.Enqueue;
            client.Start();
            await engine.WaitForConnectionAsync().WaitAsync(TimeSpan.FromSeconds(5));
            using var reader = new StreamReader(engine);
            using var writer = new StreamWriter(engine) { AutoFlush = true };
            // Read all the time, as the engine does: the client's writes wait for it
            var loginKeys = new System.Collections.Concurrent.BlockingCollection<string>();
            _ = Task.Run(async () =>
            {
                while (await reader.ReadLineAsync() is { } line)
                    if (line.Contains("\"login_key\"")) loginKeys.Add(line);
            });
            string NextLoginKey() => loginKeys.TryTake(out string line, TimeSpan.FromSeconds(5)) ? line : null;

            // Ego is away: locked logins wait for it, and nobody makes them a new key
            await writer.WriteLineAsync("{\"event\":\"ready\",\"logins\":\"locked\"}");
            await Until(() => states.LastOrDefault() == GarrioLogins.WaitForEgo);
            Assert.False(client.StartLoginsAfresh());

            // Ego is there without the key: the user is asked
            await using var daemon = new MockEgoPipeDaemon(egoPipe);
            daemon.Start();
            Assert.True(store.TryConnect(5000));
            await Until(() => states.LastOrDefault() == GarrioLogins.NoKey);
            Assert.Null(daemon.Get(GarrioSecrets.EgoLoginKeyId));

            Assert.True(client.StartLoginsAfresh());
            string key = daemon.Get(GarrioSecrets.EgoLoginKeyId);
            string sent = NextLoginKey();
            Assert.Contains(key, sent);
            Assert.Contains("\"fresh\":true", sent);
            await writer.WriteLineAsync("{\"event\":\"login_key\",\"ok\":true,\"logins\":\"open\"}");
            await Until(() => states.LastOrDefault() == GarrioLogins.Fine);

            // From then on the same key, and never "fresh"
            await writer.WriteLineAsync("{\"event\":\"ready\",\"logins\":\"locked\"}");
            sent = NextLoginKey();
            Assert.Contains(key, sent);
            Assert.DoesNotContain("fresh", sent);
        }

        [Fact]
        public async Task ARefusedKeyIsStillAKey_AndTheChoiceNeverAsksForIt()
        {
            string pipeName = "Roda.Ego.Refused." + Guid.NewGuid().ToString("N");
            await using var daemon = new MockEgoPipeDaemon(pipeName) { RefusesReading = true };
            daemon.Put("garrio/history-key", "the real key", DateTimeOffset.UtcNow);
            daemon.Start();
            using var store = new EgoSecretStore(pipeName, allowLegacyFallback: false);
            var secrets = new GarrioSecrets(store);

            Assert.Equal(HistoryChoice.Key, secrets.Choice);
            Assert.Equal(0, daemon.Reads);   // Settings shows the page without asking for the key
            Assert.Null(secrets.HistoryKey);   // the person said no
            Assert.Equal(HistoryChoice.Key, secrets.Choice);   // so "Make a key..." stays off: no new key over the real one
            Assert.Equal("History closed: the key was not handed out", HistoryKeyRules.Describe(GarrioHistoryState.KeyRefused, secrets.Choice).Title);
        }

        [Fact]
        public async Task AQuestionNobodyAnsweredIsNoAnswer_AndTheConnectionStaysSoNothingAsksAgain()
        {
            string pipeName = "Roda.Ego.Unanswered." + Guid.NewGuid().ToString("N");
            await using var daemon = new MockEgoPipeDaemon(pipeName) { NobodyAnswers = true };
            daemon.Put("garrio/history-key", "the real key", DateTimeOffset.UtcNow);
            daemon.Start();
            using var store = new EgoSecretStore(pipeName, allowLegacyFallback: false);
            int connected = 0;
            store.Connected += () => connected++;

            Assert.Null(store.Read("garrio/history-key", "Open chat history archive"));
            Assert.Null(store.Read("garrio/history-key", "Open chat history archive"));

            Assert.True(store.IsEgoConnected);
            Assert.Equal(1, connected);   // a dropped connection would have connected again, and that opens the history and asks again
        }

        [Fact]
        public async Task AMoveThatDidNotFinishIsTriedAgain_AndCredentialManagersKeyCountsMeanwhile()
        {
            string pipeName = "Roda.Ego.Move." + Guid.NewGuid().ToString("N");
            string legacyPrefix = "RodaTestMove-" + Guid.NewGuid().ToString("N");
            string legacyKey = legacyPrefix + "/Garrio/history-key";
            WindowsCredentials.Write(legacyKey, "the key from before Ego");
            await using var daemon = new MockEgoPipeDaemon(pipeName) { MoveFailures = 1 };
            daemon.Start();
            using var store = new EgoSecretStore(pipeName, legacyPrefix);
            try
            {
                Assert.True(store.TryConnect());   // kept although the move failed: Ego asks its questions through it
                Assert.True(store.Exists("garrio/history-key"));
                Assert.Equal("the key from before Ego", store.Read("garrio/history-key"));

                _ = store.StayConnectedAsync(TimeSpan.FromMilliseconds(50));
                await Until(() => WindowsCredentials.Read(legacyKey) == null);
                Assert.Equal("the key from before Ego", store.Read("garrio/history-key"));
            }
            finally
            {
                DeleteAll(legacyPrefix);
            }
        }

        [Fact]
        public async Task AKeyInEgoIsNotMissingWhileEgoIsNotRunning_AndHistoryOpensWhenItIsBack()
        {
            string id = Guid.NewGuid().ToString("N");
            string pipeName = "Roda.Ego.Off." + id, legacyPrefix = "RodaTestOff-" + id, garrioPipe = "garrio-test-off-" + id;
            WindowsCredentials.Write(legacyPrefix + "/Garrio/history-key", "the real key");
            try
            {
                await using (var daemon = new MockEgoPipeDaemon(pipeName))
                {
                    daemon.Start();
                    using var moving = new EgoSecretStore(pipeName, legacyPrefix);
                    Assert.True(moving.TryConnect());
                }
                Assert.Null(WindowsCredentials.Read(legacyPrefix + "/Garrio/history-key"));   // it is in Ego only

                using var store = new EgoSecretStore(pipeName, legacyPrefix);
                var secrets = new GarrioSecrets(store);
                Assert.Equal(HistoryChoice.Key, secrets.Choice);   // no "Make a key..." that would replace it later

                using var engine = new NamedPipeServerStream(garrioPipe, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                using var client = new GarrioClient(new GarrioOptions { PipeName = garrioPipe, Secrets = secrets }, TimeSpan.FromMilliseconds(100));
                client.Start();
                await engine.WaitForConnectionAsync().WaitAsync(TimeSpan.FromSeconds(5));
                using var reader = new StreamReader(engine);
                using var writer = new StreamWriter(engine) { AutoFlush = true };
                await writer.WriteLineAsync("{\"event\":\"ready\"}");
                await Until(() => client.HistoryState == GarrioHistoryState.KeyRefused);

                await using var back = new MockEgoPipeDaemon(pipeName);
                back.Put("garrio/history-key", "the real key", DateTimeOffset.UtcNow);
                back.Start();
                Assert.True(store.TryConnect());
                string sent = await reader.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(5));
                Assert.Contains("history_open", sent);
                Assert.Contains("the real key", sent);
            }
            finally
            {
                DeleteAll(legacyPrefix);
            }
        }

        [Fact]
        public async Task ARefusedOldKeyClosesHistory_InsteadOfOpeningItWithTheNewKeyAlone()
        {
            string id = Guid.NewGuid().ToString("N");
            string pipeName = "Roda.Ego.Old." + id, garrioPipe = "garrio-test-old-" + id;
            await using var daemon = new MockEgoPipeDaemon(pipeName) { RefusedId = "garrio/history-key-old" };
            daemon.Put("garrio/history-key", "the new key", DateTimeOffset.UtcNow);
            daemon.Put("garrio/history-key-old", "the old key", DateTimeOffset.UtcNow);
            daemon.Start();
            using var store = new EgoSecretStore(pipeName, allowLegacyFallback: false);

            using var engine = new NamedPipeServerStream(garrioPipe, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
                PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            using var client = new GarrioClient(new GarrioOptions { PipeName = garrioPipe, Secrets = new GarrioSecrets(store) }, TimeSpan.FromMilliseconds(100));
            client.Start();
            await engine.WaitForConnectionAsync().WaitAsync(TimeSpan.FromSeconds(5));
            using var writer = new StreamWriter(engine) { AutoFlush = true };
            await writer.WriteLineAsync("{\"event\":\"ready\",\"history_key_change\":true}");
            await Until(() => client.HistoryState == GarrioHistoryState.KeyRefused);
        }

        private static async Task Until(Func<bool> condition)
        {
            for (int i = 0; i < 200 && !condition(); i++) await Task.Delay(25);
            Assert.True(condition());
        }

        [Fact]
        public async Task Revoke_TakesBackRodasOwnPermissionToo()
        {
            string pipeName = "Roda.Ego.Revoke." + Guid.NewGuid().ToString("N");
            await using var daemon = new MockEgoPipeDaemon(pipeName);
            daemon.Start();
            await using EgoPipeClient client = await EgoPipeClient.ConnectAsync(pipeName);

            await client.RevokeSecretAsync("spoke-garrio", "garrio/history-key");

            Assert.Equal(new[] { "roda-shell", "spoke-garrio" }, daemon.Revoked.OrderBy(c => c, StringComparer.Ordinal));
        }

        private static void DeleteAll(string prefix)
        {
            foreach (string target in WindowsCredentials.ListTargets(prefix + "/*"))
                WindowsCredentials.Delete(target);
        }

        [Fact]
        public void EgoMigrator_SanitizesAccountTargets()
        {
            Assert.True(EgoMigrator.TryMapGarrioTarget("Roda/Garrio", "Roda/Garrio/history-key", out string id1, out _));
            Assert.Equal("garrio/history-key", id1);

            Assert.True(EgoMigrator.TryMapGarrioTarget("Roda/Garrio", "Roda/Garrio/account/IRC/Alice@Libera", out string id2, out _));
            Assert.Equal("garrio/account/irc/alice-libera", id2);
        }

        [Fact]
        public void EgoUiModel_GroupsByProgram_FiltersProfiles_AndFormatsAudit()
        {
            var now = DateTimeOffset.UtcNow;
            var secrets = new[]
            {
                new EgoSecretMeta("garrio/history-key", "garrio", "Chat history key", "spoke-garrio", "personal", now, now, 1),
                new EgoSecretMeta("quaero/connection/prod", "quaero", "Analytics SQL", "spoke-quaero", "work", now, now, 1)
            };
            var grants = new[]
            {
                new EgoGrantInfo("g1", "spoke-garrio", "garrio/history-key", "Silent", now),
                new EgoGrantInfo("g2", "spoke-quaero", "quaero/*", "WindowsHello", now)
            };

            // Roda reads the key for Garrio, so its permission counts as well
            EgoGrantInfo[] onlyRoda = { new EgoGrantInfo("g3", "roda-shell", "garrio/history-key", "Silent", now) };
            Assert.Equal("Allowed", EgoUiModel.GroupByProgram(secrets, onlyRoda, "personal")[0].Items[0].PolicyText);

            EgoProgramGroup[] all = EgoUiModel.GroupByProgram(secrets, grants, "all");
            Assert.Equal(2, all.Length);
            Assert.Equal("Chat (Spoke-Garrio)", all[0].ProgramName);
            Assert.Equal("Allowed", all[0].Items[0].PolicyText);
            Assert.Equal("Databases (Spoke-Quaero)", all[1].ProgramName);
            Assert.Equal("Windows Hello", all[1].Items[0].PolicyText);

            EgoProgramGroup[] workOnly = EgoUiModel.GroupByProgram(secrets, grants, "work");
            Assert.Single(workOnly);
            Assert.Equal("Analytics SQL", workOnly[0].Items[0].Label);

            var entry = new EgoAuditEntry(1, now, "spoke-garrio", "secret.get", "garrio/history-key", "allowed", "Silent", "0", "abc");
            string line = EgoUiModel.FormatAuditLine(entry);
            Assert.Contains("Chat (Spoke-Garrio) read garrio/history-key", line);
            Assert.Contains("Allowed", line);

            string signedIn = EgoUiModel.FormatAuditLine(new EgoAuditEntry(2, now, "roda-shell", "account.sign_in", "account/google/1", "signed_in", "google", "abc", "def"));
            Assert.Contains("Roda asked to sign in with Google", signedIn);
            Assert.Contains("Signed in", signedIn);
            Assert.DoesNotContain("account/", signedIn);

            Assert.Contains("Log intact (42 entries)", EgoUiModel.FormatAuditBadge(new EgoAuditVerifyResult(true, 42, null)));
            Assert.Contains("Log changed at entry #7", EgoUiModel.FormatAuditBadge(new EgoAuditVerifyResult(false, 6, 7)));
        }

        [Fact]
        public void SignedInAccountsAndTheRegistrationAreNotKeysToRevoke()
        {
            var now = DateTimeOffset.UtcNow;
            var secrets = new[]
            {
                new EgoSecretMeta("garrio/history-key", "garrio", "Chat history key", "spoke-garrio", "personal", now, now, 1),
                new EgoSecretMeta("account/google/1", "account", "someone@example.com", "ego-daemon", "personal", now, now, 1),
                new EgoSecretMeta("account/google-client", "account", "Google registration", "ego-daemon", "personal", now, now, 1)
            };

            EgoItemView[] shown = EgoUiModel.GroupByProgram(secrets, Array.Empty<EgoGrantInfo>()).SelectMany(g => g.Items).ToArray();

            Assert.Equal("garrio/history-key", Assert.Single(shown).SecretId);
        }

        [Fact]
        public void GoogleRegistrationFile_DesktopAppIsAccepted_WebAppIsRefused()
        {
            Assert.True(EgoUiModel.TryReadGoogleClient("{\"installed\":{\"client_id\":\"id-1\",\"client_secret\":\"s-1\",\"project_id\":\"p\"}}", out string id, out string secret));
            Assert.Equal("id-1", id);
            Assert.Equal("s-1", secret);

            Assert.True(EgoUiModel.TryReadGoogleClient("{\"installed\":{\"client_id\":\"id-2\"}}", out _, out string noSecret));
            Assert.Null(noSecret);

            Assert.False(EgoUiModel.TryReadGoogleClient("{\"web\":{\"client_id\":\"id-3\",\"client_secret\":\"s-3\"}}", out _, out _));
            Assert.False(EgoUiModel.TryReadGoogleClient("not json", out _, out _));
        }

        [Fact]
        public async Task GoogleSignIn_OverThePipe_CancelOnTheWaitingConnection_TokenAndSignOut()
        {
            string pipeName = "Roda.Ego.RodaTest." + Guid.NewGuid().ToString("N");
            await using var daemon = new MockEgoPipeDaemon(pipeName);
            daemon.Start();
            await using EgoPipeClient client = await EgoPipeClient.ConnectAsync(pipeName);

            Assert.Contains("accounts", await client.GetCapabilitiesAsync());
            await client.SetGoogleClientAsync("id-1", "s-1");
            Assert.Equal(("id-1", "s-1"), daemon.GoogleClient);

            // The panel cancels on the connection that is still waiting for the browser.
            Assert.StartsWith("https://accounts.google.com/", await client.SignInStartAsync());
            Task<(string, string)> waiting = client.SignInFinishAsync();
            await client.SignInCancelAsync();
            EgoRpcException cancelled = await Assert.ThrowsAsync<EgoRpcException>(() => waiting.WaitAsync(TimeSpan.FromSeconds(5)));
            Assert.Equal(EgoRpcException.Refused, cancelled.ErrorCode);

            await client.SignInStartAsync();
            Task<(string, string)> finish = client.SignInFinishAsync();
            daemon.GoogleAnswers();
            Assert.Equal(("account/google/1", "someone@example.com"), await finish.WaitAsync(TimeSpan.FromSeconds(5)));

            Assert.Equal("access-1", await client.GetAccountTokenAsync("account/google/1"));
            daemon.GoogleDroppedTheSignIn = true;
            EgoRpcException again = await Assert.ThrowsAsync<EgoRpcException>(() => client.GetAccountTokenAsync("account/google/1"));
            Assert.Equal(EgoRpcException.SignInAgain, again.ErrorCode);

            Assert.False(await client.SignOutAsync("account/google/1"));
        }

        [Fact]
        public async Task GoogleSignIn_ClickedTwiceWhileConnecting_RunsOnce_AndCancelShowsNoFailure()
        {
            string pipeName = "Roda.Ego.RodaTest." + Guid.NewGuid().ToString("N");
            await using var daemon = new MockEgoPipeDaemon(pipeName);
            daemon.Start();
            var flow = new GoogleSignInFlow();
            var waiting = new TaskCompletionSource();
            Func<Task<EgoPipeClient>> connect = async () => { await Task.Delay(100); return await EgoPipeClient.ConnectAsync(pipeName); };

            Task<Exception> first = flow.RunAsync(connect, url => { }, () => waiting.TrySetResult());
            Task<Exception> second = flow.RunAsync(connect, url => { }, () => { });
            await waiting.Task.WaitAsync(TimeSpan.FromSeconds(5));
            await Task.Delay(200);   // room for a second sign-in's start and finish to reach Ego

            await flow.CancelAsync();

            Assert.Null(await first.WaitAsync(TimeSpan.FromSeconds(5)));
            Assert.Null(await second.WaitAsync(TimeSpan.FromSeconds(5)));
            Assert.False(flow.Waiting);
        }

        [Fact]
        public async Task AGoodSignInClearsTheOldSignInAgainMessage()
        {
            string pipeName = "Roda.Ego.RodaTest." + Guid.NewGuid().ToString("N");
            await using var daemon = new MockEgoPipeDaemon(pipeName);
            daemon.Start();
            GoogleAccountProblems.Set("account/google/1", GoogleAccountProblems.SignInAgain);
            var flow = new GoogleSignInFlow();
            var waiting = new TaskCompletionSource();

            Task<Exception> run = flow.RunAsync(() => EgoPipeClient.ConnectAsync(pipeName), url => { }, () => waiting.TrySetResult());
            await waiting.Task.WaitAsync(TimeSpan.FromSeconds(5));
            await Task.Delay(200);
            daemon.GoogleAnswers();

            Assert.Null(await run.WaitAsync(TimeSpan.FromSeconds(5)));
            Assert.Null(GoogleAccountProblems.Of("account/google/1"));
        }

        [Fact]
        public void PasswordManagers_DetectsInstalledInOrder_AndGeneratesStrongPasswords()
        {
            PasswordManagerInfo[] none = PasswordManagers.DetectAll(_ => false, null);
            Assert.Equal(2, none.Length);
            Assert.Equal("keepassxc", none[0].Id);
            Assert.Equal("bitwarden", none[1].Id);
            Assert.All(none, m => Assert.False(m.IsInstalled));

            PasswordManagerInfo[] kpxcOnly = PasswordManagers.DetectAll(
                p => p.EndsWith("KeePassXC.exe", StringComparison.OrdinalIgnoreCase), null);
            Assert.True(kpxcOnly[0].IsInstalled);
            Assert.False(kpxcOnly[1].IsInstalled);

            PasswordManagerInfo[] both = PasswordManagers.DetectAll(
                p => p.EndsWith("KeePassXC.exe", StringComparison.OrdinalIgnoreCase)
                  || p.EndsWith("Bitwarden.exe", StringComparison.OrdinalIgnoreCase), null);
            Assert.True(both[0].IsInstalled);
            Assert.True(both[1].IsInstalled);

            string p1 = PasswordManagers.GeneratePassword(20);
            string p2 = PasswordManagers.GeneratePassword(20);
            Assert.Equal(20, p1.Length);
            Assert.NotEqual(p1, p2);
            Assert.Contains(p1, char.IsUpper);
            Assert.Contains(p1, char.IsLower);
            Assert.Contains(p1, char.IsDigit);
            Assert.Contains(p1, c => !char.IsLetterOrDigit(c));
            Assert.DoesNotContain('0', p1);
            Assert.DoesNotContain('O', p1);
            Assert.DoesNotContain('l', p1);
            Assert.DoesNotContain('I', p1);
            Assert.DoesNotContain('1', p1);
        }

        [Fact]
        public void EgoCallerManifest_WritesAtomicSha256Manifest()
        {
            string dir = Path.Combine(Path.GetTempPath(), "ego-manifest-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string fakeExe = Path.Combine(dir, "Roda.exe");
                File.WriteAllText(fakeExe, "roda-binary-bytes");
                string manifestPath = Path.Combine(dir, "callers.json");

                EgoCallerManifestEntry[] entries = EgoCallerManifest.WriteManifest(manifestPath, new[]
                {
                    ("roda-shell", fakeExe),
                    ("spoke-garrio", Path.Combine(dir, "missing.exe"))
                });

                Assert.Single(entries);
                Assert.Equal("roda-shell", entries[0].CallerId);
                Assert.Equal(Path.GetFullPath(fakeExe), entries[0].Path);
                Assert.Equal(64, entries[0].Sha256.Length);
                Assert.True(File.Exists(manifestPath));
                Assert.False(File.Exists(manifestPath + ".tmp"));
            }
            finally
            {
                try { Directory.Delete(dir, true); } catch { }
            }
        }

        [Fact]
        public async Task EgoPipeClient_HandlesIncomingApprovalPromptRequest()
        {
            string pipeName = "Roda.Ego.PromptClient." + Guid.NewGuid().ToString("N");
            await using var daemon = new MockEgoPipeDaemon(pipeName);
            daemon.Start();

            await using EgoPipeClient client = await EgoPipeClient.ConnectAsync(pipeName);
            client.ApprovalPromptHandler = req =>
            {
                Assert.Equal("spoke-garrio", req.CallerId);
                Assert.Equal("garrio/history-key", req.SecretId);
                return Task.FromResult("AlwaysAllow");
            };

            // Ensure pipe is connected on server side
            Assert.Equal("roda-shell", await client.PingCallerIdAsync());

            string decision = await daemon.SendApprovalPromptAsync("spoke-garrio", "garrio/history-key", "Chat history key", "Open archive");
            Assert.Equal("AlwaysAllow", decision);
        }

        [Fact]
        public void AKeyReadOnTheWindowThreadStillLetsEgoAskItsQuestionThere()
        {
            string pipeName = "Roda.Ego.WindowRead." + Guid.NewGuid().ToString("N");
            var daemon = new MockEgoPipeDaemon(pipeName) { AsksBeforeReading = true };
            daemon.Start();
            using var store = new EgoSecretStore(pipeName, "Roda/Garrio/ego-window-" + Guid.NewGuid().ToString("N"), allowLegacyFallback: false);
            string read = null;
            var window = new Thread(() =>
            {
                Dispatcher dispatcher = Dispatcher.CurrentDispatcher;
                // The question is shown on the thread that is waiting for the answer
                store.ApprovalPromptHandler = req => dispatcher.InvokeAsync(() => "AllowOnce").Task;
                store.Write("garrio/history-key", "Chat history key", "the key");
                read = store.Read("garrio/history-key");
            }) { IsBackground = true };
            window.SetApartmentState(ApartmentState.STA);
            window.Start();

            Assert.True(window.Join(TimeSpan.FromSeconds(10)), "the window thread froze");
            Assert.Equal("the key", read);
            daemon.DisposeAsync().AsTask().Wait();
        }

        /// <summary>Minimal JSON-RPC 2.0 Content-Length pipe server mimicking ego-daemon.exe for unit testing.</summary>
        private sealed class MockEgoPipeDaemon : IAsyncDisposable
        {
            private readonly string _pipeName;
            private readonly Dictionary<string, string> _secrets = new Dictionary<string, string>(StringComparer.Ordinal);
            private readonly List<NamedPipeServerStream> _clients = new List<NamedPipeServerStream>();
            private readonly CancellationTokenSource _cts = new CancellationTokenSource();
            private TaskCompletionSource<string> _pendingPromptResponse;
            private Task _loop;

            public MockEgoPipeDaemon(string pipeName) => _pipeName = pipeName;

            /// <summary>As the real one for a key it has no standing permission for: the person is asked first.</summary>
            public bool AsksBeforeReading { get; set; }

            /// <summary>As the real one after a Deny or a failed Windows Hello.</summary>
            public bool RefusesReading { get; set; }

            public bool RefusesWriting { get; set; }

            /// <summary>As the real one when the question to the person was not answered in time.</summary>
            public bool NobodyAnswers { get; set; }

            public bool HasWindowsHello { get; set; } = true;

            /// <summary>The rules and secrets it was given, in order.</summary>
            public List<string> Stored { get; } = new List<string>();

            /// <summary>The one secret it refuses to hand out.</summary>
            public string RefusedId { get; set; }

            /// <summary>How many moves from Credential Manager fail before one works.</summary>
            public int MoveFailures { get; set; }

            public int Reads { get; private set; }

            public void Start()
            {
                var first = new NamedPipeServerStream(_pipeName, PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances,
                    PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                _loop = Task.Run(() => AcceptLoopAsync(first, _cts.Token));
            }

            private async Task AcceptLoopAsync(NamedPipeServerStream pending, CancellationToken ct)
            {
                while (!ct.IsCancellationRequested)
                {
                    var pipe = pending ?? new NamedPipeServerStream(_pipeName, PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances,
                        PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                    pending = null;
                    try { await pipe.WaitForConnectionAsync(ct).ConfigureAwait(false); }
                    catch { await pipe.DisposeAsync().ConfigureAwait(false); break; }

                    lock (_clients) _clients.Add(pipe);
                    _ = Task.Run(() => ServeClientAsync(pipe, ct), CancellationToken.None);
                }
            }

            private async Task ServeClientAsync(NamedPipeServerStream pipe, CancellationToken ct)
            {
                try
                {
                    while (!ct.IsCancellationRequested && pipe.IsConnected)
                    {
                        byte[] msg = await ReadFrameAsync(pipe, ct).ConfigureAwait(false);
                        if (msg == null) break;

                        using JsonDocument doc = JsonDocument.Parse(msg);
                        JsonElement root = doc.RootElement;
                        if (!root.TryGetProperty("method", out JsonElement methodEl))
                        {
                            if (root.TryGetProperty("result", out JsonElement resEl) &&
                                resEl.TryGetProperty("decision", out JsonElement decEl))
                            {
                                _pendingPromptResponse?.TrySetResult(decEl.GetString());
                            }
                            continue;
                        }

                        int id = root.GetProperty("id").GetInt32();
                        string method = methodEl.GetString();
                        JsonElement p = root.GetProperty("params");

                        // Verify replay meta envelope is always sent
                        Assert.True(p.TryGetProperty("meta", out JsonElement meta));
                        Assert.Equal(32, meta.GetProperty("nonce").GetString().Length);

                        if (method == "account.sign_in_finish")
                        {
                            // As the real one: answers only when the browser comes back or the sign-in is cancelled.
                            Task<object> signIn = _signIn.Task;
                            _ = Task.Run(async () =>
                            {
                                object answer = await signIn.ConfigureAwait(false);
                                await WriteFrameAsync(pipe, answer is int code
                                    ? (object)new { jsonrpc = "2.0", id, error = new { code, message = "The sign-in was cancelled." } }
                                    : new { jsonrpc = "2.0", id, result = answer }, ct).ConfigureAwait(false);
                            });
                            continue;
                        }

                        if (method == "account.token" && GoogleDroppedTheSignIn)
                        {
                            await WriteFrameAsync(pipe, new { jsonrpc = "2.0", id, error = new { code = -32009, message = "Google no longer accepts this sign-in." } }, ct).ConfigureAwait(false);
                            continue;
                        }

                        if (method == "secret.set" && RefusesWriting)
                        {
                            await WriteFrameAsync(pipe, new { jsonrpc = "2.0", id, error = new { code = -32003, message = "Denied" } }, ct).ConfigureAwait(false);
                            continue;
                        }

                        if (method == "grant.set" && p.GetProperty("policy").GetString() == "WindowsHello" && !HasWindowsHello)
                        {
                            await WriteFrameAsync(pipe, new { jsonrpc = "2.0", id, error = new { code = -32004, message = "Windows Hello is not set up." } }, ct).ConfigureAwait(false);
                            continue;
                        }

                        if (method == "secret.get") Reads++;
                        if ((method == "secret.get" && (RefusesReading || NobodyAnswers || p.GetProperty("secret_id").GetString() == RefusedId)) || (method == "secret.migrate_batch" && MoveFailures > 0))
                        {
                            if (method == "secret.migrate_batch") MoveFailures--;
                            var error = method == "secret.get"
                                ? new { code = NobodyAnswers ? EgoRpcException.SignInTimedOut : -32003, message = "Denied" }
                                : new { code = -32603, message = "The vault is not ready" };
                            await WriteFrameAsync(pipe, new { jsonrpc = "2.0", id, error }, ct).ConfigureAwait(false);
                            continue;
                        }

                        if (method == "secret.get" && AsksBeforeReading)
                        {
                            object value = HandleGet(p);
                            _ = Task.Run(async () =>
                            {
                                await SendApprovalPromptAsync("roda-shell", "garrio/history-key", "Chat history key", "Open archive").ConfigureAwait(false);
                                await WriteFrameAsync(pipe, new { jsonrpc = "2.0", id, result = value }, ct).ConfigureAwait(false);
                            });
                            continue;
                        }

                        object result = method switch
                        {
                            "ego.ping" => new { protocol_version = 1, caller_id = "roda-shell", windows_hello_available = HasWindowsHello, capabilities = new[] { "vault", "accounts" } },
                            "account.set_client" => SetGoogleClient(p),
                            "account.sign_in_start" => StartSignIn(),
                            "account.sign_in_cancel" => new { cancelled = _signIn.TrySetResult(-32003) },
                            "account.token" => new { access_token = "access-1", expires_utc = DateTimeOffset.UtcNow.AddHours(1) },
                            "account.sign_out" => new { revoked_at_google = false },
                            "secret.set" => HandleSet(p),
                            "secret.get" => HandleGet(p),
                            "secret.exists" => new { exists = _secrets.ContainsKey(p.GetProperty("secret_id").GetString()) },
                            "secret.delete" => new { deleted = _secrets.Remove(p.GetProperty("secret_id").GetString()) },
                            "secret.migrate_batch" => HandleMigrate(p),
                            "secret.list_meta" => HandleListMeta(),
                            "grant.list" => new { grants = new[] { new { caller_id = "roda-shell", scope = "garrio/history-key", policy = "Silent" }, new { caller_id = "spoke-quaero", scope = "quaero/*", policy = "Silent" } } },
                            "grant.set" => HandleGrantSet(p),
                            "grant.revoke" => HandleRevoke(p),
                            _ => new { }
                        };
                        if (method == "account.sign_in_cancel") await Task.Delay(100, ct).ConfigureAwait(false);   // the ended sign-in is answered first

                        await WriteFrameAsync(pipe, new { jsonrpc = "2.0", id, result }, ct).ConfigureAwait(false);
                    }
                }
                catch { }
            }

            private object HandleSet(JsonElement p)
            {
                string sid = p.GetProperty("secret_id").GetString();
                _secrets[sid] = p.GetProperty("value").GetString();
                Stored.Add("secret " + sid);
                return new { secret_id = sid, version = 1 };
            }

            private object HandleGet(JsonElement p)
            {
                string sid = p.GetProperty("secret_id").GetString();
                return new { secret_id = sid, value = _secrets.TryGetValue(sid, out string v) ? v : null, version = 1 };
            }

            private object HandleMigrate(JsonElement p)
            {
                var migrated = new List<string>();
                var skipped = new List<string>();
                foreach (JsonElement item in p.GetProperty("items").EnumerateArray())
                {
                    string sid = item.GetProperty("secret_id").GetString();
                    if (_secrets.TryAdd(sid, item.GetProperty("value").GetString())) migrated.Add(sid);
                    else skipped.Add(sid);
                    _updated.TryAdd(sid, DateTimeOffset.UtcNow);
                }
                return new { migrated = migrated.ToArray(), skipped_existing = skipped.ToArray() };
            }

            private TaskCompletionSource<object> _signIn = new TaskCompletionSource<object>(TaskCreationOptions.RunContinuationsAsynchronously);

            public (string Id, string Secret) GoogleClient { get; private set; }

            public bool GoogleDroppedTheSignIn { get; set; }

            private object SetGoogleClient(JsonElement p)
            {
                GoogleClient = (p.GetProperty("client_id").GetString(), p.GetProperty("client_secret").GetString());
                return new { saved = true };
            }

            private object StartSignIn()
            {
                _signIn.TrySetResult(-32003);   // as the real one: a second start ends the first
                _signIn = new TaskCompletionSource<object>(TaskCreationOptions.RunContinuationsAsynchronously);
                return new { url = "https://accounts.google.com/o/oauth2/v2/auth?client_id=id-1" };
            }

            /// <summary>The browser comes back from Google with the person signed in.</summary>
            public void GoogleAnswers() => _signIn.TrySetResult(new { account_id = "account/google/1", email = "someone@example.com" });

            private readonly Dictionary<string, DateTimeOffset> _updated = new Dictionary<string, DateTimeOffset>(StringComparer.Ordinal);

            public List<string> Revoked { get; } = new List<string>();

            public void Put(string secretId, string value, DateTimeOffset updated)
            {
                _secrets[secretId] = value;
                _updated[secretId] = updated;
            }

            public string Get(string secretId) => _secrets.TryGetValue(secretId, out string value) ? value : null;

            private object HandleListMeta() =>
                new { items = _updated.Select(u => new { secret_id = u.Key, updated_utc = u.Value }).ToArray() };

            public void Remove(string secretId)
            {
                _secrets.Remove(secretId);
                _updated.Remove(secretId);
            }

            private object HandleGrantSet(JsonElement p)
            {
                Stored.Add($"grant {p.GetProperty("caller_id").GetString()} {p.GetProperty("scope").GetString()} {p.GetProperty("policy").GetString()}");
                return new { };
            }

            private object HandleRevoke(JsonElement p)
            {
                Revoked.Add(p.GetProperty("caller_id").GetString());
                return new { revoked = true, notified_connections = 0 };
            }

            public async Task<string> SendApprovalPromptAsync(string callerId, string secretId, string label, string reason)
            {
                _pendingPromptResponse = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
                NamedPipeServerStream[] snapshot;
                lock (_clients) snapshot = _clients.ToArray();
                foreach (var pipe in snapshot)
                {
                    if (!pipe.IsConnected) continue;
                    await WriteFrameAsync(pipe, new
                    {
                        jsonrpc = "2.0",
                        id = 9001,
                        method = "approval.prompt",
                        @params = new { caller_id = callerId, secret_id = secretId, label, reason }
                    }, CancellationToken.None).ConfigureAwait(false);
                }
                return await _pendingPromptResponse.Task.WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);
            }

            public async Task PushGrantRevokedAsync(string scope, string reason)
            {
                NamedPipeServerStream[] snapshot;
                lock (_clients) snapshot = _clients.ToArray();
                foreach (var pipe in snapshot)
                {
                    if (!pipe.IsConnected) continue;
                    await WriteFrameAsync(pipe, new
                    {
                        jsonrpc = "2.0",
                        method = "grant.revoked",
                        @params = new { scope, reason, ts = DateTimeOffset.UtcNow.ToString("O") }
                    }, CancellationToken.None).ConfigureAwait(false);
                }
            }

            private static async Task<byte[]> ReadFrameAsync(Stream stream, CancellationToken ct)
            {
                var ms = new MemoryStream();
                byte[] one = new byte[1];
                int crlf = 0;
                while (true)
                {
                    int n = await stream.ReadAsync(one, 0, 1, ct).ConfigureAwait(false);
                    if (n == 0) return null;
                    byte b = one[0];
                    ms.WriteByte(b);
                    if (b == '\r' && (crlf == 0 || crlf == 2)) crlf++;
                    else if (b == '\n' && (crlf == 1 || crlf == 3)) crlf++;
                    else crlf = 0;
                    if (crlf == 4) break;
                }
                string headers = Encoding.ASCII.GetString(ms.ToArray());
                int len = 0;
                foreach (string line in headers.Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries))
                    if (line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
                        int.TryParse(line.Substring("Content-Length:".Length).Trim(), out len);
                byte[] body = new byte[len];
                int read = 0;
                while (read < len)
                {
                    int n = await stream.ReadAsync(body, read, len - read, ct).ConfigureAwait(false);
                    if (n == 0) return null;
                    read += n;
                }
                return body;
            }

            // A late answer (sign-in, approval) is written beside the loop's own answers: one frame at a time.
            private readonly SemaphoreSlim _writes = new SemaphoreSlim(1, 1);

            private async Task WriteFrameAsync(Stream stream, object payload, CancellationToken ct)
            {
                byte[] body = JsonSerializer.SerializeToUtf8Bytes(payload);
                byte[] header = Encoding.ASCII.GetBytes($"Content-Length: {body.Length}\r\n\r\n");
                await _writes.WaitAsync(ct).ConfigureAwait(false);
                try
                {
                    await stream.WriteAsync(header, 0, header.Length, ct).ConfigureAwait(false);
                    await stream.WriteAsync(body, 0, body.Length, ct).ConfigureAwait(false);
                    await stream.FlushAsync(ct).ConfigureAwait(false);
                }
                finally
                {
                    _writes.Release();
                }
            }

            public async ValueTask DisposeAsync()
            {
                _cts.Cancel();
                lock (_clients)
                {
                    foreach (var c in _clients) try { c.Dispose(); } catch { }
                    _clients.Clear();
                }
                if (_loop != null) try { await _loop.ConfigureAwait(false); } catch { }
                _cts.Dispose();
            }
        }
    }
}
