using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Roda.Common;
using Roda.Common.Localization;

namespace Roda
{
    // Roda addition (25 Dec 2026, 1853A): the lines of the Slideshow choice under Background type on the Wallpaper page, built in
    // code so the XAML stays as it is: the folder, how often, in order or shuffled, and how many pictures the folder has.
    public partial class SettingsUI
    {
        private static readonly int[] SlideshowEvery = { 1, 5, 10, 15, 30, 60 };

        private StackPanel _slideshowPanel;
        private TextBlock _slideshowCount;

        private void buildSlideshowPanel()
        {
            if (_slideshowPanel != null) return;
            _slideshowPanel = new StackPanel { Orientation = Orientation.Vertical, Visibility = Visibility.Collapsed };

            var folderRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                ToolTip = "Each screen shows a picture of its own from the folder; the folder itself only, not its subfolders.",
            };
            folderRow.Children.Add(new TextBlock { Text = "Folder:" });
            var folder = new TextBox { IsReadOnly = true, MinWidth = 260, Text = _settings.SlideshowFolder };
            folderRow.Children.Add(folder);
            var choose = new Button { Content = "Choose folder...", Height = 24, Padding = new Thickness(10, 0, 10, 0) };
            choose.Click += (s, e) =>
            {
                using var dialog = new System.Windows.Forms.FolderBrowserDialog
                {
                    Description = DisplayString.Translate("A folder of pictures for the slideshow"),
                    UseDescriptionForTitle = true,
                    SelectedPath = _settings.SlideshowFolder ?? "",
                };
                if (dialog.ShowDialog() != System.Windows.Forms.DialogResult.OK || string.IsNullOrWhiteSpace(dialog.SelectedPath)) return;
                _settings.SlideshowFolder = dialog.SelectedPath;
                folder.Text = dialog.SelectedPath;
                showSlideshowCount();
            };
            folderRow.Children.Add(choose);
            _slideshowPanel.Children.Add(folderRow);

            var everyRow = new StackPanel { Orientation = Orientation.Horizontal };
            everyRow.Children.Add(new TextBlock { Text = "Change the picture every:" });
            var every = new ComboBox { IsEditable = false };
            foreach (int minutes in SlideshowEvery.Union(new[] { _settings.SlideshowMinutes }).OrderBy(m => m))
                every.Items.Add(new ComboBoxItem { Content = minutes == 1 ? "1 minute" : $"{minutes} minutes", Tag = minutes });
            every.SelectedItem = every.Items.Cast<ComboBoxItem>().First(i => (int)i.Tag == _settings.SlideshowMinutes);
            every.SelectionChanged += (s, e) =>
            {
                if (every.SelectedItem is ComboBoxItem item) _settings.SlideshowMinutes = (int)item.Tag;
            };
            everyRow.Children.Add(every);
            _slideshowPanel.Children.Add(everyRow);

            var shuffle = new CheckBox
            {
                Content = new Label { Content = "In a random order" },
                ToolTip = "Unticked, the pictures come in the order of their file names.",
                IsChecked = _settings.SlideshowShuffle,
            };
            shuffle.Checked += (s, e) => _settings.SlideshowShuffle = true;
            shuffle.Unchecked += (s, e) => _settings.SlideshowShuffle = false;
            _slideshowPanel.Children.Add(shuffle);

            _slideshowCount = new TextBlock { TextWrapping = TextWrapping.Wrap, MaxWidth = 460, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(5, 4, 5, 8), Opacity = 0.8 };
            _slideshowPanel.Children.Add(_slideshowCount);

            rodaBackgroundSettingsStackPanel.Children.Insert(rodaBackgroundSettingsStackPanel.Children.IndexOf(backgroundColourStackPanel) + 1, _slideshowPanel);
        }

        private void showSlideshowPanel(bool visible)
        {
            if (_slideshowPanel == null) return;
            _slideshowPanel.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
            if (visible) showSlideshowCount();
        }

        /// <summary>How many pictures the folder has: counted off the UI thread, a stick or a share may be slow.</summary>
        private async void showSlideshowCount()
        {
            string folder = _settings.SlideshowFolder;
            if (string.IsNullOrWhiteSpace(folder))
            {
                _slideshowCount.Text = "Choose a folder with pictures (jpg, png or bmp).";
                return;
            }
            int count = await Task.Run(() => SlideshowFolder.Pictures(folder).Count);
            _slideshowCount.Text = count switch
            {
                0 => "No pictures in this folder, or the folder is not there. The pictures that stand stay.",
                1 => "One picture in the folder. Subfolders are not used.",
                _ => $"{count} pictures in the folder. Subfolders are not used.",
            };
        }
    }
}
