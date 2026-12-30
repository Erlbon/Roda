#if !RODAPE
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Roda.Common;
using Roda.DynamicDesktop.Wallpaper;
using Roda.MenuBar;
using Roda.SupportingClasses;
using OpenFileDialog = System.Windows.Forms.OpenFileDialog;
using Screen = System.Windows.Forms.Screen;

namespace Roda
{
    // Roda addition (26 Dec 2026, 1851C): the "Screens" line under "A picture" on the Wallpaper page, shown with two screens or more (and
    // for a saved Span, which stays): the same picture on every screen, each fitted to its own; a picture for each screen, picked on a
    // drawing of the screens; or one picture across all of them (Span, no longer in the fit list). Windows' own calls only (IDesktopWallpaper),
    // all of them off the UI thread. Not in RodaPE.
    public partial class SettingsUI
    {
        private enum Way { Same, Each, Span }

        private StackPanel _screensRow;          // "Screens:" and the list of the three ways
        private ComboBox _ways;
        private StackPanel _screensEach;         // the drawing of the screens and what each shows
        private ScreenDrawingPicker _screenDrawing;
        private TextBlock _screenLines;
        private bool _fillingWays;               // while the list follows the settings, showing a way must not set it

        private Way currentWay() => WindowsWallpaper.Fit() == RodaWallpaperStyle.Span ? Way.Span : _settings.PictureEach ? Way.Each : Way.Same;

        private void buildWays()
        {
            if (_ways != null)
            {
                showWays();
                return;
            }
            _ways = new ComboBox { IsEditable = false };
            foreach (var (name, way) in new[] { ("The same picture on every screen", Way.Same), ("A picture for each screen", Way.Each), ("One picture across all screens", Way.Span) })
                _ways.Items.Add(new ComboBoxItem { Content = name, Tag = way });
            _ways.SelectionChanged += (s, e) =>
            {
                if (!_fillingWays && _ways.SelectedItem is ComboBoxItem { Tag: Way way }) setWay(way);
            };
            _screensRow = new StackPanel { Orientation = Orientation.Horizontal };
            _screensRow.Children.Add(new TextBlock { Text = "Screens:" });
            _screensRow.Children.Add(_ways);

            _screenDrawing = new ScreenDrawingPicker(everyScreen(), 440, 150) { HorizontalAlignment = HorizontalAlignment.Left };
            _screenDrawing.ScreenClicked += pickScreenPicture;
            _screenLines = new TextBlock { TextWrapping = TextWrapping.Wrap, MaxWidth = 460, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(5, 0, 5, 8), Opacity = 0.8 };
            _screensEach = new StackPanel { Orientation = Orientation.Vertical, Visibility = Visibility.Collapsed };
            _screensEach.Children.Add(new TextBlock { Text = "Click a screen to pick its picture.", Margin = new Thickness(5, 4, 5, 0), Opacity = 0.8 });
            _screensEach.Children.Add(_screenDrawing);
            _screensEach.Children.Add(_screenLines);

            windowsImageBackgroundStackPanel.Children.Add(_screensRow);
            windowsImageBackgroundStackPanel.Children.Add(_screensEach);

            WindowsWallpaper.Looked += windowsLooked;
            Closed += (s, e) => WindowsWallpaper.Looked -= windowsLooked;
            showWays();
        }

        /// <summary>Which lines of "A picture" show: the path and the fit, the Screens line, and the drawing.</summary>
        private void showWays()
        {
            if (_ways == null) return;
            bool offered = _settings.DesktopBackgroundType != ImageWallpaper && (Screen.AllScreens.Length >= 2 || currentWay() == Way.Span);
            Way way = currentWay();
            _screensRow.Visibility = offered ? Visibility.Visible : Visibility.Collapsed;
            _fillingWays = true;
            _ways.SelectedItem = _ways.Items.Cast<ComboBoxItem>().First(i => (Way)i.Tag == way);
            if (way != Way.Span)
                cboWindowsBackgroundStyle.SelectedItem = cboWindowsBackgroundStyle.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (RodaWallpaperStyle)i.Tag == WindowsWallpaper.Fit());
            _fillingWays = false;
            bool each = offered && way == Way.Each;
            (txtWindowsBackgroundPath.Parent as UIElement).Visibility = each ? Visibility.Collapsed : Visibility.Visible;
            (cboWindowsBackgroundStyle.Parent as UIElement).Visibility = offered && way == Way.Span ? Visibility.Collapsed : Visibility.Visible;
            _screensEach.Visibility = each ? Visibility.Visible : Visibility.Collapsed;
            if (each) showScreenLines();
        }

