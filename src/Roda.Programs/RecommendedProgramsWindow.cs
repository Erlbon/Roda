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
using Roda.Common;
using Roda.Common.Loading;
using static Roda.Programs.ProgramsText;

namespace Roda.Programs
{
    /// <summary>
    /// "Install programs" (the Programs menu's button; cards 3090A-3093A, 14 Dec 2026): Roda's list in boxes side by
    /// side, one per Programs menu heading, with a search, "Open source only", "Hide installed" and the tiers (Classic,
    /// Choice) that tick a whole set. Nothing is ticked at first; programs already on the PC are marked and cannot be
    /// ticked. "Install N programs" installs the ticked ones one after the other through Spoke-Capio. The list shows at
    /// once; the installed marks follow when the PC's programs have been read.
    /// </summary>
    public sealed class RecommendedProgramsWindow : Window
    {
        private const double ColumnWidth = 300;

        private sealed class Row
        {
            public ProgramEntry Entry;
            public string Licence;
            public CheckBox Box;
            public TextBlock Title;
            public TextBlock Outcome;
            public bool Installed;
            public bool Shown = true;
        }

        private sealed class Section
        {
            public string Heading;
            public List<Row> Rows = new List<Row>();
            public DecoBorder Frame;
            public TextBlock Count;
        }

        private static RecommendedProgramsWindow _open;

        private readonly Grid _columns = new Grid { VerticalAlignment = VerticalAlignment.Top };
        private readonly TextBox _search = new TextBox { Width = 200, Margin = new Thickness(0, 0, 14, 0), VerticalContentAlignment = VerticalAlignment.Center };
        private readonly CheckBox _openOnly = new CheckBox { Content = L("Open source only"), Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center };
        private readonly CheckBox _hideInstalled = new CheckBox { Content = L("Hide installed"), Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center };
        private readonly CheckBox _classic = new CheckBox { Content = L("Classic"), IsThreeState = true, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center, ToolTip = L("What most people use") };
        private readonly CheckBox _choice = new CheckBox { Content = L("Choice"), IsThreeState = true, VerticalAlignment = VerticalAlignment.Center, ToolTip = L("Picked by the maker of the list") };
        private readonly TextBlock _status = new TextBlock { TextWrapping = TextWrapping.Wrap, MaxWidth = 700, Margin = new Thickness(0, 8, 0, 0) };
        private readonly Button _install = new Button { MinWidth = 140, IsDefault = true, Margin = new Thickness(0, 0, 8, 0) };
        private readonly Button _close = new Button { Content = L("Close"), IsCancel = true, MinWidth = 80 };
        private readonly List<Section> _sections = new List<Section>();
        private readonly List<Row> _rows = new List<Row>();
        private readonly RodaWheel _wheel = new RodaWheel { Margin = new Thickness(0, 9, 8, 0), VerticalAlignment = VerticalAlignment.Top, Visibility = Visibility.Collapsed };   // 11 Dec 2026
        private IReadOnlyList<ProgramEntry> _list;
        private int _columnCount;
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
            Title = L("Install programs");
            SetResourceReference(StyleProperty, "RodaDialogWindow");
            Width = 960;
            MinWidth = 420;
            Height = Math.Min(760, SystemParameters.WorkArea.Height * 0.85);
            MinHeight = 320;
            ResizeMode = ResizeMode.CanResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;

            var intro = new TextBlock
            {
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 10),
                Text = L("Tick the programs to install. Programs already on this PC are marked.") + " "
                     + L("They come from winget's catalogue, or from Chocolatey when winget has no way to install them. Installing accepts each program's licence terms."),
            };

            _search.ToolTip = L("Search");
            _search.TextChanged += (s, e) => ApplyFilter();
            _openOnly.Click += (s, e) => ApplyFilter();
            _hideInstalled.Click += (s, e) => ApplyFilter();
            _classic.Click += (s, e) => TickTier("classic", _classic);
            _choice.Click += (s, e) => TickTier("choice", _choice);
            var tools = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            tools.Children.Add(_search);
            tools.Children.Add(_openOnly);
            tools.Children.Add(_hideInstalled);
            tools.Children.Add(_classic);
            tools.Children.Add(_choice);

            _install.Click += async (s, e) => await InstallAsync();
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
            buttons.Children.Add(_install);
            buttons.Children.Add(_close);

