// Roda addition (new file, 25 Dec 2026, card 4278A). Licensed under the Apache License 2.0, like the rest of this tree.
// What the uninstalled programs left behind, opened with Look for leftovers when their uninstallers are done. Before anything
// is moved the search is done once more, and only what it finds again goes: a program can have come since the list was made.
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Data;
using ManagedShell.Common.Logging;
using Roda.AppGrabber;
using Roda.Common;
using Roda.Common.Localization;

namespace Roda.MenuBar
{
    public partial class LeftoversWindow : Window
    {
        /// <summary>A line of the list, in words.</summary>
        public sealed class Row : INotifyPropertyChanged
        {
            private readonly Action _tickChanged;
            private bool _ticked;
            private string _note;

            public Row(Leftover item, Action tickChanged)
            {
                Item = item;
                _tickChanged = tickChanged;
                _ticked = CanTick && IsSure && item.IsKey;   // 4317A: a folder may hold the user's own files
                _note = item.Blocked == null ? null : AutoTranslate.Text(item.Blocked);
            }

            public event PropertyChangedEventHandler PropertyChanged;

            public Leftover Item { get; }
            public string Program => string.Format(AutoTranslate.Text("Left behind by {0}"), Item.Program);
            public string Kind => AutoTranslate.Text(Item.IsKey ? "Registry" : "Folder");
            public string Path => Item.Path;
            public string Why => string.Format(AutoTranslate.Text(Item.Why), Item.WhyName);
            public string Sure => AutoTranslate.Text(Item.Sure == Sureness.VerySure ? "very sure" : Item.Sure == Sureness.Sure ? "sure" : "not sure");
            public bool IsSure => Item.Sure != Sureness.NotSure;
            public bool CanTick => Item.Blocked == null;
            public string Spoken => $"{Kind} {Path}, {Sure}: {Why} {Note}";

            public bool Ticked
            {
                get => _ticked;
                set
                {
                    _ticked = value;
                    _tickChanged();
                }
            }

            /// <summary>Why it can only be shown, or why it was left; null when there is nothing to say.</summary>
            public string Note
            {
                get => _note;
                set
                {
                    _note = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
                }
            }
        }

        private readonly Func<(List<Leftover> Found, List<string> StillThere)> _search;
        private readonly Quarantine _quarantine;
        private readonly ObservableCollection<Row> _rows = new ObservableCollection<Row>();
        private bool _moving;

        public static void ShowFor(IReadOnlyList<UninstallPlan> programs, IReadOnlyList<ApplicationInfo> menu) =>
            new LeftoversWindow(() => LeftoverSearch.OnThisPc(programs, menu), new Quarantine(Quarantine.DefaultFolder)).Show();

        private LeftoversWindow(Func<(List<Leftover> Found, List<string> StillThere)> search, Quarantine quarantine)
        {
            _search = search;
            _quarantine = quarantine;
            InitializeComponent();
            this.KeepInWorkArea();
            var view = new ListCollectionView(_rows);
            view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(Row.Program)));
            Items.ItemsSource = view;
            Loaded += async (s, e) => await LookAsync();
            Closing += (s, e) => e.Cancel = _moving;   // the window tells what was left, and why
        }

        private async Task LookAsync()
        {
            Again.Visibility = Visibility.Collapsed;
            Line.Begin("Looking for folders and registry keys...");
            try
            {
                (List<Leftover> found, List<string> stillThere) = await Task.Run(_search);
                Show(found, stillThere);
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"Leftovers: the search failed: {ex}");
                Again.Visibility = Visibility.Visible;
                Line.End("The search failed, so Roda cannot tell what was left behind.");
            }
        }

        private void Show(List<Leftover> found, List<string> stillThere)
        {
            _rows.Clear();
            foreach (Leftover x in found) _rows.Add(new Row(x, ShowButtons));
            Again.Visibility = stillThere.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            Line.End(stillThere.Count > 0 ? string.Format(AutoTranslate.Text("Windows still has {0} in its list, so the uninstaller may not be done. Nothing was looked for there."), string.Join(", ", stillThere))
                : found.Count == 0 ? "Roda found nothing that was left behind."
                : "");
            ShowButtons();
        }

        private void ShowButtons()
        {
            int ticked = _rows.Count(r => r.Ticked);
            Take.Content = string.Format(AutoTranslate.Text("Put {0} in quarantine"), ticked);
            Take.IsEnabled = ticked > 0;
            Take.Visibility = _rows.Any(r => r.CanTick) ? Visibility.Visible : Visibility.Collapsed;
            Leave.Content = AutoTranslate.Text(_rows.Any(r => r.CanTick) ? "Leave them all" : "Close");
        }

        private async void Take_Click(object sender, RoutedEventArgs e)
        {
            List<Row> ticked = _rows.Where(r => r.Ticked).ToList();
            _moving = true;
            Items.IsEnabled = Take.IsEnabled = Again.IsEnabled = Leave.IsEnabled = false;
            Line.Begin("Looking once more, and putting them aside...");
            string failed = null;
            var left = new Dictionary<Row, string>();   // why each was left; null for one that was taken
            try
            {
                await Task.Run(() =>
                {
                    List<Leftover> now = _search().Found;
                    foreach (Row row in ticked)
                    {
                        Leftover same = now.FirstOrDefault(x => x.Path == row.Path && x.Blocked == null && x.Sure >= row.Item.Sure);
                        left[row] = same == null ? "It has changed since it was found, so it was left." : _quarantine.Take(same);
                    }
                });
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"Leftovers: putting aside stopped: {ex}");
                failed = AutoTranslate.Text("Something went wrong on the way. What is not in the quarantine is where it was.");
            }
            foreach (var (row, why) in left)
            {
                if (why == null) _rows.Remove(row);
                else row.Note = AutoTranslate.Text(why);
            }
            int taken = left.Values.Count(why => why == null);
            if (taken > 0) OpenQuarantine.Visibility = Visibility.Visible;
            Line.End(failed ?? string.Format(AutoTranslate.Text("Put in quarantine: {0}. Left: {1}."), taken, left.Count - taken));
            _moving = false;
            Items.IsEnabled = Again.IsEnabled = Leave.IsEnabled = true;
            ShowButtons();
        }

        private void OpenQuarantine_Click(object sender, RoutedEventArgs e) => QuarantineWindow.ShowOne();

        private async void Again_Click(object sender, RoutedEventArgs e) => await LookAsync();

        private void Leave_Click(object sender, RoutedEventArgs e) => Close();
    }
}
