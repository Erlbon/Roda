// Roda addition (new file, 16 Dec 2026, cards 3240A-3247B). Licensed under the Apache License 2.0. Desktop build only.
// Owns the one Garrio client and the room's model for the whole run of Roda once SoMe has been opened (the client starts
// then, not with Roda), so unread messages count while the window is closed. The engine's events arrive on a background
// thread and are handed to the model on the UI thread, one at a time.

using System;
using System.Windows;
using Roda.Common.Garrio;

namespace Roda
{
    internal static class SomeRoomHost
    {
        private static GarrioClient _client;
        private static GarrioOptions _options;

        public static SomeRoomModel Model { get; } = new SomeRoomModel(Send);

        public static bool Started => _client != null;

        /// <summary>3247B/3B (Erlend, 16 Dec 2026: "resource-light, not done by starting all services before they are needed"):
        /// nothing connects until SoMe is first opened. Until then the menu line only asks, with two cheap file checks,
        /// whether there is an engine to start (its program) or one already running (its pipe).</summary>
        public static bool EngineThere
        {
            get
            {
                _options ??= GarrioOptions.Load();
                return (_options.ExePath != null && System.IO.File.Exists(_options.ExePath))
                    || System.IO.File.Exists(@"\\.\pipe\" + _options.PipeName);
            }
        }

        /// <summary>PLACE FOR THE HISTORY KEY SCREENS (create, change, blank key, forget), another thread's page (cards 3230-3239).
        /// While this is null the strip over the messages shows no button. The screens call GarrioClient.OpenHistory() when done.</summary>
        public static Action OpenHistoryKeyScreens;

        public static void Start()
        {
            if (_client != null) return;
            _options ??= GarrioOptions.Load();
            _client = new GarrioClient(_options);
            Model.SetEngine(_client.State, _client.Reason);
            _client.StateChanged += state => OnUi(() => Model.SetEngine(state, _client.Reason));
            _client.HistoryStateChanged += state => OnUi(() => Model.SetHistory(state));
            _client.EventReceived += (name, body) =>
            {
                var copy = body.Clone();
                OnUi(() => Model.Handle(name, copy));
            };
            _client.Start();
        }

        /// <summary>"Stop Garrio" (3110B): the engine ends; Roda looks for it again by itself.</summary>
        public static void StopEngine() => _client?.Send("quit");

        private static bool Send(string cmd, (string Key, object Value)[] fields)
        {
            if (cmd == "add_account")
            {
                // GarrioClient.AddAccount adds the account's stored secret (Credential Manager) to the command
                string protocol = null, name = null;
                foreach (var f in fields)
                {
                    if (f.Key == "protocol") protocol = (string)f.Value;
                    else if (f.Key == "name") name = (string)f.Value;
                }
                return _client.AddAccount(protocol, name);
            }
            return _client.Send(cmd, fields);
        }

        private static void OnUi(Action action)
        {
            var dispatcher = System.Windows.Application.Current?.Dispatcher;
            if (dispatcher == null) return;
            dispatcher.BeginInvoke(action);
        }
    }
}
