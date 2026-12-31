// Roda addition (30 Dec 2026). Licensed under the Apache License 2.0. Fast IPTV category filter dialog for the Media
// room's receiver deck: Hide all / Show all, instant search + Show matching / Hide matching, auto-detected prefix chips
// (click to filter, double-click to toggle whole country block), quick Adult/24-7 hide buttons, Shift+Click range toggle,
// and automatic allowlist/blocklist compaction in deck.json.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Roda.Common;
using Roda.Common.Localization;

namespace Roda.FeatureDesktops.Deck
{
    internal sealed class CategoryFilterWindow : Window
    {
        private static readonly Regex PrefixRegex = new Regex(@"^([A-Za-z0-9/]+)\s*[\|:\-]", RegexOptions.Compiled);
        private static readonly Regex AdultRegex = new Regex(@"\b(xxx|adult|18\+|porn|erotic)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex Dump247Regex = new Regex(@"(24/7|24x7|\bppv\b)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private readonly IReadOnlyList<(string Name, int Count)> _all;
        private readonly HashSet<string> _hidden;
        private readonly TextBlock _summary = new TextBlock { FontFamily = RodaFonts.Text, FontSize = RodaFonts.SmallSize, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        private readonly TextBlock _modeBadge = new TextBlock { FontFamily = RodaFonts.Small, FontSize = RodaFonts.SmallSize, Opacity = 0.78, VerticalAlignment = VerticalAlignment.Center };
        private readonly TextBox _search = new TextBox { FontFamily = RodaFonts.Text, FontSize = RodaFonts.SmallSize, Padding = new Thickness(8, 5, 8, 5) };
        private readonly Button _btnShowMatch = new Button();
        private readonly Button _btnHideMatch = new Button();
        private readonly WrapPanel _chipsPanel = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
        private readonly Button _viewAll = new Button();
        private readonly Button _viewKept = new Button();
        private readonly Button _viewHidden = new Button();
        private readonly StackPanel _rowsPanel = new StackPanel();

        private List<(string Name, int Count)> _shown = new List<(string, int)>();
        private string _activePrefix;
        private int _viewMode; // 0 = All, 1 = Kept, 2 = Hidden
        private int _lastClicked = -1;

        public CategoryFilter ResultFilter { get; private set; }

        public CategoryFilterWindow(string title, IReadOnlyList<(string Name, int Count)> categories, CategoryFilter existing)
        {
            _all = categories;
            _hidden = existing?.ComputeHidden(categories.Select(c => c.Name)) ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            Title = title;
            Width = 620;
            Height = 560;
            MinWidth = 500;
            MinHeight = 420;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ShowInTaskbar = false;
            SetResourceReference(StyleProperty, "RodaWindow");
            this.SetResourceReference(BackgroundProperty, "RodaBarBack");
            this.SetResourceReference(ForegroundProperty, "RodaBarText");
            _summary.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");
            _modeBadge.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");

            var root = new DockPanel { Margin = new Thickness(14) };

            // Top summary + Show all / Hide all
            var topRow = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            Button btnHideAll = MakeButton(AutoTranslate.Text("Hide all"));
            Button btnShowAll = MakeButton(AutoTranslate.Text("Show all"));
            btnHideAll.Margin = new Thickness(6, 0, 0, 0);
            btnShowAll.Click += (s, e) => { _hidden.Clear(); RefreshAll(); };
            btnHideAll.Click += (s, e) => { foreach (var c in _all) _hidden.Add(c.Name); RefreshAll(); };
            DockPanel.SetDock(btnHideAll, Dock.Right);
            DockPanel.SetDock(btnShowAll, Dock.Right);
            topRow.Children.Add(btnHideAll);
            topRow.Children.Add(btnShowAll);
            topRow.Children.Add(_summary);
            DockPanel.SetDock(topRow, Dock.Top);
            root.Children.Add(topRow);

            // Search + Show matching / Hide matching
            var searchRow = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            StyleButton(_btnShowMatch, AutoTranslate.Text("Show matching"), hot: true);
            StyleButton(_btnHideMatch, AutoTranslate.Text("Hide matching"), hot: false);
            _btnHideMatch.Margin = new Thickness(6, 0, 0, 0);
            _btnShowMatch.Margin = new Thickness(6, 0, 0, 0);
            _btnShowMatch.Click += (s, e) => { foreach (var c in _shown) _hidden.Remove(c.Name); RefreshAll(); };
            _btnHideMatch.Click += (s, e) => { foreach (var c in _shown) _hidden.Add(c.Name); RefreshAll(); };
            DockPanel.SetDock(_btnHideMatch, Dock.Right);
            DockPanel.SetDock(_btnShowMatch, Dock.Right);
            searchRow.Children.Add(_btnHideMatch);
            searchRow.Children.Add(_btnShowMatch);
            if (Application.Current?.TryFindResource("RodaSearchBox") != null)
                _search.SetResourceReference(StyleProperty, "RodaSearchBox");
            _search.TextChanged += (s, e) => { _lastClicked = -1; RefreshList(); };
            var searchBorder = new DecoBorder { CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(1), Child = _search };
            searchBorder.SetResourceReference(Border.BackgroundProperty, "SettingsTextBoxBackground");
            searchBorder.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            searchRow.Children.Add(searchBorder);
            DockPanel.SetDock(searchRow, Dock.Top);
            root.Children.Add(searchRow);

            // Prefix chips
            DockPanel.SetDock(_chipsPanel, Dock.Top);
            root.Children.Add(_chipsPanel);

            // View pills + quick hide presets
            var viewRow = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            var presets = new StackPanel { Orientation = Orientation.Horizontal };
            Button btnAdult = MakeButton(AutoTranslate.Text("Hide Adult / XXX"));
            Button btn247 = MakeButton(AutoTranslate.Text("Hide 24/7 & PPV"));
            btn247.Margin = new Thickness(6, 0, 0, 0);
            btnAdult.Click += (s, e) => { foreach (var c in _all) if (AdultRegex.IsMatch(c.Name)) _hidden.Add(c.Name); RefreshAll(); };
            btn247.Click += (s, e) => { foreach (var c in _all) if (Dump247Regex.IsMatch(c.Name)) _hidden.Add(c.Name); RefreshAll(); };
            presets.Children.Add(btnAdult);
            presets.Children.Add(btn247);
            DockPanel.SetDock(presets, Dock.Right);
            viewRow.Children.Add(presets);

            var pills = new StackPanel { Orientation = Orientation.Horizontal };
            _viewKept.Margin = new Thickness(5, 0, 5, 0);
            _viewAll.Click += (s, e) => { _viewMode = 0; _lastClicked = -1; RefreshList(); };
            _viewKept.Click += (s, e) => { _viewMode = 1; _lastClicked = -1; RefreshList(); };
            _viewHidden.Click += (s, e) => { _viewMode = 2; _lastClicked = -1; RefreshList(); };
            pills.Children.Add(_viewAll);
            pills.Children.Add(_viewKept);
            pills.Children.Add(_viewHidden);
            viewRow.Children.Add(pills);
            DockPanel.SetDock(viewRow, Dock.Top);
            root.Children.Add(viewRow);

            // Footer
            var foot = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
            Button btnCancel = MakeButton(AutoTranslate.Text("Cancel"));
            Button btnApply = MakeButton(AutoTranslate.Text("Apply filter"), hot: true);
            Button btnReset = MakeButton(AutoTranslate.Text("Reset"));
            btnCancel.Margin = new Thickness(6, 0, 0, 0);
            btnApply.Margin = new Thickness(6, 0, 0, 0);
            btnCancel.Click += (s, e) => { DialogResult = false; Close(); };
            btnReset.Click += (s, e) => { _hidden.Clear(); _search.Text = ""; _activePrefix = null; _viewMode = 0; RefreshAll(); };
            btnApply.Click += (s, e) =>
            {
                ResultFilter = CategoryFilter.FromHidden(_all.Select(c => c.Name).ToList(), _hidden);
                DialogResult = true;
                Close();
            };
            DockPanel.SetDock(btnCancel, Dock.Right);
            DockPanel.SetDock(btnApply, Dock.Right);
            DockPanel.SetDock(btnReset, Dock.Right);
            foot.Children.Add(btnCancel);
            foot.Children.Add(btnApply);
            foot.Children.Add(btnReset);
            foot.Children.Add(_modeBadge);
            DockPanel.SetDock(foot, Dock.Bottom);
            root.Children.Add(foot);

            // Scrollable category rows
            var listBorder = new DecoBorder
            {
                CornerRadius = new CornerRadius(4),
                BorderThickness = new Thickness(1),
                Child = new ScrollViewer
                {
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    Content = _rowsPanel,
                },
            };
            listBorder.SetResourceReference(Border.BackgroundProperty, "SettingsTextBoxBackground");
            listBorder.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            root.Children.Add(listBorder);

            Content = root;
            if (Application.Current?.TryFindResource("RodaButton") != null)
                ButtonLook.Use(root);
            PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape) { DialogResult = false; Close(); e.Handled = true; } };
            RefreshAll();
        }

