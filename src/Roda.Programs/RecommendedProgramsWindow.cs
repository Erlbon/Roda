// Roda addition (10 Dec 2026, Spoke-Capio slice 5). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Capio.Engine.Managers;
using Capio.Engine.Operations;
using Capio.Engine.Packages;
using Roda.Common.Loading;
using static Roda.Programs.ProgramsText;

namespace Roda.Programs
{
    /// <summary>
    /// "Add recommended programs" (the Programs menu's Add button): Roda's list by category. Nothing is ticked at first;
    /// programs already on the PC are marked and cannot be ticked (decided 10 Dec 2026). "Install N programs" installs the
    /// ticked ones one after the other through Spoke-Capio.
    /// </summary>
    public sealed class RecommendedProgramsWindow : Window
    {
        private static RecommendedProgramsWindow _open;

        private readonly StackPanel _groups = new StackPanel();
        private readonly TextBlock _status = new TextBlock { TextWrapping = TextWrapping.Wrap, MaxWidth = 520, Margin = new Thickness(0, 8, 0, 0) };
        private readonly Button _install = new Button { MinWidth = 140, IsDefault = true, Margin = new Thickness(0, 0, 8, 0) };
        private readonly Button _close = new Button { Content = L("Close"), IsCancel = true, MinWidth = 80 };
        private readonly List<(ProgramEntry Entry, CheckBox Box, TextBlock Title, TextBlock Outcome)> _rows = new List<(ProgramEntry, CheckBox, TextBlock, TextBlock)>();
        private IReadOnlyList<ProgramEntry> _list;
        private readonly RodaWheel _wheel = new RodaWheel { Margin = new Thickness(0, 9, 8, 0), VerticalAlignment = VerticalAlignment.Top, Visibility = Visibility.Collapsed };   // 11 Dec 2026
        private bool _busy;
        private bool _reading;   // the installed programs are being read: the list shows and can be ticked, Install waits

        public static void ShowFor()
        {
            if (_open != null) { _open.Activate(); return; }
            _open = new RecommendedProgramsWindow();
            _open.Closed += (s, e) => _open = null;
            _open.Show();
            _ = _open.LoadAsync();
        }

        private RecommendedProgramsWindow()
        {
            Title = L("Add recommended programs");
            SetResourceReference(StyleProperty, "RodaDialogWindow");
            Width = 560;
            SizeToContent = SizeToContent.Height;
            MaxHeight = SystemParameters.WorkArea.Height * 0.85;
            ResizeMode = ResizeMode.CanMinimize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;

            var intro = new TextBlock
            {
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 10),
                Text = L("Tick the programs to install. Programs already on this PC are marked.") + " "
                     + L("They come from winget's catalogue, or from Chocolatey when winget has no way to install them. Installing accepts each program's licence terms."),
            };
            _install.Click += async (s, e) => await InstallAsync();
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
            buttons.Children.Add(_install);
            buttons.Children.Add(_close);

            var root = new DockPanel { Margin = new Thickness(14) };
            DockPanel.SetDock(intro, Dock.Top);
            DockPanel.SetDock(buttons, Dock.Bottom);
            var statusLine = new DockPanel();
            statusLine.Children.Add(_wheel);
            statusLine.Children.Add(_status);
            DockPanel.SetDock(statusLine, Dock.Bottom);
            root.Children.Add(intro);
            root.Children.Add(buttons);
            root.Children.Add(statusLine);
            root.Children.Add(new ScrollViewer { Content = _groups, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = 520 });
            Content = root;
            ShowState();
        }

        private async Task LoadAsync()
        {
            // The list shows at once; reading the installed programs takes several seconds (longer while an update
            // check holds the engine), and only the "installed" marks wait for it.
            _reading = true;
            Busy(true, L("Looking at the programs on this PC..."));
            try
            {
                _list = RecommendedList.Read();
                Build();
                ScanResult<InstalledPackage> installed = await ProgramsService.Instance.ListInstalledAsync();
                MarkInstalled(installed);
                _reading = false;
                Busy(false, installed.Warnings.Count == 0 ? "" : string.Join(Environment.NewLine, installed.Warnings));
            }
            catch (Exception ex)
            {
                _reading = false;
                Busy(false, F("Could not read the programs: {0}", ex.Message));
            }
        }

