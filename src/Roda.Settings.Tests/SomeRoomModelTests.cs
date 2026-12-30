using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Roda.Common.Garrio;
using Roda.Common.Localization;
using Xunit;

namespace Roda.Settings.Tests
{
    /// <summary>The first SoMe room's rules (cards 3240A-3247B), with events as the engine sends them (INTERFACE.md). No window.</summary>
    [Collection("Language shown")]   // what a person or a group without a name is called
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

        [Fact]
        public void A_session_on_the_web_is_taken_only_once_the_home_page_is_reached()
        {
            var cookies = new[] { ("c_user", "100"), ("xs", "s"), ("datr", "d"), ("locale", "nb_NO") };
            var facebook = WebSignIn.For(SomeRoomModel.Messenger);
            Assert.Null(facebook.Session("https://www.facebook.com/checkpoint/?next=x", cookies));
            Assert.Null(facebook.Session("https://www.facebook.com/", new[] { ("datr", "d") }));
            var session = JsonDocument.Parse(facebook.Session("https://www.facebook.com/?sk=welcome", cookies)).RootElement;
            Assert.Equal(new[] { "c_user", "datr", "xs" }, session.EnumerateObject().Select(c => c.Name).OrderBy(n => n));

            cookies = new[] { ("sessionid", "s"), ("csrftoken", "c"), ("ds_user_id", "7"), ("mid", "m"), ("ig_nrcb", "1") };
            var instagram = WebSignIn.For(SomeRoomModel.Instagram);
            Assert.Null(instagram.Session("https://www.instagram.com/challenge/", cookies));
            Assert.Null(instagram.Session("https://www.instagram.com/", new[] { ("csrftoken", "c"), ("mid", "m") }));
            session = JsonDocument.Parse(instagram.Session("https://www.instagram.com/accounts/onetap/?next=%2F", cookies)).RootElement;
            Assert.Equal(new[] { "csrftoken", "ds_user_id", "mid", "sessionid" }, session.EnumerateObject().Select(c => c.Name).OrderBy(n => n));
        }

        [Fact]
        public void A_Slack_session_is_the_opened_workspaces_token_and_the_cookie()
        {
            var cookies = new[] { ("d", "xoxd-a%2Fb"), ("b", "x") };
            var slack = WebSignIn.For(SomeRoomModel.Slack);
            Assert.Null(slack.Session("https://example.slack.com/ssb/redirect", cookies, "xoxc-1"));
            Assert.Null(slack.Session("https://app.slack.com/client/T1/C1", cookies));
            Assert.Null(slack.Session("https://app.slack.com/client/T1/C1", new[] { ("b", "x") }, "xoxc-1"));
            var session = JsonDocument.Parse(slack.Session("https://app.slack.com/client/T1/C1", cookies, "xoxc-1")).RootElement;
            Assert.Equal(new[] { "d=xoxd-a%2Fb", "token=xoxc-1" }, session.EnumerateObject().Select(p => p.Name + "=" + p.Value.GetString()).OrderBy(n => n));
        }

        [Fact]
        public void Microsofts_page_gives_the_address_it_ends_at_and_nothing_before()
        {
            var microsoft = WebSignIn.For(SomeRoomModel.Teams);
            Assert.Null(microsoft.Session(microsoft.Page, new[] { ("ESTSAUTH", "s") }));
            const string end = "/common/oauth2/nativeclient?code=0.AX&session_state=1";
            Assert.Null(microsoft.Session("https://example.com" + end, new[] { ("ESTSAUTH", "s") }));
            Assert.Equal("https://login.microsoftonline.com" + end, microsoft.Session("https://login.microsoftonline.com" + end, new[] { ("ESTSAUTH", "s") }));
        }

        [Theory]
        [InlineData("", "organizations")]
        [InlineData(" contoso.com ", "contoso.com")]
        [InlineData("contoso", "contoso.onmicrosoft.com")]
        [InlineData("11111111-2222-3333-4444-555555555555", "11111111-2222-3333-4444-555555555555")]
        [InlineData("a/b?c.d", "a%2Fb%3Fc.d")]
        public void Microsofts_page_is_the_set_organizations(string set, string asked) =>
            Assert.StartsWith($"https://login.microsoftonline.com/{asked}/oauth2/authorize?", WebSignIn.For(SomeRoomModel.Teams, set).Page);

        private void ConnectedDemoAccount()
        {
            _m.AddAccount("prpl-demo", "anna");
            Event("{\"event\":\"account_added\",\"account\":\"acc1\"}");
            Event("{\"event\":\"account_state\",\"account\":\"acc1\",\"state\":2}");
        }

        [Fact]
        public void AGroupThatIsOffSignsItsAccountsOffAndOnlyThoseOnAgain()
        {
            foreach (var id in new[] { "work", "mine" })
            {
                Event($"{{\"event\":\"account_added\",\"account\":\"{id}\",\"protocol\":\"prpl-demo\",\"name\":\"{id}\"}}");
                Event($"{{\"event\":\"account_state\",\"account\":\"{id}\",\"state\":2}}");
                Event($"{{\"event\":\"conversation\",\"conversation\":\"c-{id}\",\"account\":\"{id}\",\"title\":\"Bo\",\"kind\":\"dm\"}}");
                Event($"{{\"event\":\"message\",\"conversation\":\"c-{id}\",\"account\":\"{id}\",\"id\":\"1\",\"from\":\"bo\",\"text\":\"hi\",\"time\":\"2026-12-16T10:00:00Z\"}}");
            }
            _m.SetEngine(GarrioState.Connected, "");
            var area = _m.AddArea("Work", "GroupWork");
            _m.PutInArea("work", area);
            _m.TurnArea(area, false);
            _m.Move("work", "mine");
            Assert.Equal(new object[] { "work" }, _sent.Where(s => s.Cmd == "disable_account").Select(s => s.Fields[0].Value));
            Assert.Equal((1, 0), (_m.UnreadTotal, _m.UnreadIn(area)));
            Assert.Equal("mine", _m.Accounts.Single(_m.InView).Id);

            // Removed while off: the account comes back by itself, once
            Event("{\"event\":\"account_state\",\"account\":\"work\",\"state\":0}");
            _m.RemoveArea(area);
            Event("{\"event\":\"account_state\",\"account\":\"work\",\"state\":2}");
            Assert.Equal(new object[] { "work" }, _sent.Where(s => s.Cmd == "enable_account").Select(s => s.Fields[0].Value));
            Assert.Equal(2, _m.UnreadTotal);
        }

        [Fact]
        public void AGroupsHoursMayRunPastMidnightAndBelongToTheDayTheyBegan()
        {
            var night = new SomeRoomModel.Area { Timed = true, From = 22 * 60, To = 6 * 60, Days = new List<DayOfWeek> { DayOfWeek.Friday } };
            var friday = new DateTime(2026, 12, 18);
            Assert.False(night.Active(friday.AddHours(5)));
            Assert.True(night.Active(friday.AddHours(23)));
            Assert.True(night.Active(friday.AddHours(29)));
            Assert.False(night.Active(friday.AddHours(30)));
            Assert.False(night.Active(friday.AddHours(47)));
            Assert.Equal(friday.AddDays(7).AddHours(22), night.Wakes(friday.AddHours(23)));
        }

