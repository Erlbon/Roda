// Roda addition (30 Dec 2026). Licensed under the Apache License 2.0. Modland demoscene module search window for the
// Media room's deck: caches https://ftp.modland.com/allmods.zip locally (~5.7 MB) so searching 400,000+ Amiga & PC
// tracker modules takes milliseconds and streams straight into Spoke-Fruor's libopenmpt engine.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Roda.Common;
using Roda.Common.Localization;

namespace Roda.FeatureDesktops.Deck
{
    internal sealed class ModlandWindow : Window
    {
        private const string IndexUrl = "https://ftp.modland.com/allmods.zip";
        private const string ModulesBase = "https://ftp.modland.com/pub/modules/";
        private static readonly HttpClient Web = new HttpClient { Timeout = TimeSpan.FromSeconds(45) };
        private static string CachePath => Path.Combine(Roda.Places.RodaFolder.Root, "Deck", "modland-allmods.txt");
        private static string[] _cachedLines;

        private readonly TextBox _query = new TextBox { FontFamily = RodaFonts.Text, FontSize = RodaFonts.SmallSize, Padding = new Thickness(8, 5, 8, 5) };
        private readonly ListBox _list = new ListBox { FontFamily = RodaFonts.Text, FontSize = RodaFonts.SmallSize };
        private readonly TextBlock _status = new TextBlock { FontFamily = RodaFonts.Small, FontSize = RodaFonts.SmallSize, Opacity = 0.78, VerticalAlignment = VerticalAlignment.Center };
        private List<(string Display, string Format, string Url)> _hits = new List<(string, string, string)>();
        private CancellationTokenSource _cts;

        public string SelectedName { get; private set; }
        public string SelectedUrl { get; private set; }

