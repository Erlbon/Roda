// Roda addition (new file, 16 Dec 2026, cards 3231B and 3237A). Licensed under the Apache License 2.0.
// The status panel's alert for Garrio's history: "not being saved" (a key is needed) and "closed: wrong key". The words and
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
        private readonly Action<Action> _makeKey, _enterKey, _forgetKey;
        private GarrioHistoryState _state;

        /// <param name="client">May be null (tests): call <see cref="Apply"/> yourself.</param>
        /// <param name="makeKey">Each button's action gets what to call when its window is closed with nothing chosen.</param>
        public GarrioHistoryAlerts(AlertCenter center, GarrioClient client, Action<Action> makeKey, Action<Action> enterKey, Action<Action> forgetKey)
        {
            _center = center;
            _client = client;
            _makeKey = makeKey;
            _enterKey = enterKey;
            _forgetKey = forgetKey;
            if (_client != null) _client.HistoryStateChanged += OnHistoryState;
        }

        public void Dispose()
        {
            if (_client != null) _client.HistoryStateChanged -= OnHistoryState;
        }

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
            _state = state;
            _center.DismissKey(AlertKey);
            HistoryAlertText text = HistoryKeyRules.AlertFor(state);
            if (text == null) return;
            _center.Post(new Alert
            {
                Key = AlertKey,
                Source = "Garrio",
                Title = text.Title,
                Message = text.Message,
                Colour = text.Red ? AlertColour.Red : AlertColour.Yellow,
                ActionText = text.ActionText,
                Act = () => (text.Red ? _enterKey : _makeKey)(Restore),
                SecondText = text.SecondText,
                SecondAct = text.SecondForgets ? () => _forgetKey(Restore) : null,
            });
        }

        // A button ends its alert; when nothing came of its window, what the alert warned about is still so
        private void Restore() => Apply(_state);
    }
}
