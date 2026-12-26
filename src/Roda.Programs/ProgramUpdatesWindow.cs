// Roda addition (10 Dec 2026, Spoke-Capio slice 5). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ManagedShell.Common.Logging;
using Roda.AppGrabber;
using Roda.Common.Loading;
using Roda.Common.Localization;
using Roda.Common;
using static Roda.Programs.ProgramsText;

namespace Roda.Programs
{
    /// <summary>
    /// "Program updates" (opened from the action centre's alert): every program with an update waiting, in a box, with
    /// Update on each, and Update all. Hold is not a button of its own (card 3094A, 14 Dec 2026): it sits under the caret
    /// next to Update. A program linked to its package by its name only gets "Check..." instead of Update: it is updated
    /// only after you confirm that it is that package. Held programs are listed in a second box, with Unhold. Chocolatey's
    /// ".install" helper packages are folded into their program (one row, updated and held together).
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
        private CapioAnswer _updates;
        private IReadOnlyList<ProgramEntry> _known = Array.Empty<ProgramEntry>();
        private readonly Dictionary<PackageKey, TextBlock> _outcomes = new Dictionary<PackageKey, TextBlock>();
        private readonly RodaWheel _wheel = new RodaWheel { Margin = new Thickness(0, 9, 8, 0), VerticalAlignment = VerticalAlignment.Top, Visibility = Visibility.Collapsed };   // 11 Dec 2026
        private Task<(IReadOnlyList<UninstallEntry> Entries, IReadOnlyList<ApplicationInfo> Programs)> _installed;   // where the icons come from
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
            this.KeepInWorkArea();
            _known = RecommendedList.Read();

