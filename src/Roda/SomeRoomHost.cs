// Roda addition (new file, 16 Dec 2026, cards 3240A-3247B). Licensed under the Apache License 2.0. Desktop build only.
// Owns the one Garrio client and the room's model for the whole run of Roda once SoMe has been opened (the client starts
// then, not with Roda), so unread messages count while the window is closed. The engine's events arrive on a background
// thread and are handed to the model on the UI thread, one at a time.

using System;
using System.Collections.Generic;
using System.Windows;
using Roda.ActionCentre;
using Roda.Common.Garrio;
using Roda.Common;

namespace Roda
{
    internal static class SomeRoomHost
    {
        private static GarrioClient _client;
        private static GarrioOptions _options;

        public static SomeRoomModel Model { get; } = new SomeRoomModel(Send);

        public static bool Started => _client != null;

        /// <summary>Where the engine's program is, installed or not.</summary>
        public static string EnginePath => (_options ??= GarrioOptions.Load()).ExePath;

        /// <summary>3247B/3B (the owner, 16 Dec 2026: "resource-light, not done by starting all services before they are needed"):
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

        private static GarrioHistoryAlerts _alerts;

        static SomeRoomHost() => Model.CallChanged += CallWindow.Changed;

        /// <summary>The strip's "History key..." button: the window that answers what is wrong (3232C, 3237A).</summary>
        public static void OpenHistoryKeyWindow() => ShowKeyWindow(
            Model.History == GarrioHistoryState.WrongKey ? HistoryKeyMode.Enter : HistoryKeyMode.Make);

        private static void ShowKeyWindow(HistoryKeyMode mode) => HistoryKeyWindow.ShowFor(null, mode, _options.Secrets);

        public static void Start()
        {
            if (_client != null) return;
            _options ??= GarrioOptions.Load();
            ReadAreas();
            var client = _client = new GarrioClient(_options);
            Model.SetEngine(client.State, client.Reason);
            client.StateChanged += state => OnUi(() => Model.SetEngine(state, client.Reason));
            client.HistoryStateChanged += state => OnUi(() => Model.SetHistory(state));
            client.EventReceived += (name, body) =>
            {
                var copy = body.Clone();
                OnUi(() => Model.Handle(name, copy));
            };
            var center = ActionCentreHost.Instance?.Center;
            client.SignInNotStored += name => OnUi(() => center?.Post(new Alert
            {
                Key = "garrio-sign-in",
                Source = "Garrio",
                Title = "A chat sign-in could not be saved",
                Message = string.Format(Roda.Common.Localization.AutoTranslate.Text("{0} works until Garrio or Roda restarts, and then has to sign in again. Roda tries to save it again when Spoke-Ego starts."), name),
                Colour = AlertColour.Yellow,
            }));
            client.LoginsChanged += logins => OnUi(() => ShowLogins(center, logins));
            if (center != null)
                _alerts = new GarrioHistoryAlerts(center, client, () => ShowKeyWindow(HistoryKeyMode.Make),
                    () => ShowKeyWindow(HistoryKeyMode.Enter), () => SettingsUI.AskForgetHistoryKey(null, _options.Secrets),
                    () => ShowKeyWindow(HistoryKeyMode.Show), () => _options.Secrets.KeyNotCopied);
            client.Start();
        }

        private static void ShowLogins(AlertCenter center, GarrioLogins logins)
        {
            const string key = "garrio-logins";
            center?.DismissKey(key);
            if (logins == GarrioLogins.Fine) return;
            bool lost = logins == GarrioLogins.NoKey;
            center?.Post(new Alert
            {
                Key = key,
                Source = "Garrio",
                Title = lost ? "WhatsApp, Messenger and Instagram cannot sign in" : "WhatsApp, Messenger and Instagram wait for Spoke-Ego",
                Message = lost ? "Their logins on this PC are locked, and Spoke-Ego does not have the right key. To use them here, sign in again."
                    : "Spoke-Ego keeps the key to their logins. They connect when it runs and gives Roda the key.",
                Colour = lost ? AlertColour.Red : AlertColour.Yellow,
                ActionText = lost ? "Sign in again..." : null,
                Act = lost ? AskLoginsAfresh : null,
                StaysUntilSolved = true,
            });
        }