        private static string ExtractPrefix(string name)
        {
            Match m = PrefixRegex.Match((name ?? "").Trim());
            return m.Success ? m.Groups[1].Value.ToUpperInvariant() : null;
        }

        private void RefreshAll()
        {
            RebuildChips();
            RefreshList();
        }

        private void RebuildChips()
        {
            _chipsPanel.Children.Clear();
            var counts = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (var (name, _) in _all)
            {
                string p = ExtractPrefix(name);
                if (p == null) continue;
                if (!counts.TryGetValue(p, out var list)) counts[p] = list = new List<string>();
                list.Add(name);
            }
            var top = counts.OrderByDescending(kv => kv.Value.Count).ThenBy(kv => kv.Key).Take(12).ToList();
            _chipsPanel.Visibility = top.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            foreach (var (pfx, names) in top)
            {
                int kept = names.Count(n => !_hidden.Contains(n));
                bool active = string.Equals(_activePrefix, pfx, StringComparison.OrdinalIgnoreCase);
                Button chip = MakeButton($"{pfx} ({kept}/{names.Count})", hot: active);
                chip.Margin = new Thickness(0, 0, 5, 4);
                chip.Padding = new Thickness(8, 2, 8, 2);
                if (kept == 0 && !active) chip.Opacity = 0.55;
                chip.Click += (s, e) =>
                {
                    _activePrefix = string.Equals(_activePrefix, pfx, StringComparison.OrdinalIgnoreCase) ? null : pfx;
                    _lastClicked = -1;
                    RefreshAll();
                };
                chip.MouseDoubleClick += (s, e) =>
                {
                    e.Handled = true;
                    bool hideGroup = kept > 0;
                    foreach (string n in names)
                    {
                        if (hideGroup) _hidden.Add(n); else _hidden.Remove(n);
                    }
                    RefreshAll();
                };
                _chipsPanel.Children.Add(chip);
            }
        }

