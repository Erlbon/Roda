// Roda addition (new file, 16 Dec 2026, cards 3231B and 3237A). Licensed under the Apache License 2.0.
// The status panel's alert for Garrio's history: "not being saved" (a key is needed), "closed: wrong key" and
// "closed: a saved file could not be read". The words and
// the rule are Roda.Common.Garrio.HistoryKeyRules.AlertFor; the buttons open the key windows (the callers pass what they do,
// the windows are in the Roda project). SomeRoomHost attaches it to its GarrioClient.
using System;
using System.Windows;
using Roda.Common.Garrio;

namespace Roda.ActionCentre
{
    public sealed class GarrioHistoryAlerts : IDisposable
    {
        public const string AlertKey = "garrio-history";

        private readonly AlertCenter _center;
        private readonly GarrioClient _client;
        private readonly Action _makeKey, _enterKey, _forgetKey, _showKey;
        private readonly Func<bool> _keyNotCopied;

        /// <param name="client">May be null (tests): call <see cref="Apply"/> yourself.</param>
        public GarrioHistoryAlerts(AlertCenter center, GarrioClient client, Action makeKey, Action enterKey, Action forgetKey, Action showKey, Func<bool> keyNotCopied)
        {
            _center = center;
            _client = client;
            _makeKey = makeKey;
            _enterKey = enterKey;
            _forgetKey = forgetKey;
            _showKey = showKey;
            _keyNotCopied = keyNotCopied;
            if (_client == null) return;
            _client.HistoryStateChanged += OnHistoryState;
            GarrioSecrets.HistoryChanged += OnHistoryChanged;
        }

        public void Dispose()
        {
            if (_client == null) return;
            _client.HistoryStateChanged -= OnHistoryState;
            GarrioSecrets.HistoryChanged -= OnHistoryChanged;
        }

        // A copied key changes no state, but ends its alert
        private void OnHistoryChanged(GarrioSecrets changed) => OnHistoryState(_client.HistoryState);

        // The client raises on a background thread; the alert centre and the buttons belong to the UI thread
        private void OnHistoryState(GarrioHistoryState state)
        {
            var dispatcher = System.Windows.Application.Current?.Dispatcher;
            if (dispatcher != null) dispatcher.BeginInvoke(new Action(() => Apply(state)));
            else Apply(state);
        }

        /// <summary>The state changed: the old alert goes, the new state's alert (if it has one) takes its place.</summary>
        public void Apply(GarrioHistoryState state)
        {
            _center.DismissKey(AlertKey);
            bool copy = state == GarrioHistoryState.OpenEncrypted && _keyNotCopied();
            HistoryAlertText text = copy ? HistoryKeyRules.CopyAlert() : HistoryKeyRules.AlertFor(state);
            if (text == null) return;
            _center.Post(new Alert
            {
                Key = AlertKey,
                Source = "Garrio",
                Title = text.Title,
                Message = text.Message,
                Colour = text.Red ? AlertColour.Red : AlertColour.Yellow,
                ActionText = text.ActionText,
                Act = text.ActionText == null ? null : copy ? _showKey : text.Red ? _enterKey : _makeKey,
                SecondText = text.SecondText,
                SecondAct = text.SecondForgets ? _forgetKey : null,
                StaysUntilSolved = true,
            });
        }
    }
}
