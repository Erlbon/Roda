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
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace Roda
{
    // Roda addition (10 Dec 2026, Spoke Manager first slice: 2621A 2623B 2624A 2626A 2629A 2630A 2670A 2671A 2672C): one
    // row per part: its name (which opens a short page: version, size, licence, repository, what in Roda needs it), what
    // it does, its state, and Open, Add, Update or Remove. "Get Roda's QEMU..." opens it at QEMU (2671A). 3011A (13 Dec 2026):
    // the rows sit on "Roda and its parts", under Roda's own row (SettingsUpdatesPanel.cs), not on a page of their own.
    //
    // Add and Update ask once, with the size, before anything is downloaded. In RodaPE the page shows what is on the
    // stick, read-only (2629A).
    public partial class SettingsUI
    {
        private StackPanel _pnlSpokeRows;
        private string _spokeHighlight;
        private readonly HashSet<string> _spokeOpen = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _spokeProgress = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, double> _spokePercent = new Dictionary<string, double>(StringComparer.Ordinal);
        private readonly Dictionary<string, (TextBlock text, ProgressBar bar)> _spokeRowUi = new Dictionary<string, (TextBlock, ProgressBar)>(StringComparer.Ordinal);
        private readonly Dictionary<string, CancellationTokenSource> _spokeCts = new Dictionary<string, CancellationTokenSource>(StringComparer.Ordinal);
        private readonly HashSet<string> _busyParts = new HashSet<string>(StringComparer.Ordinal);
        private bool _batchBusy;

        private void loadSpokes()
        {
#if !RODAPE
            SpokeManager.Instance.RodaVersion = Roda.Updates.RodaUpdater.RunningVersion;   // as Roda's own update sees it
#endif
            if (SpokeManager.ReadOnly)
                pnlParts.Children.Add(new TextBlock
                {
                    Text = DisplayString.Translate("What is on this stick. Parts are added and removed on the PC that builds the stick."),
                    Margin = new Thickness(5, 2, 5, 8),
                    TextWrapping = TextWrapping.Wrap,
                    MaxWidth = 560,
                    HorizontalAlignment = HorizontalAlignment.Left,
                });
#if !RODAPE
            loadAndroidApps();
#endif
            _pnlSpokeRows = new StackPanel { Orientation = Orientation.Vertical };
            pnlParts.Children.Add(_pnlSpokeRows);

            SpokeManager.Instance.Changed += onSpokesChanged;
            Closed += (s, e) => SpokeManager.Instance.Changed -= onSpokesChanged;
            showSpokes();
        }

        private void onSpokesChanged(string id) => Dispatcher.BeginInvoke(new Action(() =>
        {
            showSpokes();
#if !RODAPE
            showUpdateAll();
#endif
        }));

        /// <summary>Shows Roda and its parts, at a part when one is named ("Get Roda's QEMU...").</summary>
        public void ShowSpokes(string id)
        {
            TabUpdates.IsSelected = true;
            _spokeHighlight = string.IsNullOrEmpty(id) ? null : id;
            if (_spokeHighlight != null) _spokeOpen.Add(_spokeHighlight);
            showSpokes();
        }

        private void showSpokes()
        {
            if (_pnlSpokeRows == null) return;
            var manager = SpokeManager.Instance;
            _pnlSpokeRows.Children.Clear();
            _spokeRowUi.Clear();
            FrameworkElement highlighted = null;
            // 3922A 3923A: updates first, then what is installed, then "Add a part" with what is not (not released at the end)
            int shownGroup = 0;
            foreach (var (part, state) in manager.Parts.Select(p => (part: p, state: manager.StateOf(p))).OrderBy(x => groupOf(x.state)))
            {
                int group = groupOf(state);
                if (group >= 2 && shownGroup < 2)
                    _pnlSpokeRows.Children.Add(new TextBlock { Text = DisplayString.Translate("Add a part"), FontWeight = FontWeights.SemiBold, Margin = new Thickness(5, 14, 5, 4) });
                shownGroup = group;
                var row = spokeRow(part, state, group == 3);
                _pnlSpokeRows.Children.Add(row);
                if (part.Id == _spokeHighlight) highlighted = row;
            }
            if (highlighted != null)
            {
                UpdateLayout();   // on a page just opened the rows are not in the window yet, and WPF drops the scroll without a word
                highlighted.BringIntoView();
            }
        }

        // 0 an update is ready, 1 on this PC, 2 can be added, 3 cannot be added now
        private static int groupOf(PartState s) =>
            s.Status == PartStatus.UpdateReady ? 0
            : s.Status == PartStatus.Installed ? 1
            : s.Status == PartStatus.NotInstalled ? 2
            : 3;

        // 3922A: two lines (name, then the first line of what it does) and its state beside them; a click opens the rest
        private Border spokeRow(PartEntry part, PartState state, bool greyed)
        {
            var grid = new Grid { Margin = new Thickness(5, 4, 5, 4), Cursor = Cursors.Hand, Background = Brushes.Transparent,
                ToolTip = DisplayString.Translate("Show its version, size, licence and repository") };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(190) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto, MinWidth = 70 });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.MouseLeftButtonUp += (s, e) =>
            {
                if (!_spokeOpen.Remove(part.Id)) _spokeOpen.Add(part.Id);
                showSpokes();
            };

            var left = new StackPanel { Orientation = Orientation.Vertical, VerticalAlignment = VerticalAlignment.Top };
            var name = new TextBlock { FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
            if (state.Status == PartStatus.UpdateReady)
                name.Inlines.Add(NewsDot());
            name.Inlines.Add(new Run(part.ShownName));
            left.Children.Add(name);
            if (!string.IsNullOrEmpty(part.About))
            {
                string about = DisplayString.Translate(part.About);
                left.Children.Add(Muted(new TextBlock { Text = about, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = about }));
            }
            Grid.SetColumn(left, 0);
            grid.Children.Add(left);

            var stateLine = new TextBlock { Text = stateText(part, state), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Top,
                FontWeight = state.Status == PartStatus.UpdateReady ? FontWeights.SemiBold : FontWeights.Normal };
            Grid.SetColumn(stateLine, 1);
            grid.Children.Add(stateLine);

            var under = new StackPanel { Orientation = Orientation.Vertical };
            var progressText = new TextBlock
            {
                Text = _spokeProgress.TryGetValue(part.Id, out string progress) ? progress : "",
                TextWrapping = TextWrapping.Wrap,
                Opacity = 0.8,
                Visibility = string.IsNullOrEmpty(progress) ? Visibility.Collapsed : Visibility.Visible,
            };
            var progressBar = new ProgressBar
            {
                Height = 6,
                Minimum = 0,
                Maximum = 100,
                Margin = new Thickness(0, 3, 0, 2),
                MaxWidth = 340,
                HorizontalAlignment = HorizontalAlignment.Left,
                Value = _spokePercent.TryGetValue(part.Id, out double pct) ? Math.Clamp(pct * 100, 0, 100) : 0,
                Visibility = _busyParts.Contains(part.Id) ? Visibility.Visible : Visibility.Collapsed,
            };
            under.Children.Add(progressText);
            under.Children.Add(progressBar);
            _spokeRowUi[part.Id] = (progressText, progressBar);
            if (_spokeOpen.Contains(part.Id)) under.Children.Add(spokeDetails(part, state));
            Grid.SetRow(under, 1);
            Grid.SetColumnSpan(under, 3);
            grid.Children.Add(under);
            if (greyed) grid.Opacity = 0.6;

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(10, 0, 0, 0) };
#if !RODAPE
            bool partBusy = _busyParts.Contains(part.Id);
            if (partBusy && _spokeCts.TryGetValue(part.Id, out var partCts))
            {
                var cancel = new Button { Content = DisplayString.Translate("Cancel"), Padding = new Thickness(10, 2, 10, 2), Margin = new Thickness(0, 0, 6, 0) };
                cancel.Click += (s, e) => partCts.Cancel();
                buttons.Children.Add(cancel);
            }
            else
            {
                if (part.Opens && SpokeManager.Instance.IsThere(part)) buttons.Children.Add(spokeButton("Open", () => openPart(part), partBusy));
                if (state.CanAdd) buttons.Children.Add(spokeButton("Add", () => addOrUpdatePart(part), partBusy));
                if (state.CanUpdate) buttons.Children.Add(spokeButton("Update", () => addOrUpdatePart(part), partBusy));
                if (state.CanRemove && !SpokeManager.Instance.IsNeeded(part)) buttons.Children.Add(spokeButton("Remove", () => removePart(part), partBusy));
            }
#endif
            Grid.SetColumn(buttons, 2);
            grid.Children.Add(buttons);

            var border = new Border
            {
                Child = grid,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(0, 2, 0, 4),
            };
            border.SetResourceReference(Border.BorderBrushProperty, "SettingsButtonBorder");
            if (part.Id == _spokeHighlight)
            {
                border.SetResourceReference(Border.BackgroundProperty, "SettingsTabHoverBackground");
                border.SetResourceReference(Border.BorderBrushProperty, "SettingsTabSelectedMarker");
                border.BorderThickness = new Thickness(2, 0, 0, 1);
            }
            return border;
        }

        private static TextBlock Muted(TextBlock text)
        {
            text.SetResourceReference(TextBlock.ForegroundProperty, "SettingsMutedText");
            return text;
        }

        /// <summary>The dot before a name there is news about.</summary>
        private static Run NewsDot()
        {
            var dot = new Run("\u25CF ");
            dot.SetResourceReference(TextElement.ForegroundProperty, "SettingsTabSelectedMarker");
            return dot;
        }

        private static string stateText(PartEntry part, PartState s)
        {
            string text;
            switch (s.Status)
            {
                case PartStatus.Installed when s.OwnSetup:
                    // 2625B: a Spoke its own setup put here; its own setup updates and removes it
                    text = s.Installed != null
                        ? string.Format(DisplayString.Translate("Installed by its own setup: {0}. Its own setup updates and removes it."), s.Installed)
                        : DisplayString.Translate("Installed by its own setup. Its own setup updates and removes it.");
                    break;
                case PartStatus.Installed:
                    text = s.InstalledName != null
                        ? string.Format(DisplayString.Translate("Installed: {0}."), s.InstalledName)
                        : DisplayString.Translate("Installed (it came with Roda's setup or was put there by hand).");
                    if (s.NewerNeedsRoda)
                        text += " " + string.Format(DisplayString.Translate("{0} is out, but it needs a newer Roda: update Roda first."), s.AvailableName);
                    break;
                case PartStatus.UpdateReady:
                    text = string.Format(DisplayString.Translate("Installed: {0}. Update ready: {1} ({2})."), s.InstalledName, s.AvailableName, UpdateRules.SizeText(s.Size));
                    break;
                case PartStatus.NotInstalled:
                    text = s.Size > 0
                        ? string.Format(DisplayString.Translate("Not installed: {0}, {1}."), s.AvailableName, UpdateRules.SizeText(s.Size))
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
        private FrameworkElement spokeDetails(PartEntry part, PartState state)
        {
            var panel = new StackPanel { Margin = new Thickness(12, 4, 0, 2) };
            void line(string label, string value)
            {
                if (string.IsNullOrEmpty(value)) return;
                panel.Children.Add(Muted(new TextBlock { Text = $"{DisplayString.Translate(label)}: {value}", TextWrapping = TextWrapping.Wrap }));
            }
            var manager = SpokeManager.Instance;
            var record = manager.Records.Get(part.Id);
            line("Version", state.InstalledName ?? (state.Status == PartStatus.Installed ? DisplayString.Translate("not known") : null));
            if (record != null) line("Installed", record.When.ToString("d MMM yyyy HH:mm"));
            line("Newest release", state.AvailableName);
            if (state.Size > 0) line("Size", UpdateRules.SizeText(state.Size));
            line("Licence", part.Licence == null ? null : DisplayString.Translate(part.Licence));
            if (part.NeededBy != null) line("Needed by", DisplayString.Translate(part.NeededBy));
            line("Folder", manager.PlaceOf(part).Folder);
            if (part.Repository != null)
            {
                var repo = Muted(new TextBlock { TextWrapping = TextWrapping.Wrap });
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
        private Button spokeButton(string text, Func<Task> click, bool disabled = false)
        {
            var b = new Button { Content = text, Padding = new Thickness(10, 2, 10, 2), Margin = new Thickness(0, 0, 6, 0), IsEnabled = !disabled };
            b.Click += async (s, e) => await click();
            return b;
        }

        // a Spoke with a window of its own, from the folder it is in (its own setup's folder too)
        private Task openPart(PartEntry part)
        {
            string folder = SpokeManager.Instance.PlaceOf(part).Folder;
            string workIn = folder;
            if (part.AsksFolder != null)
            {
                var dlg = new Microsoft.Win32.OpenFolderDialog { Title = DisplayString.Translate(part.AsksFolder) };
                if (dlg.ShowDialog(this) != true) return Task.CompletedTask;
                workIn = dlg.FolderName;
            }
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(System.IO.Path.Combine(folder, part.Check)) { UseShellExecute = true, WorkingDirectory = workIn })?.Dispose();
                showSpokeProgress(part.Id, null);
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception || ex is System.IO.FileNotFoundException)
            {
                ShellLogger.Warning($"Spokes: {part.Id} did not start: {ex.Message}");
                showSpokeProgress(part.Id, string.Format(DisplayString.Translate("{0} did not start"), part.ShownName));
            }
            return Task.CompletedTask;
        }

        /// <summary>A part's Add, started from outside this page: the same question, progress and failure on its row.</summary>
        public async Task AddSpoke(string id)
        {
            var part = SpokeManager.Instance.Find(id);
            if (part != null && !_busyParts.Contains(part.Id)) await addOrUpdatePart(part);
        }

        /// <summary>3954A: adds the parts not on this PC yet, after one question that gives their size together (411).</summary>
        public async Task AddSpokes(string[] ids)
        {
            var manager = SpokeManager.Instance;
            var parts = ids.Select(manager.Find).Where(p => p != null && !manager.IsThere(p)).ToList();
            if (parts.Count == 0 || _batchBusy) return;
            _batchBusy = true;
            showUpdateAll();
            try
            {
                foreach (var part in parts)
                {
                    showSpokeProgress(part.Id, DisplayString.Translate("Asking GitHub..."));
                    if (manager.LookupOf(part) is not { Error: null }) await manager.LookUpAsync(part);
                    showSpokeProgress(part.Id, null);
                }
                // a part with no release, or a failed look-up, says so on its own row
                var ready = parts.Where(p => manager.StateOf(p).CanAdd && manager.LookupOf(p)?.File != null).ToList();
                if (ready.Count == 0) return;
                bool yes = await askAsync(
                    string.Format(DisplayString.Translate("Download {0} ({1}) from github.com/{2}?"), string.Join(", ", ready.Select(p => p.ShownName)),
                        UpdateRules.SizeText(ready.Sum(p => manager.StateOf(p).Size)), string.Join(", github.com/", ready.Select(p => manager.LookupOf(p).Release.Repository).Distinct()))
                        + dotNetToo(ready),
                    DisplayString.Translate("Add a part"), DisplayString.Translate("Download"));
                if (!yes) return;
                var tasks = ready.Select(installPart).ToList();
                await Task.WhenAll(tasks);
            }
            finally
            {
                _batchBusy = false;
                showUpdateAll();
            }
        }

        // what else a Spoke without its own .NET brings the first time, or with a newer .NET
        internal static string dotNetToo(IReadOnlyCollection<PartEntry> parts)
        {
            long size = SpokeManager.Instance.DotNetWith(parts);
            return size == 0 ? "" : " " + string.Format(DisplayString.Translate("Microsoft's .NET ({0}) comes with it, one copy for all the Spokes that use it."), UpdateRules.SizeText(size));
        }

        // Add and Update (2621A): looked up first when no check has run, then one question with the size (411)
        private async Task<bool> addOrUpdatePart(PartEntry part, PartEntry neededBy = null)
        {
            var manager = SpokeManager.Instance;
            // 3664A: a part that needs another (PhoneBox needs scrcpy's adb) adds that one first, with its own question
            if (manager.MissingFor(part) is { } needed && !await addOrUpdatePart(needed, part)) return false;
            if (!_busyParts.Add(part.Id)) return false;
            showSpokes();
            try
            {
                var lookup = manager.LookupOf(part);
                if (lookup == null || (lookup.Error != null && lookup.File == null))
                {
                    showSpokeProgress(part.Id, DisplayString.Translate("Asking GitHub..."));
                    lookup = await manager.LookUpAsync(part);
                }
                var state = manager.StateOf(part);
                if (!state.CanAdd && !state.CanUpdate || lookup.File == null)
                {
                    showSpokeProgress(part.Id, null);
                    return false;
                }
                // 2773: the first part put in the Roda folder asks where that is, once
                if (manager.InRodaFolder(part) && !Roda.MenuBar.RodaFolderQuestion.EnsureChosen(this))
                {
                    showSpokeProgress(part.Id, null);
                    return false;
                }
                string folder = manager.FolderOf(part);
                bool yes = await askAsync(
                    (neededBy == null ? "" : string.Format(DisplayString.Translate("{0} needs {1}."), neededBy.ShownName, part.ShownName) + " ") +
                    string.Format(DisplayString.Translate(part.Packages.Count > 0 ? "Download {0} {1} ({2}) from {3} and put it in {4}?" : "Download {0} {1} ({2}) from github.com/{3} and put it in {4}?"),
                        part.ShownName, state.AvailableName ?? lookup.Release.Tag, UpdateRules.SizeText(lookup.File.Size),
                        part.Packages.Count > 0 ? new Uri(part.Packages[0].Url).Host : lookup.Release.Repository, folder) + dotNetToo(new[] { part }),
                    state.CanUpdate ? DisplayString.Translate("Update a part") : DisplayString.Translate("Add a part"),
                    DisplayString.Translate("Download"));
                if (!yes) { showSpokeProgress(part.Id, null); return false; }
                return await installPart(part);
            }
            finally
            {
                _busyParts.Remove(part.Id);
                showSpokes();
                showUpdateAll();
            }
        }

        /// <summary>Downloads, checks and puts one part in place, updating only its own row in place with progress and Cancel.</summary>
        private async Task<bool> installPart(PartEntry part)
        {
            if (!await StopIfRunning(this, part)) { showSpokeProgress(part.Id, null); return false; }
            string what = string.Format(DisplayString.Translate("Downloading {0}"), part.ShownName);
            var cts = new CancellationTokenSource();
            _spokeCts[part.Id] = cts;
            bool addedBusy = _busyParts.Add(part.Id);
            showSpokes();
            showSpokeProgress(part.Id, what + "...");
            var progress = new Progress<double>(p => showSpokePercent(part.Id, $"{what}... {Math.Round(p * 100)} %", p));
            // a Progress, as above: BeginInvoke can put the last stage after the result, and the row then says "Installing..." for good
            IProgress<string> stage = new Progress<string>(s => showSpokeProgress(part.Id, s == "Downloading" ? what + "..." : DisplayString.Translate(s)));
            try
            {
                string error = await SpokeManager.Instance.InstallAsync(part, progress, cts.Token, stage.Report);
                if (error != null)
                {
                    showSpokeProgress(part.Id, string.Format(DisplayString.Translate("Not put in place: {0}."), DisplayString.Translate(error).TrimEnd('.')));
                    return false;
                }
                showSpokeProgress(part.Id, string.Format(DisplayString.Translate("{0} is verified and ready."), part.ShownName));
                afterPartChanged(part);
                if (part.Id == "aliquid") await Task.Run(Roda.Common.Aliquid.AliquidPrograms.RenewHelper);
                return true;
            }
            catch (OperationCanceledException)
            {
                showSpokeProgress(part.Id, DisplayString.Translate("Update cancelled."));
                return false;
            }
            finally
            {
                _spokeCts.Remove(part.Id);
                _spokePercent.Remove(part.Id);
                cts.Dispose();
                if (addedBusy) _busyParts.Remove(part.Id);
                showSpokes();
                showUpdateAll();
            }
        }

        // Remove (2630A): settings and data stay unless the tick is set
        private async Task removePart(PartEntry part)
        {
            var manager = SpokeManager.Instance;
            var window = new SpokeRemoveWindow(this, part, manager.FolderOf(part), manager.DataFolderOf(part));
            if (window.ShowDialog() != true) return;
            if (!await StopIfRunning(this, part)) return;
            bool alsoData = window.AlsoData;
            string error = null;
#if !RODAPE
            // Struo's scheduled task goes first: it would else look for the scripts every minute
            if (part.Id == "struo" && System.IO.File.Exists(System.IO.Path.Combine(manager.FolderOf(part) ?? "", "dispatcher", "uninstall.ps1")))
                error = await Roda.FeatureDesktops.FeatureDesktopHost.AiDispatcherChange(install: false);
#endif
            error ??= await Task.Run(() => manager.Remove(part, alsoData));   // the part's own uninstaller can take minutes
            showSpokeProgress(part.Id, error == null
                ? string.Format(DisplayString.Translate("{0} is removed."), part.ShownName)
                : string.Format(DisplayString.Translate("Not removed: {0}."), DisplayString.Translate(error).TrimEnd('.')));
            afterPartChanged(part);
        }

        // 3253A: a running program cannot be replaced or deleted; ask, then stop it (nothing starts again until it is needed)
        internal static async Task<bool> StopIfRunning(Window owner, PartEntry part)
        {
            // PhoneBox's agent is ended without a question: Roda starts it again when the part changes (3663A, 3665A)
            if (part.Id == "phonebox")
            {
                await Roda.ActionCentre.InfoScreenAgent.StopAsync(SpokeManager.Instance.FolderOf(part));
                return true;
            }
            if (part.Id == "aliquid") await Roda.Common.Aliquid.AliquidPrograms.CloseWindowsAsync(SpokeManager.Instance.FolderOf(part));
            string question = SpokeManager.RunningQuestion?.Invoke(part.Id);
            if (question == null) return true;
            if (!await RodaMessage.AskAsync(owner, DisplayString.Translate(question), DisplayString.Translate("Garrio is running"),
                    RodaMessageImage.Default, DisplayString.Translate("Stop and continue"))) return false;
            await SpokeManager.StopRunning();
            return true;
        }

        /// <summary>2624A: updates every part with a newer release and the Android apps (and then Roda, when asked and ready), after
        /// one question.</summary>
        private async Task updateAllParts(bool includeRoda)
        {
            var manager = SpokeManager.Instance;
            var parts = manager.UpdatesReady();
            bool roda = includeRoda && Roda.Updates.UpdateLook.Found?.Setup != null && Roda.Updates.RodaUpdater.InstalledWithSetup;
            var apps = Roda.MenuBar.AndroidRoomService.Instance?.UpdatesReady ?? Array.Empty<Roda.ActionCentre.StoreApp>();
            if (parts.Count == 0 && apps.Count == 0 && !roda) return;
            long size = parts.Sum(p => manager.StateOf(p).Size) + manager.DotNetWith(parts) + apps.Sum(a => Math.Max(0, a.Size)) + (roda ? Roda.Updates.UpdateLook.Found.Setup.Size : 0);
            var names = parts.Select(p => p.ShownName).Concat(apps.Select(a => a.Name)).ToList();
            if (roda) names.Add("Roda " + Roda.Updates.UpdateLook.Found.Version);
            bool yes = await askAsync(
                string.Format(DisplayString.Translate("Download and put in place: {0} ({1} in all)?"), string.Join(", ", names), UpdateRules.SizeText(size)) + dotNetToo(parts)
                + (roda ? " " + DisplayString.Translate("Roda itself is updated last: it closes and starts again.") : ""),
                DisplayString.Translate("Update all"), DisplayString.Translate("Download"));
            if (!yes) return;
            var failed = new List<string>();
            _batchBusy = true;
            showUpdateAll();
            try
            {
                // what another part needs goes first
                foreach (var together in parts.GroupBy(p => parts.Any(q => q.Needs == p.Id)).OrderByDescending(g => g.Key))
                {
                    var results = await Task.WhenAll(together.Select(async part => (part, ok: await installPart(part))));
                    foreach (var r in results) if (!r.ok) failed.Add(r.part.ShownName);
                }
                if (apps.Count > 0) await Roda.MenuBar.AndroidRoomService.Instance.UpdateAllAsync();
            }
            finally
            {
                _batchBusy = false;
                showUpdateAll();
            }
            if (!roda) return;
            if (failed.Count > 0)
            {
                bool goOn = await askAsync(
                    string.Format(DisplayString.Translate("Some parts could not be updated: {0}. Update Roda now anyway?"), string.Join(", ", failed)),
                    DisplayString.Translate("Update Roda"),
                    DisplayString.Translate("Update Roda"));
                if (!goOn)
                {
                    _txtUpdateStatus.Text = string.Format(DisplayString.Translate("Not updated: some parts failed ({0})."), string.Join(", ", failed));
                    return;
                }
            }
            await updateNow(confirm: false);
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
            if (_spokeRowUi.TryGetValue(id, out var ui))
            {
                ui.text.Text = text ?? "";
                ui.text.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
                return;
            }
            showSpokes();
        }

        private void showSpokePercent(string id, string text, double fraction)
        {
            _spokeProgress[id] = text;
            _spokePercent[id] = fraction;
            if (_spokeRowUi.TryGetValue(id, out var ui))
            {
                ui.text.Text = text;
                ui.text.Visibility = Visibility.Visible;
                ui.bar.Value = Math.Clamp(fraction * 100, 0, 100);
                ui.bar.Visibility = Visibility.Visible;
                return;
            }
            showSpokes();
        }

        private Task<bool> askAsync(string message, string title, string ok) =>
            RodaMessage.AskAsync(this, message, title, RodaMessageImage.Default, ok);

        /// <summary>3011A: one "Update all" at the foot, the parts first and Roda last; hidden when nothing is ready.</summary>
        private void showUpdateAll()
        {
            if (_btnUpdateAll == null) return;
            bool rodaReady = Roda.Updates.UpdateLook.Found?.Setup != null && Roda.Updates.RodaUpdater.InstalledWithSetup;
            int ready = SpokeManager.Instance.UpdatesReady().Count + SpokeManager.Instance.AppsReady + (rodaReady ? 1 : 0);
            _btnUpdateAll.Content = string.Format(DisplayString.Translate("Update all ({0})"), ready);
            _btnUpdateAll.Visibility = ready > 0 ? Visibility.Visible : Visibility.Collapsed;
            _btnUpdateAll.IsEnabled = !_batchBusy && _busyParts.Count == 0;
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
            SetResourceReference(StyleProperty, "RodaWindow");
            Background = owner.TryFindResource("SettingsWindowBackground") as Brush ?? SystemColors.WindowBrush;
            var text = owner.TryFindResource("SettingsText") as Brush ?? SystemColors.WindowTextBrush;

            var panel = new StackPanel { Margin = new Thickness(14), MaxWidth = 460 };
            panel.Children.Add(new TextBlock
            {
                Text = string.Format(DisplayString.Translate("{0} is taken away from {1}. You can add it again from Roda and its parts."), part.ShownName, folder),
                TextWrapping = TextWrapping.Wrap,
                Foreground = text,
            });
            if (dataFolder != null)
            {
                _alsoData = new CheckBox { Content = DisplayString.Translate("Also remove its settings and data"), IsChecked = false, Margin = new Thickness(0, 10, 0, 0), Foreground = text };
                panel.Children.Add(_alsoData);
                panel.Children.Add(new TextBlock { Text = string.Format(DisplayString.Translate("Its settings and data are in {0}; they stay unless this is ticked."), dataFolder), TextWrapping = TextWrapping.Wrap, Opacity = 0.8, Foreground = text, Margin = new Thickness(0, 2, 0, 0) });
            }
            else if (part.DataStays != null)
                panel.Children.Add(new TextBlock { Text = string.Format(DisplayString.Translate("Its settings and data stay in {0}."), part.DataPlace), TextWrapping = TextWrapping.Wrap, Foreground = text, Margin = new Thickness(0, 10, 0, 0) });
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
            var ok = new Button { Content = DisplayString.Translate("Remove"), IsDefault = true, MinWidth = 90, Margin = new Thickness(0, 0, 8, 0) };
            ok.Click += (s, e) => DialogResult = true;
            buttons.Children.Add(ok);
            buttons.Children.Add(new Button { Content = DisplayString.Translate("Cancel"), IsCancel = true, MinWidth = 90 });
            panel.Children.Add(buttons);
            ButtonLook.Use(this);
            Content = panel;
        }
    }
}