            var root = new DockPanel { Margin = new Thickness(14) };
            DockPanel.SetDock(intro, Dock.Top);
            DockPanel.SetDock(tools, Dock.Top);
            DockPanel.SetDock(buttons, Dock.Bottom);
            var statusLine = new DockPanel();
            statusLine.Children.Add(_wheel);
            statusLine.Children.Add(_status);
            DockPanel.SetDock(statusLine, Dock.Bottom);
            root.Children.Add(intro);
            root.Children.Add(tools);
            root.Children.Add(buttons);
            root.Children.Add(statusLine);
            root.Children.Add(new ScrollViewer { Content = _columns, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            Content = root;
            SizeChanged += (s, e) => { if (ColumnsFor(ActualWidth) != _columnCount) Relayout(); };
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
            foreach (Row row in _rows)
            {
                string installedAs = RecommendedList.InstalledAs(row.Entry, installed);
                if (installedAs == null) continue;
                SetInstalled(row, installedAs);
            }
            ApplyFilter();
        }

        private static void SetInstalled(Row row, string version)
        {
            row.Installed = true;
            row.Title.Inlines.Add(new System.Windows.Documents.Run("   " + F("installed ({0})", version)) { FontStyle = FontStyles.Italic });
            row.Box.IsChecked = false;
            row.Box.IsEnabled = false;
        }

        private void Build()
        {
            _sections.Clear();
            _rows.Clear();
            IReadOnlyDictionary<int, string> licences = RecommendedList.Licences();
            foreach (RecommendedGroup group in RecommendedList.Group(_list))
            {
                var section = new Section { Heading = group.Heading };
                foreach (ProgramEntry entry in group.Entries)
                {
                    var row = new Row { Entry = entry, Licence = licences.TryGetValue(entry.Line, out string l) ? l : "" };
                    var text = new StackPanel();
                    row.Title = new TextBlock { Text = entry.Name ?? entry.Id ?? entry.Choco, TextTrimming = TextTrimming.CharacterEllipsis };
                    text.Children.Add(row.Title);
                    if (entry.Note != null) text.Children.Add(new TextBlock { Text = entry.Note, Opacity = 0.7, FontSize = 11.5, TextWrapping = TextWrapping.Wrap });
                    row.Outcome = new TextBlock { FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };
                    text.Children.Add(row.Outcome);

                    var tags = new TextBlock { FontSize = 10.5, Opacity = 0.65, Margin = new Thickness(8, 2, 0, 0), VerticalAlignment = VerticalAlignment.Top, TextAlignment = TextAlignment.Right };
                    tags.Text = string.Join("\n", new[] { row.Licence }.Concat(entry.Stamps).Where(t => t.Length > 0));
                    var content = new Grid();
                    content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    content.Children.Add(text);
                    Grid.SetColumn(tags, 1);
                    content.Children.Add(tags);

                    row.Box = new CheckBox { Content = content, IsChecked = false, Margin = new Thickness(2, 2, 0, 2), HorizontalContentAlignment = HorizontalAlignment.Stretch };
                    row.Box.ToolTip = entry.Id != null ? entry.Source + "/" + entry.Id + (entry.Choco != null ? "  (Chocolatey: " + entry.Choco + ")" : "") : "Chocolatey: " + entry.Choco;
                    row.Box.Checked += (s, e) => { ShowState(); UpdateCounts(); };
                    row.Box.Unchecked += (s, e) => { ShowState(); UpdateCounts(); };
                    section.Rows.Add(row);
                    _rows.Add(row);
                }
                section.Frame = Frame(section);
                _sections.Add(section);
            }
            ApplyFilter();
        }

        /// <summary>One box: the heading in the accent colour, how many are ticked, All and None, then the rows.</summary>
        private DecoBorder Frame(Section section)
        {
            var frame = new DecoBorder { Margin = new Thickness(4, 0, 4, 8), Padding = new Thickness(6, 4, 6, 4), CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1) };
            frame.SetResourceReference(Border.BackgroundProperty, "RodaBarRise");
            frame.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");

            var heading = new TextBlock { Text = section.Heading, FontWeight = FontWeights.Bold, FontSize = 14, VerticalAlignment = VerticalAlignment.Center };
            heading.SetResourceReference(TextBlock.ForegroundProperty, "RodaAccent");
            section.Count = new TextBlock { Margin = new Thickness(8, 1, 8, 0), FontSize = 11.5, VerticalAlignment = VerticalAlignment.Center };
            section.Count.SetResourceReference(TextBlock.ForegroundProperty, "RodaMuted");
            Button Small(string text, bool tick)
            {
                var b = new Button { Content = text, Padding = new Thickness(6, 0, 6, 0), Margin = new Thickness(2, 0, 0, 0), FontSize = 11.5 };
                b.Click += (s, e) =>
                {
                    foreach (Row r in section.Rows.Where(r => r.Shown && !r.Installed)) r.Box.IsChecked = tick;
                };
                return b;
            }
            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 3) };
            var all = Small(L("All"), true);
            var none = Small(L("None"), false);
            DockPanel.SetDock(none, Dock.Right);
            DockPanel.SetDock(all, Dock.Right);
            head.Children.Add(none);
            head.Children.Add(all);
            head.Children.Add(heading);
            head.Children.Add(section.Count);

            var stack = new StackPanel();
            stack.Children.Add(head);
            foreach (Row r in section.Rows) stack.Children.Add(r.Box);
            frame.Child = stack;
            return frame;
        }

        private void ApplyFilter()
        {
            string words = (_search.Text ?? "").Trim();
            foreach (Row row in _rows)
            {
                string hay = string.Join(" ", row.Title.Text, row.Entry.Note, row.Licence, row.Entry.Id, row.Entry.Choco);
                row.Shown = (words.Length == 0 || words.Split(' ', StringSplitOptions.RemoveEmptyEntries).All(w => hay.Contains(w, StringComparison.CurrentCultureIgnoreCase)))
                    && (_openOnly.IsChecked != true || RecommendedList.IsOpenSource(row.Licence))
                    && (_hideInstalled.IsChecked != true || !row.Installed);
                row.Box.Visibility = row.Shown ? Visibility.Visible : Visibility.Collapsed;
            }
            foreach (Section s in _sections) s.Frame.Visibility = s.Rows.Any(r => r.Shown) ? Visibility.Visible : Visibility.Collapsed;
            UpdateCounts();
            Relayout();
        }

        private void UpdateCounts()
        {
            foreach (Section s in _sections)
            {
                var available = s.Rows.Where(r => r.Shown && !r.Installed).ToList();
                s.Count.Text = F("{0} of {1}", available.Count(r => r.Box.IsChecked == true), available.Count);
            }
            UpdateTier(_classic, "classic");
            UpdateTier(_choice, "choice");
        }

        private IEnumerable<Row> InTier(string stamp) => _rows.Where(r => r.Shown && !r.Installed && r.Entry.Stamps.Contains(stamp));

        private void UpdateTier(CheckBox box, string stamp)
        {
            var rows = InTier(stamp).ToList();
            int ticked = rows.Count(r => r.Box.IsChecked == true);
            box.IsEnabled = rows.Count > 0;
            box.IsChecked = ticked == 0 ? false : ticked == rows.Count ? true : (bool?)null;
        }

        /// <summary>A tier's tick box ticks every program of that tier still on offer, or unticks them when all are ticked.</summary>
        private void TickTier(string stamp, CheckBox box)
        {
            var rows = InTier(stamp).ToList();
            bool tick = rows.Any(r => r.Box.IsChecked != true);
            foreach (Row r in rows) r.Box.IsChecked = tick;
        }

        private static int ColumnsFor(double width) => Math.Max(1, (int)(width / ColumnWidth));

        /// <summary>Boxes go into as many columns as fit, each box into the shortest column, in the Programs menu's order.</summary>
        private void Relayout()
        {
            _columnCount = ColumnsFor(ActualWidth > 0 ? ActualWidth : Width);
            foreach (StackPanel old in _columns.Children.OfType<StackPanel>()) old.Children.Clear();
            _columns.Children.Clear();
            _columns.ColumnDefinitions.Clear();
            var stacks = new List<StackPanel>();
            var heights = new int[_columnCount];
            for (int i = 0; i < _columnCount; i++)
            {
                _columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                var stack = new StackPanel();
                Grid.SetColumn(stack, i);
                _columns.Children.Add(stack);
                stacks.Add(stack);
            }
            foreach (Section s in _sections.Where(s => s.Frame.Visibility == Visibility.Visible))
            {
                int at = Array.IndexOf(heights, heights.Min());
                stacks[at].Children.Add(s.Frame);
                heights[at] += 2 + s.Rows.Count(r => r.Shown);
            }
        }

        private async Task InstallAsync()
        {
            var picked = _rows.Where(r => r.Box.IsChecked == true && r.Box.IsEnabled).ToList();
            if (picked.Count == 0) return;
            var results = new List<OperationResult>();
            for (int i = 0; i < picked.Count; i++)
            {
                Row row = picked[i];
                ProgramEntry entry = row.Entry;
                string name = entry.Name ?? entry.Id ?? entry.Choco;
                Busy(true, picked.Count == 1 ? F("Installing {0}...", name) : F("Installing {0} ({1} of {2})...", name, i + 1, picked.Count));
                OperationResult r;
                try { r = await ProgramsService.Instance.InstallAsync(entry); }
                catch (Exception ex) { r = new OperationResult { Kind = OperationKind.Install, Source = entry.Source, Id = entry.Id ?? entry.Choco, Outcome = OperationOutcome.Failed, Message = ex.Message }; }
                results.Add(r);

                row.Outcome.Text = r.Message;
                row.Outcome.Foreground = r.Succeeded ? Brushes.SeaGreen : Brushes.IndianRed;
                row.Outcome.ToolTip = r.Log.Count == 0 ? null : string.Join(Environment.NewLine, r.Log);
                row.Outcome.Visibility = Visibility.Visible;
                if (r.Succeeded) { row.Box.IsChecked = false; row.Box.IsEnabled = false; row.Installed = true; }
            }

            int done = results.Count(r => r.Succeeded), failed = results.Count - done;
            string summary = failed == 0 ? F("{0} installed.", done) : F("{0} installed, {1} not.", done, failed);
            if (results.Any(r => r.RebootRequired)) summary += " " + L("Restart Windows to finish.");
            Busy(false, summary);
            UpdateCounts();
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
            _columns.IsEnabled = !_busy || _reading;
        }
    }
}
