using Roda.Clock;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Roda.MenuBarExtensions
{
    /// <summary>Roda addition (6 Dec 2026, 1920B): the date converter ("Convert dates..." in the clock's menu). The
    /// Gregorian date on the left, a chosen calendar on the right, both at once; type in either. The weekday under both;
    /// a calendar outside its .NET range is greyed with the range shown. Below: the double date to copy, which calendar
    /// each country used on that day (Roda's own table), and the warnings.</summary>
    public sealed class ClockConverterWindow : Window
    {
        private static ClockConverterWindow _open;

        private static readonly string[] JapaneseEraNames = { "Meiji", "Taisho", "Showa", "Heisei", "Reiwa" };

        private readonly TextBox _gDay = new TextBox { Width = 36 }, _gYear = new TextBox { Width = 56 };
        private readonly ComboBox _gMonth = new ComboBox { Width = 110 };
        private readonly TextBlock _gWeekday = new TextBlock(), _gNote = new TextBlock { Opacity = 0.75, TextWrapping = TextWrapping.Wrap };

        private readonly ComboBox _calendar = new ComboBox { Width = 250 };
        private readonly ComboBox _era = new ComboBox { Width = 80, Visibility = Visibility.Collapsed };
        private readonly TextBox _cDay = new TextBox { Width = 36 }, _cYear = new TextBox { Width = 56 };
        private readonly ComboBox _cMonth = new ComboBox { Width = 150 };
        private readonly TextBlock _cWeekday = new TextBlock(), _cText = new TextBlock { TextWrapping = TextWrapping.Wrap }, _cNote = new TextBlock { Opacity = 0.75, TextWrapping = TextWrapping.Wrap };
        private readonly StackPanel _cFields = new StackPanel();

        private readonly TextBlock _double = new TextBlock { FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        private readonly Button _copy = new Button { Content = "Copy", MinWidth = 60, Margin = new Thickness(10, 0, 0, 0) };
        private readonly StackPanel _countries = new StackPanel();
        private readonly StackPanel _warnings = new StackPanel();

        private DateTime _date = DateTime.Today;
        private bool _filling;

        public static void Open(string calendarId)
        {
            if (_open != null)
            {
                _open.Activate();
                return;
            }
            _open = new ClockConverterWindow(calendarId);
            _open.Closed += (s, e) => _open = null;
            _open.Show();
            _open.Activate();
        }

        private ClockConverterWindow(string calendarId)
        {
            Title = "Convert dates";
            SetResourceReference(StyleProperty, "RodaDialogWindow");   // the theme's dialog look (themes build, 6 Dec 2026)
            SizeToContent = SizeToContent.WidthAndHeight;
            ResizeMode = ResizeMode.CanMinimize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;

            for (int m = 1; m <= 12; m++) _gMonth.Items.Add(ClockCalendars.GregorianMonth(m));
            foreach (ClockCalendar c in ClockCalendars.All.Where(c => c.Id != "Gregorian"))
                _calendar.Items.Add(new ComboBoxItem { Content = c.Name, Tag = c.Id });
            _calendar.SelectedItem = _calendar.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == calendarId) ?? _calendar.Items[0];
            for (int i = 0; i < JapaneseEraNames.Length; i++) _era.Items.Add(JapaneseEraNames[i]);

            var left = Side("Gregorian (New Style)", null, _gDay, _gMonth, _gYear, null);
            left.Children.Add(Pad(_gWeekday));
            left.Children.Add(Pad(_gNote));

            _cFields.Children.Add(Fields(_cDay, _cMonth, _cYear, _era));
            _cFields.Children.Add(Pad(_cWeekday));
            _cFields.Children.Add(Pad(_cText));
            var right = Side(null, _calendar, null, null, null, _cFields);
            right.Children.Add(Pad(_cNote));

            var sides = new Grid();
            sides.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(300) });
            sides.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(330) });
            Grid.SetColumn(right, 1);
            sides.Children.Add(left);
            sides.Children.Add(right);

            var doubleLine = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };
            doubleLine.Children.Add(new TextBlock { Text = "Double date (Old / New Style): ", VerticalAlignment = VerticalAlignment.Center });
            doubleLine.Children.Add(_double);
            doubleLine.Children.Add(_copy);
            _copy.Click += (s, e) => CopyDouble();

            var root = new StackPanel { Margin = new Thickness(14) };
            root.Children.Add(sides);
            root.Children.Add(new Separator { Margin = new Thickness(0, 10, 0, 6) });
            root.Children.Add(doubleLine);
            root.Children.Add(new TextBlock { Text = "The calendar in civil use on this day:", Margin = new Thickness(0, 10, 0, 2) });
            root.Children.Add(new ScrollViewer { Content = _countries, MaxHeight = 180, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            root.Children.Add(_warnings);
            Content = root;

            _gDay.TextChanged += (s, e) => FromGregorian();
            _gYear.TextChanged += (s, e) => FromGregorian();
            _gMonth.SelectionChanged += (s, e) => FromGregorian();
            _cDay.TextChanged += (s, e) => FromCalendar();
            _cYear.TextChanged += (s, e) => { FillCalendarMonths(); FromCalendar(); };
            _cMonth.SelectionChanged += (s, e) => FromCalendar();
            _era.SelectionChanged += (s, e) => { FillCalendarMonths(); FromCalendar(); };
            _calendar.SelectionChanged += (s, e) => Fill(fromLeft: true);

            Fill(fromLeft: false);
            Fill(fromLeft: true);
        }

        private static FrameworkElement Pad(FrameworkElement e)
        {
            e.Margin = new Thickness(0, 4, 10, 0);
            return e;
        }

        private static StackPanel Side(string title, ComboBox picker, TextBox day, ComboBox month, TextBox year, UIElement fields)
        {
            var p = new StackPanel { Margin = new Thickness(0, 0, 10, 0) };
            if (title != null) p.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 3, 0, 6) });
            if (picker != null)
            {
                picker.Margin = new Thickness(0, 0, 0, 4);
                p.Children.Add(picker);
            }
            if (day != null) p.Children.Add(Fields(day, month, year, null));
            if (fields != null) p.Children.Add(fields);
            return p;
        }

        private static StackPanel Fields(TextBox day, ComboBox month, TextBox year, ComboBox era)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            void Label(string t) => row.Children.Add(new TextBlock { Text = t, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) });
            Label("Day");
            day.Margin = new Thickness(0, 0, 8, 0);
            row.Children.Add(day);
            month.Margin = new Thickness(0, 0, 8, 0);
            row.Children.Add(month);
            if (era != null)
            {
                era.Margin = new Thickness(0, 0, 6, 0);
                row.Children.Add(era);
            }
            Label("Year");
            row.Children.Add(year);
            return row;
        }

        private ClockCalendar Chosen => ClockCalendars.Get((_calendar.SelectedItem as ComboBoxItem)?.Tag as string) ?? ClockCalendars.Get("Julian");

        private static bool TryInt(string text, out int v) => int.TryParse((text ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out v);

        private void FromGregorian()
        {
            if (_filling) return;
            if (TryInt(_gDay.Text, out int d) && TryInt(_gYear.Text, out int y) && _gMonth.SelectedIndex >= 0
                && y >= 1 && y <= 9999 && d >= 1 && d <= DateTime.DaysInMonth(y, _gMonth.SelectedIndex + 1))
            {
                _date = new DateTime(y, _gMonth.SelectedIndex + 1, d);
                _gNote.Text = "";
                Fill(fromLeft: true);
            }
            else
            {
                _gNote.Text = "Not a date (years 1 to 9999).";
            }
        }

        private void FromCalendar()
        {
            if (_filling) return;
            ClockCalendar c = Chosen;
            int era = c.Id == "Japanese" && _era.SelectedIndex >= 0 ? _era.SelectedIndex + 1 : 0;
            if (TryInt(_cDay.Text, out int d) && TryInt(_cYear.Text, out int y) && _cMonth.SelectedIndex >= 0
                && ClockCalendars.TryToGregorian(c, y, _cMonth.SelectedIndex + 1, d, out DateTime g, era))
            {
                _date = g;
                _cNote.Text = "";
                Fill(fromLeft: false);
            }
            else
            {
                _cNote.Text = "Not a date in this calendar.";
            }
        }

        private void FillCalendarMonths()
        {
            if (_filling) return;
            ClockCalendar c = Chosen;
            if (!TryInt(_cYear.Text, out int y)) return;
            int era = c.Id == "Japanese" && _era.SelectedIndex >= 0 ? _era.SelectedIndex + 1 : 0;
            IReadOnlyList<string> names;
            try { names = ClockCalendars.MonthNames(c, y, era); }
            catch (Exception) { return; }
            if (names.Count == 0) return;
            int keep = _cMonth.SelectedIndex;
            bool was = _filling;
            _filling = true;
            _cMonth.Items.Clear();
            foreach (string n in names) _cMonth.Items.Add(n);
            _cMonth.SelectedIndex = Math.Min(Math.Max(keep, 0), names.Count - 1);
            _filling = was;
        }

        /// <summary>Shows _date on both sides; fromLeft fills the right side (the left was typed), else the left.</summary>
        private void Fill(bool fromLeft)
        {
            _filling = true;
            try
            {
                if (!fromLeft)
                {
                    _gDay.Text = _date.Day.ToString(CultureInfo.InvariantCulture);
                    _gMonth.SelectedIndex = _date.Month - 1;
                    _gYear.Text = _date.Year.ToString(CultureInfo.InvariantCulture);
                    _gNote.Text = "";
                }
                _gWeekday.Text = _date.ToString("dddd", CultureInfo.InvariantCulture);

                ClockCalendar c = Chosen;
                _era.Visibility = c.Id == "Japanese" ? Visibility.Visible : Visibility.Collapsed;
                CalendarDate p = ClockCalendars.Parts(c, _date);
                if (p == null)
                {
                    _cFields.IsEnabled = false;
                    _cFields.Opacity = 0.45;
                    _cNote.Text = "Outside this calendar's range here: " + ClockCalendars.RangeText(c) + " (Gregorian).";
                }
                else
                {
                    _cFields.IsEnabled = true;
                    _cFields.Opacity = 1;
                    if (fromLeft)
                    {
                        if (c.Id == "Japanese") _era.SelectedIndex = Math.Max(0, Math.Min(JapaneseEraNames.Length - 1, p.Era - 1));
                        _cDay.Text = p.Day.ToString(CultureInfo.InvariantCulture);
                        _cYear.Text = p.Year.ToString(CultureInfo.InvariantCulture);
                        _cMonth.Items.Clear();
                        foreach (string n in ClockCalendars.MonthNames(c, p.Year, p.Era)) _cMonth.Items.Add(n);
                        _cMonth.SelectedIndex = p.Month - 1;
                        _cNote.Text = "";
                    }
                    _cWeekday.Text = _date.ToString("dddd", CultureInfo.InvariantCulture);
                    _cText.Text = ClockCalendars.Format(c, _date) ?? "";
                }

                _double.Text = HistoricDates.DoubleDate(_date);
                _countries.Children.Clear();
                foreach (SwitchOver s in HistoricDates.Table)
                {
                    _countries.Children.Add(new TextBlock
                    {
                        Text = s.Country + ": " + s.CivilCalendarOn(_date), ToolTip = s.SwitchText, Margin = new Thickness(8, 1, 0, 1)
                    });
                }
                _warnings.Children.Clear();
                foreach (string w in HistoricDates.Warnings(_date))
                    _warnings.Children.Add(new TextBlock { Text = "• " + w, TextWrapping = TextWrapping.Wrap, MaxWidth = 620, Margin = new Thickness(0, 6, 0, 0) });
            }
            finally
            {
                _filling = false;
            }
        }

        private void CopyDouble()
        {
            try
            {
                Clipboard.SetText(_double.Text);
                _copy.Content = "Copied";
                var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
                t.Tick += (s, e) => { t.Stop(); _copy.Content = "Copy"; };
                t.Start();
            }
            catch (Exception)
            {
                _copy.Content = "Clipboard busy";
            }
        }
    }
}
