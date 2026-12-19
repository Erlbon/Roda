using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Roda.Common.Garrio;
using Xunit;

namespace Roda.Settings.Tests
{
    /// <summary>The first SoMe room's rules (cards 3240A-3247B), with events as the engine sends them (INTERFACE.md). No window.</summary>
    public class SomeRoomModelTests
    {
        private readonly List<(string Cmd, (string Key, object Value)[] Fields)> _sent = new List<(string, (string, object)[])>();
        private readonly DateTime _t0 = new DateTime(2026, 12, 16, 12, 0, 0, DateTimeKind.Local);
        private readonly SomeRoomModel _m;

        public SomeRoomModelTests()
        {
            _m = new SomeRoomModel((cmd, fields) => { _sent.Add((cmd, fields)); return true; }, () => _t0);
        }

        private void Event(string json) => _m.Handle(JsonDocument.Parse(json).RootElement.GetProperty("event").GetString(), JsonDocument.Parse(json).RootElement.Clone());

        private object Field(string cmd, string key) => _sent.Last(s => s.Cmd == cmd).Fields.First(f => f.Key == key).Value;

        private void ConnectedDemoAccount()
        {
            _m.AddAccount("prpl-demo", "anna");
            Event("{\"event\":\"account_added\",\"account\":\"acc1\"}");
            Event("{\"event\":\"account_state\",\"account\":\"acc1\",\"state\":2}");
        }

        [Fact]
        public void AnAccountShowsItsNameAndAskedForItsContactsWhenItConnects()
        {
            ConnectedDemoAccount();
            Assert.Equal("anna", _m.Accounts.Single().Title);
            Assert.True(_m.Accounts.Single().Connected);
            Assert.Equal("acc1", Field("contacts", "account"));
        }

        [Fact]
        public void ADroppedAccountNeedsAttentionWithTheEnginesOwnWordsAndAConnectedOneDoesNot()
        {
            ConnectedDemoAccount();
            Event("{\"event\":\"account_state\",\"account\":\"acc1\",\"state\":0,\"error\":\"Pairing is needed.\"}");
            var a = _m.Accounts.Single();
            Assert.True(a.NeedsAttention);
            Assert.Equal("Pairing is needed.", a.Error);
            Event("{\"event\":\"account_state\",\"account\":\"acc1\",\"state\":2}");
            Assert.False(a.NeedsAttention);
        }

        [Fact]
        public void AnAccountThatNeedsItsPasswordAsksForItUntilOneIsSent()
        {
            _m.AddAccount("prpl-ircv3", "anna", "test password");
            Assert.Equal("test password", Field("add_account", "secret"));
            Event("{\"event\":\"account_added\",\"account\":\"acc1\"}");
            Event("{\"event\":\"account_state\",\"account\":\"acc1\",\"state\":0,\"error\":\"No valid SASL mechanisms found\"}");
            Event("{\"event\":\"password_needed\",\"account\":\"acc1\",\"error\":\"No valid SASL mechanisms found\"}");
            var a = _m.Accounts.Single();
            Assert.True(a.NeedsPassword && a.PasswordRejected && a.NeedsAttention);

            Assert.True(_m.SetPassword("acc1", "another one"));
            Assert.Equal("another one", Field("set_password", "password"));
            Assert.False(a.NeedsPassword);

            // Waiting for it (state 3, no error) needs attention too, and connecting ends the question
            Event("{\"event\":\"account_state\",\"account\":\"acc1\",\"state\":3}");
            Event("{\"event\":\"password_needed\",\"account\":\"acc1\"}");
            Assert.True(a.NeedsPassword && !a.PasswordRejected && a.NeedsAttention);
            Event("{\"event\":\"account_state\",\"account\":\"acc1\",\"state\":2}");
            Assert.False(a.NeedsAttention);
        }

        [Fact]
        public void AWhatsAppAccountIsItsPhoneNumberAndShowsTheCodeUntilItConnects()
        {
            Assert.False(_m.AddAccount(SomeRoomModel.WhatsApp, "anna"));
            Assert.True(_m.AddAccount(SomeRoomModel.WhatsApp, "+47 123 45 678"));
            Assert.Equal("4712345678", ((Dictionary<string, string>)Field("add_account", "settings"))["e164_phone_number"]);
            Event("{\"event\":\"account_added\",\"account\":\"acc1\"}");
            Event("{\"event\":\"account_state\",\"account\":\"acc1\",\"state\":3}");
            Event("{\"event\":\"qr\",\"title\":\"Pairing\",\"text\":\"payload\",\"alt\":\"ABCD-EFGH\"}");
            var a = _m.Accounts.Single();
            Assert.Equal(("payload", "ABCD-EFGH", true), (a.LinkQr, a.LinkCode, a.NeedsAttention));

            // A new code is a new sign-in: the old one goes at once
            Assert.True(_m.NewCode("acc1"));
            Assert.Null(a.LinkQr);
            Assert.Equal(new[] { "disable_account", "enable_account" }, _sent.TakeLast(2).Select(s => s.Cmd));

            Event("{\"event\":\"qr\",\"text\":\"second\",\"alt\":\"\"}");
            Event("{\"event\":\"account_state\",\"account\":\"acc1\",\"state\":2}");
            Assert.Null(a.LinkQr);
            Assert.False(a.NeedsAttention);
        }

