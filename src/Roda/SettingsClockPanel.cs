using Roda.Clock;
using Roda.Common.Localization;
using Roda.MenuBarExtensions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Roda
{
    // Roda addition (6 Dec 2026, 1903A): the Clock group, on the Status panel page since 10 Dec 2026 (2641A; it was on
    // the Menu Bar page). The ticks compose TimeFormat
    // (ClockFormatOptions); a format they cannot express stays as it is and shows as "Custom".
    // Then the faces' switches (1915B) and the other calendar (1918C), counts (1919B), world clocks (1910B), the
    // working-day line (1913A), .ics files (1909B), the box pin (1916A) and the time-sync check (1914A).
    // String lists are saved by assigning a NEW array (Settings.Set compares by reference).
    public partial class SettingsUI
    {
        private static readonly string[] PlaceNames = { "Off", "On the bar", "In the box" };
        private static readonly DayOfWeek[] WeekFromMonday =
            { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday };

        private void buildClockGroup()
        {
            pnlClock.Children.Clear();
#if RODAPE
            // RodaPE has no status panel, so no clock window: its menu bar clock is ticked here
            ClockFormatOptions parsed = ClockFormatOptions.TryParse(_settings.TimeFormat);
            ClockFormatOptions o = parsed ?? new ClockFormatOptions();

            var row = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(5, 0, 5, 0) };
            CheckBox Tick(string text, bool on, System.Action<bool> set)
            {
                var t = new CheckBox { Content = new Label { Content = text }, IsChecked = on, Margin = new Thickness(0, 1, 12, 1) };
                RoutedEventHandler changed = (s, e) => { set(t.IsChecked == true); _settings.TimeFormat = o.Compose(); buildClockGroup(); };
                t.Checked += changed;   // not Click: a screen reader's toggle raises none
                t.Unchecked += changed;
                row.Children.Add(t);
                return t;
            }
            Tick("24 hours", o.Hours24, v => o.Hours24 = v);
            Tick("Seconds", o.Seconds, v => o.Seconds = v);
            Tick("Weekday", o.Weekday, v => o.Weekday = v);
            Tick("Date", o.Date, v => { o.Date = v; if (!v) o.Year = false; });
            Tick("Year", o.Year, v => { o.Year = v; if (v) o.Date = true; });   // the year belongs to the date (7 Dec 2026)
            Tick("Week number", o.WeekNumber, v => o.WeekNumber = v);
            pnlClock.Children.Add(row);

            if (parsed == null)
            {
                pnlClock.Children.Add(new TextBlock
                {
                    Text = "Custom format: " + _settings.TimeFormat + ". A tick above replaces it.",
                    Margin = new Thickness(5, 2, 5, 2), Opacity = 0.75, TextWrapping = TextWrapping.Wrap
                });
            }
#endif

            buildClockFaces();

            buildClockCounts();
            buildWorldClocks();
            buildWorkingDay();
            buildIcsFiles();
            buildClockChecks();
            buildTimerPresets();   // 2182B (7 Dec 2026)
            buildEggTimes();       // the egg timer (7 Dec 2026)
        }

        private TextBlock ClockSubHeader(string text, string note = null)
        {
            var t = new TextBlock { Text = text, FontWeight = FontWeights.SemiBold, Margin = new Thickness(5, 10, 5, 2), TextWrapping = TextWrapping.Wrap };
            if (note != null)
                t.Inlines.Add(new System.Windows.Documents.Run("  " + note) { FontWeight = FontWeights.Normal });
            pnlClock.Children.Add(t);
            return t;
        }

        #region Faces and the other calendar (1915B, 1918C)

        /// <summary>10 Dec 2026 (2633A, 2636A): one face for the block's folded line (saved as the face "on the bar", which
        /// RodaPE's menu bar clock shows), and the other calendar as a line in the hover card on or off ("in the box").
        /// The old per-face Off / On the bar / In the box lists went with the menu bar clock.</summary>
        private void buildClockFaces()
        {
            ClockSubHeader("Faces", "(the folded block shows the face instead of the time)");
            ClockFaceModes modes = ClockFaceModes.Parse(_settings.ClockFaces);

            var line = new StackPanel { Orientation = Orientation.Horizontal };
            line.Children.Add(RowLabel("Folded line", 200));
            var box = new ComboBox { Width = 190, IsEditable = false };
            foreach (ClockFace f in ClockFaceModes.Faces) box.Items.Add(ClockFaceModes.NameOf(f));
            box.SelectedIndex = Array.IndexOf(ClockFaceModes.Faces, modes.BarFace);
            box.SelectionChanged += (s, e) =>
            {
                if (box.SelectedIndex < 0) return;
                ClockFaceModes m = ClockFaceModes.Parse(_settings.ClockFaces);
                ClockFace pick = ClockFaceModes.Faces[box.SelectedIndex];
                foreach (ClockFace f in ClockFaceModes.Faces) m.Set(f, f == pick ? ClockPlace.Bar : ClockPlace.Off);
                _settings.ClockFaces = m.ToString();
            };
            line.Children.Add(box);
            pnlClock.Children.Add(line);

            var calLine = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 3, 0, 0) };
            var show = new CheckBox
            {
                Content = new Label { Content = "Other calendar in the hover card" }, Width = 200, VerticalAlignment = VerticalAlignment.Center,
                IsChecked = modes[ClockFace.Calendar] != ClockPlace.Off
            };
            var cal = new ComboBox { Width = 190, IsEditable = false, ToolTip = "The calendar shown beside today's date" };
            // handled in code with 3as (13 Dec 2026): the calendar list shows only while its tick is on
            void ShowCal() => cal.Visibility = show.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            RoutedEventHandler showChanged = (s, e) =>
            {
                ClockFaceModes m = ClockFaceModes.Parse(_settings.ClockFaces);
                m.Set(ClockFace.Calendar, show.IsChecked == true ? ClockPlace.Box : ClockPlace.Off);
                _settings.ClockFaces = m.ToString();
                ShowCal();
            };
            show.Checked += showChanged;
            show.Unchecked += showChanged;
            calLine.Children.Add(show);
            ShowCal();
            foreach (ClockCalendar c in ClockCalendars.All.Where(c => c.Id != "Gregorian"))
                cal.Items.Add(new ComboBoxItem { Content = c.Name, Tag = c.Id });
            cal.SelectedItem = cal.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == _settings.ClockOtherCalendar)
                               ?? cal.Items[0];
            cal.SelectionChanged += (s, e) =>
            {
                if (cal.SelectedItem is ComboBoxItem item) _settings.ClockOtherCalendar = (string)item.Tag;
            };
            calLine.Children.Add(cal);
            pnlClock.Children.Add(calLine);
        }

        #endregion

        #region The status panel's big clock (2548C)

        /// <summary>The big clock's face in the status panel's block (9 Dec 2026); what it shows is chosen in the
        /// clock's own window.</summary>
        private void buildBigClock()
        {
            var header = new TextBlock { Text = "Status panel", FontWeight = FontWeights.SemiBold, Margin = new Thickness(5, 4, 5, 2) };
            header.Inlines.Add(new System.Windows.Documents.Run("  " + "(the block with the big clock, the month view and the tasks)") { FontWeight = FontWeights.Normal });
            pnlStatus.Children.Add(header);
            // 2554A-2557A (9 Dec 2026): the face, the 24-hour dial tick (every face) and the face's dial. Every face has
            // dials (the owner, 9 Dec): Plain is light or dark, Classic is silver or dark, Commander has four.
            var faceLine = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 3, 0, 0) };
            faceLine.Children.Add(RowLabel("Face", 200));
            var faceBox = new ComboBox { Width = 190, IsEditable = false };
            foreach (string name in new[] { "Plain", "Classic", "Commander", "Skeleton", "Minimal" }) faceBox.Items.Add(name);
            faceBox.SelectedIndex = (int)StatusClock.ParseFace(_settings.StatusPanelFace);
            faceLine.Children.Add(faceBox);
            pnlStatus.Children.Add(faceLine);

            var dialLine = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 3, 0, 0) };
            dialLine.Children.Add(RowLabel("Dial", 200));
            var dialBox = new ComboBox { Width = 190, IsEditable = false };
            dialLine.Children.Add(dialBox);
            pnlStatus.Children.Add(dialLine);
            bool filling = false;
            string[] DialsOf(int f) => StatusClock.DialsOf((BigClockFace)f);
            var dial24 = new CheckBox { Content = new Label { Content = "24-hour dial" }, IsChecked = _settings.StatusPanelDial24, Margin = new Thickness(200, 3, 0, 0) };
            void FillDials()
            {
                filling = true;
                int f = faceBox.SelectedIndex;
                string[] list = DialsOf(f);
                // Minimal has no dial and no numerals to count to 24
                dialLine.Visibility = dial24.Visibility = list.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
                if (list.Length == 0) { filling = false; return; }
                string inUse = f == (int)BigClockFace.Commander ? StatusClock.ParseDial(_settings.StatusPanelCommanderDial)
                    : f == (int)BigClockFace.Classic ? StatusClock.ParseOf(list, _settings.StatusPanelDressDial)
                    : f == (int)BigClockFace.Skeleton ? StatusClock.ParseOf(list, _settings.StatusPanelSkeletonDial) : StatusClock.ParseOf(list, _settings.StatusPanelPlainDial);
                dialBox.Items.Clear();
                foreach (string name in list) dialBox.Items.Add(name);
                dialBox.SelectedIndex = System.Array.IndexOf(list, inUse);
                filling = false;
            }
            FillDials();
            dialBox.SelectionChanged += (s, e) =>
            {
                if (filling || dialBox.SelectedIndex < 0) return;
                int f = faceBox.SelectedIndex;
                string pick = DialsOf(f)[dialBox.SelectedIndex];
                if (f == (int)BigClockFace.Commander) _settings.StatusPanelCommanderDial = pick;
                else if (f == (int)BigClockFace.Classic) _settings.StatusPanelDressDial = pick;
                else if (f == (int)BigClockFace.Skeleton) _settings.StatusPanelSkeletonDial = pick;
                else _settings.StatusPanelPlainDial = pick;
            };
            faceBox.SelectionChanged += (s, e) =>
            {
                if (faceBox.SelectedIndex < 0) return;
                _settings.StatusPanelFace = ((BigClockFace)faceBox.SelectedIndex).ToString();
                FillDials();
            };

            dial24.Checked += (s, e) => _settings.StatusPanelDial24 = true;
            dial24.Unchecked += (s, e) => _settings.StatusPanelDial24 = false;
            pnlStatus.Children.Add(dial24);
            buildTasksFile();
        }

        /// <summary>One line: the file the status panel's task list is kept in (2550A, 9 Dec 2026). It starts as
        /// tasks.md in Roda's settings folder; "Choose..." points it at another file, which need not exist yet.</summary>
        private void buildTasksFile()
        {
            // the path takes the room the label and the buttons leave, so the buttons stay on the page
            var line = new DockPanel { Margin = new Thickness(0, 3, 0, 0) };
            line.Children.Add(RowLabel("Tasks file", 200));
            var path = new TextBox
            {
                IsReadOnly = true, VerticalContentAlignment = VerticalAlignment.Center,
                Text = Roda.Common.Settings.TasksFileInUse(_settings.TasksFile)
            };
            path.ToolTip = path.Text;
            Button own = null;
            void Show()
            {
                path.Text = Roda.Common.Settings.TasksFileInUse(_settings.TasksFile);
                path.ToolTip = path.Text;
                own.Visibility = string.IsNullOrWhiteSpace(_settings.TasksFile) ? Visibility.Collapsed : Visibility.Visible;
            }
            own = SmallButton("Roda's own file", () =>
            {
                _settings.TasksFile = "";
                Show();
            });
            DockPanel.SetDock(own, Dock.Right);
            line.Children.Add(own);
            var choose = SmallButton("Choose...", () =>
            {
                using var dlg = new System.Windows.Forms.OpenFileDialog
                {
                    Filter = "Markdown files|*.md|Text files|*.txt|All files|*.*", CheckFileExists = false,
                    FileName = System.IO.Path.GetFileName(path.Text),
                    InitialDirectory = System.IO.Path.GetDirectoryName(path.Text)
                };
                if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
                _settings.TasksFile = dlg.FileName;
                Show();
            });
            DockPanel.SetDock(choose, Dock.Right);
            line.Children.Add(choose);
            line.Children.Add(path);
            Show();
            pnlStatus.Children.Add(line);
            pnlStatus.Children.Add(new TextBlock
            {
                Text = "A Markdown checklist, one task a line. Roda reads the file again when it changes, so it can be edited anywhere.",
                Opacity = 0.75, Margin = new Thickness(5, 2, 5, 0), TextWrapping = TextWrapping.Wrap
            });
        }

        #endregion

        #region Counts (1919B)

        private ListBox _countList;

        private void buildClockCounts()
        {
            ClockSubHeader("Counts", "(count-downs to and count-ups from named dates; also on the status panel's Counts tab)");
            var line = new StackPanel { Orientation = Orientation.Horizontal };
            _countList = new ListBox { Width = 340, Height = 90, Margin = new Thickness(5, 0, 5, 0) };
            System.Windows.Automation.AutomationProperties.SetName(_countList, "Counts");
            fillCounts(-1);
            line.Children.Add(_countList);
            var buttons = new StackPanel { Orientation = Orientation.Vertical };
            buttons.Children.Add(SmallButton("Add count-down...", () => addCount(false)));
            buttons.Children.Add(SmallButton("Add count-up...", () => addCount(true)));
            buttons.Children.Add(SmallButton("Edit...", editCount));
            buttons.Children.Add(SmallButton("Remove", () =>
            {
                int i = _countList.SelectedIndex;
                if (i < 0 || i >= _settings.ClockCounts.Length) return;
                var list = _settings.ClockCounts.ToList();
                list.RemoveAt(i);
                _settings.ClockCounts = list.ToArray();
                fillCounts(Math.Min(i, list.Count - 1));
            }));
            line.Children.Add(buttons);
            _countList.MouseDoubleClick += (s, e) => editCount();
            pnlClock.Children.Add(line);
        }

        private void fillCounts(int select)
        {
            _countList.Items.Clear();
            DateTime now = DateTime.Now;
            WorkingWeek week = WorkingWeek.Parse(_settings.WorkingFreeDays);
            foreach (string l in _settings.ClockCounts)
            {
                ClockCount c = ClockCount.Parse(l);
                _countList.Items.Add(c == null ? l : $"{c.Describe(now, week)}   ({AutoTranslate.Text(PlaceNames[(int)c.Place]).ToLowerInvariant()})");
            }
            _countList.SelectedIndex = select;
        }

        private void addCount(bool countUp)
        {
            ClockCount c = ClockCountDialog.Ask(null, countUp, this);
            if (c == null) return;
            ClockCountDialog.AddTo(_settings, c);
            fillCounts(_settings.ClockCounts.Length - 1);
        }

        private void editCount()
        {
            int i = _countList.SelectedIndex;
            if (i < 0 || i >= _settings.ClockCounts.Length) return;
            ClockCount old = ClockCount.Parse(_settings.ClockCounts[i]);
            if (old == null) return;
            ClockCount c = ClockCountDialog.Ask(old, !old.IsCountDown(DateTime.Now), this);
            if (c == null) return;
            var list = _settings.ClockCounts.ToList();
            list[i] = c.ToString();
            _settings.ClockCounts = list.ToArray();
            fillCounts(i);
        }

        #endregion

        #region World clocks (1910B)

        private void buildWorldClocks()
        {
            ClockSubHeader("World clocks", "(in the hover card on the status panel's clock)");
            var list = new ListBox { Width = 340, Height = 80, Margin = new Thickness(5, 0, 5, 0), HorizontalAlignment = HorizontalAlignment.Left };
            System.Windows.Automation.AutomationProperties.SetName(list, "World clocks");
            void Fill(int select)
            {
                list.Items.Clear();
                foreach (string l in _settings.WorldClocks)
                {
                    WorldClock w = WorldClock.Parse(l);
                    if (w == null) { list.Items.Add(l); continue; }
                    string zone = w.ZoneId;
                    try { zone = TimeZoneInfo.FindSystemTimeZoneById(w.ZoneId).DisplayName; } catch (Exception) { zone += " (unknown to Windows)"; }
                    list.Items.Add(w.Name + "   " + zone);
                }
                list.SelectedIndex = select;
            }
            Fill(-1);
            pnlClock.Children.Add(list);

            var edit = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };
            var zones = new ComboBox { Width = 250, IsEditable = false, Margin = new Thickness(5, 0, 5, 0) };
            System.Windows.Automation.AutomationProperties.SetName(zones, "Time zone");
            foreach (TimeZoneInfo z in TimeZoneInfo.GetSystemTimeZones())
                zones.Items.Add(new ComboBoxItem { Content = z.DisplayName, Tag = z.Id });
            var name = new TextBox { Width = 110, VerticalContentAlignment = VerticalAlignment.Center, ToolTip = "The name shown, as Tokyo" };
            zones.SelectionChanged += (s, e) =>
            {
                // a new pick fills the name from the zone's cities when the name box is empty
                if (string.IsNullOrWhiteSpace(name.Text) && zones.SelectedItem is ComboBoxItem z)
                {
                    string shown = (string)z.Content;
                    int close = shown.IndexOf(") ");
                    string cities = close > 0 ? shown.Substring(close + 2) : shown;
                    name.Text = cities.Split(',')[0].Trim();
                }
            };
            edit.Children.Add(zones);
            edit.Children.Add(RowLabel("Name", 30));
            edit.Children.Add(name);   // 2635A (10 Dec 2026): no "On the bar" tick; the menu bar clock is retired
            pnlClock.Children.Add(edit);

            WorldClock FromRow()
            {
                if (zones.SelectedItem is not ComboBoxItem z) return null;
                string n = string.IsNullOrWhiteSpace(name.Text) ? (string)z.Tag : name.Text.Trim();
                return new WorldClock { Name = n, ZoneId = (string)z.Tag };
            }
            void Change(Func<List<string>, int, int> change)
            {
                var l = _settings.WorldClocks.ToList();
                int select = change(l, list.SelectedIndex);
                _settings.WorldClocks = l.ToArray();
                Fill(select);
            }

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(3, 2, 0, 0) };
            buttons.Children.Add(SmallButton("Add", () =>
            {
                WorldClock w = FromRow();
                if (w != null) Change((l, i) => { l.Add(w.ToString()); return l.Count - 1; });
            }));
            buttons.Children.Add(SmallButton("Save", () =>
            {
                WorldClock w = FromRow();
                if (w != null) Change((l, i) => { if (i >= 0 && i < l.Count) l[i] = w.ToString(); return i; });
            }));
            buttons.Children.Add(SmallButton("Remove", () => Change((l, i) => { if (i >= 0 && i < l.Count) l.RemoveAt(i); return Math.Min(i, l.Count - 1); })));
            pnlClock.Children.Add(buttons);

            list.SelectionChanged += (s, e) =>
            {
                int i = list.SelectedIndex;
                WorldClock w = i >= 0 && i < _settings.WorldClocks.Length ? WorldClock.Parse(_settings.WorldClocks[i]) : null;
                if (w == null) return;
                name.Text = w.Name;
                zones.SelectedItem = zones.Items.Cast<ComboBoxItem>().FirstOrDefault(z => (string)z.Tag == w.ZoneId);
            };
        }

        #endregion

        #region Working-day line (1913A)

        private void buildWorkingDay()
        {
            ClockSubHeader("Working day");
            var line = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(5, 0, 5, 0) };
            var show = new CheckBox { Content = new Label { Content = "A line under the status panel's clock for how far the working day has come" }, IsChecked = _settings.ShowWorkingDayLine, VerticalAlignment = VerticalAlignment.Center };
            show.Checked += (s, e) => _settings.ShowWorkingDayLine = true;
            show.Unchecked += (s, e) => _settings.ShowWorkingDayLine = false;
            line.Children.Add(show);
            pnlClock.Children.Add(line);

            var hoursLine = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 3, 5, 0) };
            hoursLine.Children.Add(RowLabel("Working hours", 100));
            var hours = new TextBox { Width = 95, Text = _settings.WorkingHours, VerticalContentAlignment = VerticalAlignment.Center, ToolTip = "As 08:00-16:00" };
            var wrong = new TextBlock { Text = "write it as 08:00-16:00", Opacity = 0.75, Visibility = Visibility.Collapsed, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
            hours.TextChanged += (s, e) =>
            {
                bool ok = WorkingDay.TryParseHours(hours.Text, out _, out _);
                wrong.Visibility = ok ? Visibility.Collapsed : Visibility.Visible;
                if (ok) _settings.WorkingHours = hours.Text.Trim();
            };
            hoursLine.Children.Add(hours);
            hoursLine.Children.Add(wrong);
            pnlClock.Children.Add(hoursLine);

            var free = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 3, 5, 0) };
            free.Children.Add(RowLabel("Free days", 100));
            WorkingWeek week = WorkingWeek.Parse(_settings.WorkingFreeDays);
            foreach (DayOfWeek day in WeekFromMonday)
            {
                var t = new CheckBox { Content = new Label { Content = day.ToString().Substring(0, 3) }, IsChecked = week.FreeDays.Contains(day), Margin = new Thickness(0, 3, 10, 0), VerticalAlignment = VerticalAlignment.Center };
                DayOfWeek captured = day;
                RoutedEventHandler dayChanged = (s, e) =>
                {
                    WorkingWeek w = WorkingWeek.Parse(_settings.WorkingFreeDays);
                    if (t.IsChecked == true) w.FreeDays.Add(captured); else w.FreeDays.Remove(captured);
                    _settings.WorkingFreeDays = string.Join(";", WeekFromMonday.Where(w.FreeDays.Contains).Select(d => d.ToString().Substring(0, 3)));
                };
                t.Checked += dayChanged;
                t.Unchecked += dayChanged;
                free.Children.Add(t);
            }
            pnlClock.Children.Add(free);
            pnlClock.Children.Add(new TextBlock
            {
                Text = "Norway's public holidays are never working days. Working-day counts skip the free days too.",
                Opacity = 0.75, Margin = new Thickness(5, 2, 5, 0), TextWrapping = TextWrapping.Wrap
            });
        }

        #endregion

        #region .ics calendar files (1909B)

        private void buildIcsFiles()
        {
            ClockSubHeader("Calendar files", "(.ics, read only; their days are marked and named in the status panel's month view)");
            var line = new StackPanel { Orientation = Orientation.Horizontal };
            var list = new ListBox { Width = 340, Height = 90, Margin = new Thickness(5, 0, 5, 0) };
            System.Windows.Automation.AutomationProperties.SetName(list, "Calendar files");
            foreach (string f in _settings.ClockIcsFiles) list.Items.Add(IcsListItem(f));
            line.Children.Add(list);
            var buttons = new StackPanel { Orientation = Orientation.Vertical };
            buttons.Children.Add(SmallButton("Add file...", () =>
            {
                using var dlg = new System.Windows.Forms.OpenFileDialog { Filter = "Calendar files|*.ics|All files|*.*" };
                if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
                if (_settings.ClockIcsFiles.Contains(dlg.FileName, StringComparer.OrdinalIgnoreCase)) return;
                _settings.ClockIcsFiles = _settings.ClockIcsFiles.Concat(new[] { dlg.FileName }).ToArray();
                list.Items.Add(dlg.FileName);
            }));
            buttons.Children.Add(SmallButton("Remove", () =>
            {
                int i = list.SelectedIndex;
                if (i < 0 || i >= _settings.ClockIcsFiles.Length) return;
                var l = _settings.ClockIcsFiles.ToList();
#if !RODAPE
                Roda.Common.Ego.CalendarAddressStore.Forget(EgoRuntime.Store, l[i]);   // the address itself is in the secret store
#endif
                l.RemoveAt(i);
                _settings.ClockIcsFiles = l.ToArray();
                list.Items.RemoveAt(i);
            }));
            line.Children.Add(buttons);
            pnlClock.Children.Add(line);
#if !RODAPE
            // 24 Dec 2026: an iCal address, read with the Google calendars every 15 minutes (OnlineCalendars)
            var addressLine = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };
            var address = new TextBox { Width = 340, Margin = new Thickness(5, 0, 5, 0), VerticalContentAlignment = VerticalAlignment.Center, ToolTip = "An iCal address, as https://... or webcal://..." };
            var refused = new TextBlock { Text = "Only https:// and webcal:// addresses can be read.", Margin = new Thickness(5, 2, 5, 0), Opacity = 0.75, Visibility = Visibility.Collapsed };
            addressLine.Children.Add(address);
            addressLine.Children.Add(SmallButton("Add address", () =>
            {
                string a = address.Text.Trim();
                refused.Text = "Only https:// and webcal:// addresses can be read.";
                refused.Visibility = IcsCalendar.AddressUri(a) == null ? Visibility.Visible : Visibility.Collapsed;
                if (refused.Visibility == Visibility.Visible) return;
                address.Clear();
                var store = EgoRuntime.Store;
                if (_settings.ClockIcsFiles.Any(l => (Roda.Common.Ego.CalendarAddressStore.IsEntry(l) ? Roda.Common.Ego.CalendarAddressStore.Read(store, l) : l) == a)) return;
                string line;
                try { line = Roda.Common.Ego.CalendarAddressStore.Add(store, a); }
                catch (Exception)
                {
                    refused.Text = "Roda could not keep this address safely, so it was not added. Is Spoke-Ego working?";
                    refused.Visibility = Visibility.Visible;
                    return;
                }
                _settings.ClockIcsFiles = _settings.ClockIcsFiles.Concat(new[] { line }).ToArray();
                list.Items.Add(IcsListItem(line));
            }));
            pnlClock.Children.Add(addressLine);
            pnlClock.Children.Add(refused);