        private void showScreenLines()
        {
            string windows = Path.GetFileName(txtWindowsBackgroundPath.Text);
            _screenLines.Text = string.Join("\n", Screen.AllScreens.Select((screen, i) =>
            {
                string picture = Path.GetFileName(ScreenPictureChoices.Get(_settings.ScreenPictures, WindowsWallpaper.MonitorOf(screen.DeviceName), screen.DeviceName)) is { Length: > 0 } own ? own : windows;
                return $"Screen {i + 1}: {picture}";
            }));
        }

        private void setWay(Way way)
        {
            Way was = currentWay();
            if (way == was) return;
            RodaWallpaperStyle fit = way == Way.Span ? RodaWallpaperStyle.Span : was == Way.Span ? RodaWallpaperStyle.Fill : WindowsWallpaper.Fit();
            string picture = txtWindowsBackgroundPath.Text;
            _settings.PictureEach = way == Way.Each;
            Task.Run(() =>
            {
                if (way == Way.Span)
                {
                    if (picture.Length > 0) WindowsWallpaper.SetSpan(picture);
                }
                else if (way == Way.Same && was == Way.Each && picture.Length > 0 && WindowsWallpaper.ReadScreens() is { } read)
                {
                    WindowsWallpaper.SetScreens(read.Screens.Select(s => (s.Monitor, picture)), fit);
                }
                else
                {
                    WindowsWallpaper.SetFit(fit);
                }
            }).ContinueWith(_ => Dispatcher.BeginInvoke(new Action(refreshFromWindows)), TaskScheduler.Default);
            showWays();
        }

        private static System.Collections.Generic.IEnumerable<int> everyScreen() => Enumerable.Range(0, Screen.AllScreens.Length);

        private void pickScreenPicture(int index, System.Drawing.Rectangle bounds)
        {
            _screenDrawing.SetSelectedIndices(everyScreen());   // a click asks for a picture, it singles out no screen
            Screen screen = Screen.AllScreens.FirstOrDefault(s => s.Bounds == bounds);
            if (screen == null) return;
            using var dialog = new OpenFileDialog { Filter = GetImageFilter() };
            if (dialog.SafeShowDialog() != System.Windows.Forms.DialogResult.OK) return;

            string file = dialog.FileName;
            _settings.ScreenPictures = ScreenPictureChoices.With(_settings.ScreenPictures, WindowsWallpaper.MonitorOf(screen.DeviceName), screen.DeviceName, file);
            RodaWallpaperStyle fit = WindowsWallpaper.Fit();
            _ = Task.Run(() =>
            {
                var monitor = WindowsWallpaper.ReadScreens()?.Screens.FirstOrDefault(s => s.Bounds == bounds);
                if (monitor != null) WindowsWallpaper.SetScreens(new[] { (monitor.Monitor, file) }, fit);
            });
            showScreenLines();
        }

        private void windowsLooked()
        {
            if (TabWallpaper.IsSelected) refreshFromWindows();
        }

        /// <summary>What Windows shows now, read off the UI thread: a change made in Windows' own Settings shows here. Beside Explorer
        /// a picture for each screen, and the fit, are Windows' own; as the shell only the registry can be read.</summary>
        private async void refreshFromWindows()
        {
            var now = await Task.Run(() => (Picture: WindowsWallpaper.Current(), Read: WindowsWallpaper.ReadScreens()));
            if (_settings.DesktopBackgroundType != ImageWallpaper) txtWindowsBackgroundPath.Text = now.Picture;
            if (now.Read is { } read)
            {
                var (style, tile) = WindowsWallpaper.StyleValues(Enum.Parse<RodaWallpaperStyle>(read.Position));
                if (WindowsWallpaper.Fit() != Enum.Parse<RodaWallpaperStyle>(read.Position))
                {
                    Microsoft.Win32.Registry.SetValue(@"HKEY_CURRENT_USER\Control Panel\Desktop", "WallpaperStyle", style);
                    Microsoft.Win32.Registry.SetValue(@"HKEY_CURRENT_USER\Control Panel\Desktop", "TileWallpaper", tile);
                }
                if (read.Screens.Select(s => s.Picture).Distinct(StringComparer.OrdinalIgnoreCase).Count() > 1) _settings.PictureEach = true;
                if (_settings.PictureEach)
                {
                    string text = null;
                    foreach (var monitor in read.Screens)
                        if (Screen.AllScreens.FirstOrDefault(s => s.Bounds == monitor.Bounds) is { } screen) text = ScreenPictureChoices.With(text, monitor.Monitor, screen.DeviceName, monitor.Picture);
                    _settings.ScreenPictures = text;
                }
            }
            showWays();
        }
    }
}
#endif
