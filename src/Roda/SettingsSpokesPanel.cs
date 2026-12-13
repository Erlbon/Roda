using ManagedShell.Common.Helpers;
using ManagedShell.Common.Logging;
using Roda.Common;
using Roda.Common.Localization;
using Roda.Common.Spokes;
using Roda.Common.Updates;
using Roda.MenuBar.Spokes;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace Roda
{
    // Roda addition (10 Dec 2026, Spoke Manager first slice: 2621A 2623B 2624A 2626A 2629A 2630A 2670A 2671A 2672C): the
    // "Spokes" page, before Updates, built in code so SettingsUI.xaml stays as it is. One row per part: its name (which
    // opens a short page: version, size, licence, repository, what in Roda needs it), what it does, its state, and Add,
    // Update or Remove. "Get Roda's QEMU..." opens it at QEMU (2671A).
    //
    // Nothing runs by itself (card 411): sizes and updates show after "Check for updates" (here or on the Updates page,
    // the same one check, 2624A); Add and Update ask once, with the size, before anything is downloaded. In RodaPE the
    // page shows what is on the stick, read-only (2629A).
    public partial class SettingsUI
    {
        internal TabItem TabSpokes { get; private set; }
        private StackPanel _pnlSpokeRows;
        private TextBlock _txtSpokesStatus, _txtSpokesLooked;
        private Button _btnSpokesCheck, _btnSpokesUpdateAll;
        private string _spokeHighlight;
        private readonly HashSet<string> _spokeOpen = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _spokeProgress = new Dictionary<string, string>(StringComparer.Ordinal);
        private bool _spokeBusy;

        private void loadSpokes()
        {
            if (!(TabUpdates.Parent is TabControl tabs)) return;
#if !RODAPE
            SpokeManager.Instance.RodaVersion = Roda.Updates.RodaUpdater.RunningVersion;   // as Roda's own update sees it
#endif
            var page = new StackPanel { Orientation = Orientation.Vertical };
            page.Children.Add(new TextBlock { Text = DisplayString.Translate("Spokes and parts"), Style = TryFindResource("SettingGroupHeader") as Style });
            page.Children.Add(new TextBlock
            {
                Text = SpokeManager.ReadOnly
                    ? DisplayString.Translate("What is on this stick. Parts are added and removed on the PC that builds the stick.")
                    : DisplayString.Translate("Roda's engines (Spokes), Roda's own extra pieces and programs we build. Each comes from its own GitHub release and is checked before it is put in place. Nothing is fetched until you press Add or Update; sizes and updates show after Check for updates."),
                Margin = new Thickness(5, 2, 5, 8),
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = 560,
                HorizontalAlignment = HorizontalAlignment.Left,
            });
            _pnlSpokeRows = new StackPanel { Orientation = Orientation.Vertical };
            page.Children.Add(_pnlSpokeRows);

#if !RODAPE
            {
                var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(5, 8, 5, 2) };
                _btnSpokesCheck = new Button { Content = "Check for updates", Padding = new Thickness(10, 2, 10, 2), ToolTip = "Asks GitHub for the newest Roda and every part now. Roda also looks once a day by itself." };
                _btnSpokesCheck.Click += async (s, e) => await checkForUpdates();
                row.Children.Add(_btnSpokesCheck);
                _btnSpokesUpdateAll = new Button { Content = "Update all", Padding = new Thickness(10, 2, 10, 2), Margin = new Thickness(6, 0, 0, 0), IsEnabled = false, ToolTip = "Updates every part that has a newer release." };
                _btnSpokesUpdateAll.Click += async (s, e) => await updateAllParts(includeRoda: false);
                row.Children.Add(_btnSpokesUpdateAll);
                _txtSpokesLooked = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0), Opacity = 0.8 };
                row.Children.Add(_txtSpokesLooked);
                page.Children.Add(row);
            }