            _updateAll.Click += async (s, e) => await UpdateAllAsync();
            _checkAgain.Click += async (s, e) => await LoadAsync();
            _close.Click += (s, e) => Close();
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
                _updates = (fresh ? null : ProgramsService.Instance.LastUpdates) ?? await ProgramsService.Instance.CheckAsync();
                Build();
                Busy(false, Warnings(_updates));
            }
            catch (Exception ex)
            {
                Busy(false, F("The check failed: {0}", ex.Message));
            }
        }

        private static string Warnings(CapioAnswer r) =>
            r.Warnings.Count == 0 ? "" : string.Join(Environment.NewLine, r.Warnings);

        private IReadOnlyList<UpdateRow> Waiting => UpdateRows.Fold(_updates.Items.Where(u => u.Hold == null));

        private void Build()
        {
            _rows.Children.Clear();
            _outcomes.Clear();
            _installed = Task.Run<(IReadOnlyList<UninstallEntry>, IReadOnlyList<ApplicationInfo>)>(() => (ProgramUninstaller.ReadEntries(), ProgramsService.InstalledPrograms()));
            IReadOnlyList<UpdateRow> waiting = Waiting;
            IReadOnlyList<UpdateRow> held = UpdateRows.Fold(_updates.Items.Where(u => u.Hold != null));

            _summary.Text = waiting.Count == 0 ? L("Every program is up to date.")
                : waiting.Count == 1 ? L("1 program has an update.")
                : F("{0} programs have updates.", waiting.Count);
            if (ProgramsService.Instance.LastChecked is DateTime at)
                _summary.Text += " " + F("Checked at {0:t}.", at);

            if (waiting.Count > 0) _rows.Children.Add(Box(L("Updates"), waiting));
            if (held.Count > 0) _rows.Children.Add(Box(L("Held back"), held));
            ShowState();
        }

        /// <summary>A box like the Programs menu's: the heading in bold, then one line per program.</summary>
        private DecoBorder Box(string heading, IReadOnlyList<UpdateRow> rows)
        {
            var frame = new DecoBorder { Margin = new Thickness(0, 0, 0, 8), Padding = new Thickness(8, 4, 8, 4), CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1) };
            frame.SetResourceReference(Border.BackgroundProperty, "RodaBarRise");
            frame.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            var stack = new StackPanel();
            var title = new TextBlock { Text = heading, FontWeight = FontWeights.Bold, FontSize = RodaFonts.LargeSize, Margin = new Thickness(0, 0, 0, 3) };
            title.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");
            stack.Children.Add(title);
            foreach (UpdateRow r in rows) stack.Children.Add(Row(r));
            frame.Child = stack;
            return frame;
        }

        private FrameworkElement Row(UpdateRow row)
        {
            Package p = row.Main;
            var grid = new Grid { Margin = new Thickness(0, 3, 0, 3) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            string niceName = UpdateRows.NiceName(p, _known);
            var icon = new Image { Width = 24, Height = 24, Margin = new Thickness(0, 0, 8, 0) };
            RenderOptions.SetBitmapScalingMode(icon, BitmapScalingMode.HighQuality);
            _ = ShowIconAsync(icon, p, niceName);
            var program = new DockPanel { Children = { icon } };
            grid.Children.Add(program);

            var name = new StackPanel();
            name.Children.Add(new TextBlock { Text = niceName, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
            AutoTranslate.SetKeep(name.Children[0], true);
            var via = new TextBlock { Text = L(UpdateRows.Via(p)), Opacity = 0.7, FontSize = RodaFonts.NoteSize, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = p.Key.ToString() };
            name.Children.Add(via);
            var outcome = new TextBlock { FontSize = RodaFonts.NoteSize, TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };
            name.Children.Add(outcome);
            _outcomes[p.Key] = outcome;
            program.Children.Add(name);

            var versions = new TextBlock { Text = p.InstalledVersion + "  →  " + p.AvailableVersion, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 8, 0), TextTrimming = TextTrimming.CharacterEllipsis };
            if (p.Hold != null) versions.ToolTip = p.Hold.Text;
            Grid.SetColumn(versions, 1);
            grid.Children.Add(versions);

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            if (p.Hold != null)
            {
                buttons.Children.Add(new TextBlock { Text = p.Hold.Text, Opacity = 0.7, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
                buttons.Children.Add(Small(L("Unhold"), () => ChangeAsync(row.All, each => CapioClient.UnholdAsync(each.Key))));
            }
            else
            {
                buttons.Children.Add(p.Match == MatchConfidence.NameOnly
                    ? Small(L("Check..."), () => ConfirmAsync(p))
                    : Small(L("Update"), () => UpdateAsync(new[] { row })));
                buttons.Children.Add(Caret(row));
            }
            Grid.SetColumn(buttons, 2);
            grid.Children.Add(buttons);
            return grid;
        }

        /// <summary>The icon comes after its row: Windows' list and the icon files are read on worker threads.</summary>
        private async Task ShowIconAsync(Image icon, Package p, string name)
        {
            var reading = _installed;
            icon.Source = await Task.Run(async () =>
            {
                try
                {
                    var installed = await reading;
                    var (file, program) = UpdateRows.IconOf(p, name, installed.Entries, installed.Programs);
                    return await UpdateRows.LoadIconAsync(file, program);
                }
                catch (Exception ex)
                {
                    ShellLogger.Debug($"Program updates: could not look up the icon of {name}: {ex.Message}");
                    return await UpdateRows.LoadIconAsync(null, null);
                }
            });
        }

        private Button Small(string text, Func<Task> act)
        {
            var b = new Button { Content = text, Margin = new Thickness(4, 0, 0, 0), MinWidth = 64 };
            b.Click += async (s, e) => { if (!_busy) await act(); };
            return b;
        }

        /// <summary>The caret next to Update: Hold, in its three kinds, for the program and its folded helper packages.</summary>
        private Button Caret(UpdateRow row)
        {
            var b = new Button { Content = "▾", Margin = new Thickness(1, 0, 0, 0), Padding = new Thickness(5, 1, 5, 1), ToolTip = L("Hold") };
            var menu = new ContextMenu();
            void Add(string text, Func<Package, Task> hold)
            {
                var item = new MenuItem { Header = text };
                item.Click += async (s, e) => await ChangeAsync(row.All, hold);
                menu.Items.Add(item);
            }
            Add(F("Skip {0}", row.Main.AvailableVersion), each => CapioClient.HoldAsync(each.Key, skipVersion: each.AvailableVersion));
            Add(L("Pause for 30 days"), each => CapioClient.HoldAsync(each.Key, until: DateOnly.FromDateTime(DateTime.Today.AddDays(30))));
            Add(L("Hold until I unhold it"), each => CapioClient.HoldAsync(each.Key));
            b.ContextMenu = menu;
            b.Click += (s, e) => { if (_busy) return; menu.PlacementTarget = b; menu.IsOpen = true; };
            return b;
        }

        /// <summary>Tells Capio something about these programs, then looks again.</summary>
        private async Task ChangeAsync(IEnumerable<Package> programs, Func<Package, Task> change)
        {
            Busy(true, L("Looking for updates..."));
            try
            {
                foreach (Package each in programs) await ProgramsService.Instance.ChangeAsync(() => change(each));
            }
            catch (Exception ex)
            {
                Busy(false, ex.Message);
                return;
            }
            await LoadAsync();
        }

        private async Task ConfirmAsync(Package p)
        {
            string text = F("Only the name links \"{0}\" on this PC ({1}) to the package {2}/{3}.", p.Name, p.LocalId, p.Source, p.Id)
                + Environment.NewLine + Environment.NewLine
                + L("Update it only if it is that program. If it is something else with the same name, the update could replace it.");
            if (!await RodaMessage.AskAsync(this, text, L("Check the program"), RodaMessageImage.Default, L("It is that program"))) return;
            await ChangeAsync(new[] { p }, each => CapioClient.ConfirmAsync(each.Key));
        }

        private Task UpdateAllAsync() =>
            UpdateAsync(Waiting.Where(r => r.Main.Match != MatchConfidence.NameOnly).ToList());

        private async Task UpdateAsync(IReadOnlyList<UpdateRow> rows)
        {
            if (rows.Count == 0) return;
            // the helper packages of a program go right after it, named after it; the row shows the program's own outcome
            var ops = new List<ProgramOperation>();
            var mainAt = new List<int>();
            foreach (UpdateRow row in rows)
            {
                string name = UpdateRows.NiceName(row.Main, _known);
                mainAt.Add(ops.Count);
                ops.Add(ProgramOperation.Update(row.Main, name));
                ops.AddRange(row.Twins.Select(t => ProgramOperation.Update(t, F("{0} (helper package)", name))));
            }
            Busy(true, rows.Count == 1 ? F("Updating {0}...", ops[0].Name) : F("Updating {0} programs...", rows.Count));
            IReadOnlyList<OperationResult> all = await ProgramProgressWindow.RunAsync(L("Updating programs"), ops);
            var results = mainAt.Select(i => all[i]).ToList();
            for (int i = 0; i < rows.Count; i++) ShowOutcome(rows[i].Main.Key, results[i]);

            int done = results.Count(r => r.Succeeded), failed = results.Count - done;
            string summary = failed == 0 ? F("{0} updated.", done) : F("{0} updated, {1} not.", done, failed);
            if (results.Any(r => r.RebootRequired)) summary += " " + L("Restart Windows to finish.");
            Busy(false, summary);
            // the list is checked again, but the outcomes stay readable on the status line
            try { _updates = await ProgramsService.Instance.CheckAsync(); Build(); Busy(false, summary); }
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
            int ready = _updates == null ? 0 : Waiting.Count(r => r.Main.Match != MatchConfidence.NameOnly);
            _updateAll.Content = ready > 0 ? F("Update all ({0})", ready) : L("Update all");
            _updateAll.IsEnabled = !_busy && ready > 0;
            _checkAgain.IsEnabled = !_busy;
            _rows.IsEnabled = !_busy;
        }
    }
}