        public ModlandWindow()
        {
            Title = AutoTranslate.Text("Modland Demoscene Archive");
            Width = 560;
            Height = 460;
            MinWidth = 440;
            MinHeight = 340;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ShowInTaskbar = false;
            SetResourceReference(StyleProperty, "RodaWindow");
            this.SetResourceReference(BackgroundProperty, "RodaBarBack");
            this.SetResourceReference(ForegroundProperty, "RodaBarText");
            _status.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");
            _status.Text = AutoTranslate.Text("Search 400,000+ Amiga and PC modules (caches index on first search)");

            var root = new DockPanel { Margin = new Thickness(14) };

            var searchRow = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            var btnSearch = new Button
            {
                Content = AutoTranslate.Text("Search"),
                Padding = new Thickness(12, 4, 12, 4),
                Margin = new Thickness(6, 0, 0, 0),
                FontFamily = RodaFonts.Small,
                FontSize = RodaFonts.SmallSize,
            };
            if (Application.Current?.TryFindResource("RodaButtonHot") != null)
                btnSearch.SetResourceReference(StyleProperty, "RodaButtonHot");
            btnSearch.Click += async (s, e) => await RunSearchAsync();
            DockPanel.SetDock(btnSearch, Dock.Right);
            searchRow.Children.Add(btnSearch);

            if (Application.Current?.TryFindResource("RodaSearchBox") != null)
                _query.SetResourceReference(StyleProperty, "RodaSearchBox");
            _query.KeyDown += async (s, e) => { if (e.Key == Key.Enter) { e.Handled = true; await RunSearchAsync(); } };
            var searchBorder = new DecoBorder { CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(1), Child = _query };
            searchBorder.SetResourceReference(Border.BackgroundProperty, "SettingsTextBoxBackground");
            searchBorder.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            searchRow.Children.Add(searchBorder);
            DockPanel.SetDock(searchRow, Dock.Top);
            root.Children.Add(searchRow);

            var foot = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
            var btnClose = new Button { Content = AutoTranslate.Text("Close"), Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(6, 0, 0, 0), FontFamily = RodaFonts.Small, FontSize = RodaFonts.SmallSize };
            var btnPlay = new Button { Content = AutoTranslate.Text("Play"), Padding = new Thickness(14, 4, 14, 4), Margin = new Thickness(6, 0, 0, 0), FontFamily = RodaFonts.Small, FontSize = RodaFonts.SmallSize };
            if (Application.Current?.TryFindResource("RodaButton") != null) btnClose.SetResourceReference(StyleProperty, "RodaButton");
            if (Application.Current?.TryFindResource("RodaButtonHot") != null) btnPlay.SetResourceReference(StyleProperty, "RodaButtonHot");
            btnClose.Click += (s, e) => { DialogResult = false; Close(); };
            btnPlay.Click += (s, e) => PickSelected();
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
            _list.MouseDoubleClick += (s, e) => PickSelected();
            root.Children.Add(_list);

            Content = root;
            if (Application.Current?.TryFindResource("RodaButton") != null)
                ButtonLook.Use(root);
            PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape) { DialogResult = false; Close(); e.Handled = true; } };
            Loaded += (s, e) => _query.Focus();
            Closed += (s, e) => { _cts?.Cancel(); _cts?.Dispose(); };
        }

        private async Task RunSearchAsync()
        {
            string q = (_query.Text ?? "").Trim();
            if (q.Length < 2) return;
            _cts?.Cancel();
            _cts = new CancellationTokenSource();
            CancellationToken cancel = _cts.Token;
            _status.Text = AutoTranslate.Text("Searching Modland...");
            try
            {
                string[] lines = await EnsureIndexAsync(cancel);
                string[] terms = q.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                var found = await Task.Run(() =>
                {
                    var res = new List<(string Display, string Format, string Url)>(80);
                    foreach (string line in lines)
                    {
                        cancel.ThrowIfCancellationRequested();
                        int tab = line.IndexOf('\t');
                        if (tab < 0 || tab + 1 >= line.Length) continue;
                        string rel = line.Substring(tab + 1);
                        bool ok = true;
                        foreach (string t in terms)
                            if (rel.IndexOf(t, StringComparison.OrdinalIgnoreCase) < 0) { ok = false; break; }
                        if (!ok || !DeckRules.IsPlayable(rel)) continue;
                        string[] parts = rel.Split('/');
                        string fmt = parts.Length >= 1 ? parts[0] : "";
                        string comp = parts.Length >= 3 ? parts[1] : "";
                        string file = parts[^1];
                        string disp = string.IsNullOrEmpty(comp) ? file : $"{comp} — {file}";
                        string encoded = string.Join("/", parts.Select(Uri.EscapeDataString));
                        res.Add((disp, fmt, ModulesBase + encoded));
                        if (res.Count >= 100) break;
                    }
                    return res;
                }, cancel);

                _hits = found;
                _list.Items.Clear();
                foreach (var h in _hits) _list.Items.Add($"[{h.Format}]  {h.Display}");
                _status.Text = _hits.Count == 0
                    ? AutoTranslate.Text("No matching modules found.")
                    : string.Format(AutoTranslate.Text("{0} modules found"), _hits.Count);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _status.Text = ex.Message;
            }
        }

        private void PickSelected()
        {
            if (_list.SelectedIndex < 0 || _list.SelectedIndex >= _hits.Count) return;
            var hit = _hits[_list.SelectedIndex];
            SelectedName = hit.Display;
            SelectedUrl = hit.Url;
            DialogResult = true;
            Close();
        }

        private static async Task<string[]> EnsureIndexAsync(CancellationToken cancel)
        {
            if (_cachedLines != null) return _cachedLines;
            bool fresh = File.Exists(CachePath) && (DateTime.UtcNow - File.GetLastWriteTimeUtc(CachePath)) < TimeSpan.FromDays(14);
            if (!fresh)
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, IndexUrl);
                req.Headers.TryAddWithoutValidation("User-Agent", XtreamClient.DefaultUserAgent);
                using HttpResponseMessage resp = await Web.SendAsync(req, cancel).ConfigureAwait(false);
                resp.EnsureSuccessStatusCode();
                byte[] bytes = await resp.Content.ReadAsByteArrayAsync(cancel).ConfigureAwait(false);
                using var ms = new MemoryStream(bytes);
                using var zip = new ZipArchive(ms, ZipArchiveMode.Read);
                ZipArchiveEntry entry = zip.Entries.FirstOrDefault(e => e.Name.EndsWith(".txt", StringComparison.OrdinalIgnoreCase)) ?? zip.Entries.FirstOrDefault();
                if (entry != null)
                {
                    string dir = Path.GetDirectoryName(CachePath);
                    if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                    string tmp = CachePath + ".tmp";
                    using (Stream src = entry.Open())
                    using (FileStream dst = File.Create(tmp))
                        await src.CopyToAsync(dst, cancel).ConfigureAwait(false);
                    File.Move(tmp, CachePath, overwrite: true);
                }
            }
            _cachedLines = File.Exists(CachePath) ? await File.ReadAllLinesAsync(CachePath, cancel).ConfigureAwait(false) : Array.Empty<string>();
            return _cachedLines;
        }
    }
}
#endif