#endif
            _txtSpokesStatus = new TextBlock { Margin = new Thickness(5, 2, 5, 8), TextWrapping = TextWrapping.Wrap, MaxWidth = 560, Opacity = 0.8, HorizontalAlignment = HorizontalAlignment.Left };
            page.Children.Add(_txtSpokesStatus);

            TabSpokes = new TabItem { Header = "Spokes", Content = new ScrollViewer { Content = page, VerticalScrollBarVisibility = ScrollBarVisibility.Auto } };
            tabs.Items.Insert(tabs.Items.IndexOf(TabUpdates), TabSpokes);

            SpokeManager.Instance.Changed += onSpokesChanged;
            Closed += (s, e) => SpokeManager.Instance.Changed -= onSpokesChanged;
            showSpokes();
        }

        private void onSpokesChanged(string id) => Dispatcher.BeginInvoke(new Action(() =>
        {
            showSpokes();
#if !RODAPE
            showPartUpdates();
#endif
        }));

        /// <summary>Shows the Spokes page, at a part when one is named ("Get Roda's QEMU...").</summary>
        public void ShowSpokes(string id)
        {
            if (TabSpokes == null) return;
            TabSpokes.IsSelected = true;
            _spokeHighlight = string.IsNullOrEmpty(id) ? null : id;
            if (_spokeHighlight != null) _spokeOpen.Add(_spokeHighlight);
            showSpokes();
        }

        private void showSpokes()
        {
            if (_pnlSpokeRows == null) return;
            var manager = SpokeManager.Instance;
            _pnlSpokeRows.Children.Clear();
            FrameworkElement highlighted = null;
            foreach (var part in manager.Parts)
            {
                var row = spokeRow(part, manager.StateOf(part));
                _pnlSpokeRows.Children.Add(row);
                if (part.Id == _spokeHighlight) highlighted = row;
            }
            if (highlighted != null) Dispatcher.BeginInvoke(new Action(highlighted.BringIntoView), System.Windows.Threading.DispatcherPriority.Loaded);

            if (_txtSpokesLooked != null)
                _txtSpokesLooked.Text = manager.LastLooked == null
                    ? DisplayString.Translate("Last looked: never")
                    : string.Format(DisplayString.Translate("Last looked: {0}"), manager.LastLooked.Value.ToString("HH:mm"));
#if !RODAPE
            if (_btnSpokesUpdateAll != null) _btnSpokesUpdateAll.IsEnabled = !_spokeBusy && manager.UpdatesReady().Count > 0;
            if (_btnSpokesCheck != null) _btnSpokesCheck.IsEnabled = !_spokeBusy && (_btnCheck == null || _btnCheck.IsEnabled);
#endif
        }

        private Border spokeRow(PartEntry part, PartState state)
        {
            var muted = TryFindResource("SettingsMutedText") as Brush ?? Brushes.Gray;
            var grid = new Grid { Margin = new Thickness(5, 4, 5, 4) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var left = new StackPanel { Orientation = Orientation.Vertical, MaxWidth = 380, HorizontalAlignment = HorizontalAlignment.Left };
            var name = new TextBlock { FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
            var link = new Hyperlink(new Run(part.ShownName)) { ToolTip = DisplayString.Translate("Show its version, size, licence and repository") };
            link.Click += (s, e) =>
            {
                if (!_spokeOpen.Remove(part.Id)) _spokeOpen.Add(part.Id);
                showSpokes();
            };
            name.Inlines.Add(link);
            left.Children.Add(name);
            if (!string.IsNullOrEmpty(part.About))
                left.Children.Add(new TextBlock { Text = DisplayString.Translate(part.About), TextWrapping = TextWrapping.Wrap, Foreground = muted });
            var stateLine = new TextBlock { Text = stateText(part, state), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) };
            left.Children.Add(stateLine);
            if (_spokeProgress.TryGetValue(part.Id, out string progress))
                left.Children.Add(new TextBlock { Text = progress, TextWrapping = TextWrapping.Wrap, Opacity = 0.8 });
            if (_spokeOpen.Contains(part.Id)) left.Children.Add(spokeDetails(part, state, muted));
            Grid.SetColumn(left, 0);
            grid.Children.Add(left);

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(10, 0, 0, 0) };
#if !RODAPE
            if (state.CanAdd) buttons.Children.Add(spokeButton("Add", () => addOrUpdatePart(part)));
            if (state.CanUpdate) buttons.Children.Add(spokeButton("Update", () => addOrUpdatePart(part)));
            if (state.CanRemove) buttons.Children.Add(spokeButton("Remove", () => removePart(part)));
#endif
            Grid.SetColumn(buttons, 1);
            grid.Children.Add(buttons);

            var border = new Border
            {
                Child = grid,
                BorderThickness = new Thickness(0, 0, 0, 1),
                BorderBrush = new SolidColorBrush(Color.FromArgb(40, 128, 128, 128)),
                Padding = new Thickness(0, 2, 0, 4),
            };
            if (part.Id == _spokeHighlight)
            {
                border.Background = new SolidColorBrush(Color.FromArgb(40, 0, 120, 215));
                border.BorderThickness = new Thickness(2, 0, 0, 1);
                border.BorderBrush = SystemColors.HighlightBrush;
            }
            return border;
        }

        private static string stateText(PartEntry part, PartState s)
        {
            string text;
            switch (s.Status)
            {
                case PartStatus.BuiltIn:
                    text = DisplayString.Translate("Built into Roda: it is updated with Roda.");
                    break;
                case PartStatus.Installed when s.OwnSetup:
                    // 2625B: a Spoke its own setup put here; its own setup updates and removes it
                    text = s.Installed != null
                        ? string.Format(DisplayString.Translate("Installed by its own setup: {0}. Its own setup updates and removes it."), s.Installed)
                        : DisplayString.Translate("Installed by its own setup. Its own setup updates and removes it.");
                    break;
                case PartStatus.Installed:
                    text = s.Installed != null
                        ? string.Format(DisplayString.Translate("Installed: {0}."), s.Installed)
                        : DisplayString.Translate("Installed (it came with Roda's setup or was put there by hand).");
                    if (s.NewerNeedsRoda && s.Available != null)
                        text += " " + string.Format(DisplayString.Translate("{0} is out, but it needs a newer Roda: update Roda first."), s.Available);
                    break;
                case PartStatus.UpdateReady:
                    text = string.Format(DisplayString.Translate("Installed: {0}. Update ready: {1} ({2})."), s.Installed, s.Available, UpdateRules.SizeText(s.Size));
                    break;
                case PartStatus.NotInstalled:
                    text = s.Size > 0
                        ? string.Format(DisplayString.Translate("Not installed: {0}, {1}."), s.Available, UpdateRules.SizeText(s.Size))
                        : DisplayString.Translate("Not installed.");
                    break;
                case PartStatus.NotReleased:
                    text = DisplayString.Translate("Not released yet.");
                    break;
                case PartStatus.NeedsNewerRoda:
                    text = DisplayString.Translate("Needs a newer Roda: update Roda first.");
                    break;
                case PartStatus.NotForThisRoda:
                    text = DisplayString.Translate("Not for this Roda.");
                    break;
                default:
                    text = "";
                    break;
            }
            if (s.LookupError != null)
                text += " " + string.Format(DisplayString.Translate("Could not look it up: {0}."), DisplayString.Translate(s.LookupError));
            return text;
        }

        // 2621A: each name opens a short page: version, size, licence, repository, what in Roda needs it
        private FrameworkElement spokeDetails(PartEntry part, PartState state, Brush muted)
        {
            var panel = new StackPanel { Margin = new Thickness(12, 4, 0, 2) };
            void line(string label, string value)
            {
                if (string.IsNullOrEmpty(value)) return;
                panel.Children.Add(new TextBlock { Text = $"{DisplayString.Translate(label)}: {value}", TextWrapping = TextWrapping.Wrap, Foreground = muted });
            }
            var manager = SpokeManager.Instance;
            var record = manager.Records.Get(part.Id);
            line("Version", state.Installed?.ToString() ?? (state.Status == PartStatus.Installed ? DisplayString.Translate("not known") : null));
            if (record != null) line("Installed", record.When.ToString("d MMM yyyy HH:mm"));
            if (state.Available != null) line("Newest release", state.Available.ToString());
            if (state.Size > 0) line("Size", UpdateRules.SizeText(state.Size));
            line("Licence", part.Licence == null ? null : DisplayString.Translate(part.Licence));
            if (part.NeededBy != null) line("Needed by", DisplayString.Translate(part.NeededBy));
            if (part.IsSeparate) line("Folder", manager.PlaceOf(part).Folder);
            if (part.Repository != null)
            {
                var repo = new TextBlock { TextWrapping = TextWrapping.Wrap, Foreground = muted };
                repo.Inlines.Add(new Run(DisplayString.Translate("Repository") + ": "));
                string url = "https://github.com/" + part.Repository;
                var link = new Hyperlink(new Run("github.com/" + part.Repository)) { ToolTip = url };
                link.Click += (s, e) => ShellHelper.StartProcess(url);
                repo.Inlines.Add(link);
                panel.Children.Add(repo);
            }
            return panel;
        }

