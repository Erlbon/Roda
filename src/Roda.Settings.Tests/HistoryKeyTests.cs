// Roda addition (16 Dec 2026, cards 3230A-3239B): the rules and the words of Garrio's history key screens, and the
// changes the screens make to Credential Manager. Credentials use a prefix of their own per test and are deleted afterwards.
using System;
using System.Linq;
using Roda.Common.Garrio;
using Xunit;

namespace Roda.Settings.Tests
{
    public class HistoryKeyRulesTests
    {
        [Theory]
        [InlineData("", "", "Type a key.")]
        [InlineData("short", "short", "Too short. Use at least 10 characters. A few words in a row make a good, easy key.")]
        [InlineData("123456789", "123456789", "Too short. Use at least 10 characters. A few words in a row make a good, easy key.")]
        [InlineData("1234567890", "1234567890", null)]
        [InlineData("long enough key", "long enough kez", "The two keys are not the same.")]
        public void ATypedKeyHasToBeLongEnoughAndTypedTwice(string key, string again, string expected) =>
            Assert.Equal(expected, HistoryKeyRules.Problem(key, again));

        [Fact]
        public void AKeyCredentialManagerCannotStoreIsAProblem_notAnExceptionAtMakeKey()
        {
            string longest = new string('k', 1280), tooLong = new string('k', 1281);
            Assert.Null(HistoryKeyRules.Problem(longest, longest));
            Assert.Equal("Too long. Use at most 1280 characters.", HistoryKeyRules.Problem(tooLong, tooLong));
        }

        [Fact]
        public void ALongKeyTypedTwiceIsAccepted_withNoRuleAboutCapitalsOrSymbols() =>
            Assert.Null(HistoryKeyRules.Problem("correct horse battery", "correct horse battery"));

        [Fact]
        public void TheStrengthHintNeverBlocksAndSaysNothingAboutAKeyTooShortToJudge()
        {
            Assert.Null(HistoryKeyRules.Strength("short"));
            Assert.Equal("Long enough. Longer is stronger.", HistoryKeyRules.Strength("0123456789"));
            Assert.Equal("Strong.", HistoryKeyRules.Strength("0123456789abcdef"));
        }

        [Fact]
        public void AMadeKeyIsLongRandomAndPassesTheRules()
        {
            string a = HistoryKeyRules.GenerateKey(), b = HistoryKeyRules.GenerateKey();
            Assert.NotEqual(a, b);
            Assert.Equal(32, a.Replace("-", "").Length);
            Assert.All(a.Replace("-", ""), c => Assert.False("01IO".Contains(c)));
            Assert.Null(HistoryKeyRules.Problem(a, a));
        }

        [Fact]
        public void TheStateLineUsesTheEnginesWordWhenItHasOne()
        {
            Assert.Equal("History closed: wrong key", HistoryKeyRules.Describe(GarrioHistoryState.WrongKey, HistoryChoice.Key).Title);
            Assert.Equal(HistoryLevel.Bad, HistoryKeyRules.Describe(GarrioHistoryState.WrongKey, HistoryChoice.Key).Level);
            Assert.Equal("History open, encrypted", HistoryKeyRules.Describe(GarrioHistoryState.OpenEncrypted, HistoryChoice.Key).Title);
            Assert.Equal("History open, unencrypted", HistoryKeyRules.Describe(GarrioHistoryState.OpenPlain, HistoryChoice.Plain).Title);
            Assert.Equal("No history key yet", HistoryKeyRules.Describe(GarrioHistoryState.KeyNeeded, HistoryChoice.None).Title);
        }

        [Fact]
        public void WithNoEngineTheStateLineSaysWhatRodaHoldsAndNeverClaimsHistoryIsOpen()
        {
            Assert.Equal("No history key yet", HistoryKeyRules.Describe(GarrioHistoryState.Unknown, HistoryChoice.None).Title);
            var key = HistoryKeyRules.Describe(GarrioHistoryState.Unknown, HistoryChoice.Key);
            Assert.Equal("History key set", key.Title);
            Assert.Contains("not running", key.Text);
            var plain = HistoryKeyRules.Describe(GarrioHistoryState.Unknown, HistoryChoice.Plain);
            Assert.Equal(HistoryLevel.Warning, plain.Level);
            Assert.Contains("can read them", plain.Text);
        }

