using Roda.Clock;
using Roda.Common;
using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Roda.MenuBarExtensions
{
    /// <summary>Roda addition (6 Dec 2026, 1919B): the small window for one count (name, date, optional time, every year,
    /// how it is counted, where it shows). Shared by the clock's menu (Count-down... / Count-up...) and Settings' Clock
    /// group.</summary>
    public sealed class ClockCountDialog : Window
    {
        private readonly TextBox _name = new TextBox { Width = 220 };
        private readonly DatePicker _date = new DatePicker { Width = 140 };
        private readonly TextBox _time = new TextBox { Width = 60, ToolTip = "Optional, as 14:30. Empty = the whole day." };
        private readonly CheckBox _yearly = new CheckBox { Content = "Every year", VerticalAlignment = VerticalAlignment.Center };
        private readonly ComboBox _mode = new ComboBox { Width = 260 };
        private readonly ComboBox _place = new ComboBox { Width = 140 };
        private readonly TextBlock _problem = new TextBlock { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap };

        public ClockCount Result { get; private set; }

        private ClockCountDialog(ClockCount count, string title)
        {
            Title = title;
            SetResourceReference(StyleProperty, "RodaDialogWindow");   // the theme's dialog look (themes build, 6 Dec 2026)
            SizeToContent = SizeToContent.WidthAndHeight;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ShowInTaskbar = true;
            Topmost = true;

            _mode.Items.Add("Days");
            _mode.Items.Add("Days, then days-hours-minutes in the last week");
            _mode.Items.Add("Working days");
            _place.Items.Add("Off");
            _place.Items.Add("On the bar");
            _place.Items.Add("In the box");

            _name.Text = count.Name;
            _date.SelectedDate = count.Moment.Date;
            _time.Text = count.HasTime ? count.Moment.ToString("HH:mm", CultureInfo.InvariantCulture) : "";
            _yearly.IsChecked = count.Yearly;
            _mode.SelectedIndex = (int)count.Mode;
            _place.SelectedIndex = (int)count.Place;

            var grid = new Grid { Margin = new Thickness(14) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            void Row(int r, string label, UIElement content)
            {
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var l = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 4, 12, 4) };
                Grid.SetRow(l, r);
                grid.Children.Add(l);
                if (content is FrameworkElement fe) fe.Margin = new Thickness(0, 4, 0, 4);
                Grid.SetRow(content, r);
                Grid.SetColumn(content, 1);
                grid.Children.Add(content);
            }

            var when = new StackPanel { Orientation = Orientation.Horizontal };
            when.Children.Add(_date);
            when.Children.Add(new TextBlock { Text = "Time", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 6, 0) });
            when.Children.Add(_time);
            when.Children.Add(new TextBlock { Text = "(optional)", Opacity = 0.7, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) });

            Row(0, "Name", _name);
            Row(1, "Date", when);
            Row(2, "", _yearly);
            Row(3, "Counted in", _mode);
            Row(4, "Shows", _place);

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
            var ok = new Button { Content = "OK", IsDefault = true, MinWidth = 75, Margin = new Thickness(0, 0, 6, 0) };
            var cancel = new Button { Content = "Cancel", IsCancel = true, MinWidth = 75 };
            ok.Click += (s, e) => Accept();
            buttons.Children.Add(ok);
            buttons.Children.Add(cancel);

            var root = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
            root.Children.Add(grid);
            _problem.Margin = new Thickness(14, 0, 14, 0);
            root.Children.Add(_problem);
            buttons.Margin = new Thickness(14, 10, 14, 0);
            root.Children.Add(buttons);
            Content = root;

            Loaded += (s, e) => { _name.Focus(); _name.SelectAll(); };
        }

        private void Accept()
        {
            if (_date.SelectedDate is not DateTime day)
            {
                Problem("Pick a date.");
                return;
            }
            var c = new ClockCount
            {
                Name = (_name.Text ?? "").Trim().Replace("|", "/"),
                Yearly = _yearly.IsChecked == true,
                Mode = (CountMode)Math.Max(0, _mode.SelectedIndex),
                Place = (ClockPlace)Math.Max(0, _place.SelectedIndex),
                Moment = day.Date
            };
            string time = (_time.Text ?? "").Trim();
            if (time.Length > 0)
            {
                if (!TimeSpan.TryParseExact(time, new[] { @"h\:mm", @"hh\:mm", @"h\.mm", @"hh\.mm" }, CultureInfo.InvariantCulture, out TimeSpan t)
                    || t >= TimeSpan.FromDays(1))
                {
                    Problem("The time is not a time of day (write it as 14:30), or leave it empty.");
                    return;
                }
                c.Moment = day.Date + t;
                c.HasTime = true;
            }
            Result = c;
            DialogResult = true;
        }

        private void Problem(string text)
        {
            _problem.Text = text;
            _problem.Visibility = Visibility.Visible;
        }

        /// <summary>Opens the window for a new count (count is null) or an existing one; returns the count, or null when
        /// cancelled. countUp only picks the title and the new count's date (today rather than a week ahead).</summary>
        public static ClockCount Ask(ClockCount count, bool countUp, Window owner = null)
        {
            DateTime today = DateTime.Today;
            ClockCount start = count ?? new ClockCount { Moment = countUp ? today : today.AddDays(7), Place = ClockPlace.Box };
            string title = count != null ? "Count" : countUp ? "Count-up" : "Count-down";
            var dlg = new ClockCountDialog(start, title);
            if (owner != null && owner.IsVisible)
            {
                dlg.Owner = owner;
                dlg.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            }
            return dlg.ShowDialog() == true ? dlg.Result : null;
        }

        /// <summary>Adds a count to Settings.ClockCounts (a new array, so the change is saved).</summary>
        public static void AddTo(Settings settings, ClockCount count)
        {
            if (count == null) return;
            settings.ClockCounts = settings.ClockCounts.Concat(new[] { count.ToString() }).ToArray();
        }
    }
}