#if !RODAPE
        private Button spokeButton(string text, Func<Task> click)
        {
            var b = new Button { Content = text, Padding = new Thickness(10, 2, 10, 2), Margin = new Thickness(0, 0, 6, 0), IsEnabled = !_spokeBusy };
            b.Click += async (s, e) => await click();
            return b;
        }

        // Add and Update (2621A): looked up first when no check has run, then one question with the size (411)
        private async Task addOrUpdatePart(PartEntry part)
        {
            var manager = SpokeManager.Instance;
            setSpokeBusy(true);
            try
            {
                var lookup = manager.LookupOf(part);
                if (lookup == null || lookup.Error != null)
                {
                    showSpokeProgress(part.Id, DisplayString.Translate("Asking GitHub..."));
                    lookup = await manager.LookUpAsync(part);
                }
                var state = manager.StateOf(part);
                if (!state.CanAdd && !state.CanUpdate || lookup.File == null)
                {
                    showSpokeProgress(part.Id, null);
                    return;
                }
                // 2773: the first part put in the Roda folder asks where that is, once
                if (manager.InRodaFolder(part) && !Roda.MenuBar.RodaFolderQuestion.EnsureChosen(this))
                {
                    showSpokeProgress(part.Id, null);
                    return;
                }
                string folder = manager.FolderOf(part);
                bool yes = await askAsync(
                    string.Format(DisplayString.Translate("Download {0} {1} ({2}) from github.com/{3} and put it in {4}?"),
                        part.ShownName, lookup.Release.Version?.ToString() ?? lookup.Release.Tag, UpdateRules.SizeText(lookup.File.Size), lookup.Release.Repository, folder),
                    state.CanUpdate ? DisplayString.Translate("Update a part") : DisplayString.Translate("Add a part"),
                    DisplayString.Translate("Download"));
                if (!yes) { showSpokeProgress(part.Id, null); return; }
                await installPart(part);
            }
            finally
            {
                setSpokeBusy(false);
            }
        }

        /// <summary>Downloads, checks and puts one part in place, with its progress on its row. True when done.</summary>
        private async Task<bool> installPart(PartEntry part)
        {
            string what = string.Format(DisplayString.Translate("Downloading {0}"), part.ShownName);
            showSpokeProgress(part.Id, what + "...");
            var progress = new Progress<double>(p => showSpokeProgress(part.Id, $"{what}... {Math.Round(p * 100)} %"));
            string error = await SpokeManager.Instance.InstallAsync(part, progress);
            if (error != null)
            {
                showSpokeProgress(part.Id, string.Format(DisplayString.Translate("Not put in place: {0}."), DisplayString.Translate(error)));
                return false;
            }
            showSpokeProgress(part.Id, string.Format(DisplayString.Translate("{0} matches the release's SHA256SUMS and is in place."), part.ShownName));
            afterPartChanged(part);
            return true;
        }

        // Remove (2630A): settings and data stay unless the tick is set
        private Task removePart(PartEntry part)
        {
            var manager = SpokeManager.Instance;
            var window = new SpokeRemoveWindow(this, part, manager.FolderOf(part), manager.DataFolderOf(part));
            if (window.ShowDialog() != true) return Task.CompletedTask;
            string error = manager.Remove(part, window.AlsoData);
            showSpokeProgress(part.Id, error == null
                ? string.Format(DisplayString.Translate("{0} is removed."), part.ShownName)
                : string.Format(DisplayString.Translate("Not removed: {0}."), DisplayString.Translate(error)));
            afterPartChanged(part);
            return Task.CompletedTask;
        }

        /// <summary>2624A: updates every part with a newer release (and then Roda, when asked and ready), after one question.</summary>
        private async Task updateAllParts(bool includeRoda)
        {
            var manager = SpokeManager.Instance;
            var parts = manager.UpdatesReady();
            bool roda = includeRoda && Roda.Updates.UpdateLook.Found?.Setup != null && Roda.Updates.RodaUpdater.InstalledWithSetup;
            if (parts.Count == 0 && !roda) return;
            long size = parts.Sum(p => manager.StateOf(p).Size) + (roda ? Roda.Updates.UpdateLook.Found.Setup.Size : 0);
            var names = parts.Select(p => p.ShownName).ToList();
            if (roda) names.Add("Roda " + Roda.Updates.UpdateLook.Found.Version);
            bool yes = await askAsync(
                string.Format(DisplayString.Translate("Download and put in place: {0} ({1} in all)?"), string.Join(", ", names), UpdateRules.SizeText(size))
                + (roda ? " " + DisplayString.Translate("Roda itself is updated last: it closes and starts again.") : ""),
                DisplayString.Translate("Update all"), DisplayString.Translate("Download"));
            if (!yes) return;
            setSpokeBusy(true);
            try
            {
                foreach (var part in parts) await installPart(part);
            }
            finally
            {
                setSpokeBusy(false);
            }
            if (roda) await updateNow();
        }

        /// <summary>What a part's change does at once: the wheel reads its picture list again.</summary>
        private void afterPartChanged(PartEntry part)
        {
            if (part.Id == "wallpapers")
            {
                Roda.DynamicDesktop.Wallpaper.WheelPictureFiles.Reset();
                showWheelNow();   // the "missing" line and its "Get it..." go once the pictures are there
            }
        }

        private void showSpokeProgress(string id, string text)
        {
            if (string.IsNullOrEmpty(text)) _spokeProgress.Remove(id); else _spokeProgress[id] = text;
            showSpokes();
        }

        private void setSpokeBusy(bool busy)
        {
            _spokeBusy = busy;
            showSpokes();
        }

        private Task<bool> askAsync(string message, string title, string ok)
        {
            var done = new TaskCompletionSource<bool>();
            RodaMessage.ShowOkCancel(this, message, title, RodaMessageImage.Default, ok, DisplayString.Translate("Cancel"), result => done.TrySetResult(result == true));
            return done.Task;
        }

        /// <summary>The parts' share of the Updates page's answer (2624A): what is ready, with Update and "Update all".</summary>
        private void showPartUpdates()
        {
            if (_pnlPartUpdates == null) return;
            var manager = SpokeManager.Instance;
            _pnlPartUpdates.Children.Clear();
            if (manager.LastLooked == null) { _pnlPartUpdates.Visibility = Visibility.Collapsed; return; }
            _pnlPartUpdates.Visibility = Visibility.Visible;
            var ready = manager.UpdatesReady();
            var failed = manager.Parts.Where(p => p.IsSeparate && manager.LookupOf(p)?.Error != null).ToList();
            var held = manager.Parts.Where(p => manager.StateOf(p).NewerNeedsRoda).ToList();
            if (ready.Count == 0)
                _pnlPartUpdates.Children.Add(new TextBlock { Text = DisplayString.Translate("Parts: every installed part is the newest."), TextWrapping = TextWrapping.Wrap, MaxWidth = 460, HorizontalAlignment = HorizontalAlignment.Left });
            foreach (var part in ready)
            {
                var s = manager.StateOf(part);
                var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 2) };
                row.Children.Add(new TextBlock
                {
                    Text = string.Format(DisplayString.Translate("{0}: {1} is out ({2}); this PC has {3}."), part.ShownName, s.Available, UpdateRules.SizeText(s.Size), s.Installed),
                    VerticalAlignment = VerticalAlignment.Center,
                    TextWrapping = TextWrapping.Wrap,
                    MaxWidth = 380,
                });
                row.Children.Add(spokeButton("Update", () => addOrUpdatePart(part)));
                ((Button)row.Children[1]).Margin = new Thickness(8, 0, 0, 0);
                _pnlPartUpdates.Children.Add(row);
            }
            foreach (var part in held)
                _pnlPartUpdates.Children.Add(new TextBlock { Text = string.Format(DisplayString.Translate("{0}: {1} is out, but it needs a newer Roda: update Roda first."), part.ShownName, manager.StateOf(part).Available), TextWrapping = TextWrapping.Wrap, MaxWidth = 460, HorizontalAlignment = HorizontalAlignment.Left, Opacity = 0.8 });
            foreach (var part in failed)
                _pnlPartUpdates.Children.Add(new TextBlock { Text = string.Format(DisplayString.Translate("{0}: could not look it up: {1}."), part.ShownName, DisplayString.Translate(manager.LookupOf(part).Error)), TextWrapping = TextWrapping.Wrap, MaxWidth = 460, HorizontalAlignment = HorizontalAlignment.Left, Opacity = 0.8 });

            bool rodaReady = Roda.Updates.UpdateLook.Found?.Setup != null && Roda.Updates.RodaUpdater.InstalledWithSetup;
            if (ready.Count + (rodaReady ? 1 : 0) >= 2)
            {
                var all = new Button { Content = "Update all", Padding = new Thickness(10, 2, 10, 2), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 4, 0, 0), IsEnabled = !_spokeBusy,
                    ToolTip = "Updates every part with a newer release, then Roda itself (it closes and starts again)." };
                all.Click += async (s, e) => await updateAllParts(includeRoda: true);
                _pnlPartUpdates.Children.Add(all);
            }
            var link = new TextBlock { Margin = new Thickness(0, 4, 0, 0) };
            var open = new Hyperlink(new Run(DisplayString.Translate("Open the Spokes page")));
            open.Click += (s, e) => ShowSpokes(null);
            link.Inlines.Add(open);
            _pnlPartUpdates.Children.Add(link);
        }
