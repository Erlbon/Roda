// Roda addition (30 Dec 2026). Licensed under the Apache License 2.0. Self-hosted Media Servers browser & connection
// window for the Media room's receiver deck: Subsonic / OpenSubsonic, Jellyfin / Emby, and Plex (with 1-click PIN).
#if !RODAPE
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Roda.Common;
using Roda.Common.Localization;

namespace Roda.FeatureDesktops.Deck
{
    internal sealed class ServerBrowserWindow : Window
    {
        private readonly DeckController _deck;
        private readonly WrapPanel _serverStrip = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
        private readonly WrapPanel _sectionStrip = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
        private readonly TextBox _search = new TextBox { FontFamily = RodaFonts.Text, FontSize = RodaFonts.SmallSize, Padding = new Thickness(8, 5, 8, 5) };
        private readonly Button _btnBack = new Button { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 0, 8, 0) };
        private readonly TextBlock _crumb = new TextBlock { FontFamily = RodaFonts.Small, FontSize = RodaFonts.SmallSize, Opacity = 0.8, VerticalAlignment = VerticalAlignment.Center };
        private readonly ListBox _list = new ListBox { FontFamily = RodaFonts.Text, FontSize = RodaFonts.SmallSize };
        private readonly TextBlock _status = new TextBlock { FontFamily = RodaFonts.Small, FontSize = RodaFonts.SmallSize, Opacity = 0.78, VerticalAlignment = VerticalAlignment.Center };

        private MediaServerAccount _activeServer;
        private List<ServerSection> _sections = new List<ServerSection>();
        private ServerSection _activeSection;
        private readonly Stack<(string Label, List<ServerEntry> Items)> _history = new Stack<(string, List<ServerEntry>)>();
        private List<ServerEntry> _entries = new List<ServerEntry>();

