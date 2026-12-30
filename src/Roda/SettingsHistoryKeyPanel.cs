using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Roda.Common;
using Roda.Common.Garrio;
using Roda.Common.Localization;

namespace Roda
{
    // Roda addition (16 Dec 2026, cards 3230A-3239B): the "Chat history" page of Roda Settings. It shows what Roda holds for
    // Garrio's history key and opens the key windows (HistoryKeyWindow.cs). The rules and words are HistoryKeyRules. It works
    // without the engine: it only touches Spoke-Ego or Windows' Credential Manager. While SoMe is connected, the engine's own word on
    // the key (open, wrong key) is the state line. Desktop build only.
    public partial class SettingsUI
    {
        private void loadHistoryKey()
        {
#if RODAPE
            TabHistoryKey.Visibility = Visibility.Collapsed;
#else
            buildHistoryKey();
            System.Action<GarrioSecrets> rebuild = s => buildHistoryKey();
            GarrioSecrets.HistoryChanged += rebuild;
            var shown = SomeRoomHost.Model.History;
            System.Action engineSpoke = () =>
            {
                if (shown == SomeRoomHost.Model.History) return;   // the model also changes with every message
                shown = SomeRoomHost.Model.History;
                buildHistoryKey();
            };
            SomeRoomHost.Model.Changed += engineSpoke;
            Closed += (s, e) =>
            {
                GarrioSecrets.HistoryChanged -= rebuild;
                SomeRoomHost.Model.Changed -= engineSpoke;
            };
#endif
        }

#if !RODAPE
        private GarrioSecrets _historySecrets;

        private void buildHistoryKey()
        {
            GarrioSecrets secrets = _historySecrets ??= new GarrioSecrets();   // one per window: each ties itself to the process-wide store for good
            HistoryChoice choice = secrets.Choice;
            bool secondChance = choice == HistoryChoice.None && secrets.ForgottenKeyHeld;
            pnlHistoryKey.Children.Clear();

            pnlHistoryKey.Children.Add(new TextBlock { Text = "History key", Style = GroupHeader });
            pnlHistoryKey.Children.Add(Note(GarrioSecrets.DefaultStore is Roda.Common.Ego.EgoSecretStore ego && (ego.IsEgoConnected || ego.IsNotedAsHeld(GarrioSecrets.EgoHistoryKeyId))
                ? "Garrio, the chat engine, saves your chats as archives on this PC, locked with a key. Spoke-Ego keeps the key in its vault on this PC, and Roda gives it to Garrio each time Garrio starts."
                : "Garrio, the chat engine, saves your chats as archives on this PC, locked with a key. Roda keeps the key on this PC in Windows' Credential Manager and gives it to Garrio each time Garrio starts."));

            HistoryStatus status = HistoryKeyRules.Describe(SomeRoomHost.Model.History, choice, secondChance);
            var plate = new StackPanel();
            plate.Children.Add(new TextBlock { Text = status.Title, FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.Wrap });
            plate.Children.Add(new TextBlock { Text = status.Text, TextWrapping = TextWrapping.Wrap });
            var levelBox = new Border
            {
                BorderThickness = new Thickness(4, 1, 1, 1), Padding = new Thickness(10, 6, 10, 6),
                Margin = new Thickness(5, 4, 5, 8), MaxWidth = 560, HorizontalAlignment = HorizontalAlignment.Left, Child = plate,
            };
            levelBox.SetResourceReference(Border.BorderBrushProperty, LevelKey(status.Level));
            pnlHistoryKey.Children.Add(levelBox);

            var row = new WrapPanel();
            var make = SmallButton(secondChance ? "Open my chats again..." : "Make a key...", (s, e) => HistoryKeyWindow.ShowFor(this, HistoryKeyMode.Make, secrets));
            make.IsEnabled = choice != HistoryChoice.Key;
            var change = SmallButton("Change key...", (s, e) => HistoryKeyWindow.ShowFor(this, HistoryKeyMode.Change, secrets));
            change.IsEnabled = choice == HistoryChoice.Key;
            var forget = secondChance
                ? SmallButton("Delete the key for good...", (s, e) => AskDeleteForgottenKey(this, secrets))
                : SmallButton("Forget key...", (s, e) => AskForgetHistoryKey(this, secrets));
            forget.IsEnabled = secondChance || choice != HistoryChoice.None;
            row.Children.Add(make);
            row.Children.Add(change);
            if (choice == HistoryChoice.Key)
                row.Children.Add(SmallButton("Show the key...", (s, e) => HistoryKeyWindow.ShowFor(this, HistoryKeyMode.Show, secrets)));
            row.Children.Add(forget);
            pnlHistoryKey.Children.Add(row);

            pnlHistoryKey.Children.Add(Note("Garrio cannot open an archive without its key. Write the key down: once neither you nor this PC has it, nobody can get the chats back. Forgetting the key deletes no archives; they stay on this PC.", 5));
            pnlHistoryKey.Children.Add(Note("This key does not cover the logins of WhatsApp, Messenger and Instagram. They have a key of their own in Spoke-Ego.", 5));
        }

        private static string LevelKey(HistoryLevel level) => level switch
        {
            HistoryLevel.Good => "SettingsGood",
            HistoryLevel.Warning => "SettingsWarning",
            HistoryLevel.Bad => "SettingsBad",
            _ => "SettingsLink",
        };

        /// <summary>3238A: one confirm window that says what happens; nothing is deleted from the disk. Where Spoke-Ego can keep
        /// the key behind Windows Hello there is a second chance; a key that does not open the chats is not worth one.</summary>
        internal static void AskForgetHistoryKey(Window owner, GarrioSecrets secrets)
        {
            if (secrets.Choice != HistoryChoice.Key || SomeRoomHost.Model.History == GarrioHistoryState.WrongKey || !secrets.CanKeepForgottenKey)
            {
                AskForgetForGood(owner, secrets);
                return;
            }
            RodaMessage.ShowOkCancel(owner,
                AutoTranslate.Text("Your saved chats close now. Spoke-Ego keeps the key and gives it back only after Windows Hello, so you can open them again. Nothing is deleted."),
                "Forget the history key?", RodaMessageImage.Information, "Forget key", "Cancel",
                result => { if (result == true && !secrets.ForgetHistoryKeyForNow()) AskForgetForGood(owner, secrets); });
        }

        private static void AskDeleteForgottenKey(Window owner, GarrioSecrets secrets) =>
            RodaMessage.ShowOkCancel(owner,
                AutoTranslate.Text("Nobody can open your older chats after this, not even Roda, unless you have written the key down. The chats stay on this PC, locked."),
                "Delete the key for good?", RodaMessageImage.Warning, "Delete the key", "Cancel",
                result => { if (result == true) secrets.DeleteForgottenKey(); });

        private static void AskForgetForGood(Window owner, GarrioSecrets secrets) =>
            RodaMessage.ShowOkCancel(owner,
                AutoTranslate.Text(secrets.KeyChangeWaits
                    ? "Roda will forget the key, and the key from before your last change as well: Garrio has not finished moving the saved chats to the new key, so they are still locked with the OLD one. Write the key from before the change down if you want to open them again. Nothing is deleted."
                    : "Roda will forget the key for good. Your chats stay on this PC but will not open again unless you enter this key. No chats are deleted."),
                "Forget the history key?", RodaMessageImage.Warning, "Forget key", "Cancel",
                result => { if (result == true) secrets.ForgetHistoryKey(); });
#endif
    }
}
