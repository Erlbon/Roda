// Roda addition (new file, 16 Dec 2026, cards 3230A-3239B). Licensed under the Apache License 2.0. Desktop build only.
// The small windows of Garrio's history key: make it (3232C, 3233B, 3234B), change it (3235A), keep history unencrypted
// (3236A) and type the right key again (3237A). Built in code, in the frame of Roda's own windows. The rules and the words
// are in Roda.Common.Garrio.HistoryKeyRules; the keys go to Windows' Credential Manager through GarrioSecrets.
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Roda.Common;
using Roda.Common.Garrio;
using Roda.Common.Localization;

namespace Roda
{
    public enum HistoryKeyMode { Make, Change, Enter, Blank, Show }

    public sealed class HistoryKeyWindow : Window
    {
        private const string LostKeyNotice = "If you lose this key, your saved chats cannot be read again. Nobody can get them back, not even Roda. " +
            "Roda keeps the key only on this PC. Write it down or keep it in a password manager. " +
            "This key does not cover the logins of WhatsApp, Messenger and Instagram. They have a key of their own in Spoke-Ego.";

        private readonly GarrioSecrets _secrets;
        private readonly HistoryKeyMode _mode;
        private readonly StackPanel _stack = new StackPanel();
        private readonly TextBlock _problem = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 4) };
        private readonly CheckBox _tick = new CheckBox { Margin = new Thickness(0, 8, 0, 8) };
        private readonly Button _go;
        private KeyField _old, _key, _again;
        private Button _copy;

        public static void ShowFor(Window owner, HistoryKeyMode mode, GarrioSecrets secrets)
        {
            if (mode == HistoryKeyMode.Make && secrets.ForgottenKeyHeld)
            {
                AskSecondChance(owner, secrets);
                return;
            }
            string shown = null;
            if (mode == HistoryKeyMode.Show)
            {
                shown = secrets.CanKeepForgottenKey ? secrets.HistoryKeyAfterWindowsHello() : secrets.HistoryKey;
                if (shown == null)
                {
                    RodaMessage.Show(AutoTranslate.Text("Roda did not get the key: Windows Hello did not pass, or Spoke-Ego did not hand it out. You can try again."),
                        "Your history key", RodaMessageImage.Information);
                    return;
                }
            }
            Open(owner, mode, secrets, shown);
        }

        private static void Open(Window owner, HistoryKeyMode mode, GarrioSecrets secrets, string shown = null)
        {
            // The alert that opens it stays, so its button can be pressed again: two windows could each set a key
            if (System.Windows.Application.Current.Windows.OfType<HistoryKeyWindow>().FirstOrDefault(o => o._mode == mode) is HistoryKeyWindow open)
            {
                open.Activate();
                return;
            }
            var w = new HistoryKeyWindow(mode, secrets);
            if (shown != null) w._key.Value = shown;
            if (owner != null && owner.IsVisible)
            {
                w.Owner = owner;
                w.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            }
            else w.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            w.Show();
            w.Activate();
        }

        // Before a new key is made: the forgotten one still opens the older chats
        private static void AskSecondChance(Window owner, GarrioSecrets secrets) => RodaMessage.ShowChoice(
            AutoTranslate.Text("You forgot the key to your saved chats, but Spoke-Ego still has it. Windows Hello opens them again. If you make a new key instead, the old one is deleted, and nobody can open the older chats."),
            "Open your saved chats again?", RodaMessageImage.Default, "Open my chats again", "Make a new key...",
            result =>
            {
                if (result == true && !secrets.ReopenWithForgottenKey())
                    RodaMessage.Show(AutoTranslate.Text("Your chats are still closed. Windows Hello did not pass, or Spoke-Ego is not running. You can try again."),
                        "Open your saved chats again?", RodaMessageImage.Information);
                else if (result == false) Open(owner, HistoryKeyMode.Make, secrets);
            });

        private HistoryKeyWindow(HistoryKeyMode mode, GarrioSecrets secrets)
        {
            _mode = mode;
            _secrets = secrets;
            ButtonLook.Use(this);
            Width = 480;
            SizeToContent = SizeToContent.Height;
            AllowsTransparency = true;
            WindowStyle = WindowStyle.None;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            UseLayoutRounding = true;
            PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape) { e.Handled = true; Close(); } };

            var grid = new Grid();
            grid.Children.Add(new DecoBorder { Style = (Style)System.Windows.Application.Current.FindResource("RodaWindowStyle") });
            var frame = new Border { Style = (Style)System.Windows.Application.Current.FindResource("RodaWindowContainer"), Padding = new Thickness(22, 16, 22, 16), Background = Brushes.Transparent, Child = _stack };
            frame.MouseLeftButtonDown += (s, e) => { if (e.ButtonState == MouseButtonState.Pressed && e.OriginalSource is Border) { try { DragMove(); } catch (InvalidOperationException) { } } };
            grid.Children.Add(frame);
            Content = grid;

            _go = Btn("", Go);
            _go.IsEnabled = false;
            Build();
            Refresh();
        }

        private static Button Btn(string text, Action click)
        {
            var b = new Button { Content = text, Margin = new Thickness(0, 0, 6, 0), Padding = new Thickness(10, 3, 10, 3) };
            if (System.Windows.Application.Current.TryFindResource("RodaButtonStyle") is Style style) b.Style = style;
            b.Click += (s, e) => click();
            return b;
        }

        private static TextBlock Text(string text, double bottom = 6) => new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, bottom) };

        private Border Warning(string bold, string text)
        {
            var inner = new StackPanel();
            if (bold != null) inner.Children.Add(new TextBlock { Text = bold, FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.Wrap });
            inner.Children.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap });
            var box = new Border { BorderThickness = new Thickness(1, 1, 1, 1), Padding = new Thickness(10, 6, 10, 6), Margin = new Thickness(0, 6, 0, 6), Child = inner };
            box.SetResourceReference(Border.BorderBrushProperty, "SettingsWarning");
            box.SetResourceReference(Border.BackgroundProperty, "SettingsWarningTint");
            return box;
        }

        private KeyField Field(string label)
        {
            _stack.Children.Add(new TextBlock { Text = label, Margin = new Thickness(0, 4, 0, 2) });
            var f = new KeyField();
            f.Changed += Refresh;
            _stack.Children.Add(f);
            return f;
        }

        private void Build()
        {
            string title = _mode switch
            {
                HistoryKeyMode.Make => "Make a history key",
                HistoryKeyMode.Change => "Change the history key",
                HistoryKeyMode.Enter => "Enter the history key",
                HistoryKeyMode.Show => "Your history key",
                _ => "Keep history unencrypted?",
            };
            Title = title;
            _stack.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.Bold, FontSize = RodaFonts.MediumTitleSize, Margin = new Thickness(0, 0, 0, 8) });

            if (_mode == HistoryKeyMode.Blank)
            {
                _stack.Children.Add(Warning("Anyone who can open your files can read your chats.",
                    "Without a key the archives on this PC are plain zip files of text. Backups and cloud sync of this folder carry them too. You can make a key later."));
                _tick.Content = new TextBlock { Text = "Keep my chat history unencrypted.", TextWrapping = TextWrapping.Wrap };
                _go.Content = "Keep unencrypted";
            }
            else if (_mode == HistoryKeyMode.Enter)
            {
                _stack.Children.Add(Text("The key Roda holds does not open your archives. Type the right one. It replaces the one Roda holds."));
                _key = Field("Key");
                _go.Content = "Use this key";
            }
            else if (_mode == HistoryKeyMode.Show)
            {
                _stack.Children.Add(Text("This key opens your saved chats. Keep a copy outside this PC, for example on paper or in a password manager."));
                _key = Field("Key");
                _key.ShowOnly();
                _copy = Btn("Copy the key", CopyKey);
                _copy.HorizontalAlignment = HorizontalAlignment.Left;
                _copy.Margin = new Thickness(0, 6, 0, 0);
                _stack.Children.Add(_copy);
                _stack.Children.Add(_problem);
                _tick.Content = new TextBlock { Text = "I have a copy of the key outside this PC.", TextWrapping = TextWrapping.Wrap };
                _go.Content = "Done";
            }
            else
            {
                if (_mode == HistoryKeyMode.Change) _old = Field("Old key");
                _key = Field(_mode == HistoryKeyMode.Change ? "New key" : "Key");
                _again = Field("Again");
                var show = new CheckBox { Content = "Show", Margin = new Thickness(0, 4, 0, 4) };
                RoutedEventHandler showChanged = (s, e) => { _key.Reveal = _again.Reveal = show.IsChecked == true; if (_old != null) _old.Reveal = show.IsChecked == true; };
                show.Checked += showChanged;   // not Click: a screen reader's toggle raises none
                show.Unchecked += showChanged;
                _stack.Children.Add(show);
                _stack.Children.Add(_problem);

                var row = new WrapPanel();
                var make = new TextBlock { Margin = new Thickness(0, 0, 14, 0) };
                var makeLink = new Hyperlink(new Run(Roda.Common.Localization.AutoTranslate.Text("Make one for me")));
                makeLink.Click += (s, e) => MakeOne(show);
                make.Inlines.Add(makeLink);
                row.Children.Add(make);
                if (_mode == HistoryKeyMode.Make)
                {
                    var blank = new TextBlock();
                    var blankLink = new Hyperlink(new Run(Roda.Common.Localization.AutoTranslate.Text("Keep my history unencrypted instead...")));
                    blankLink.Click += (s, e) => { var owner = Owner; Close(); ShowFor(owner, HistoryKeyMode.Blank, _secrets); };
                    blank.Inlines.Add(blankLink);
                    row.Children.Add(blank);
                }
                else if (_secrets.CanKeepForgottenKey)   // the same needs: Spoke-Ego, and a PC with Windows Hello
                {
                    var lost = new TextBlock();
                    var lostLink = new Hyperlink(new Run(AutoTranslate.Text("I do not remember the old key")));
                    lostLink.Click += (s, e) => ShowOldKey(show);
                    lost.Inlines.Add(lostLink);
                    row.Children.Add(lost);
                }
                _stack.Children.Add(row);
                _copy = Btn("Copy the key", CopyKey);
                _copy.Visibility = Visibility.Collapsed;
                _copy.HorizontalAlignment = HorizontalAlignment.Left;
                _copy.Margin = new Thickness(0, 6, 0, 0);
                _stack.Children.Add(_copy);

                bool change = _mode == HistoryKeyMode.Change;
                _stack.Children.Add(Warning(change ? "Garrio moves your saved chats to the new key." : null, LostKeyNotice));
                _tick.Content = new TextBlock { Text = "I understand that a lost key means unreadable history.", TextWrapping = TextWrapping.Wrap };
                _go.Content = change ? "Change key" : "Make key";
            }

            if (_mode == HistoryKeyMode.Blank || _mode == HistoryKeyMode.Make || _mode == HistoryKeyMode.Change || _mode == HistoryKeyMode.Show)
            {
                _tick.Checked += (s, e) => Refresh();
                _tick.Unchecked += (s, e) => Refresh();
                _stack.Children.Add(_tick);
            }
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
            buttons.Children.Add(_go);
            buttons.Children.Add(Btn("Cancel", Close));
            _stack.Children.Add(buttons);
        }

        private void MakeOne(CheckBox show)
        {
            string key = HistoryKeyRules.GenerateKey();
            _key.Value = key;
            _again.Value = key;
            show.IsChecked = true;
            _key.Reveal = _again.Reveal = true;
            if (_old != null) _old.Reveal = true;
            _copy.Visibility = Visibility.Visible;
            _problem.Text = "Roda made this key. Copy it and keep it somewhere safe: it is shown only now.";
        }

        private void ShowOldKey(CheckBox show)
        {
            string key = _secrets.HistoryKeyAfterWindowsHello();
            if (key == null)
            {
                _problem.Text = "Windows Hello did not pass, so Roda does not show the key.";
                return;
            }
            _old.Value = key;
            show.IsChecked = true;
        }

        private void CopyKey()
        {
            if (!ClipboardWrite.TrySetSecret(_key.Value, TimeSpan.FromSeconds(60)))
                _problem.Text = "Windows would not let Roda use the clipboard. Select the key and copy it by hand.";
        }

        private void Refresh()
        {
            if (_go == null) return;
            switch (_mode)
            {
                case HistoryKeyMode.Blank:
                case HistoryKeyMode.Show:
                    _go.IsEnabled = _tick.IsChecked == true;
                    break;
                case HistoryKeyMode.Enter:
                    _go.IsEnabled = !string.IsNullOrEmpty(_key.Value);
                    break;
                default:
                    string problem = HistoryKeyRules.Problem(_key.Value, _again.Value);
                    if (_key.Value.Length == 0) _problem.Text = "";
                    else _problem.Text = problem ?? HistoryKeyRules.Strength(_key.Value) ?? "";
                    _problem.SetResourceReference(TextBlock.ForegroundProperty, problem != null && _key.Value.Length > 0 ? "SettingsBad" : "SettingsMutedText");
                    _go.IsEnabled = problem == null && _tick.IsChecked == true && (_mode != HistoryKeyMode.Change || !string.IsNullOrEmpty(_old.Value));
                    break;
            }
        }

        private void Go()
        {
            // Saving may wait for Ego while the window keeps working: one press is enough
            _go.IsEnabled = false;
            // The window may have been opened before Ego was there with the real key
            if ((_mode == HistoryKeyMode.Make || _mode == HistoryKeyMode.Blank) && _secrets.HistoryKeyHeld)
            {
                _problem.Text = "Roda already holds a key. To replace it, use Change key... in Settings, under Chat history.";
                _problem.SetResourceReference(TextBlock.ForegroundProperty, "SettingsBad");
                return;
            }
            switch (_mode)
            {
                case HistoryKeyMode.Blank:
                    _secrets.ConfirmPlainHistory();
                    break;
                case HistoryKeyMode.Show:
                    _secrets.KeyCopied();
                    break;
                case HistoryKeyMode.Enter:
                    _secrets.EnterHistoryKey(_key.Value);
                    break;
                case HistoryKeyMode.Make:
                    _secrets.SetHistoryKey(_key.Value);
                    break;
                case HistoryKeyMode.Change:
                    if (!_secrets.ChangeHistoryKey(_old.Value, _key.Value))
                    {
                        _problem.Text = _secrets.KeyChangeWaits
                            ? "Garrio has not finished the last change of key. Start or update Garrio, and try again."
                            : "The old key is not the key Roda holds, or Spoke-Ego did not hand it out.";
                        _problem.SetResourceReference(TextBlock.ForegroundProperty, "SettingsBad");
                        _go.IsEnabled = true;
                        return;
                    }
                    break;
            }
            Close();
        }

        /// <summary>A key box that shows dots, or the key itself while "Show" is ticked.</summary>
        private sealed class KeyField : Grid
        {
            private readonly PasswordBox _dots = new PasswordBox();
            private readonly TextBox _plain = new TextBox { Visibility = Visibility.Collapsed };

            public KeyField()
            {
                Children.Add(_dots);
                Children.Add(_plain);
                _dots.PasswordChanged += (s, e) => Changed?.Invoke();
                _plain.TextChanged += (s, e) => Changed?.Invoke();
            }

            public event Action Changed;

            /// <summary>The key can be read and selected, not typed over.</summary>
            public void ShowOnly()
            {
                Reveal = true;
                _plain.IsReadOnly = true;
            }

            public string Value
            {
                get => _plain.Visibility == Visibility.Visible ? _plain.Text : _dots.Password;
                set { _dots.Password = value; _plain.Text = value; }
            }

            public bool Reveal
            {
                set
                {
                    string v = Value;
                    _plain.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
                    _dots.Visibility = value ? Visibility.Collapsed : Visibility.Visible;
                    Value = v;
                }
            }
        }
    }
}