        [Fact]
        public void OnlyAKeyNeededAKeyNotHandedOutAndAWrongKeyRaiseAnAlert_andTheWrongKeyOneIsRed()
        {
            Assert.False(HistoryKeyRules.AlertFor(GarrioHistoryState.KeyNeeded).Red);
            var refused = HistoryKeyRules.AlertFor(GarrioHistoryState.KeyRefused);
            Assert.False(refused.Red);
            Assert.Equal(HistoryKeyRules.Describe(GarrioHistoryState.KeyRefused, HistoryChoice.Key).Title, refused.Title);
            var wrong = HistoryKeyRules.AlertFor(GarrioHistoryState.WrongKey);
            Assert.True(wrong.Red);
            Assert.True(wrong.SecondForgets);
            Assert.Null(HistoryKeyRules.AlertFor(GarrioHistoryState.OpenEncrypted));
            Assert.Null(HistoryKeyRules.AlertFor(GarrioHistoryState.OpenPlain));
            Assert.Null(HistoryKeyRules.AlertFor(GarrioHistoryState.Unknown));
        }
    }

    [Collection("Garrio secrets")]
    public class GarrioSecretsHistoryTests : IDisposable
    {
        private readonly GarrioSecrets _secrets = new GarrioSecrets("Roda/Garrio/test-" + Guid.NewGuid().ToString("N"));

        public void Dispose() => _secrets.ForgetHistoryKey();

        [Fact]
        public void TheChoiceIsWhatCredentialManagerHolds()
        {
            Assert.Equal(HistoryChoice.None, _secrets.Choice);
            _secrets.SetHistoryKey("first key for the test");
            Assert.Equal(HistoryChoice.Key, _secrets.Choice);
            _secrets.ConfirmPlainHistory();
            Assert.Equal(HistoryChoice.Plain, _secrets.Choice);
            _secrets.ForgetHistoryKey();
            Assert.Equal(HistoryChoice.None, _secrets.Choice);
        }

        [Fact]
        public void ChangingTheKeyNeedsTheOldOne_andAWrongOldKeyChangesNothing()
        {
            _secrets.SetHistoryKey("the old key, typed right");
            Assert.False(_secrets.ChangeHistoryKey("not the old key", "a brand new key"));
            Assert.Equal("the old key, typed right", _secrets.HistoryKey);
            Assert.True(_secrets.ChangeHistoryKey("the old key, typed right", "a brand new key"));
            Assert.Equal("a brand new key", _secrets.HistoryKey);
        }

        [Fact]
        public void AChangeKeepsTheOldKeyUntilTheChatsAreMoved_andWaitsForTheOneBeforeIt()
        {
            _secrets.SetHistoryKey("the first key");
            Assert.Null(_secrets.OldHistoryKey);
            Assert.True(_secrets.ChangeHistoryKey("the first key", "the second key"));
            Assert.Equal("the first key", _secrets.OldHistoryKey);
            Assert.False(_secrets.ChangeHistoryKey("the second key", "the third key"));
            Assert.Equal("the second key", _secrets.HistoryKey);

            _secrets.ForgetOldHistoryKey();
            Assert.True(_secrets.ChangeHistoryKey("the second key", "the third key"));
            _secrets.ForgetHistoryKey();
            Assert.Null(_secrets.OldHistoryKey);
        }

        [Fact]
        public void ThereIsNoKeyToChangeAfterForgettingOrChoosingABlank()
        {
            Assert.False(_secrets.ChangeHistoryKey("", "a brand new key"));
            _secrets.ConfirmPlainHistory();
            Assert.False(_secrets.ChangeHistoryKey("", "a brand new key"));
            Assert.Null(_secrets.HistoryKey);
        }

        [Fact]
        public void MakingAKeyAfterAChosenBlankEndsTheBlank()
        {
            _secrets.ConfirmPlainHistory();
            _secrets.SetHistoryKey("now with a real key");
            Assert.False(_secrets.HistoryPlainConfirmed);
        }

        [Fact]
        public void EveryChangeToTheKeyIsAnnouncedForTheRoomToOpenHistoryAgain()
        {
            int raised = 0;
            Action<GarrioSecrets> count = s => { if (s == _secrets) raised++; };
            GarrioSecrets.HistoryChanged += count;
            try
            {
                _secrets.SetHistoryKey("a key for counting");
                _secrets.ConfirmPlainHistory();
                _secrets.ForgetHistoryKey();
                _secrets.ChangeHistoryKey("x", "y");
            }
            finally { GarrioSecrets.HistoryChanged -= count; }
            Assert.Equal(3, raised);
        }
    }
}
