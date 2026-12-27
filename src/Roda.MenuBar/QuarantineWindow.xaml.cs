// Roda addition (new file, 25 Dec 2026, card 4278A). Licensed under the Apache License 2.0, like the rest of this tree.
// The quarantine's list, opened from the power tools menu and from the list of leftovers: what was put aside, from which
// program and how long ago, each with Put back and Delete for good.
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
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
    public partial class QuarantineWindow : Window
    {
        /// <summary>A line of the list, in words.</summary>
        public sealed class Row
        {
            public QuarantineItem Item { get; init; }
            public string Program { get; init; }
            public string Kind => AutoTranslate.Text(Item.Record?.Key != null ? "Registry" : "Folder");
            public string Path => Item.Record?.From ?? Item.Folder;
            public string Note => Item.PartGone ? AutoTranslate.Text("Roda began to delete this for good and did not finish. What is left can only be deleted.")
                : Item.StillThere ? AutoTranslate.Text("It is at its old place too.") : null;
            public bool CanPutBack => Item.Record != null && !Item.PartGone;
            public string Spoken => $"{Kind} {Path}, {Program} {Note}";
        }

        private static QuarantineWindow _open;

        private readonly Quarantine _quarantine;
        private ObservableCollection<Row> _rows;
        private bool _moving;

        public static void ShowOne()
        {
            if (_open == null)
            {
                _open = new QuarantineWindow(new Quarantine(Quarantine.DefaultFolder));
                _open.Closed += (s, e) => _open = null;
                _open.Show();
            }
            else if (_open.Items.IsEnabled) _ = _open.ReadAsync();   // more may have been put aside since
            _open.Activate();
        }

        private QuarantineWindow(Quarantine quarantine)
        {
            _quarantine = quarantine;
            InitializeComponent();
            this.KeepInWorkArea();
            Loaded += async (s, e) => await ReadAsync();
            Closing += (s, e) => e.Cancel = _moving;
        }

        private async Task ReadAsync()
        {
            Items.IsEnabled = false;
            Line.Begin("Reading the quarantine...");
            try
            {
                Show(await Task.Run(_quarantine.List), DateTime.Now);
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"Quarantine window: the quarantine could not be read: {ex}");
                Line.End("The quarantine could not be read.");
            }
            Items.IsEnabled = true;
        }

        private void Show(List<QuarantineItem> items, DateTime now)
        {
            _rows = new ObservableCollection<Row>(items.Select(i => new Row
            {
                Item = i,
                Program = i.Record == null ? AutoTranslate.Text("Roda cannot read what this was") : $"{i.Record.Program}, {AgeText(i.Record.TakenUtc.ToLocalTime(), now)}",
            }));
            var view = new ListCollectionView(_rows);
            view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(Row.Program)));
            Items.ItemsSource = view;
            Line.End(items.Count == 0 ? "The quarantine is empty." : "");
        }

        /// <summary>"Today", "Yesterday", or the day and how many days ago that is.</summary>
        internal static string AgeText(DateTime taken, DateTime now)
        {
            int days = (now.Date - taken.Date).Days;
            string day = WhereWasIWindow.DayText(taken, now);
            return days < 2 ? day : $"{day}, {string.Format(AutoTranslate.Text("{0} days ago"), days)}";
        }

        private async void PutBack_Click(object sender, RoutedEventArgs e) =>
            await DoAsync((Row)((FrameworkElement)sender).DataContext, "Putting it back...", _quarantine.PutBack, "{0} is back where it was.");

        private async void Delete_Click(object sender, RoutedEventArgs e)
        {
            var row = (Row)((FrameworkElement)sender).DataContext;
            Items.IsEnabled = false;   // the question does not hold this window: nothing may be put back behind it
            if (await RodaMessage.AskAsync(this, Question(row), AutoTranslate.Text("Delete for good?"), RodaMessageImage.Warning, AutoTranslate.Text("Delete for good"), cancelIsDefault: true))
                await DoAsync(row, "Deleting it for good...", _quarantine.DeleteForGood, "{0} is deleted for good.");
            Items.IsEnabled = true;
        }

        internal static string Question(Row row) =>
            string.Format(AutoTranslate.Text("Roda deletes this for good. It cannot be undone.\n\n{0}\n{1} {2}\n\nOnly what is in the quarantine goes. What is at its old place now stays."), row.Program, row.Kind, row.Path);

        /// <param name="what">Gives null when it was done, else why not, for the translation table.</param>
        private async Task DoAsync(Row row, string wait, Func<QuarantineItem, string> what, string done)
        {
            _moving = true;
            Items.IsEnabled = CloseButton.IsEnabled = false;
            Line.Begin(wait);
            string why;
            try
            {
                why = await Task.Run(() => what(row.Item));
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"Quarantine window: {row.Path}: {ex}");
                why = "Something went wrong on the way. The list shows what is left.";
            }
            if (why == null) _rows.Remove(row);
            else await ReadAsync();   // what is left of it can have changed
            Line.End(why ?? string.Format(AutoTranslate.Text(done), row.Path));
            _moving = false;
            Items.IsEnabled = CloseButton.IsEnabled = true;
        }

        private void Close_Click(object sender, RoutedEventArgs e) => Close();
    }
}