        private void MarkInstalled(ScanResult<InstalledPackage> installed)
        {
            foreach (var (entry, box, title, _) in _rows)
            {
                string installedAs = RecommendedList.InstalledAs(entry, installed);
                if (installedAs == null) continue;
                title.Inlines.Add(new System.Windows.Documents.Run("   " + F("installed ({0})", installedAs)) { FontStyle = FontStyles.Italic });
                box.IsChecked = false;
                box.IsEnabled = false;
            }
            ShowState();
        }

        private void Build()
        {
            _groups.Children.Clear();
            _rows.Clear();
            foreach (RecommendedGroup group in RecommendedList.Group(_list))
            {
                _groups.Children.Add(new TextBlock { Text = group.Heading, FontWeight = FontWeights.SemiBold, FontSize = 13.5, Margin = new Thickness(0, 8, 0, 2) });
                foreach (ProgramEntry entry in group.Entries)
                {
                    var text = new StackPanel();
                    var title = new TextBlock { Text = entry.Name ?? entry.Id ?? entry.Choco };
                    text.Children.Add(title);
                    if (entry.Note != null) text.Children.Add(new TextBlock { Text = entry.Note, Opacity = 0.7, FontSize = 11.5 });
                    var outcome = new TextBlock { FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };
                    text.Children.Add(outcome);

                    var box = new CheckBox { Content = text, IsChecked = false, Margin = new Thickness(6, 2, 0, 2) };
                    box.ToolTip = entry.Id != null ? entry.Source + "/" + entry.Id + (entry.Choco != null ? "  (Chocolatey: " + entry.Choco + ")" : "") : "Chocolatey: " + entry.Choco;
                    box.Checked += (s, e) => ShowState();
                    box.Unchecked += (s, e) => ShowState();
                    _groups.Children.Add(box);
                    _rows.Add((entry, box, title, outcome));
                }
            }
            ShowState();
        }

        private async Task InstallAsync()
        {
            var picked = _rows.Where(r => r.Box.IsChecked == true && r.Box.IsEnabled).ToList();
            if (picked.Count == 0) return;
            var results = new List<OperationResult>();
            for (int i = 0; i < picked.Count; i++)
            {
                var (entry, box, _, outcome) = picked[i];
                string name = entry.Name ?? entry.Id ?? entry.Choco;
                Busy(true, picked.Count == 1 ? F("Installing {0}...", name) : F("Installing {0} ({1} of {2})...", name, i + 1, picked.Count));
                OperationResult r;
                try { r = await ProgramsService.Instance.InstallAsync(entry); }
                catch (Exception ex) { r = new OperationResult { Kind = OperationKind.Install, Source = entry.Source, Id = entry.Id ?? entry.Choco, Outcome = OperationOutcome.Failed, Message = ex.Message }; }
                results.Add(r);

                outcome.Text = r.Message;
                outcome.Foreground = r.Succeeded ? Brushes.SeaGreen : Brushes.IndianRed;
                outcome.ToolTip = r.Log.Count == 0 ? null : string.Join(Environment.NewLine, r.Log);
                outcome.Visibility = Visibility.Visible;
                if (r.Succeeded) { box.IsChecked = false; box.IsEnabled = false; }
            }

            int done = results.Count(r => r.Succeeded), failed = results.Count - done;
            string summary = failed == 0 ? F("{0} installed.", done) : F("{0} installed, {1} not.", done, failed);
            if (results.Any(r => r.RebootRequired)) summary += " " + L("Restart Windows to finish.");
            Busy(false, summary);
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
            int ticked = _rows.Count(r => r.Box.IsChecked == true && r.Box.IsEnabled);
            _install.Content = ticked == 0 ? L("Install") : ticked == 1 ? L("Install 1 program") : F("Install {0} programs", ticked);
            _install.IsEnabled = !_busy && ticked > 0;
            _groups.IsEnabled = !_busy || _reading;
        }
    }
}
