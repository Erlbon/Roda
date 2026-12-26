// Roda addition (new file, 25 Dec 2026, card 4255A). Licensed under the Apache License 2.0, like the rest of this tree.
// "Where was I", opened from the Files menu's Recent box: the files and folders opened lately, day by day, with a search
// line, Open and Show in folder. The list is the one Windows keeps (OpenedList.cs); nothing is written down here.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using ManagedShell.Common.Logging;
using Roda.Application.Interfaces;
using Roda.Common;
using Roda.Common.Localization;

namespace Roda.MenuBar
{
    public partial class WhereWasIWindow : Window
    {
        /// <summary>A line of the list, in words.</summary>
        public sealed class Row
        {
            public OpenedItem Item { get; init; }
            public string Day { get; init; }
            public string Name => Item.Name;
            public string Path => Item.Path;
            public string Folder => Item.Folder;
            public string Time => Item.Opened.ToString("HH:mm");
            public string Spoken => $"{Time} {Name}, {Folder}";
            public object Icon => Item.IsFolder ? IconSets.Icon(IconSets.Places) : new Image { Source = FilesMenu.IconOf(Item.Path), Width = 16, Height = 16 };
        }

        private static WhereWasIWindow _open;

        private readonly ICommandService _commands;
        private readonly CancellationTokenSource _closing = new CancellationTokenSource();
        private ICollectionView _view;

        public static void ShowOne(ICommandService commands)
        {
            if (_open == null)
            {
                _open = new WhereWasIWindow(commands);
                _open.Closed += (s, e) => _open = null;
                _open.Show();
            }
            _open.Activate();
        }

        private WhereWasIWindow(ICommandService commands)
        {
            _commands = commands;
            InitializeComponent();
            this.KeepInWorkArea();
            Closed += (s, e) => _closing.Cancel();
            Loaded += async (s, e) =>
            {
                SearchLine.Focus();
                await ReadAsync();
            };
        }

        private async Task ReadAsync()
        {
            Line.Begin("Reading what was opened...");
            StaAnswer<List<OpenedItem>>[] answer = await StaWork.All(new Func<List<OpenedItem>>[] { () => OpenedList.Read(OpenedList.WindowsFolder, _closing.Token) }, Timeout.InfiniteTimeSpan);
            if (_closing.IsCancellationRequested) return;
            if (!answer[0].Answered)
            {
                ShellLogger.Warning($"Where was I: Windows' list could not be read: {OpenedList.WindowsFolder}");
                Line.End("Windows' list of what was opened could not be read.");
                return;
            }
            Show(answer[0].Value, DateTime.Now);
        }

        internal void Show(List<OpenedItem> opened, DateTime now)
        {
            _view = new ListCollectionView(opened.Select(o => new Row { Item = o, Day = DayText(o.Opened, now) }).ToList()) { Filter = r => OpenedList.Matches(((Row)r).Item, SearchLine.Text) };
            _view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(Row.Day)));
            Items.ItemsSource = _view;
            Items.SelectedIndex = 0;
            Line.End(opened.Count == 0 ? "Windows' list of what was opened is empty." : "");
        }

        /// <summary>Today, Yesterday, or the day's name and date in Roda's language.</summary>
        internal static string DayText(DateTime day, DateTime now)
        {
            if (day.Date == now.Date) return AutoTranslate.Text("Today");
            if (day.Date == now.Date.AddDays(-1)) return AutoTranslate.Text("Yesterday");
            var culture = CultureInfo.GetCultureInfo(AutoTranslate.LanguageShown.Replace('_', '-'));
            string text = day.ToString(day.Year == now.Year ? "dddd d MMMM" : "dddd d MMMM yyyy", culture);
            return char.ToUpper(text[0], culture) + text.Substring(1);
        }

        private void Search_TextChanged(object sender, TextChangedEventArgs e)
        {
            Hint.Visibility = SearchLine.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            if (_view == null) return;
            _view.Refresh();
            Items.SelectedIndex = 0;
            Line.End(_view.IsEmpty ? "Nothing matches." : "");
        }

        // the arrows walk the list while the search line keeps the keyboard, and Enter opens the chosen line
        private void Search_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            int step = e.Key == Key.Down ? 1 : e.Key == Key.Up ? -1 : 0;
            if (step != 0 && Items.Items.Count > 0)
            {
                e.Handled = true;
                Items.SelectedIndex = Math.Clamp(Items.SelectedIndex + step, 0, Items.Items.Count - 1);
                Items.ScrollIntoView(Items.SelectedItem);
            }
            else if (e.Key == Key.Enter && Items.SelectedItem is Row row)
            {
                e.Handled = true;
                Act(row, showInFolder: false);
            }
            else if (e.Key == Key.Escape && SearchLine.Text.Length > 0)
            {
                e.Handled = true;
                SearchLine.Text = "";
            }
        }

        private void Items_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Enter || e.OriginalSource is not ListBoxItem { DataContext: Row row }) return;
            e.Handled = true;
            Act(row, showInFolder: false);
        }

        private void Row_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            var line = (ListBoxItem)sender;
            if (e.ChangedButton != MouseButton.Left || ((UIElement)line.Template.FindName("Buttons", line)).IsMouseOver) return;   // two quick clicks on Show in folder
            Act((Row)line.DataContext, showInFolder: false);
        }

        private void Open_Click(object sender, RoutedEventArgs e) => Act((Row)((FrameworkElement)sender).DataContext, showInFolder: false);

        private void ShowInFolder_Click(object sender, RoutedEventArgs e) => Act((Row)((FrameworkElement)sender).DataContext, showInFolder: true);

        /// <summary>Opens it, or its folder with it marked. Explorer opens another folder, with no word, when the file is
        /// gone, so that is looked at first; a drive that is away can take long to answer.</summary>
        private async void Act(Row row, bool showInFolder)
        {
            Task<bool> looking = Task.Run(() => File.Exists(row.Path) || Directory.Exists(row.Path));
            if (await Task.WhenAny(looking, Task.Delay(300)) != looking) Line.Begin($"Looking for {row.Name}...");
            bool there = await looking;
            if (_closing.IsCancellationRequested) return;
            Line.End(there ? "" : $"{row.Name} is not there any more, or its drive is away.");
            if (!there) return;
            if (!showInFolder)
            {
                _commands.InvokeCommand("OpenLocationInWindow", ("Path", row.Path));
                return;
            }
            try { Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{row.Path}\"") { UseShellExecute = true })?.Dispose(); }
            catch (Win32Exception ex) { ShellLogger.Warning($"Where was I: Explorer did not open {row.Folder}: {ex.Message}"); }
        }

        private void Close_Click(object sender, RoutedEventArgs e) => Close();
    }
}
