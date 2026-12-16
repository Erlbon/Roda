using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Roda.Common;
using Roda.Common.Garrio;

namespace Roda
{
    // Roda addition (16 Dec 2026, cards 3230A-3239B): the "Chat history" page of Roda Settings. It shows what Roda holds for
    // Garrio's history key and opens the key windows (HistoryKeyWindow.cs). The rules and words are HistoryKeyRules. It works
    // without the engine: it only touches Windows' Credential Manager. The engine's own word on the key (open, wrong key)
    // joins the state line when something connects a GarrioClient (the SoMe room, not built). Desktop build only.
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
            Closed += (s, e) => GarrioSecrets.HistoryChanged -= rebuild;
#endif
        }

#if !RODAPE
        private void buildHistoryKey()
        {
            var secrets = new GarrioSecrets();
            HistoryChoice choice = secrets.Choice;
            pnlHistoryKey.Children.Clear();

            pnlHistoryKey.Children.Add(new TextBlock { Text = "History key", Style = GroupHeader });
            pnlHistoryKey.Children.Add(Note("Garrio, the chat engine, saves your chats as archives on this PC, locked with a key you make. Roda keeps the key on this PC in Windows' Credential Manager and gives it to Garrio each time Garrio starts."));

            HistoryStatus status = HistoryKeyRules.Describe(GarrioHistoryState.Unknown, choice);
            var plate = new StackPanel();
            plate.Children.Add(new TextBlock { Text = status.Title, FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.Wrap });
            plate.Children.Add(new TextBlock { Text = status.Text, TextWrapping = TextWrapping.Wrap });
            pnlHistoryKey.Children.Add(new Border
            {
                BorderBrush = LevelBrush(status.Level), BorderThickness = new Thickness(4, 1, 1, 1), Padding = new Thickness(10, 6, 10, 6),
                Margin = new Thickness(5, 4, 5, 8), MaxWidth = 560, HorizontalAlignment = HorizontalAlignment.Left, Child = plate,
            });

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

        private static Brush LevelBrush(HistoryLevel level) => level switch
        {
            HistoryLevel.Good => new SolidColorBrush(Color.FromRgb(0x2F, 0x6B, 0x3A)),
            HistoryLevel.Warning => new SolidColorBrush(Color.FromRgb(0x8A, 0x64, 0x10)),
            HistoryLevel.Bad => new SolidColorBrush(Color.FromRgb(0x9B, 0x2D, 0x2D)),
            _ => new SolidColorBrush(Color.FromRgb(0x3C, 0x5F, 0x86)),
        };

        /// <summary>3238A: one confirm window that says what happens; nothing is deleted from the disk.</summary>
        internal static void AskForgetHistoryKey(Window owner, GarrioSecrets secrets) =>
            RodaMessage.ShowOkCancel(owner,
                "Roda will forget the key. Your chats stay on this PC but will not open again unless you enter this key. Nothing is deleted.",
                "Forget the history key?", RodaMessageImage.Warning, "Forget key", "Cancel",
                result => { if (result == true) secrets.ForgetHistoryKey(); });
#endif
    }
}