#endif
        }

        /// <summary>An address whose last read gave no calendar says so under it.</summary>
        private static object IcsListItem(string source)
        {
#if !RODAPE
            bool kept = Roda.Common.Ego.CalendarAddressStore.IsEntry(source);
            string shown = kept ? AutoTranslate.Text("iCal address at ") + Roda.Common.Ego.CalendarAddressStore.Host(source) + AutoTranslate.Text(" (kept private)") : source;
            if (kept && !OnlineCalendars.CouldNotRead(source)) return shown;
            if (OnlineCalendars.IsAddress(source) && OnlineCalendars.CouldNotRead(source))
            {
                var item = new StackPanel();
                item.Children.Add(new TextBlock { Text = shown });
                item.Children.Add(new TextBlock { Text = "No calendar came from this address the last time. Roda tries again.", Opacity = 0.75, MaxWidth = 290, HorizontalAlignment = HorizontalAlignment.Left, TextWrapping = TextWrapping.Wrap });
                return item;
            }
#endif
            return source;
        }

        #endregion

        #region Box pin and time-sync check (1916A, 1914A)

        private void buildClockChecks()
        {
            // 2634A (10 Dec 2026): the box pin went with the menu bar clock; the hover card has no pin
            ClockSubHeader("Checks");

            var sync = new CheckBox
            {
                Content = new Label { Content = "Warn in the status panel when the clock may be wrong (asks Windows' time service every 6 hours)" },
                IsChecked = _settings.EnableTimeSyncCheck, Margin = new Thickness(5, 1, 5, 1)
            };
            sync.Checked += (s, e) => _settings.EnableTimeSyncCheck = true;
            sync.Unchecked += (s, e) => _settings.EnableTimeSyncCheck = false;
            pnlClock.Children.Add(sync);
        }

        #endregion

        #region Timer presets (2182B)

        /// <summary>The action centre's three timer buttons: a length as in the search box, then an optional name
        /// ("25", "4 Tea", "1:30 Bread").</summary>
        private void buildTimerPresets()
        {
            ClockSubHeader("Timer buttons", "the three buttons on the status panel's Timer tab");
            var line = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 3, 5, 0) };
            line.Children.Add(RowLabel("Buttons", 100));
            string[] presets = _settings.TimerPresets ?? new string[0];
            var boxes = new TextBox[3];
            var wrong = new TextBlock { Text = "write a length, then a name if you like: 25, 4 Tea, 1:30 Bread", Opacity = 0.75, Visibility = Visibility.Collapsed, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
            for (int i = 0; i < 3; i++)
            {
                boxes[i] = new TextBox
                {
                    Width = 90, Margin = new Thickness(0, 0, 6, 0), VerticalContentAlignment = VerticalAlignment.Center,
                    Text = i < presets.Length ? presets[i] : "", ToolTip = "A length (25 = 25 min, 1:30, 90s, 2h), then a name if you like"
                };
                boxes[i].TextChanged += (s, e) =>
                {
                    string[] texts = boxes.Select(b => b.Text.Trim()).ToArray();
                    bool ok = texts.All(t => t.Length == 0 || ClockRequests.TryPreset(t, out _, out _));
                    wrong.Visibility = ok ? Visibility.Collapsed : Visibility.Visible;
                    if (ok) _settings.TimerPresets = texts.Where(t => t.Length > 0).ToArray();
                };
                line.Children.Add(boxes[i]);
            }
            line.Children.Add(wrong);
            pnlClock.Children.Add(line);
        }

        /// <summary>The egg timer's three lengths (7 Dec 2026): Soft, Medium, Hard, minutes in boiling water.</summary>
        private void buildEggTimes()
        {
            var line = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 3, 5, 0) };
            line.Children.Add(RowLabel("Eggs", 100));
            string[] times = _settings.EggTimes ?? new string[0];
            var boxes = new TextBox[3];
            var wrong = new TextBlock { Text = "minutes, or minutes and seconds: 6, 6:30", Opacity = 0.75, Visibility = Visibility.Collapsed, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
            for (int i = 0; i < 3; i++)
            {
                line.Children.Add(new TextBlock { Text = ClockRequests.EggKinds[i], VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) });
                boxes[i] = new TextBox
                {
                    Width = 44, Margin = new Thickness(0, 0, 10, 0), VerticalContentAlignment = VerticalAlignment.Center,
                    Text = i < times.Length ? times[i] : "", ToolTip = "Minutes in boiling water (6), or minutes and seconds (6:30)"
                };
                boxes[i].TextChanged += (s, e) =>
                {
                    string[] texts = boxes.Select(b => b.Text.Trim()).ToArray();
                    bool ok = texts.All(t => t.Length == 0 || ClockRequests.TryEggLength(t, out _));
                    wrong.Visibility = ok ? Visibility.Collapsed : Visibility.Visible;
                    if (ok) _settings.EggTimes = texts;   // kept in place: the second box is always Medium
                };
                line.Children.Add(boxes[i]);
            }
            line.Children.Add(wrong);
            pnlClock.Children.Add(line);
        }

        #endregion
    }
}