        public ServerBrowserWindow(DeckController deck)
        {
            _deck = deck;
            Title = AutoTranslate.Text("Media Servers");
            Width = 640;
            Height = 560;
            MinWidth = 500;
            MinHeight = 420;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ShowInTaskbar = false;
            SetResourceReference(StyleProperty, "RodaWindow");
            this.SetResourceReference(BackgroundProperty, "RodaBarBack");
            this.SetResourceReference(ForegroundProperty, "RodaBarText");
            _crumb.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");
            _status.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");

            var root = new DockPanel { Margin = new Thickness(14) };
            DockPanel.SetDock(_serverStrip, Dock.Top);
            DockPanel.SetDock(_sectionStrip, Dock.Top);
            root.Children.Add(_serverStrip);
            root.Children.Add(_sectionStrip);

            var searchRow = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
            Button btnSearch = MakeButton(AutoTranslate.Text("Search"), hot: true);
            btnSearch.Margin = new Thickness(6, 0, 0, 0);
            btnSearch.Click += async (s, e) => await RunSearchAsync();
            DockPanel.SetDock(btnSearch, Dock.Right);
            searchRow.Children.Add(btnSearch);
            if (Application.Current?.TryFindResource("RodaSearchBox") != null)
                _search.SetResourceReference(StyleProperty, "RodaSearchBox");
            _search.KeyDown += async (s, e) => { if (e.Key == Key.Enter) { e.Handled = true; await RunSearchAsync(); } };
            var sb = new DecoBorder { CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(1), Child = _search };
            sb.SetResourceReference(Border.BackgroundProperty, "SettingsTextBoxBackground");
            sb.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            searchRow.Children.Add(sb);
            DockPanel.SetDock(searchRow, Dock.Top);
            root.Children.Add(searchRow);

            var navRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
            StyleButton(_btnBack, AutoTranslate.Text("Back"), hot: false);
            _btnBack.Click += (s, e) => PopHistory();
            navRow.Children.Add(_btnBack);
            navRow.Children.Add(_crumb);
            DockPanel.SetDock(navRow, Dock.Top);
            root.Children.Add(navRow);

            var foot = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
            Button btnClose = MakeButton(AutoTranslate.Text("Close"));
            Button btnPlay = MakeButton(AutoTranslate.Text("Play"), hot: true);
            btnClose.Margin = new Thickness(6, 0, 0, 0);
            btnPlay.Margin = new Thickness(6, 0, 0, 0);
            btnClose.Click += (s, e) => Close();
            btnPlay.Click += async (s, e) => await ActivateSelectedAsync();
            DockPanel.SetDock(btnClose, Dock.Right);
            DockPanel.SetDock(btnPlay, Dock.Right);
            foot.Children.Add(btnClose);
            foot.Children.Add(btnPlay);
            foot.Children.Add(_status);
            DockPanel.SetDock(foot, Dock.Bottom);
            root.Children.Add(foot);

            _list.SetResourceReference(Control.BackgroundProperty, "SettingsTextBoxBackground");
            _list.SetResourceReference(Control.ForegroundProperty, "RodaBarText");
            _list.SetResourceReference(Control.BorderBrushProperty, "RodaBarLine");
            _list.MouseDoubleClick += async (s, e) => await ActivateSelectedAsync();
            root.Children.Add(_list);

            Content = root;
            if (Application.Current?.TryFindResource("RodaButton") != null)
                ButtonLook.Use(root);
            PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape) { Close(); e.Handled = true; } };

            _activeServer = _deck.Memory.MediaServers.FirstOrDefault();
            RebuildServerStrip();
            Loaded += async (s, e) =>
            {
                if (_activeServer != null) await LoadServerAsync(_activeServer);
                else _status.Text = AutoTranslate.Text("Connect Subsonic, Jellyfin or Plex to browse your library.");
            };
        }

        private void RebuildServerStrip()
        {
            _serverStrip.Children.Clear();
            foreach (MediaServerAccount srv in _deck.Memory.MediaServers)
            {
                bool active = _activeServer?.Id == srv.Id;
                Button b = MakeButton($"{srv.Name} ({srv.Kind})", hot: active);
                b.Margin = new Thickness(0, 0, 6, 4);
                b.Click += async (s, e) => await LoadServerAsync(srv);
                _serverStrip.Children.Add(b);
            }
            Button btnAdd = MakeButton(AutoTranslate.Text("Connect server..."), hot: _deck.Memory.MediaServers.Count == 0);
            btnAdd.Margin = new Thickness(0, 0, 6, 4);
            btnAdd.Click += async (s, e) =>
            {
                var dlg = new AddMediaServerWindow();
                if (dlg.ShowDialog() == true && dlg.Account != null)
                {
                    _deck.Memory.MediaServers.Add(dlg.Account);
                    _deck.Save();
                    await LoadServerAsync(dlg.Account);
                }
            };
            _serverStrip.Children.Add(btnAdd);

            if (_activeServer != null)
            {
                Button btnDel = MakeButton(AutoTranslate.Text("Remove"));
                btnDel.Margin = new Thickness(0, 0, 0, 4);
                btnDel.Click += async (s, e) =>
                {
                    _deck.Memory.MediaServers.RemoveAll(x => x.Id == _activeServer.Id);
                    _deck.Save();
                    _activeServer = _deck.Memory.MediaServers.FirstOrDefault();
                    RebuildServerStrip();
                    if (_activeServer != null) await LoadServerAsync(_activeServer);
                    else { _sections.Clear(); _entries.Clear(); _sectionStrip.Children.Clear(); _list.Items.Clear(); }
                };
                _serverStrip.Children.Add(btnDel);
            }
        }

        private async Task LoadServerAsync(MediaServerAccount srv)
        {
            _activeServer = srv;
            _history.Clear();
            RebuildServerStrip();
            _status.Text = AutoTranslate.Text("Connecting...");
            try
            {
                _sections = await MediaServerClient.GetSectionsAsync(DeckController.SharedWeb, srv);
                RebuildSectionStrip();
                if (_sections.Count > 0) await LoadSectionAsync(_sections[0]);
                else { _entries.Clear(); RenderEntries(); }
            }
            catch (Exception ex) { _status.Text = ex.Message; }
        }

        private void RebuildSectionStrip()
        {
            _sectionStrip.Children.Clear();
            foreach (ServerSection sec in _sections)
            {
                Button b = MakeButton(sec.Name, hot: _activeSection?.Id == sec.Id);
                b.Margin = new Thickness(0, 0, 5, 4);
                b.Click += async (s, e) => await LoadSectionAsync(sec);
                _sectionStrip.Children.Add(b);
            }
        }

        private async Task LoadSectionAsync(ServerSection sec)
        {
            if (_activeServer == null) return;
            _activeSection = sec;
            _history.Clear();
            RebuildSectionStrip();
            _status.Text = AutoTranslate.Text("Loading...");
            try
            {
                _entries = await MediaServerClient.BrowseSectionAsync(DeckController.SharedWeb, _activeServer, sec);
                _crumb.Text = $"{_activeServer.Name} / {sec.Name}";
                RenderEntries();
            }
            catch (Exception ex) { _status.Text = ex.Message; }
        }

        private async Task RunSearchAsync()
        {
            if (_activeServer == null) return;
            string q = (_search.Text ?? "").Trim();
            if (q.Length < 2) return;
            _status.Text = AutoTranslate.Text("Loading...");
            try
            {
                _history.Clear();
                _entries = await MediaServerClient.SearchAsync(DeckController.SharedWeb, _activeServer, q);
                _crumb.Text = $"{_activeServer.Name} / {q}";
                RenderEntries();
            }
            catch (Exception ex) { _status.Text = ex.Message; }
        }

        private void RenderEntries()
        {
            _btnBack.Visibility = _history.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            _list.Items.Clear();
            foreach (ServerEntry e in _entries)
            {
                string icon = e.IsContainer ? "▸ " : (e.IsVideo ? "▶ " : "♪ ");
                string sub = string.IsNullOrWhiteSpace(e.Subtitle) ? "" : $"   ({e.Subtitle})";
                _list.Items.Add(icon + e.Name + sub);
            }
            _status.Text = string.Format(AutoTranslate.Text("{0} items"), _entries.Count);
        }

        private void PopHistory()
        {
            if (_history.Count == 0) return;
            var (lbl, prev) = _history.Pop();
            _crumb.Text = lbl;
            _entries = prev;
            RenderEntries();
        }

        private async Task ActivateSelectedAsync()
        {
            if (_activeServer == null || _list.SelectedIndex < 0 || _list.SelectedIndex >= _entries.Count) return;
            ServerEntry entry = _entries[_list.SelectedIndex];
            if (entry.IsContainer)
            {
                _status.Text = AutoTranslate.Text("Loading...");
                try
                {
                    List<ServerEntry> children = await MediaServerClient.DrillDownAsync(DeckController.SharedWeb, _activeServer, entry);
                    _history.Push((_crumb.Text, _entries));
                    _crumb.Text = $"{_crumb.Text} / {entry.Name}";
                    _entries = children;
                    RenderEntries();
                }
                catch (Exception ex) { _status.Text = ex.Message; }
                return;
            }
            var playable = _entries.Where(e => !e.IsContainer && !string.IsNullOrEmpty(e.StreamUrl)).ToList();
            int idx = playable.FindIndex(e => e.Id == entry.Id);
            if (idx < 0) return;
            var items = playable.Select(e => new DeckItem(e.Name, e.StreamUrl, null, e.Subtitle, null, e.ArtUrl, e.LyricsUrl)).ToList();
            _deck.PlayServerItems(items, idx, entry.ResumeSeconds, _activeServer, entry.Id, entry.IsVideo);
            Close();
        }

        private static Button MakeButton(string text, bool hot = false) { var b = new Button(); StyleButton(b, text, hot); return b; }
        private static void StyleButton(Button b, string text, bool hot)
        {
            b.Content = text;
            b.Padding = new Thickness(10, 4, 10, 4);
            b.FontFamily = RodaFonts.Small;
            b.FontSize = RodaFonts.SmallSize;
            string key = hot && Application.Current?.TryFindResource("RodaButtonHot") != null ? "RodaButtonHot" : "RodaButton";
            if (Application.Current?.TryFindResource(key) != null) b.SetResourceReference(StyleProperty, key);
        }
    }

    internal sealed class AddMediaServerWindow : Window
    {
        public MediaServerAccount Account { get; private set; }

        public AddMediaServerWindow()
        {
            Title = AutoTranslate.Text("Connect Media Server");
            Width = 450;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ShowInTaskbar = false;
            SetResourceReference(StyleProperty, "RodaWindow");
            this.SetResourceReference(BackgroundProperty, "RodaBarBack");
            this.SetResourceReference(ForegroundProperty, "RodaBarText");

            var stack = new StackPanel { Margin = new Thickness(16) };
            TextBlock Lbl(string text)
            {
                var tb = new TextBlock { Text = text, FontFamily = RodaFonts.Small, FontSize = RodaFonts.SmallSize, Margin = new Thickness(0, 6, 0, 3) };
                tb.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");
                return tb;
            }
            TextBox Box()
            {
                var tb = new TextBox { FontFamily = RodaFonts.Text, FontSize = RodaFonts.SmallSize, Padding = new Thickness(6, 4, 6, 4) };
                if (Application.Current?.TryFindResource("RodaSearchBox") != null) tb.SetResourceReference(StyleProperty, "RodaSearchBox");
                return tb;
            }

            var kindBox = new ComboBox { FontFamily = RodaFonts.Text, FontSize = RodaFonts.SmallSize, Padding = new Thickness(6, 4, 6, 4) };
            kindBox.Items.Add("Subsonic / Navidrome");
            kindBox.Items.Add("Jellyfin / Emby");
            kindBox.Items.Add("Plex");
            kindBox.SelectedIndex = 0;

            var nameBox = Box();
            var urlBox = Box();
            var userLbl = Lbl(AutoTranslate.Text("Username"));
            var userBox = Box();
            var secLbl = Lbl(AutoTranslate.Text("Password"));
            var secBox = new PasswordBox { FontFamily = RodaFonts.Text, FontSize = RodaFonts.SmallSize, Padding = new Thickness(6, 4, 6, 4) };
            var status = new TextBlock { FontFamily = RodaFonts.Small, FontSize = RodaFonts.SmallSize, Opacity = 0.8, Margin = new Thickness(0, 8, 0, 0), TextWrapping = TextWrapping.Wrap };
            status.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");

            var btnPin = new Button { Content = AutoTranslate.Text("Plex PIN..."), Padding = new Thickness(10, 4, 10, 4), FontFamily = RodaFonts.Small, FontSize = RodaFonts.SmallSize, Visibility = Visibility.Collapsed };
            var btnConnect = new Button { Content = AutoTranslate.Text("Connect"), Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(6, 0, 0, 0), FontFamily = RodaFonts.Small, FontSize = RodaFonts.SmallSize };
            var btnCancel = new Button { Content = AutoTranslate.Text("Cancel"), Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(6, 0, 0, 0), FontFamily = RodaFonts.Small, FontSize = RodaFonts.SmallSize };
            if (Application.Current?.TryFindResource("RodaButton") != null) { btnPin.SetResourceReference(StyleProperty, "RodaButton"); btnCancel.SetResourceReference(StyleProperty, "RodaButton"); }
            if (Application.Current?.TryFindResource("RodaButtonHot") != null) btnConnect.SetResourceReference(StyleProperty, "RodaButtonHot");

            kindBox.SelectionChanged += (s, e) =>
            {
                int i = kindBox.SelectedIndex;
                userLbl.Visibility = userBox.Visibility = i != 2 ? Visibility.Visible : Visibility.Collapsed;
                btnPin.Visibility = i == 2 ? Visibility.Visible : Visibility.Collapsed;
                secLbl.Text = i == 0 ? AutoTranslate.Text("Password") : i == 1 ? AutoTranslate.Text("Password or API key") : AutoTranslate.Text("Plex token");
            };

            btnPin.Click += async (s, e) =>
            {
                btnPin.IsEnabled = false;
                status.Text = AutoTranslate.Text("Requesting plex.tv/link PIN...");
                var pin = await MediaServerClient.StartPlexPinAsync(DeckController.SharedWeb);
                if (pin == null) { status.Text = AutoTranslate.Text("Could not reach plex.tv"); btnPin.IsEnabled = true; return; }
                status.Text = string.Format(AutoTranslate.Text("Enter code {0} at plex.tv/link"), pin.Value.Code);
                try { Process.Start(new ProcessStartInfo("https://plex.tv/link") { UseShellExecute = true }); } catch { }
                for (int i = 0; i < 45 && IsVisible; i++)
                {
                    await Task.Delay(2000);
                    string tok = await MediaServerClient.PollPlexPinAsync(DeckController.SharedWeb, pin.Value.PinId);
                    if (!string.IsNullOrEmpty(tok)) { secBox.Password = tok; status.Text = AutoTranslate.Text("Plex token received."); break; }
                }
                btnPin.IsEnabled = true;
            };

            btnCancel.Click += (s, e) => { DialogResult = false; Close(); };
            btnConnect.Click += async (s, e) =>
            {
                if (string.IsNullOrWhiteSpace(urlBox.Text) || string.IsNullOrWhiteSpace(secBox.Password)) return;
                btnConnect.IsEnabled = false;
                status.Text = AutoTranslate.Text("Connecting...");
                string kind = kindBox.SelectedIndex switch { 1 => "jellyfin", 2 => "plex", _ => "subsonic" };
                var acc = new MediaServerAccount
                {
                    Kind = kind,
                    Name = string.IsNullOrWhiteSpace(nameBox.Text) ? kindBox.Text : nameBox.Text.Trim(),
                    Server = urlBox.Text.Trim(),
                    Username = userBox.Text.Trim(),
                };
                var (ok, err) = await MediaServerClient.AuthenticateAsync(DeckController.SharedWeb, acc, secBox.Password);
                if (ok) { Account = acc; DialogResult = true; Close(); return; }
                status.Text = err ?? AutoTranslate.Text("Connection failed");
                btnConnect.IsEnabled = true;
            };

            var foot = new DockPanel { Margin = new Thickness(0, 12, 0, 0) };
            DockPanel.SetDock(btnCancel, Dock.Right);
            DockPanel.SetDock(btnConnect, Dock.Right);
            foot.Children.Add(btnCancel);
            foot.Children.Add(btnConnect);
            foot.Children.Add(btnPin);

            stack.Children.Add(Lbl(AutoTranslate.Text("Server type")));
            stack.Children.Add(kindBox);
            stack.Children.Add(Lbl(AutoTranslate.Text("Name")));
            stack.Children.Add(nameBox);
            stack.Children.Add(Lbl(AutoTranslate.Text("Server address")));
            stack.Children.Add(urlBox);
            stack.Children.Add(userLbl);
            stack.Children.Add(userBox);
            stack.Children.Add(secLbl);
            stack.Children.Add(secBox);
            stack.Children.Add(status);
            stack.Children.Add(foot);

            Content = stack;
            if (Application.Current?.TryFindResource("RodaButton") != null) ButtonLook.Use(stack);
            PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape) { DialogResult = false; Close(); e.Handled = true; } };
        }
    }
}
#endif
