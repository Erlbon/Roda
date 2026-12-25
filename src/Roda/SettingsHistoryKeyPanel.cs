using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Roda.Common;
using Roda.Common.Garrio;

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
            pnlHistoryKey.Children.Clear();

            pnlHistoryKey.Children.Add(new TextBlock { Text = "History key", Style = GroupHeader });
            pnlHistoryKey.Children.Add(Note(GarrioSecrets.DefaultStore is Roda.Common.Ego.EgoSecretStore ego && (ego.IsEgoConnected || ego.IsNotedAsHeld(GarrioSecrets.EgoHistoryKeyId))
                ? "Garrio, the chat engine, saves your chats as archives on this PC, locked with a key you make. Spoke-Ego keeps the key in its vault on this PC, and Roda gives it to Garrio each time Garrio starts."
                : "Garrio, the chat engine, saves your chats as archives on this PC, locked with a key you make. Roda keeps the key on this PC in Windows' Credential Manager and gives it to Garrio each time Garrio starts."));

            HistoryStatus status = HistoryKeyRules.Describe(SomeRoomHost.Model.History, choice);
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

            var row = new StackPanel { Orientation = Orientation.Horizontal };
            var make = SmallButton("Make a key...", (s, e) => HistoryKeyWindow.ShowFor(this, HistoryKeyMode.Make, secrets));
            make.IsEnabled = choice != HistoryChoice.Key;
            var change = SmallButton("Change key...", (s, e) => HistoryKeyWindow.ShowFor(this, HistoryKeyMode.Change, secrets));
            change.IsEnabled = choice == HistoryChoice.Key;
            var forget = SmallButton("Forget key...", (s, e) => AskForgetHistoryKey(this, secrets));
            forget.IsEnabled = choice != HistoryChoice.None;
            row.Children.Add(make);
            row.Children.Add(change);
            row.Children.Add(forget);
            pnlHistoryKey.Children.Add(row);

            pnlHistoryKey.Children.Add(Note("A lost key cannot be recovered: Roda keeps no second copy, and Garrio cannot open an archive without it. Forgetting the key deletes nothing; the archives stay on this PC.", 5));
            pnlHistoryKey.Children.Add(Note("The key does not cover WhatsApp's own login file, which Garrio keeps unencrypted.", 5));
        }

        private static string LevelKey(HistoryLevel level) => level switch
        {
            HistoryLevel.Good => "SettingsGood",
            HistoryLevel.Warning => "SettingsWarning",
            HistoryLevel.Bad => "SettingsBad",
            _ => "SettingsLink",
        };

        /// <summary>3238A: one confirm window that says what happens; nothing is deleted from the disk.</summary>
        internal static void AskForgetHistoryKey(Window owner, GarrioSecrets secrets) =>
            RodaMessage.ShowOkCancel(owner,
                secrets.KeyChangeWaits
                    ? "Roda will forget the key, and the key from before your last change as well: Garrio has not finished moving the saved chats to the new key, so they are still locked with the OLD one. Write the key from before the change down if you want to open them again. Nothing is deleted."
                    : "Roda will forget the key. Your chats stay on this PC but will not open again unless you enter this key. Nothing is deleted.",
                "Forget the history key?", RodaMessageImage.Warning, "Forget key", "Cancel",
                result => { if (result == true) secrets.ForgetHistoryKey(); });
#endif
    }
}
