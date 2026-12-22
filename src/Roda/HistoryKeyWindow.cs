// Roda addition (new file, 16 Dec 2026, cards 3230A-3239B). Licensed under the Apache License 2.0. Desktop build only.
// The small windows of Garrio's history key: make it (3232C, 3233B, 3234B), change it (3235A), keep history unencrypted
// (3236A) and type the right key again (3237A). Built in code, in the frame of Roda's own windows. The rules and the words
// are in Roda.Common.Garrio.HistoryKeyRules; the keys go to Windows' Credential Manager through GarrioSecrets.
using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Roda.Common;
using Roda.Common.Garrio;

namespace Roda
{
    public enum HistoryKeyMode { Make, Change, Enter, Blank }

    public sealed class HistoryKeyWindow : Window
    {
        private const string LostKeyNotice = "If you lose this key, your saved chats cannot be read again. Nobody can get them back, not even Roda. " +
            "Roda keeps the key on this PC in Windows' Credential Manager. Write it down or keep it in a password manager. " +
            "This key does not cover WhatsApp's own login file.";

        private readonly GarrioSecrets _secrets;
        private readonly HistoryKeyMode _mode;
        private readonly StackPanel _stack = new StackPanel();
        private readonly TextBlock _problem = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 4) };
        private readonly CheckBox _tick = new CheckBox { Margin = new Thickness(0, 8, 0, 8) };
        private readonly Button _go;
        private KeyField _old, _key, _again;
        private Button _copy;
        private Action _nothingChosen;

        public static void ShowFor(Window owner, HistoryKeyMode mode, GarrioSecrets secrets, Action nothingChosen = null)
        {
            var w = new HistoryKeyWindow(mode, secrets) { _nothingChosen = nothingChosen };
            w.Closed += (s, e) => w._nothingChosen?.Invoke();
            if (owner != null && owner.IsVisible)
            {
                w.Owner = owner;
                w.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            }
            else w.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            w.Show();
            w.Activate();
        }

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
            SetResourceReference(ForegroundProperty, "MenuItemForeground");
            SetResourceReference(FontFamilyProperty, "DialogFontFamily");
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
                _ => "Keep history unencrypted?",
            };
            Title = title;
            _stack.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.Bold, FontSize = 18, Margin = new Thickness(0, 0, 0, 8) });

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
            else
            {
                if (_mode == HistoryKeyMode.Change) _old = Field("Old key");
                _key = Field(_mode == HistoryKeyMode.Change ? "New key" : "Key");
                _again = Field("Again");
                var show = new CheckBox { Content = "Show", Margin = new Thickness(0, 4, 0, 4) };
                show.Click += (s, e) => { _key.Reveal = _again.Reveal = show.IsChecked == true; if (_old != null) _old.Reveal = show.IsChecked == true; };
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
                    blankLink.Click += (s, e) =>
                    {
                        var owner = Owner;
                        var nothingChosen = _nothingChosen;
                        _nothingChosen = null;   // the next window answers for it
                        Close();
                        ShowFor(owner, HistoryKeyMode.Blank, _secrets, nothingChosen);
                    };
                    blank.Inlines.Add(blankLink);
                    row.Children.Add(blank);
                }
                _stack.Children.Add(row);
                _copy = Btn("Copy the key", CopyKey);
                _copy.Visibility = Visibility.Collapsed;
                _copy.HorizontalAlignment = HorizontalAlignment.Left;
                _copy.Margin = new Thickness(0, 6, 0, 0);
                _stack.Children.Add(_copy);

                if (_mode == HistoryKeyMode.Change)
                {
                    _stack.Children.Add(Warning("Your old chats will not open.",
                        "Roda cannot convert them to the new key yet. They stay on this PC, locked with the old key. Only chats from now on are saved under the new one. " +
                        "Write the new key down: if you lose it, those chats cannot be read either."));
                    _tick.Content = new TextBlock { Text = "I understand my old chats will stay closed.", TextWrapping = TextWrapping.Wrap };
                    _go.Content = "Change key";
                }
                else
                {
                    _stack.Children.Add(Warning(null, LostKeyNotice));
                    _tick.Content = new TextBlock { Text = "I understand that a lost key means unreadable history.", TextWrapping = TextWrapping.Wrap };
                    _go.Content = "Make key";
                }
            }

            if (_mode == HistoryKeyMode.Blank || _mode == HistoryKeyMode.Make || _mode == HistoryKeyMode.Change)
            {
                _tick.Click += (s, e) => Refresh();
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

        private void CopyKey()
        {
            string key = _key.Value;
            try
            {
                var data = new DataObject();
                data.SetText(key);
                // the formats Windows' clipboard history and cloud sync, and Roda's own history, leave alone (card 3407)
                foreach (string format in new[] { "ExcludeClipboardContentFromMonitorProcessing", "CanIncludeInClipboardHistory", "CanUploadToCloudClipboard" })
                    data.SetData(format, new System.IO.MemoryStream(new byte[4]));
                System.Windows.Clipboard.SetDataObject(data, true);
                var dispatcher = Dispatcher;
                System.Threading.Tasks.Task.Delay(TimeSpan.FromSeconds(60)).ContinueWith(_ => dispatcher.BeginInvoke(new Action(() =>
                {
                    try { if (System.Windows.Clipboard.ContainsText() && System.Windows.Clipboard.GetText() == key) System.Windows.Clipboard.Clear(); }
                    catch (COMException) { }
                })));
            }
            catch (COMException) { _problem.Text = "Windows would not let Roda use the clipboard. Select the key and copy it by hand."; }
        }

        private void Refresh()
        {
            if (_go == null) return;
            switch (_mode)
            {
                case HistoryKeyMode.Blank:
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
            switch (_mode)
            {
                case HistoryKeyMode.Blank:
                    _secrets.ConfirmPlainHistory();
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
                        _problem.Text = "The old key is not the key Roda holds.";
                        _problem.SetResourceReference(TextBlock.ForegroundProperty, "SettingsBad");
                        return;
                    }
                    break;
            }
            _nothingChosen = null;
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