#endif
    }

    /// <summary>"Remove Roda's QEMU?" (2630A): the program goes; its settings and data stay unless the tick is set.</summary>
    internal sealed class SpokeRemoveWindow : Window
    {
        private readonly CheckBox _alsoData;

        public bool AlsoData => _alsoData?.IsChecked == true;

        public SpokeRemoveWindow(Window owner, PartEntry part, string folder, string dataFolder)
        {
            Owner = owner;
            Title = string.Format(DisplayString.Translate("Remove {0}?"), part.ShownName);
            SizeToContent = SizeToContent.WidthAndHeight;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ShowInTaskbar = false;
            Background = owner.TryFindResource("SettingsWindowBackground") as Brush ?? SystemColors.WindowBrush;
            var text = owner.TryFindResource("SettingsText") as Brush ?? SystemColors.WindowTextBrush;

            var panel = new StackPanel { Margin = new Thickness(14), MaxWidth = 460 };
            panel.Children.Add(new TextBlock
            {
                Text = string.Format(DisplayString.Translate("{0} is taken away from {1}. You can add it again from the Spokes page."), part.ShownName, folder),
                TextWrapping = TextWrapping.Wrap,
                Foreground = text,
            });
            if (dataFolder != null)
            {
                _alsoData = new CheckBox { Content = DisplayString.Translate("Also remove its settings and data"), IsChecked = false, Margin = new Thickness(0, 10, 0, 0), Foreground = text };
                panel.Children.Add(_alsoData);
                panel.Children.Add(new TextBlock { Text = string.Format(DisplayString.Translate("Its settings and data are in {0}; they stay unless this is ticked."), dataFolder), TextWrapping = TextWrapping.Wrap, Opacity = 0.8, Foreground = text, Margin = new Thickness(0, 2, 0, 0) });
            }
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
            var ok = new Button { Content = DisplayString.Translate("Remove"), IsDefault = true, MinWidth = 90, Height = 26, Margin = new Thickness(0, 0, 8, 0) };
            ok.Click += (s, e) => DialogResult = true;
            buttons.Children.Add(ok);
            buttons.Children.Add(new Button { Content = DisplayString.Translate("Cancel"), IsCancel = true, MinWidth = 90, Height = 26 });
            panel.Children.Add(buttons);
            Content = panel;
        }
    }
}