        private void RefreshList()
        {
            string q = (_search.Text ?? "").Trim();
            _shown = _all.Where(c =>
            {
                bool hid = _hidden.Contains(c.Name);
                if (_viewMode == 1 && hid) return false;
                if (_viewMode == 2 && !hid) return false;
                if (_activePrefix != null && !string.Equals(ExtractPrefix(c.Name), _activePrefix, StringComparison.OrdinalIgnoreCase)) return false;
                if (q.Length > 0 && c.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0) return false;
                return true;
            }).ToList();

            int keptCats = _all.Count(c => !_hidden.Contains(c.Name));
            int keptItems = _all.Where(c => !_hidden.Contains(c.Name)).Sum(c => c.Count);
            int totalItems = _all.Sum(c => c.Count);
            _summary.Text = totalItems > 0
                ? string.Format(AutoTranslate.Text("Keeping {0} of {1} categories ({2} of {3})"), keptCats, _all.Count, keptItems, totalItems)
                : string.Format(AutoTranslate.Text("Keeping {0} of {1} categories"), keptCats, _all.Count);

            CategoryFilter preview = CategoryFilter.FromHidden(_all.Select(c => c.Name).ToList(), _hidden);
            _modeBadge.Text = preview == null
                ? AutoTranslate.Text("All categories visible")
                : string.Equals(preview.Mode, "only", StringComparison.OrdinalIgnoreCase)
                    ? string.Format(AutoTranslate.Text("Allowlist ({0} kept)"), preview.Categories.Count)
                    : string.Format(AutoTranslate.Text("Blocklist ({0} hidden)"), preview.Categories.Count);

            bool filtered = q.Length > 0 || _activePrefix != null;
            StyleButton(_btnShowMatch, filtered ? $"{AutoTranslate.Text("Show matching")} ({_shown.Count})" : AutoTranslate.Text("Show all"), hot: true);
            StyleButton(_btnHideMatch, filtered ? $"{AutoTranslate.Text("Hide matching")} ({_shown.Count})" : AutoTranslate.Text("Hide all"), hot: false);
            StyleButton(_viewAll, $"{AutoTranslate.Text("All")} ({_all.Count})", hot: _viewMode == 0);
            StyleButton(_viewKept, $"{AutoTranslate.Text("Kept")} ({keptCats})", hot: _viewMode == 1);
            StyleButton(_viewHidden, $"{AutoTranslate.Text("Hidden")} ({_all.Count - keptCats})", hot: _viewMode == 2);

            _rowsPanel.Children.Clear();
            for (int i = 0; i < _shown.Count; i++)
            {
                int rowIdx = i;
                var (name, count) = _shown[i];
                bool kept = !_hidden.Contains(name);

                var row = new DockPanel
                {
                    Margin = new Thickness(4, 1, 4, 1),
                    Background = Brushes.Transparent,
                    Cursor = Cursors.Hand,
                };
                if (count > 0)
                {
                    var cnt = new TextBlock
                    {
                        Text = count.ToString("N0"),
                        FontFamily = RodaFonts.Small,
                        FontSize = RodaFonts.SmallSize,
                        Opacity = 0.65,
                        Margin = new Thickness(8, 4, 6, 4),
                        VerticalAlignment = VerticalAlignment.Center,
                    };
                    cnt.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");
                    DockPanel.SetDock(cnt, Dock.Right);
                    row.Children.Add(cnt);
                }

                var mark = new TextBlock
                {
                    Text = kept ? "✓" : "○",
                    Width = 22,
                    FontFamily = RodaFonts.Small,
                    FontSize = RodaFonts.SmallSize,
                    FontWeight = kept ? FontWeights.Bold : FontWeights.Normal,
                    Opacity = kept ? 1.0 : 0.45,
                    Margin = new Thickness(4, 4, 4, 4),
                    VerticalAlignment = VerticalAlignment.Center,
                };
                mark.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");
                DockPanel.SetDock(mark, Dock.Left);
                row.Children.Add(mark);

                var label = new TextBlock
                {
                    Text = name,
                    FontFamily = RodaFonts.Text,
                    FontSize = RodaFonts.SmallSize,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    Opacity = kept ? 1.0 : 0.5,
                    TextDecorations = kept ? null : TextDecorations.Strikethrough,
                    Margin = new Thickness(0, 4, 4, 4),
                    VerticalAlignment = VerticalAlignment.Center,
                };
                label.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");
                row.Children.Add(label);

                row.MouseLeftButtonDown += (s, e) =>
                {
                    bool targetHide = !_hidden.Contains(_shown[rowIdx].Name);
                    if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0 && _lastClicked >= 0 && _lastClicked < _shown.Count)
                    {
                        int lo = Math.Min(_lastClicked, rowIdx);
                        int hi = Math.Max(_lastClicked, rowIdx);
                        for (int k = lo; k <= hi; k++)
                        {
                            if (targetHide) _hidden.Add(_shown[k].Name); else _hidden.Remove(_shown[k].Name);
                        }
                    }
                    else
                    {
                        if (targetHide) _hidden.Add(_shown[rowIdx].Name); else _hidden.Remove(_shown[rowIdx].Name);
                    }
                    _lastClicked = rowIdx;
                    RefreshAll();
                };
                _rowsPanel.Children.Add(row);
            }
        }

        private static Button MakeButton(string text, bool hot = false)
        {
            var b = new Button();
            StyleButton(b, text, hot);
            return b;
        }

        private static void StyleButton(Button b, string text, bool hot)
        {
            b.Content = text;
            b.Padding = new Thickness(10, 4, 10, 4);
            b.FontFamily = RodaFonts.Small;
            b.FontSize = RodaFonts.SmallSize;
            string key = hot && Application.Current?.TryFindResource("RodaButtonHot") != null ? "RodaButtonHot" : "RodaButton";
            if (Application.Current?.TryFindResource(key) != null)
                b.SetResourceReference(StyleProperty, key);
        }
    }
}
#endif