        [Fact]
        public void AFailedSendLeavesNothingWaitingForTheNextAccountOrChat()
        {
            bool works = false;
            var m = new SomeRoomModel((cmd, fields) => works, () => _t0);
            Assert.False(m.AddAccount("prpl-failed", "ghost"));
            works = true;
            Assert.True(m.AddAccount("prpl-demo", "anna"));
            m.Handle("account_added", JsonDocument.Parse("{\"account\":\"acc1\"}").RootElement.Clone());
            Assert.Equal("anna", m.Accounts.Single().Title);
            Assert.Equal("prpl-demo", m.Accounts.Single().Protocol);
        }

        [Fact]
        public void TryAgainAsksTheEngineToEnableTheAccount()
        {
            ConnectedDemoAccount();
            Assert.True(_m.Retry("acc1"));
            Assert.Equal("acc1", Field("enable_account", "account"));
        }

        [Fact]
        public void TheBannerAndTheHistoryStripFollowTheStates()
        {
            Assert.Equal("Garrio is not installed...", Banner(GarrioState.Missing, "Garrio is not installed"));
            Assert.Null(Banner(GarrioState.Connected, ""));

            _m.SetHistory(GarrioHistoryState.OpenEncrypted);
            Assert.Null(_m.HistoryStrip);
            _m.SetHistory(GarrioHistoryState.OpenPlain);
            Assert.NotNull(_m.HistoryStrip);
            Assert.False(_m.HistoryNeedsKey);
            _m.SetHistory(GarrioHistoryState.KeyNeeded);
            Assert.True(_m.HistoryNeedsKey);
            _m.SetHistory(GarrioHistoryState.WrongKey);
            Assert.True(_m.HistoryNeedsKey);
        }

        private string Banner(GarrioState state, string reason)
        {
            _m.SetEngine(state, reason);
            return _m.Banner;
        }

        [Fact]
        public void AChatOpenedForAnAccountBelongsToItAndMessagesCountAsUnreadOnlyWhileItIsNotOpen()
        {
            ConnectedDemoAccount();
            _m.OpenChat("acc1", "echo");
            Event("{\"event\":\"conversation\",\"conversation\":\"c1\",\"title\":\"echo\",\"kind\":\"dm\"}");
            var c = _m.Conversations.Single();
            Assert.Equal("acc1", c.AccountId);
            Assert.Same(c, _m.Selected);
            _m.Deselect();

            Event("{\"event\":\"message\",\"conversation\":\"c1\",\"from\":\"echo\",\"own\":false,\"text\":\"hi\"}");
            Assert.Equal(1, c.Unread);
            Assert.Equal(1, _m.UnreadTotal);

            _m.Select(c);
            Assert.Equal(0, c.Unread);
            Event("{\"event\":\"message\",\"conversation\":\"c1\",\"from\":\"echo\",\"own\":false,\"text\":\"again\"}");
            Assert.Equal(0, c.Unread);

            _m.Deselect();
            Event("{\"event\":\"message\",\"conversation\":\"c1\",\"from\":\"echo\",\"own\":false,\"text\":\"later\"}");
            Assert.Equal(1, c.Unread);
        }

        [Fact]
        public void OpeningAChatThatAlreadyExistsSelectsItAndDoesNotLeaveAPendingOpenForTheNextNewChat()
        {
            ConnectedDemoAccount();
            _m.OpenChat("acc1", "echo");
            Event("{\"event\":\"conversation\",\"conversation\":\"c1\",\"title\":\"echo\",\"kind\":\"dm\"}");
            _m.Deselect();

            _m.OpenChat("acc1", "echo");
            Event("{\"event\":\"conversation\",\"conversation\":\"c1\",\"title\":\"echo\",\"kind\":\"dm\"}");
            Assert.Same(_m.Conversations.Single(), _m.Selected);
            _m.Deselect();

            Event("{\"event\":\"conversation\",\"conversation\":\"c2\",\"title\":\"other\",\"kind\":\"dm\"}");
            Assert.Null(_m.Selected);
        }

        [Fact]
        public void ASentLineShowsAtOnceIsNotDoubledByTheEnginesOwnMessageAndFailsOnSentFalse()
        {
            ConnectedDemoAccount();
            _m.OpenChat("acc1", "echo");
            Event("{\"event\":\"conversation\",\"conversation\":\"c1\",\"title\":\"echo\",\"kind\":\"dm\"}");
            var c = _m.Conversations.Single();
            _m.Select(c);

            Assert.True(_m.SendText("hello"));
            Assert.Equal("acc1", Field("send", "account"));
            Assert.Equal("c1", Field("send", "conversation"));
            Event("{\"event\":\"message\",\"conversation\":\"c1\",\"from\":\"anna\",\"own\":true,\"text\":\"hello\"}");
            Assert.Single(c.Lines);

            Assert.True(_m.SendText("lost"));
            Event("{\"event\":\"sent\",\"conversation\":\"c1\",\"ok\":false,\"text\":\"offline\"}");
            Assert.True(c.Lines.Last().Failed);
            Assert.False(c.Lines.First().Failed);
        }