        private static void AskLoginsAfresh() => RodaMessage.ShowOkCancel(
            Roda.Common.Localization.AutoTranslate.Text("Garrio starts with new logins and a new key. You link WhatsApp again with a code from your phone, and Messenger and Instagram sign in anew. Your saved chats are not touched. The locked files are put aside, not deleted."),
            "Sign in to WhatsApp, Messenger and Instagram again?", RodaMessageImage.Warning, "Sign in again", "Cancel",
            result =>
            {
                if (result == true && !_client.StartLoginsAfresh())
                    RodaMessage.Show(Roda.Common.Localization.AutoTranslate.Text("Spoke-Ego has to run to keep the new key. Start it and try again."), "Garrio", RodaMessageImage.Warning);
            });

        /// <summary>3253A: the question the Spoke Manager asks before it updates or removes Spoke-Garrio, or null when no
        /// engine runs (one cheap pipe check) or the part is another.</summary>
        public static string RunningQuestion(string partId)
        {
            if (partId != "garrio") return null;
            _options ??= GarrioOptions.Load();
            return System.IO.File.Exists(@"\\.\pipe\" + _options.PipeName)
                ? "Garrio is running. To change it, it has to stop. Your chats go offline until you open Garrio again. Stop it and continue?"
                : null;
        }

        /// <summary>3253A: ends the client and then the engine; nothing starts again until SoMe is opened.</summary>
        public static async System.Threading.Tasks.Task StopForChangeAsync()
        {
            var client = _client;
            _client = null;
            if (client != null)
            {
                _alerts?.Dispose();
                _alerts = null;
                await System.Threading.Tasks.Task.Run(client.Dispose);
                Model.SetEngine(GarrioState.Stopped, "Garrio is off");
            }
            _options ??= GarrioOptions.Load();
            await GarrioClient.QuitEngineAsync(_options, TimeSpan.FromSeconds(10));
        }

        private static string AreasFile => System.IO.Path.Combine(Roda.Places.RodaFolder.LocalData, "garrio-groups.json");

        private sealed class KeptAreas
        {
            public List<SomeRoomModel.Area> Groups { get; set; } = new List<SomeRoomModel.Area>();
            public List<string> SignedOff { get; set; } = new List<string>();
        }

        private static bool _areasRead;

        // Kept here and not by the window: an account may answer while the window is closed
        private static void ReadAreas()
        {
            if (_areasRead) return;
            _areasRead = true;
            try
            {
                if (System.IO.File.Exists(AreasFile)
                    && System.Text.Json.JsonSerializer.Deserialize<KeptAreas>(System.IO.File.ReadAllText(AreasFile)) is { } kept)
                    Model.ReadAreas(kept.Groups, kept.SignedOff);
            }
            catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
            {
                ManagedShell.Common.Logging.ShellLogger.Warning("Garrio: cannot read your groups: " + e.Message);
            }
            Model.AreasChanged += KeepAreas;
        }

        private static void KeepAreas()
        {
            try
            {
                Roda.Common.Helpers.AtomicFile.WriteAllText(AreasFile, System.Text.Json.JsonSerializer.Serialize(new KeptAreas { Groups = Model.Areas, SignedOff = new List<string>(Model.SignedOffByArea) }));
            }
            catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException)
            {
                RodaMessage.Show(e.Message, "Garrio", RodaMessageImage.Warning);
            }
        }

        private static bool Send(string cmd, (string Key, object Value)[] fields)
        {
            if (_client == null) return false;   // stopped so that the Spoke Manager can change it, with the window open
            // Passwords pass through the client, which keeps them in Credential Manager
            string Field(string key) => (string)Array.Find(fields, f => f.Key == key).Value;
            if (cmd == "add_account")
                return _client.AddAccount(Field("protocol"), Field("name"),
                    Array.Find(fields, f => f.Key == "settings").Value as IReadOnlyDictionary<string, object>, Field("secret"));
            if (cmd == "set_password" || cmd == "remove_account")
            {
                string id = Field("account");
                var account = Model.Accounts.Find(a => a.Id == id);
                if (cmd == "set_password") return _client.SetPassword(id, account.Protocol, account.Name, Field("password"));
                _client.ForgetAccountSecret(account.Protocol, account.Name);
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
