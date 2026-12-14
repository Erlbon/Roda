// Roda addition (10 Dec 2026, Spoke-Capio slice 5). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Capio.Engine.Holds;
using Capio.Engine.Managers;
using Capio.Engine.Operations;
using Capio.Engine.Packages;
using Roda.Common.Loading;
using Roda.Common;
using static Roda.Programs.ProgramsText;

namespace Roda.Programs
{
    /// <summary>
    /// "Program updates" (opened from the action centre's alert): every program with an update waiting, with Update and
    /// Hold on each, and Update all. A program linked to its package by its name only gets "Check..." instead of Update:
    /// it is updated only after you confirm that it is that package. Held programs are listed below, with Unhold.
    /// </summary>
    public sealed class ProgramUpdatesWindow : Window
    {
        private static ProgramUpdatesWindow _open;

        private readonly StackPanel _rows = new StackPanel();
        private readonly TextBlock _summary = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) };
        private readonly TextBlock _status = new TextBlock { TextWrapping = TextWrapping.Wrap, MaxWidth = 560, Margin = new Thickness(0, 8, 0, 0) };
        private readonly Button _updateAll = new Button { MinWidth = 110, Margin = new Thickness(0, 0, 8, 0) };
        private readonly Button _checkAgain = new Button { Content = L("Check again"), MinWidth = 100, Margin = new Thickness(0, 0, 8, 0) };
        private readonly Button _close = new Button { Content = L("Close"), IsCancel = true, MinWidth = 80 };
        private ScanResult<PackageUpdate> _updates;
        private readonly Dictionary<PackageKey, TextBlock> _outcomes = new Dictionary<PackageKey, TextBlock>();
        private readonly RodaWheel _wheel = new RodaWheel { Margin = new Thickness(0, 9, 8, 0), VerticalAlignment = VerticalAlignment.Top, Visibility = Visibility.Collapsed };   // 11 Dec 2026
        private bool _busy;

        public static void ShowFor()
        {
            if (_open != null) { _open.Activate(); return; }
            _open = new ProgramUpdatesWindow();
            _open.Closed += (s, e) => _open = null;
            _open.Show();
            _ = _open.LoadAsync(fresh: false);
        }

        private ProgramUpdatesWindow()
        {
            Title = L("Program updates");
            SetResourceReference(StyleProperty, "RodaDialogWindow");
            Width = 720;
            SizeToContent = SizeToContent.Height;
            MaxHeight = SystemParameters.WorkArea.Height * 0.85;
            ResizeMode = ResizeMode.CanMinimize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;

            _updateAll.Click += async (s, e) => await UpdateAllAsync();
            _checkAgain.Click += async (s, e) => await LoadAsync();
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
            buttons.Children.Add(_updateAll);
            buttons.Children.Add(_checkAgain);
            buttons.Children.Add(_close);

            var root = new DockPanel { Margin = new Thickness(14) };
            DockPanel.SetDock(_summary, Dock.Top);
            DockPanel.SetDock(buttons, Dock.Bottom);
            var statusLine = new DockPanel();
            statusLine.Children.Add(_wheel);
            statusLine.Children.Add(_status);
            DockPanel.SetDock(statusLine, Dock.Bottom);
            root.Children.Add(_summary);
            root.Children.Add(buttons);
            root.Children.Add(statusLine);
            root.Children.Add(new ScrollViewer { Content = _rows, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = 520 });
            Content = root;
            ShowState();
        }

        /// <param name="fresh">False on opening: the last check is shown at once (its time is in the summary) and only
        /// "Check again", a hold or an unhold looks again; a check takes several seconds.</param>
        private async Task LoadAsync(bool fresh = true)
        {
            Busy(true, L("Looking for updates..."));
            try
            {
                _updates = (fresh ? null : ProgramsService.Instance.LastUpdates) ?? await ProgramsService.Instance.CheckAsync(includeHeld: true);
                Build();
                Busy(false, Warnings(_updates));
            }
            catch (Exception ex)
            {
                Busy(false, F("The check failed: {0}", ex.Message));
            }
        }

        private static string Warnings(ScanResult<PackageUpdate> r) =>
            r.Warnings.Count == 0 ? "" : string.Join(Environment.NewLine, r.Warnings);

        private void Build()
        {
            _rows.Children.Clear();
            _outcomes.Clear();
            List<PackageUpdate> waiting = _updates.Items.Where(u => u.HeldBy == null).ToList();
            List<PackageUpdate> held = _updates.Items.Where(u => u.HeldBy != null).ToList();

            _summary.Text = waiting.Count == 0 ? L("Every program is up to date.")
                : waiting.Count == 1 ? L("1 program has an update.")
                : F("{0} programs have updates.", waiting.Count);
            if (ProgramsService.Instance.LastChecked is DateTime at)
                _summary.Text += " " + F("Checked at {0:t}.", at);

            foreach (PackageUpdate u in waiting) _rows.Children.Add(Row(u));
            if (held.Count > 0)
            {
                _rows.Children.Add(new TextBlock { Text = L("Held back"), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 12, 0, 4) });
                foreach (PackageUpdate u in held) _rows.Children.Add(Row(u));
            }
            ShowState();
        }

        private FrameworkElement Row(PackageUpdate u)
        {
            InstalledPackage p = u.Installed;
            var grid = new Grid { Margin = new Thickness(0, 3, 0, 3) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(240) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var name = new StackPanel();
            name.Children.Add(new TextBlock { Text = p.Name, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
            var detail = new TextBlock { Text = p.Key.Source + "/" + p.Key.Id, Opacity = 0.7, FontSize = 11.5, TextTrimming = TextTrimming.CharacterEllipsis };
            name.Children.Add(detail);
            var outcome = new TextBlock { FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };
            name.Children.Add(outcome);
            _outcomes[u.Key] = outcome;
            grid.Children.Add(name);

            var versions = new TextBlock { Text = p.InstalledVersion + "  →  " + u.AvailableVersion, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 8, 0), TextTrimming = TextTrimming.CharacterEllipsis };
            if (u.HeldBy != null) versions.ToolTip = u.HeldBy.Describe();
            Grid.SetColumn(versions, 1);
            grid.Children.Add(versions);

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            if (u.HeldBy != null)
            {
                buttons.Children.Add(new TextBlock { Text = u.HeldBy.Describe(), Opacity = 0.7, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
                buttons.Children.Add(Small(L("Unhold"), async () => { ProgramsService.Instance.Unhold(u.Key); await LoadAsync(); }));
            }
            else
            {
                if (p.Match == MatchConfidence.NameOnly)
                    buttons.Children.Add(Small(L("Check..."), () => ConfirmAsync(u)));
                else
                    buttons.Children.Add(Small(L("Update"), () => UpdateAsync(new[] { u })));
                buttons.Children.Add(HoldButton(u));
            }
            Grid.SetColumn(buttons, 2);
            grid.Children.Add(buttons);
            return grid;
        }

        private Button Small(string text, Func<Task> act)
        {
            var b = new Button { Content = text, Margin = new Thickness(4, 0, 0, 0), MinWidth = 64 };
            b.Click += async (s, e) => { if (!_busy) await act(); };
            return b;
        }

        private Button HoldButton(PackageUpdate u)
        {
            var b = new Button { Content = L("Hold") + " ▾", Margin = new Thickness(4, 0, 0, 0), MinWidth = 64 };
            var menu = new ContextMenu();
            void Add(string text, Hold hold)
            {
                var item = new MenuItem { Header = text };
                item.Click += async (s, e) => { ProgramsService.Instance.Hold(hold); await LoadAsync(); };
                menu.Items.Add(item);
            }
            Add(F("Skip {0}", u.AvailableVersion), new Hold { Source = u.Key.Source, Id = u.Key.Id, Kind = HoldKind.SkipVersion, Version = u.AvailableVersion });
            Add(L("Pause for 30 days"), new Hold { Source = u.Key.Source, Id = u.Key.Id, Kind = HoldKind.Until, Until = DateOnly.FromDateTime(DateTime.Today.AddDays(30)) });
            Add(L("Hold until I unhold it"), new Hold { Source = u.Key.Source, Id = u.Key.Id, Kind = HoldKind.Always });
            b.ContextMenu = menu;
            b.Click += (s, e) => { if (_busy) return; menu.PlacementTarget = b; menu.IsOpen = true; };
            return b;
        }

        private async Task ConfirmAsync(PackageUpdate u)
        {
            InstalledPackage p = u.Installed;
            string text = F("Only the name links \"{0}\" on this PC ({1}) to the package {2}/{3}.", p.Name, p.LocalId, p.Key.Source, p.Key.Id)
                + Environment.NewLine + Environment.NewLine
                + L("Update it only if it is that program. If it is something else with the same name, the update could replace it.");
            var answer = new TaskCompletionSource<bool?>();
            RodaMessage.ShowOkCancel(text, L("Check the program"), RodaMessageImage.Default, L("It is that program"), L("Cancel"),
                result => answer.TrySetResult(result));
            if (await answer.Task != true) return;
            await ProgramsService.Instance.ConfirmAsync(u.Key);
            await LoadAsync();
        }

        private Task UpdateAllAsync() =>
            UpdateAsync(_updates.Items.Where(u => u.HeldBy == null && u.Installed.Match != MatchConfidence.NameOnly).ToList());

        private async Task UpdateAsync(IReadOnlyList<PackageUpdate> updates)
        {
            if (updates.Count == 0) return;
            var results = new List<OperationResult>();
            for (int i = 0; i < updates.Count; i++)
            {
                PackageUpdate u = updates[i];
                Busy(true, updates.Count == 1 ? F("Updating {0}...", u.Installed.Name) : F("Updating {0} ({1} of {2})...", u.Installed.Name, i + 1, updates.Count));
                OperationResult r;
                try { r = await ProgramsService.Instance.UpdateAsync(u); }
                catch (Exception ex) { r = new OperationResult { Kind = OperationKind.Update, Source = u.Key.Source, Id = u.Key.Id, Outcome = OperationOutcome.Failed, Message = ex.Message }; }
                results.Add(r);
                ShowOutcome(u.Key, r);
            }

            int done = results.Count(r => r.Succeeded), failed = results.Count - done;
            string summary = failed == 0 ? F("{0} updated.", done) : F("{0} updated, {1} not.", done, failed);
            if (results.Any(r => r.RebootRequired)) summary += " " + L("Restart Windows to finish.");
            Busy(false, summary);
            // the list is checked again, but the outcomes stay readable on the status line
            try { _updates = await ProgramsService.Instance.CheckAsync(includeHeld: true); Build(); Busy(false, summary); }
            catch (Exception ex) { Busy(false, summary + " " + F("The check afterwards failed: {0}", ex.Message)); }
        }

        private void ShowOutcome(PackageKey key, OperationResult r)
        {
            if (!_outcomes.TryGetValue(key, out TextBlock t)) return;
            t.Text = r.Message;
            t.Foreground = r.Succeeded ? Brushes.SeaGreen : Brushes.IndianRed;
            t.ToolTip = r.Log.Count == 0 ? null : string.Join(Environment.NewLine, r.Log);
            t.Visibility = Visibility.Visible;
        }

        private void Busy(bool busy, string status)
        {
            _busy = busy;
            _status.Text = status ?? "";
            _wheel.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
            _status.Visibility = string.IsNullOrEmpty(_status.Text) ? Visibility.Collapsed : Visibility.Visible;
            ShowState();
        }

        private void ShowState()
        {
            int ready = _updates?.Items.Count(u => u.HeldBy == null && u.Installed.Match != MatchConfidence.NameOnly) ?? 0;
            _updateAll.Content = ready > 0 ? F("Update all ({0})", ready) : L("Update all");
            _updateAll.IsEnabled = !_busy && ready > 0;
            _checkAgain.IsEnabled = !_busy;
            _rows.IsEnabled = !_busy;
        }
    }
}