        [Fact]
        public void ACallIsOneAtATimeAndIsToldToBeOverWhenTheEngineGoes()
        {
            var told = new List<string>();
            _m.CallChanged += call => told.Add(call.State + " " + call.Reason);
            Event("{\"event\":\"ready\",\"calls\":true}");
            _m.SetEngine(GarrioState.Connected, "");
            Event("{\"event\":\"protocols\",\"items\":[{\"id\":\"prpl-hehoe-whatsmeow\",\"name\":\"WhatsApp\",\"settings\":[{\"key\":\"send_receipts\",\"type\":\"boolean\"}]}]}");
            _m.AddAccount(SomeRoomModel.WhatsApp, "4712345678");
            Event("{\"event\":\"account_added\",\"account\":\"acc1\"}");
            Event("{\"event\":\"account_state\",\"account\":\"acc1\",\"state\":2}");
            Event("{\"event\":\"conversation\",\"conversation\":\"1@s.whatsapp.net\",\"account\":\"acc1\",\"title\":\"Anna\",\"kind\":\"dm\"}");
            Event("{\"event\":\"conversation\",\"conversation\":\"2@g.us\",\"account\":\"acc1\",\"title\":\"All\",\"kind\":\"group\"}");
            var anna = _m.Conversations.Single(c => !c.Group);
            Assert.True(_m.Calls(anna));
            Assert.False(_m.Calls(_m.Conversations.Single(c => c.Group)));

            Event("{\"event\":\"call\",\"account\":\"acc1\",\"call_id\":\"R1\",\"conversation\":\"1@s.whatsapp.net\",\"name\":\"+1\",\"incoming\":true,\"video\":true,\"state\":\"ringing\",\"media_port\":5,\"media_key\":\"k\"}");
            Assert.Equal(("Anna", 5, true), (_m.OnCall.Name, _m.OnCall.Port, _m.OnCall.Incoming));
            _m.StartCall(anna, true);
            Assert.DoesNotContain(_sent, s => s.Cmd == "call");
            _m.Answer();
            Assert.Equal("R1", Field("call_answer", "call_id"));

            Event("{\"event\":\"call\",\"account\":\"acc1\",\"call_id\":\"another\",\"state\":\"ended\",\"reason\":\"busy\"}");
            Assert.NotNull(_m.OnCall);
            _m.SetEngine(GarrioState.Stopped, "gone");
            Assert.Null(_m.OnCall);
            Assert.Equal(new[] { "ringing ", "ended failed" }, told);
            _m.HangUp();
            Assert.DoesNotContain(_sent, s => s.Cmd == "call_end");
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
        public void OldMessagesFromANewLinkAreShownInTimeOrderAndAreNotUnread()
        {
            ConnectedDemoAccount();
            Event("{\"event\":\"conversation\",\"conversation\":\"c1\",\"account\":\"acc1\",\"title\":\"Otto\"}");
            Event("{\"event\":\"message\",\"conversation\":\"c1\",\"account\":\"acc1\",\"text\":\"new\",\"time\":\"2026-12-21T10:00:00Z\"}");
            Event("{\"event\":\"message\",\"conversation\":\"c1\",\"account\":\"acc1\",\"text\":\"last week\",\"time\":\"2026-12-14T10:00:00Z\",\"old\":true}");

            var chat = _m.Conversations.Single();
            Assert.Equal(new[] { "last week", "new" }, chat.Lines.Select(l => l.Text));
            Assert.Equal(1, chat.Unread);
        }

        [Fact]
        public void TheListIsInOrderOfLatestActivityAndASearchFindsChatsThenOtherPeople()
        {
            ConnectedDemoAccount();
            foreach (var id in new[] { "4740000001@s.whatsapp.net", "4740000002@s.whatsapp.net" })
                Event("{\"event\":\"conversation\",\"conversation\":\"" + id + "\",\"account\":\"acc1\",\"title\":\"" + (id[9] == '1' ? "Kari Old" : "Kari New") + "\"}");
            Event("{\"event\":\"message\",\"conversation\":\"4740000002@s.whatsapp.net\",\"account\":\"acc1\",\"text\":\"a\",\"time\":\"2026-12-20T10:00:00Z\",\"old\":true}");
            Event("{\"event\":\"message\",\"conversation\":\"4740000001@s.whatsapp.net\",\"account\":\"acc1\",\"text\":\"b\",\"time\":\"2026-12-01T10:00:00Z\",\"old\":true}");
            var a = _m.Accounts.Single();
            a.Contacts = new() { ("4740000003@s.whatsapp.net", "Kari Zed"), ("4740000002@s.whatsapp.net", "Kari New"), ("4790000000@s.whatsapp.net", "Ola") };

            Assert.Equal(new[] { "Kari New", "Kari Old" }, _m.ChatsOf(a).Select(c => c.Title));
            Assert.Equal(new[] { "Kari Zed" }, _m.PeopleOf(a, "kari").Select(p => p.Name));
            Assert.Equal(new[] { "Ola" }, _m.PeopleOf(a, "+47 900").Select(p => p.Name));
        }

        [Fact]
        public void NoWhatsAppIdIsShownAndAMessageWithNothingInItMakesNoRow()
        {
            var kari = WhatsAppChat();
            Event("{\"event\":\"protocols\",\"items\":[{\"id\":\"" + SomeRoomModel.WhatsApp + "\",\"name\":\"WhatsApp (whatsmeow)\"}]}");
            Assert.Equal("WhatsApp", _m.ProtocolName(SomeRoomModel.WhatsApp));
            Assert.Equal("+47 900 00 000", SomeRoomModel.Called("4790000000@s.whatsapp.net", "4790000000@s.whatsapp.net"));
            Assert.Equal("Unknown person", SomeRoomModel.Called("129876543210987", "129876543210987@lid"));
            Assert.Equal("#general", SomeRoomModel.Called("", "#general"));

            string start = "{\"event\":\"message\",\"account\":\"wa\",\"conversation\":\"" + kari.Id + "\",";
            Event(start + "\"id\":\"n\",\"text\":\"\"}");
            Assert.Empty(kari.Lines);
            Event(start + "\"id\":\"f\",\"text\":\"\",\"attachments\":[{\"id\":\"f\",\"name\":\"photo.jpg\"}]}");
            Assert.Single(kari.Lines);

            // The same in history already saved
            var csv = "time,from,own,text,id,attachments\r\n2026-01-01T10:00:00Z,x,0,,e,\r\n2026-01-01T10:01:00Z,x,0,,g,\"[{\"\"name\"\":\"\"a.png\"\"}]\"\r\n";
            var body = JsonSerializer.SerializeToElement(new { @event = "history", protocol = SomeRoomModel.WhatsApp, conversation = kari.Id, month = "2026-01", csv });
            _m.Handle("history", body);
            Assert.Equal(new[] { "g", "f" }, kari.Lines.Select(l => l.Id));
        }

        [Theory]
        [InlineData(SomeRoomModel.Messenger)]
        [InlineData(SomeRoomModel.Instagram)]
        public void AMessengerOrInstagramAccountDoesWhatWhatsAppDoesAndShowsNoRawId(string protocol)
        {
            Event("{\"event\":\"protocols\",\"items\":[{\"id\":\"" + protocol + "\",\"name\":\"Any\",\"settings\":[{\"key\":\"send_receipts\",\"type\":\"bool\"}]}]}");
            Account("fb", protocol);
            Assert.Equal("fb", Field("groups", "account"));
            Event("{\"event\":\"groups\",\"account\":\"fb\",\"items\":[{\"id\":\"555\",\"name\":\"\"}]}");
            Assert.Equal("Unnamed group", _m.Accounts.Single().Groups.Single().Name);
            Assert.Equal("Unknown person", SomeRoomModel.Called("1003", "1003"));
            Assert.Equal("Otto", SomeRoomModel.Called("Otto", "1002"));
        }

        [Fact]
        public void TwoChatsThatAreOneKeepTheirLinesAndAStoredFileIsAskedForByItsId()
        {
            ConnectedDemoAccount();
            Event("{\"event\":\"conversation\",\"conversation\":\"hidden\",\"account\":\"acc1\",\"title\":\"Otto\"}");
            Event("{\"event\":\"message\",\"conversation\":\"hidden\",\"account\":\"acc1\",\"id\":\"m1\",\"text\":\"first\","
                + "\"attachments\":[{\"id\":\"a1\",\"name\":\"photo.jpg\",\"stored\":true}]}");
            _m.Select(_m.Conversations.Single());
            Event("{\"event\":\"conversation\",\"conversation\":\"number\",\"account\":\"acc1\",\"title\":\"+1\"}");
            Event("{\"event\":\"conversation\",\"conversation\":\"number\",\"account\":\"acc1\",\"title\":\"Otto Address\"}");
            Event("{\"event\":\"conversation_removed\",\"conversation\":\"hidden\",\"account\":\"acc1\",\"replaced_by\":\"number\"}");

            var kept = _m.Conversations.Single();
            Assert.Equal(("number", "Otto Address"), (kept.Id, kept.Title));
            Assert.Same(kept, _m.Selected);
            _m.OpenAttachment(kept, kept.Lines.Single().Attachments.Single());
            Assert.Equal("a1", Field("open_attachment", "attachment"));

            string ready = null;
            _m.FileReady += (id, path) => ready = path;
            Event("{\"event\":\"attachment\",\"attachment\":\"a1\",\"path\":\"copy\"}");
            Assert.Equal("copy", ready);
        }

        [Fact]
        public void APictureShownInTheChatIsAskedForOnceAndItsFailureIsNotToldWhileASavedOnesIs()
        {
            ConnectedDemoAccount();
            Event("{\"event\":\"conversation\",\"conversation\":\"c1\",\"account\":\"acc1\",\"title\":\"Otto\"}");
            Event("{\"event\":\"message\",\"conversation\":\"c1\",\"account\":\"acc1\",\"id\":\"m1\",\"text\":\"\",\"attachments\":["
                + "{\"id\":\"a1\",\"name\":\"one.jpg\",\"stored\":true},{\"id\":\"a2\",\"name\":\"two.jpg\",\"stored\":true}]}");
            var chat = _m.Conversations.Single();
            var files = chat.Lines.Single().Attachments;
            string ready = null, failed = null;
            _m.FileReady += (id, path) => ready = id;
            _m.Failed += (command, why) => failed = why;

            _m.Preview(chat, files[0]);
            _m.Preview(chat, files[0]);
            _m.OpenAttachment(chat, files[1]);
            Assert.Equal(2, _sent.Count(s => s.Cmd == "open_attachment"));

            // Answered in order: the preview's picture, then the file that was to be saved
            Event("{\"event\":\"attachment\",\"attachment\":\"a1\",\"path\":\"copy1\"}");
            Assert.Equal("copy1", files[0].Copy);
            Assert.Null(ready);
            Event("{\"event\":\"error\",\"text\":\"Cannot get the file: gone\"}");
            Assert.Equal("gone", failed);

            failed = null;
            files[0].Asked = false;
            _m.Preview(chat, files[0]);
            Event("{\"event\":\"error\",\"text\":\"Cannot get the file: gone\"}");
            Assert.Null(failed);
        }

        [Fact]
        public void AWhatsAppAccountIsItsPhoneNumberAndShowsTheCodeUntilItConnects()
        {
            Assert.False(_m.AddAccount(SomeRoomModel.WhatsApp, "anna"));
            Assert.True(_m.AddAccount(SomeRoomModel.WhatsApp, "+47 123 45 678"));
            Assert.Equal("4712345678", ((Dictionary<string, object>)Field("add_account", "settings"))["e164_phone_number"]);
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
        public void ADiscordCodeGoesToTheDiscordAccountThoughWhatsAppWaitsToo()
        {
            _m.AddAccount(SomeRoomModel.WhatsApp, "4712345678");
            Event("{\"event\":\"account_added\",\"account\":\"acc1\"}");
            _m.AddAccount(SomeRoomModel.Discord, "anna");
            Event("{\"event\":\"account_added\",\"account\":\"acc2\"}");

            Event("{\"event\":\"qr\",\"text\":\"https://discord.com/ra/abc\",\"alt\":\"\"}");
            Assert.Equal(new[] { null, "https://discord.com/ra/abc" }, _m.Accounts.Select(x => x.LinkQr));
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

        [Fact]
        public void The_banner_is_in_the_language_shown()
        {
            string before = AutoTranslate.LanguageShown;
            try
            {
                AutoTranslate.LanguageShown = "nb_NO";
                Assert.Equal("Garrio startet ikke...", Banner(GarrioState.Failed, "Garrio did not start"));
                Assert.Equal("Garrio starter...", Banner(GarrioState.Connecting, "Garrio is starting"));
            }
            finally { AutoTranslate.LanguageShown = before; }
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
            Event("{\"event\":\"message\",\"conversation\":\"c1\",\"from\":\"42\",\"from_name\":\"Echo\",\"own\":false,\"text\":\"again\"}");
            Assert.Equal(0, c.Unread);
            Assert.Equal(new[] { "echo", "Echo" }, c.Lines.Select(l => l.From));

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

            Event("{\"event\":\"sent\",\"conversation\":\"c1\",\"ok\":true}");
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
        public void AClosedHistoryTakesItsMessagesOffTheScreenAndAnOpenOneReadsThemBack()
        {
            ConnectedDemoAccount();
            _m.SetHistory(GarrioHistoryState.OpenEncrypted);
            _m.OpenChat("acc1", "echo");
            Event("{\"event\":\"conversation\",\"conversation\":\"c1\",\"title\":\"echo\",\"kind\":\"dm\"}");
            var c = _m.Selected;
            Event("{\"event\":\"message\",\"conversation\":\"c1\",\"from\":\"echo\",\"own\":false,\"text\":\"secret\"}");
            c.Lines.Add(new SomeRoomModel.Line { Own = true, Text = "not sent", Failed = true, Time = _t0 });

            _m.SetHistory(GarrioHistoryState.KeyNeeded);
            Assert.Equal("not sent", Assert.Single(c.Lines).Text);

            _sent.Clear();
            _m.SetHistory(GarrioHistoryState.OpenEncrypted);
            Assert.Equal("c1", Field("history_months", "conversation"));
        }

        [Fact]
        public void OlderMonthsAreReadOneAtATimeAndOneThatCannotBeReadIsPassedOver()
        {
            const string months = "{\"event\":\"history_months\",\"protocol\":\"prpl-demo\",\"conversation\":\"c1\",\"months\":[\"2026-10\",\"2026-12\",\"2026-11\"]}";
            void Month(string month, string id) => _m.Handle("history", JsonSerializer.SerializeToElement(new
                { protocol = "prpl-demo", conversation = "c1", month, csv = $"\"{month}-02T10:00:00Z\",\"echo\",0,\"{month}\",\"{id}\",\"\"\n" }));
            ConnectedDemoAccount();
            _m.SetHistory(GarrioHistoryState.OpenEncrypted);
            _m.OpenChat("acc1", "echo");
            Event("{\"event\":\"conversation\",\"conversation\":\"c1\",\"title\":\"echo\",\"kind\":\"dm\"}");
            var c = _m.Selected;
            Event(months);
            _m.LoadOlder(c);   // the first month is not here yet
            Assert.Single(_sent, s => s.Cmd == "history_read");
            Month("2026-12", "c");
            Event(months);

            _m.LoadOlder(c);
            _m.LoadOlder(c);
            Assert.Equal("2026-11", Field("history_read", "month"));
            Event("{\"event\":\"error\",\"text\":\"Not a zip archive\"}");
            Event(months);
            _m.LoadOlder(c);
            Month("2026-10", "a");
            Event(months);
            _m.LoadOlder(c);   // no older one

            Assert.Equal(new object[] { "2026-12", "2026-11", "2026-10" }, _sent.Where(s => s.Cmd == "history_read").Select(s => s.Fields.Last().Value));
            Assert.Equal(new[] { "2026-10", "2026-12" }, c.Lines.Select(l => l.Text));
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
            _m.Handle("history", JsonSerializer.SerializeToElement(new { protocol = "prpl-demo", conversation = "c1", csv }));
            Assert.Equal("You", _m.Conversations.Single().Lines.Single().From);
        }

        [Fact]
        public void OnlyYourOwnSentMessageCanBeDeletedAndOnceDeletedItStaysEmpty()
        {
            var kari = WhatsAppChat();
            string start = "{\"event\":\"message\",\"account\":\"wa\",\"conversation\":\"" + kari.Id + "\",";
            Event(start + "\"id\":\"theirs\",\"text\":\"hello\",\"time\":\"2026-01-02T10:00:00Z\"}");
            Event(start + "\"id\":\"mine\",\"own\":true,\"text\":\"oops\",\"time\":\"2026-01-02T10:01:00Z\"}");
            var theirs = kari.Lines.Single(l => l.Id == "theirs");
            var mine = kari.Lines.Single(l => l.Id == "mine");

            _m.Delete(kari, theirs);
            Assert.DoesNotContain(_sent, s => s.Cmd == "delete");
            Assert.True(_m.CanDelete(kari, mine));
            _m.Delete(kari, mine);
            Assert.Equal("mine", Field("delete", "message_id"));
            Assert.Equal(kari.Id, Field("delete", "conversation"));

            // A refusal is told; the message stays
            string failed = null;
            _m.Failed += (command, why) => failed = command;
            Event("{\"event\":\"error\",\"text\":\"Cannot delete the message: the server refused it\"}");
            Assert.Equal("delete", failed);
            Assert.Equal("oops", mine.Text);

            // Done: the message itself says so, with no second row quoting what was taken back
            Event(start + "\"id\":\"r1\",\"own\":true,\"deletes\":\"mine\",\"text\":\"Deleted a message: oops\"}");
            Assert.True(mine.Deleted);
            Assert.Equal("", mine.Text);
            Assert.Equal(2, kari.Lines.Count);
            Assert.False(_m.CanDelete(kari, mine));

            // Nobody else's deletion empties your message, and theirs keeps its words as before
            Event(start + "\"id\":\"r2\",\"deletes\":\"theirs\",\"text\":\"Deleted a message: hello\"}");
            Assert.False(theirs.Deleted);
            Assert.Equal("hello", theirs.Text);
        }

        [Fact]
        public void ReactionsAndEditsStandInTheirMessageAlsoWhenHistoryBringsThem()
        {
            Event("{\"event\":\"ready\",\"react_edit\":true}");
            var kari = WhatsAppChat();
            string start = "{\"event\":\"message\",\"account\":\"wa\",\"conversation\":\"" + kari.Id + "\",\"time\":\"" + _t0.ToUniversalTime().ToString("s") + "Z\",";
            Event(start + "\"id\":\"theirs\",\"from\":\"kari\",\"text\":\"hello\"}");
            Event(start + "\"id\":\"mine\",\"own\":true,\"text\":\"tpyo\"}");
            var theirs = kari.Lines.Single(l => l.Id == "theirs");
            var mine = kari.Lines.Single(l => l.Id == "mine");

            _m.React(kari, theirs, "❤️");
            Assert.Equal(("theirs", "kari", true), (Field("react", "message_id"), Field("react", "from"), Field("react", "on")));
            Event(start + "\"id\":\"r1\",\"own\":true,\"text\":\"Reacted\",\"reacts_to\":\"theirs\",\"reaction\":\"❤\"}");
            Event(start + "\"id\":\"r2\",\"from\":\"bo\",\"text\":\"Reacted\",\"reacts_to\":\"theirs\",\"reaction\":\"❤️\"}");
            Assert.Equal(("❤", 2, true), (Assert.Single(theirs.Reactions).Emoji, theirs.Reactions[0].Count, theirs.Reactions[0].Own));
            _m.React(kari, theirs, "❤️");
            Assert.Equal(false, Field("react", "on"));
            Event(start + "\"id\":\"r3\",\"own\":true,\"text\":\"Removed\",\"reacts_to\":\"theirs\",\"reaction\":\"\"}");
            Assert.Equal((1, false), (Assert.Single(theirs.Reactions).Count, theirs.Reactions[0].Own));

            // Messenger's name for a message that is a photo
            Event(start + "\"id\":\"p#1\",\"from\":\"kari\",\"text\":\"\",\"attachments\":[{\"id\":\"p\",\"name\":\"photo.jpg\"}]}");
            Event(start + "\"id\":\"r4\",\"from\":\"bo\",\"text\":\"Reacted\",\"reacts_to\":\"p\",\"reaction\":\"👍\"}");
            Assert.Single(kari.Lines.Single(l => l.Id == "p#1").Reactions);

            Assert.False(_m.CanEdit(kari, theirs));
            Assert.True(_m.Edit(kari, mine, "typo"));
            Assert.Equal(_t0.ToUniversalTime().ToString("s") + "Z", Field("edit", "time"));
            Event(start + "\"id\":\"e1\",\"own\":true,\"text\":\"Edited: typo\",\"edits\":\"mine\"}");
            Assert.Equal(("typo", true), (mine.Text, mine.Edited));
            // Nobody changes another person's words
            Event(start + "\"id\":\"e2\",\"from\":\"bo\",\"text\":\"Edited: forged\",\"edits\":\"theirs\"}");
            Assert.Equal("hello", theirs.Text);
            Assert.Equal(new[] { "e2", "mine", "p#1", "theirs" }, kari.Lines.Select(l => l.Id).OrderBy(id => id));

            // An older month: what stands in the messages does not come again, and what it brings finds its own message
            var csv = "time,from,own,text,id,attachments\r\n2026-01-01T10:00:00Z,me,1,Edited: tp,e1,,mine\r\n2026-01-01T10:01:00Z,kari,0,see you,old,\r\n"
                + "2026-01-01T10:02:00Z,kari,0,Edited: see you soon,e0,,old\r\n2026-01-01T10:03:00Z,me,1,Reacted,r0,,reaction:👍:old\r\n";
            _m.Handle("history", JsonSerializer.SerializeToElement(new { @event = "history", protocol = SomeRoomModel.WhatsApp, conversation = kari.Id, month = "2026-01", csv }));
            var old = kari.Lines.Single(l => l.Id == "old");
            Assert.Equal(("see you soon", true, "👍"), (old.Text, old.Edited, Assert.Single(old.Reactions).Emoji));
            Assert.Equal("typo", mine.Text);
            Assert.Equal(5, kari.Lines.Count);
        }

        [Fact]
        public void AMessageDeletedEarlierIsStillEmptyWhenHistoryBringsItBack()
        {
            var kari = WhatsAppChat();
            var csv = "time,from,own,text,id,attachments\r\n2026-01-01T10:00:00Z,me,1,oops,mine,\r\n2026-01-01T10:05:00Z,me,1,Deleted a message: oops,deletes:mine,\r\n";
            var body = JsonSerializer.SerializeToElement(new { @event = "history", protocol = SomeRoomModel.WhatsApp, conversation = kari.Id, month = "2026-01", csv });
            _m.Handle("history", body);
            var line = Assert.Single(kari.Lines);
            Assert.True(line.Deleted);
            Assert.Equal("", line.Text);
        }

        [Fact]
        public void YourNameForAPersonStaysAndANumberTitleTakesTheNameOnceItIsKnown()
        {
            ConnectedDemoAccount();
            const string kai = "4740000001@s.whatsapp.net", bo = "4740000002@s.whatsapp.net";
            foreach (var id in new[] { kai, bo })
                Event("{\"event\":\"conversation\",\"conversation\":\"" + id + "\",\"account\":\"acc1\",\"title\":\"" + id + "\"}");
            var first = _m.Conversations.Single(c => c.Id == kai);
            var second = _m.Conversations.Single(c => c.Id == bo);

            _m.Rename("acc1", kai, " Kai at work ");
            Event("{\"event\":\"contacts\",\"account\":\"acc1\",\"items\":[{\"id\":\"" + kai + "\",\"name\":\"Kai N\"},{\"id\":\"" + bo + "\",\"name\":\"Bo\"}]}");
            Assert.Equal("Kai at work", first.Title);
            Assert.Equal("Bo", second.Title);
            _m.Rename("acc1", kai, "");
            Assert.Equal("Kai N", first.Title);
        }

        [Fact]
        public void TheServiceSaysWhereAChatIsKeptAndWhenItWasLastWrittenIn()
        {
            ConnectedDemoAccount();
            var a = _m.Accounts.Single();
            Event("{\"event\":\"conversation\",\"conversation\":\"x\",\"account\":\"acc1\",\"title\":\"Ann\"}");
            var c = _m.ChatsOf(a).Single();
            // Unknown time is not old
            Assert.False(_m.Older(c));
            Event("{\"event\":\"conversation\",\"conversation\":\"x\",\"account\":\"acc1\",\"title\":\"Ann\",\"folder\":\"e2ee_cutover_pending\",\"last_activity\":\"2025-03-01T10:00:00Z\"}");
            Assert.True(_m.Older(c));
            Assert.Equal("Message requests", _m.Place(a, c).Folder);
            Event("{\"event\":\"conversation\",\"conversation\":\"x\",\"account\":\"acc1\",\"title\":\"Ann\",\"folder\":\"e2ee_cutover\"}");
            Assert.Equal("", _m.Place(a, c).Folder);
        }

        [Fact]
        public void ServicesStayInTheOrderTheyWereDraggedInto()
        {
            foreach (var id in new[] { "a", "b", "c" })
                _m.Accounts.Add(new SomeRoomModel.Account { Id = id });
            _m.Move("c", "a");
            Assert.Equal(new[] { "c", "a", "b" }, _m.Ordered.Select(x => x.Id));
            _m.Move("c", "b");
            Assert.Equal(new[] { "a", "b", "c" }, _m.Ordered.Select(x => x.Id));
        }

        [Fact]
        public void DiscordsFriendsShowOnlyInASearchAndItsChannelsSitUnderTheirServer()
        {
            _m.AddAccount(SomeRoomModel.Discord, "me");
            Event("{\"event\":\"account_added\",\"account\":\"d\",\"protocol\":\"prpl-garrio-discord\",\"name\":\"me\"}");
            Event("{\"event\":\"contacts\",\"account\":\"d\",\"items\":[{\"id\":\"1\",\"name\":\"#general · Lounge\"},{\"id\":\"2\",\"name\":\"Mo\"}]}");
            var a = _m.Accounts.Single();
            Assert.Empty(_m.PeopleOf(a, ""));
            Assert.Equal("Mo", Assert.Single(_m.PeopleOf(a, "mo")).Name);
            Event("{\"event\":\"conversation\",\"conversation\":\"1\",\"account\":\"d\",\"title\":\"#general · Lounge\",\"kind\":\"group\"}");
            Assert.Equal(("Lounge", false, "#general"), _m.Place(a, _m.ChatsOf(a).Single()));
        }

        private SomeRoomModel.Account DiscordWithRooms()
        {
            _m.AddAccount(SomeRoomModel.Discord, "me");
            Event("""{"event":"account_added","account":"d","protocol":"prpl-garrio-discord","name":"me"}""");
            Event("""{"event":"account_state","account":"d","state":2}""");
            Event("""{"event":"conversation","conversation":"garrio-dm-1","account":"d","title":"#general · Lounge"}""");
            Event("""{"event":"contacts","account":"d","items":[{"id":"1","name":"#general · Lounge"},{"id":"2","name":"#music · Lounge"},{"id":"3","name":"#rules · Lounge"}]}""");
            return _m.Accounts.Single();
        }

        private string[] Listed(SomeRoomModel.Account a) => _m.RoomsOf(a, "Lounge").Where(r => r.Listed).Select(r => r.Name).ToArray();

        [Fact]
        public void AServerListsTheRoomsChosenAndFollowsANewOneWithoutShowingIt()
        {
            var a = DiscordWithRooms();
            Assert.Equal(new[] { "#general" }, Listed(a));
            var open = _m.Conversations.Single();
            _m.Select(open);

            _m.SetRoom("d", "2", true);
            Assert.Equal("2", Field("open_dm", "contact"));
            Event("""{"event":"conversation","conversation":"garrio-dm-2","account":"d","title":"#music · Lounge"}""");
            Assert.Same(open, _m.Selected);
            Assert.Equal(new[] { "#general", "#music" }, Listed(a));

            Event("""{"event":"message","conversation":"garrio-dm-2","account":"d","text":"hi"}""");
            Assert.Equal(1, _m.UnreadTotal);
            _m.SetRoom("d", "2", false);
            Assert.Equal(0, _m.UnreadTotal);
            Assert.Equal(new[] { "#general" }, Listed(a));
        }

        [Fact]
        public void AChangedMessageTakesItsPreviewAndReactionsAndIsNotANewOne()
        {
            DiscordWithRooms();
            var c = _m.Conversations.Single();
            Event("""{"event":"message","conversation":"garrio-dm-1","account":"d","id":"m","text":"look","attachments":[{"id":"p","name":"a.png"}]}""");
            Event("""{"event":"message_changed","conversation":"garrio-dm-1","account":"d","id":"m","text":"look: News","reactions":[{"emoji":"+","count":2,"own":true}],"attachments":[{"id":"p"},{"id":"q","name":"preview.jpg","stored":true}]}""");
            var line = Assert.Single(c.Lines);
            Assert.Equal("look: News", line.Text);
            Assert.Equal(new SomeRoomModel.Reaction("+", 2, true), Assert.Single(line.Reactions));
            Assert.Equal(new[] { "a.png", "preview.jpg" }, line.Attachments.Select(f => f.Name));
            Assert.Equal(1, c.Unread);
        }

        [Fact]
        public void OlderMessagesAreAskedOfThePhoneFromTheOldestLineUntilItHasNoMore()
        {
            var kari = WhatsAppChat();
            string start = "{\"event\":\"message\",\"account\":\"wa\",\"conversation\":\"" + kari.Id + "\",";
            Event(start + "\"id\":\"call-1\",\"text\":\"Missed call\",\"time\":\"2026-01-02T09:00:00Z\"}");
            Event(start + "\"id\":\"first\",\"own\":true,\"text\":\"hello\",\"time\":\"2026-01-02T10:00:00Z\"}");
            Assert.False(_m.CanAskPhone(kari));   // an engine that cannot
            Event("{\"event\":\"ready\",\"older\":true}");
            kari = WhatsAppChat();
            Event(start + "\"id\":\"call-1\",\"text\":\"Missed call\",\"time\":\"2026-01-02T09:00:00Z\"}");
            Event(start + "\"id\":\"first\",\"own\":true,\"text\":\"hello\",\"time\":\"2026-01-02T10:00:00Z\"}");

            _m.AskPhone(kari);
            _m.AskPhone(kari);
            Assert.Single(_sent, s => s.Cmd == "older");
            Assert.Equal(("first", true, "2026-01-02T10:00:00Z"), (Field("older", "message_id"), Field("older", "own"), Field("older", "time")));
            string done = "{\"event\":\"older\",\"account\":\"wa\",\"conversation\":\"" + kari.Id + "\",";
            Event(done + "\"ok\":false,\"more\":true,\"error\":\"no answer\"}");
            Assert.Equal((false, "no answer", true), (kari.AskingPhone, kari.PhoneError, _m.CanAskPhone(kari)));

            _m.AskPhone(kari);
            Event(start + "\"id\":\"older\",\"text\":\"before\",\"old\":true,\"time\":\"2026-01-01T10:00:00Z\"}");
            Event(done + "\"ok\":true,\"more\":false}");
            Assert.Equal("before", kari.Lines[0].Text);
            Assert.False(_m.CanAskPhone(kari));
        }

        [Fact]
        public void AMessageThatDisappearsLeavesTheScreen_ButNotAnothersWithItsId()
        {
            DiscordWithRooms();
            var c = _m.Conversations.Single();
            Event("""{"event":"message","conversation":"garrio-dm-1","account":"d","id":"m","from":"otto","text":"stays"}""");
            Event("""{"event":"message","conversation":"garrio-dm-1","account":"d","id":"m","from":"lisa","text":"goes"}""");
            string protocol = _m.Accounts.Single(a => a.Id == "d").Protocol;
            Event($$"""{"event":"message_expired","conversation":"garrio-dm-1","protocol":"{{protocol}}","id":"m","from":"lisa"}""");
            Assert.Equal("stays", Assert.Single(c.Lines).Text);
        }

        [Fact]
        public void OnlyWebAddressesInAMessageAreLinksWithoutTheSentencesPunctuation()
        {
            string text = "See (https://example.com/a_(b)), <http://example.org>. Not file:///c:/x or javascript:alert(1), nor https://...";
            var links = SomeRoomModel.Links(text);
            Assert.Equal(new[] { "https://example.com/a_(b)", "http://example.org" }, links.Select(l => text.Substring(l.Start, l.Length)));
        }

        [Fact]
        public void ChatsOlderThanTheDateGoIntoOlderUnlessFavouriteOrUnread()
        {
            ConnectedDemoAccount();
            foreach (var (id, when) in new[] { ("old", "2026-01-05"), ("pinned", "2026-01-06"), ("new", "2026-12-20") })
            {
                Event("{\"event\":\"conversation\",\"conversation\":\"" + id + "\",\"account\":\"acc1\",\"title\":\"" + id + " one\"}");
                Event("{\"event\":\"message\",\"conversation\":\"" + id + "\",\"account\":\"acc1\",\"text\":\"x\",\"time\":\"" + when + "T10:00:00Z\",\"old\":true}");
            }
            var a = _m.Accounts.Single();
            _m.SetFavourite("acc1", "pinned", true);
            _m.SetSince(new DateTime(2026, 6, 1));

            Assert.Equal("old", Assert.Single(_m.ChatsOf(a), _m.Older).Id);
            _m.ChatsOf(a, "old").Single().Unread = 1;
            Assert.DoesNotContain(_m.ChatsOf(a), _m.Older);
        }

        [Fact]
        public void AnAccountTakesYourLabelAndAWhatsAppNumberIsTheOneTheServiceSays()
        {
            _m.AddAccount(SomeRoomModel.WhatsApp, "40000123");
            Event("{\"event\":\"account_added\",\"account\":\"wa\"}");
            var a = _m.Accounts.Single();
            Assert.Equal("40000123", a.Title);
            Event("{\"event\":\"account_state\",\"account\":\"wa\",\"state\":2,\"self\":\"4740000123:7@s.whatsapp.net\",\"self_name\":\"Kai\"}");
            Assert.Equal(("+47 400 00 123", "Kai"), (a.Title, a.SelfName));
            _m.Rename("wa", "", "Work phone");
            Assert.Equal("Work phone", a.Title);
        }

        [Fact]
        public void AnAccountsSettingsAreReadAsTheyAreAndOnlyChangesAreSent()
        {
            ConnectedDemoAccount();
            Dictionary<string, object> read = null;
            _m.SettingsRead += (account, values) => read = values;
            Assert.True(_m.AskSettings("acc1"));
            Event("{\"event\":\"account_settings\",\"account\":\"acc1\",\"values\":{\"send_receipts\":false,\"proxy\":\"\",\"port\":6697}}");
            Assert.Equal((false, "", 6697), ((bool)read["send_receipts"], (string)read["proxy"], (int)read["port"]));
            _m.ChangeSettings("acc1", new Dictionary<string, object> { ["send_receipts"] = true });
            Assert.Equal("acc1", Field("set_settings", "account"));
        }

        [Fact]
        public void AWipedMessageOfYourOwnShowsAsDeletedAndAFailedWipeIsSaid()
        {
            var kari = WhatsAppChat();
            var csv = "time,from,own,text,id,attachments\r\n2026-01-01T10:00:00Z,me,1,\"\",mine,,deleted\r\n";
            var body = JsonSerializer.SerializeToElement(new { @event = "history", protocol = SomeRoomModel.WhatsApp, conversation = kari.Id, month = "2026-01", csv });
            _m.Handle("history", body);
            Assert.True(Assert.Single(kari.Lines).Deleted);

            string failed = null;
            _m.Failed += (command, why) => failed = command;
            Event("{\"event\":\"error\",\"text\":\"Cannot remove it from history: it is locked\"}");
            Assert.Equal("wipe", failed);
            Event("{\"event\":\"error\",\"text\":\"A saved history file could not be read (Not a zip archive). It is kept as x.damaged-1, and new messages go to a new file.\"}");
            Assert.Equal("damaged", failed);
        }

        [Fact]
        public void AReelOrVideoLinkInAMessageCanBePlayedAndOtherLinksCannot()
        {
            Assert.Equal("https://www.facebook.com/share/r/Abc123xyZ/", SomeRoomModel.ReelLink("Look https://www.facebook.com/share/r/Abc123xyZ/\n» Reel"));
            Assert.Equal("https://facebook.com/reel/2540908846401546", SomeRoomModel.ReelLink("(https://facebook.com/reel/2540908846401546)."));
            Assert.Null(SomeRoomModel.ReelLink("https://www.facebook.com/someone and https://example.com/reel/1"));
        }

        private SomeRoomModel.Conversation WhatsAppChat(bool newPlugin = true)
        {
            Event("{\"event\":\"protocols\",\"items\":[{\"id\":\"" + SomeRoomModel.WhatsApp + "\",\"name\":\"WhatsApp\",\"settings\":["
                + (newPlugin ? "{\"key\":\"send_receipts\",\"type\":\"bool\"}" : "") + "]}]}");
            Account("wa", SomeRoomModel.WhatsApp);
            Event("{\"event\":\"conversation\",\"account\":\"wa\",\"conversation\":\"4790000000@s.whatsapp.net\",\"title\":\"Kari\",\"kind\":\"dm\"}");
            return _m.Conversations.Single(c => c.AccountId == "wa");
        }

        [Fact]
        public void AnOlderWhatsAppPluginIsAskedForNothingItCannotDo()
        {
            var kari = WhatsAppChat(newPlugin: false);
            _m.Select(kari);
            _m.SetFront(true);
            _m.Typed(true);
            Assert.False(_m.HasExtras(kari));
            Assert.Null(_m.Picture("wa", kari.Id));
            Assert.DoesNotContain(_sent, s => s.Cmd is "watch" or "mark_read" or "typing" or "groups" or "avatar");
        }

        [Fact]
        public void OthersSeeReadAndOnlineOnlyForAWhatsAppChatWithTheWindowInFront()
        {
            var kari = WhatsAppChat();
            Account("irc", "prpl-ircv3");
            Event("{\"event\":\"conversation\",\"account\":\"irc\",\"conversation\":\"c1\",\"title\":\"echo\",\"kind\":\"dm\"}");

            _m.Select(kari);
            _m.Typed(true);
            Assert.DoesNotContain(_sent, s => s.Cmd is "watch" or "mark_read" or "typing");

            _m.SetFront(true);
            _m.Typed(true);
            _m.Typed(true);   // said once, not at every key
            Assert.Equal(true, Field("watch", "on"));
            Assert.Single(_sent, s => s.Cmd == "mark_read");
            Assert.Single(_sent, s => s.Cmd == "typing");

            _sent.Clear();
            _m.SetFront(false);
            Assert.Equal(new[] { "typing", "watch" }, _sent.Select(s => s.Cmd));
            Assert.Equal(false, Field("watch", "on"));

            _sent.Clear();
            _m.SetFront(true);
            _m.Select(_m.Conversations.Single(c => c.AccountId == "irc"));
            _m.Typed(true);
            Assert.Equal(false, Field("watch", "on"));
            Assert.DoesNotContain(_sent, s => s.Cmd == "typing");
        }

        [Fact]
        public void FilesAndAReplyGoWithTheSendWhichStandsUntilTheEngineSaysHowItWent()
        {
            var kari = WhatsAppChat();
            Event("{\"event\":\"message\",\"account\":\"wa\",\"conversation\":\"4790000000@s.whatsapp.net\",\"id\":\"m1\",\"from\":\"4790000000@s.whatsapp.net\",\"text\":\"the drawing?\"}");
            _m.Select(kari);

            Assert.True(_m.SendText("here", new[] { "drawing.png" }, kari.Lines.Single()));
            var reply = (Dictionary<string, object>)Field("send", "reply_to");
            Assert.Equal(("m1", "4790000000@s.whatsapp.net", "the drawing?"), (reply["id"], reply["from"], reply["text"]));
            Assert.Equal(new[] { "drawing.png" }, (string[])Field("send", "files"));
            Assert.False(_m.SendText("too soon"));

            // The engine's own copy, quote line and all, takes the place of the line that stood for it
            Event("{\"event\":\"message\",\"account\":\"wa\",\"conversation\":\"4790000000@s.whatsapp.net\",\"id\":\"m2\",\"own\":true,\"text\":\"> Kari: the drawing?\\nhere\","
                + "\"reply_to\":{\"id\":\"m1\",\"from_name\":\"Kari\",\"text\":\"the drawing?\"}}");
            Event("{\"event\":\"sent\",\"account\":\"wa\",\"conversation\":\"4790000000@s.whatsapp.net\",\"ok\":true}");
            Assert.Equal(new[] { "the drawing?", "here" }, kari.Lines.Select(l => l.Text));
            Assert.Equal("Kari", kari.Lines.Last().ReplyTo.From);

            Assert.True(_m.SendText("", new[] { "birds.wav" }));
            Event("{\"event\":\"sent\",\"account\":\"wa\",\"conversation\":\"4790000000@s.whatsapp.net\",\"ok\":false}");
            Assert.True(kari.Lines.Last().Failed);
        }

        [Theory]
        // Engine after 0.1.2: a picture is named as the .jpg it went as, and a name may hold the list's own comma
        [InlineData("only a part was sent: a.jpg. Not sent: b, c.jpg, d.pdf. Reason: refused", "b, c.png|d.pdf", "refused")]
        [InlineData("only a part was sent: the text, a.jpg, b, c.jpg. Not sent: d.pdf. Reason: cannot send d.pdf: refused", "d.pdf", "cannot send d.pdf: refused")]
        [InlineData("only a part was sent: the text. Not sent: a.jpg, b, c.jpg, d.pdf. Reason: refused", "a.jpg|b, c.png|d.pdf", "refused")]
        // Engine 0.1.2 gives only a reason
        [InlineData("refused", "a.jpg|b, c.png|d.pdf", "refused")]
        public void AFailedLineKeepsOnlyTheFilesThatWereNotSentAndSaysWhy(string told, string left, string reason)
        {
            var kari = WhatsAppChat();
            _m.Select(kari);
            _m.SendText("here", new[] { "a.jpg", "b, c.png", "d.pdf" });
            Event(JsonSerializer.Serialize(new { @event = "sent", account = "wa", conversation = kari.Id, ok = false, text = told }));

            var line = Assert.Single(kari.Lines);
            Assert.True(line.Failed);
            Assert.Equal((left, reason), (string.Join("|", line.Attachments.Select(a => a.Name)), line.Reason));
            Assert.Equal(told.Contains("the text") ? "" : "here", line.Text);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]   // the engine may tell of the sent file after the failure
        public void WordsThatWentWithASentFileLeaveTheFailedLine(bool messageFirst)
        {
            var kari = WhatsAppChat();
            _m.Select(kari);
            _m.SendText("here", new[] { "a.jpg", "b.pdf" });
            var events = new[]
            {
                "{\"event\":\"message\",\"account\":\"wa\",\"conversation\":\"4790000000@s.whatsapp.net\",\"id\":\"m1\",\"own\":true,\"text\":\"here\",\"attachments\":[{\"id\":\"m1\",\"name\":\"a.jpg\"}]}",
                "{\"event\":\"sent\",\"account\":\"wa\",\"conversation\":\"4790000000@s.whatsapp.net\",\"ok\":false,\"text\":\"only a part was sent: a.jpg. Not sent: b.pdf. Reason: refused\"}"
            };
            foreach (var e in messageFirst ? events : events.Reverse()) Event(e);

            Assert.Equal(new[] { ("", "b.pdf", true), ("here", "a.jpg", false) },
                kari.Lines.OrderByDescending(l => l.Failed).Select(l => (l.Text, l.Attachments.Single().Name, l.Failed)));
        }

        [Fact]
        public void ReadShowsUnderTheNewestReadAndDeliveredUnderANewerUnreadOne()
        {
            var kari = WhatsAppChat();
            foreach (var id in new[] { "a", "b", "c" })
                Event("{\"event\":\"message\",\"account\":\"wa\",\"conversation\":\"4790000000@s.whatsapp.net\",\"id\":\"" + id + "\",\"own\":true,\"text\":\"" + id + "\"}");
            string Receipt(string state, string ids) =>
                "{\"event\":\"receipt\",\"account\":\"wa\",\"conversation\":\"4790000000@s.whatsapp.net\",\"ids\":" + ids + ",\"state\":\"" + state + "\",\"by\":\"x\"}";

            Event(Receipt("delivered", "[\"a\",\"b\",\"c\"]"));
            Event(Receipt("read", "[\"a\",\"b\"]"));
            Event(Receipt("delivered", "[\"b\"]"));   // late: read stays read

            Assert.Equal(new[] { ("c", SomeRoomModel.Receipt.Delivered), ("b", SomeRoomModel.Receipt.Read) },
                SomeRoomModel.Marks(kari).Select(m => (m.Line.Id, m.Receipt)));
        }

        [Theory]
        [InlineData("a.png", new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, false, SomeRoomModel.FileKind.Photo)]
        [InlineData("a.gif", new byte[] { 0x47, 0x49, 0x46, 0x38, 0x39, 0x61 }, true, SomeRoomModel.FileKind.Document)]
        [InlineData("a.m4a", new byte[] { 0, 0, 0, 0x18, 0x66, 0x74, 0x79, 0x70, 0x6D, 0x70, 0x34, 0x32 }, false, SomeRoomModel.FileKind.Audio)]
        [InlineData("a.mp4", new byte[] { 0, 0, 0, 0x18, 0x66, 0x74, 0x79, 0x70, 0x6D, 0x70, 0x34, 0x32 }, false, SomeRoomModel.FileKind.Video)]
        [InlineData("a.wav", new byte[] { 0x52, 0x49, 0x46, 0x46, 0, 0, 0, 0, 0x57, 0x41, 0x56, 0x45 }, false, SomeRoomModel.FileKind.Document)]
        public void AFileIsSaidToGoAsWhatTheEngineWillSendItAs(string name, byte[] head, bool moving, SomeRoomModel.FileKind kind) =>
            Assert.Equal(kind, SomeRoomModel.SendsAs(name, head, moving));

        private void Account(string id, string protocol)
        {
            Event("{\"event\":\"account_added\",\"account\":\"" + id + "\",\"protocol\":\"" + protocol + "\",\"name\":\"anna\"}");
            Event("{\"event\":\"account_state\",\"account\":\"" + id + "\",\"state\":2}");
        }

        [Fact]
        public void AChatOrMessageStaysInItsAccounts()
        {
            Account("work", "prpl-teams");
            Account("home", "prpl-discord");
            // The same chat id on both services: the account the engine names decides
            Event("{\"event\":\"conversation\",\"account\":\"work\",\"conversation\":\"anna\",\"title\":\"Anna at work\",\"kind\":\"dm\"}");
            Event("{\"event\":\"conversation\",\"account\":\"home\",\"conversation\":\"anna\",\"title\":\"Anna\",\"kind\":\"dm\"}");
            Event("{\"event\":\"message\",\"account\":\"home\",\"conversation\":\"anna\",\"from\":\"anna\",\"own\":false,\"text\":\"dinner?\"}");
            var work = _m.Conversations.Single(c => c.AccountId == "work");
            var home = _m.Conversations.Single(c => c.AccountId == "home");
            Assert.Empty(work.Lines);
            Assert.Equal((0, 1), (work.Unread, home.Unread));
        }

        [Fact]
        public void TheAddFormsSettingsComeFromTheProtocolAndGoBackWithTheAccount()
        {
            Event("{\"event\":\"protocols\",\"items\":[{\"id\":\"prpl-ircv3\",\"name\":\"IRC\",\"settings\":["
                + "{\"key\":\"server\",\"label\":\"Server\",\"type\":\"string\",\"default\":\"irc.libera.chat\",\"advanced\":false},"
                + "{\"key\":\"require-password\",\"label\":\"Require Password\",\"type\":\"bool\",\"default\":false,\"advanced\":false},"
                + "{\"key\":\"port\",\"label\":\"Port\",\"type\":\"int\",\"default\":6697,\"advanced\":true}]}]}");
            Assert.Equal(new[] { "server", "port" }, _m.SettingsFor("prpl-ircv3").Select(s => s.Key));
            Assert.Equal(("irc.libera.chat", 6697), ((string)_m.SettingsFor("prpl-ircv3")[0].Default, (int)_m.SettingsFor("prpl-ircv3")[1].Default));

            Assert.True(_m.AddAccount("prpl-ircv3", "anna", settings: new Dictionary<string, object> { ["port"] = 6667 }));
            Assert.Equal(6667, ((Dictionary<string, object>)Field("add_account", "settings"))["port"]);
        }

        [Fact]
        public void ALoginQuestionStaysUntilItIsAnsweredOrTheProtocolClosesIt()
        {
            string question = "{\"event\":\"prompt\",\"prompt\":\"1\",\"title\":\"Two-step sign-in\",\"fields\":[{\"key\":\"code\",\"label\":\"Code\",\"kind\":\"string\",\"required\":true,\"value\":\"\"}]}";
            Event(question);
            Event(question);   // the engine tells every connect, and again when the answer was not complete
            Assert.Equal("code", _m.Prompts.Single().Fields.Single().Key);

            Assert.True(_m.AnswerPrompt("1", new Dictionary<string, object> { ["code"] = "123456" }));
            Assert.Equal("123456", ((IReadOnlyDictionary<string, object>)Field("prompt_answer", "values"))["code"]);
            Assert.Empty(_m.Prompts);

            Event(question);
            Event("{\"event\":\"prompt_closed\",\"prompt\":\"1\"}");
            Assert.Empty(_m.Prompts);
        }

        [Fact]
        public void HistoryRowsAlreadyOnScreenAreKnownByTheirIdAndKeepTheirAttachments()
        {
            ConnectedDemoAccount();
            _m.SetHistory(GarrioHistoryState.OpenEncrypted);
            _m.OpenChat("acc1", "echo");
            Event("{\"event\":\"conversation\",\"account\":\"acc1\",\"conversation\":\"c1\",\"title\":\"echo\",\"kind\":\"dm\"}");
            string now = _t0.ToUniversalTime().ToString("o");
            Event("{\"event\":\"message\",\"account\":\"acc1\",\"conversation\":\"c1\",\"from\":\"echo\",\"own\":false,\"text\":\"live\",\"id\":\"m2\",\"time\":\"" + now + "\"}");

            // Older than the line on screen, and one that came later while no client was connected
            string later = _t0.AddMinutes(1).ToUniversalTime().ToString("o");
            string attachment = "[{\"\"name\"\":\"\"cat.png\"\",\"\"size\"\":1234,\"\"remote\"\":\"\"https://example.com/cat.png\"\"}]";
            string csv = "\"" + _t0.AddDays(-1).ToUniversalTime().ToString("o") + "\",\"echo\",0,\"a picture\",\"m1\",\"" + attachment + "\"\n"
                + "\"" + now + "\",\"echo\",0,\"live\",\"m2\",\"\"\n"
                + "\"" + later + "\",\"echo\",0,\"missed\",\"m3\",\"\"\n";
            _m.Handle("history", JsonSerializer.SerializeToElement(new { protocol = "prpl-demo", conversation = "c1", csv }));

            var lines = _m.Conversations.Single().Lines;
            Assert.Equal(new[] { "a picture", "live", "missed" }, lines.Select(l => l.Text));
            Assert.Equal(("cat.png", 1234L), (lines[0].Attachments.Single().Name, lines[0].Attachments.Single().Size));
        }

        [Theory]
        [InlineData("file:///C:/Temp/cat.png", true, false)]
        [InlineData("file://server/share/cat.png", false, false)]
        [InlineData("\\\\server\\share\\cat.png", false, false)]
        [InlineData("https://example.com/cat.png", false, true)]
        [InlineData("javascript:alert(1)", false, false)]
        [InlineData("ms-settings:", false, false)]
        public void AnAttachmentIsOnlyAFileOnThisPcOrAWebAddress(string uri, bool file, bool web)
        {
            Assert.Equal(file, SomeRoomModel.LocalFile(uri) != null);
            Assert.Equal(web, SomeRoomModel.WebLink(uri) != null);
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