        [Fact]
        public void TheLatestMonthOfAnOpenHistoryComesBeforeThisSessionsLinesWithoutDoubling()
        {
            ConnectedDemoAccount();
            _m.SetHistory(GarrioHistoryState.OpenEncrypted);
            _m.OpenChat("acc1", "echo");
            Event("{\"event\":\"conversation\",\"conversation\":\"c1\",\"title\":\"echo\",\"kind\":\"dm\"}");
            var c = _m.Conversations.Single();
            Event("{\"event\":\"message\",\"conversation\":\"c1\",\"from\":\"echo\",\"own\":false,\"text\":\"live\"}");
            _m.Select(c);
            Assert.Equal("prpl-demo", Field("history_months", "protocol"));

            Event("{\"event\":\"history_months\",\"protocol\":\"prpl-demo\",\"conversation\":\"c1\",\"months\":[\"2026-11\",\"2026-12\"]}");
            Assert.Equal("2026-12", Field("history_read", "month"));

            string past = _t0.AddDays(-1).ToUniversalTime().ToString("o");
            string flushed = _t0.AddSeconds(1).ToUniversalTime().ToString("o");
            string csv = "\"time\",\"from\",\"own\",\"text\"\n\"" + past + "\",\"echo\",\"0\",\"say \"\"hi\"\"\nthere\"\n\"" + flushed + "\",\"echo\",\"0\",\"live\"\n";
            var body = JsonSerializer.SerializeToElement(new { @event = "history", protocol = "prpl-demo", conversation = "c1", month = "2026-12", csv });
            _m.Handle("history", body);

            Assert.Equal(new[] { "say \"hi\"\nthere", "live" }, c.Lines.Select(l => l.Text).ToArray());
        }

        [Fact]
        public void ANewConnectionForgetsTheAccountsOfTheLastEngine()
        {
            ConnectedDemoAccount();
            _m.OpenChat("acc1", "echo");
            Event("{\"event\":\"conversation\",\"conversation\":\"c1\",\"title\":\"echo\",\"kind\":\"dm\"}");
            Event("{\"event\":\"ready\"}");
            Assert.Empty(_m.Accounts);
            Assert.Empty(_m.Conversations);
            Assert.False(_m.SendText("into the void"));
        }

        [Fact]
        public void ARemovedAccountLeavesWithItsChats()
        {
            ConnectedDemoAccount();
            _m.OpenChat("acc1", "echo");
            Event("{\"event\":\"conversation\",\"conversation\":\"c1\",\"title\":\"echo\",\"kind\":\"dm\"}");
            Assert.True(_m.RemoveAccount("acc1"));
            Assert.Equal("acc1", Field("remove_account", "account"));
            Assert.Empty(_m.Accounts);
            Assert.Empty(_m.Conversations);
            Assert.Null(_m.Selected);
        }

        [Fact]
        public void AnAccountTheEngineKeptIsNamedFromItsOwnReport()
        {
            Event("{\"event\":\"ready\"}");
            Event("{\"event\":\"account_added\",\"account\":\"acc1\",\"protocol\":\"prpl-demo\",\"name\":\"kept-user\"}");
            var a = _m.Accounts.Single();
            Assert.Equal(("prpl-demo", "kept-user"), (a.Protocol, a.Name));
        }

        [Fact]
        public void ANewChatShowsItsHistoryAtOnceWithOwnLinesSignedYou()
        {
            ConnectedDemoAccount();
            _m.SetHistory(GarrioHistoryState.OpenEncrypted);
            _m.OpenChat("acc1", "echo");
            Event("{\"event\":\"conversation\",\"conversation\":\"c1\",\"title\":\"echo\",\"kind\":\"dm\"}");
            Assert.Equal("c1", Field("history_months", "conversation"));

            string past = _t0.AddDays(-1).ToUniversalTime().ToString("o");
            string csv = "\"" + past + "\",\"bf5db953-cef7\",\"1\",\"mine\"\n";
            _m.Handle("history", JsonSerializer.SerializeToElement(new { conversation = "c1", csv }));
            Assert.Equal("You", _m.Conversations.Single().Lines.Single().From);
        }

        [Fact]
        public void AClosedHistoryAsksForNothing()
        {
            ConnectedDemoAccount();
            _m.SetHistory(GarrioHistoryState.KeyNeeded);
            _m.OpenChat("acc1", "echo");
            Event("{\"event\":\"conversation\",\"conversation\":\"c1\",\"title\":\"echo\",\"kind\":\"dm\"}");
            _m.Select(_m.Conversations.Single());
            Assert.DoesNotContain(_sent, s => s.Cmd == "history_months");
        }
    }
}
