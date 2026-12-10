using Roda.Clock;
using Roda.MenuBarExtensions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Roda
{
    // Roda addition (6 Dec 2026, 1903A): the Clock group on the Menu Bar page. The ticks compose TimeFormat
    // (ClockFormatOptions); a format they cannot express stays as it is and shows as "Custom" (Advanced page).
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
            ClockFormatOptions parsed = ClockFormatOptions.TryParse(_settings.TimeFormat);
            ClockFormatOptions o = parsed ?? new ClockFormatOptions();
            pnlClock.Children.Add(FormatTicks(o, () => { _settings.TimeFormat = o.Compose(); buildClockGroup(); }));

            if (parsed == null)
            {
                pnlClock.Children.Add(new TextBlock
                {
                    Text = "Custom format (Advanced page): " + _settings.TimeFormat + ". A tick above replaces it.",
                    Margin = new Thickness(5, 2, 5, 2), Opacity = 0.75, TextWrapping = TextWrapping.Wrap
                });
            }

            buildClockFaces();

            buildClockCounts();
            buildWorldClocks();
            buildWorkingDay();
            buildIcsFiles();
            buildClockChecks();
            buildTimerPresets();   // 2182B (7 Dec 2026)
            buildEggTimes();       // the egg timer (7 Dec 2026)
        }

        /// <summary>The clock's format ticks (1903A), one row; <paramref name="changed"/> saves o.Compose() and draws
        /// the row again (Date and Year tick each other). The menu bar clock and the folded status block (10 Dec 2026)
        /// both use it.</summary>
        private static WrapPanel FormatTicks(ClockFormatOptions o, System.Action changed, Thickness? margin = null)
        {
            var row = new WrapPanel { Orientation = Orientation.Horizontal, Margin = margin ?? new Thickness(5, 0, 5, 0) };
            void Tick(string text, bool on, System.Action<bool> set)
            {
                var t = new CheckBox { Content = new Label { Content = text }, IsChecked = on, Margin = new Thickness(0, 1, 12, 1) };
                t.Click += (s, e) => { set(t.IsChecked == true); changed(); };
                row.Children.Add(t);
            }
            Tick("24 hours", o.Hours24, v => o.Hours24 = v);
            Tick("Seconds", o.Seconds, v => o.Seconds = v);
            Tick("Weekday", o.Weekday, v => o.Weekday = v);
            Tick("Date", o.Date, v => { o.Date = v; if (!v) o.Year = false; });
            Tick("Year", o.Year, v => { o.Year = v; if (v) o.Date = true; });   // the year belongs to the date (7 Dec 2026)
            Tick("Week number", o.WeekNumber, v => o.WeekNumber = v);
            return row;
        }

        /// <summary>The folded block's line (10 Dec 2026): the same ticks as the menu bar clock, a value of its own,
        /// starting with the date, the year and the time and no weekday (StatusClock.FoldedDefault).</summary>
        private void buildFoldedFormat()
        {
            var label = RowLabel("Folded to one line", 200);
            label.VerticalAlignment = VerticalAlignment.Top;
            label.Margin = new Thickness(label.Margin.Left, 4, label.Margin.Right, label.Margin.Bottom);
            var line = new DockPanel { Margin = new Thickness(0, 3, 0, 0) };
            DockPanel.SetDock(label, Dock.Left);
            line.Children.Add(label);
            void Fill()
            {
                while (line.Children.Count > 1) line.Children.RemoveAt(1);
                string format = string.IsNullOrWhiteSpace(_settings.StatusPanelFoldedFormat) ? StatusClock.FoldedDefault : _settings.StatusPanelFoldedFormat;
                ClockFormatOptions o = ClockFormatOptions.TryParse(format) ?? ClockFormatOptions.TryParse(StatusClock.FoldedDefault);
                line.Children.Add(FormatTicks(o, () => { _settings.StatusPanelFoldedFormat = o.Compose(); Fill(); }, new Thickness(0)));
            }
            Fill();
            pnlStatus.Children.Add(line);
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

        private void buildClockFaces()
        {
            ClockSubHeader("Faces", "(one face on the bar, instead of the time; any number in the box beneath the clock)");
            ClockFaceModes modes = ClockFaceModes.Parse(_settings.ClockFaces);
            foreach (ClockFace face in ClockFaceModes.Faces.Concat(new[] { ClockFace.Calendar }))
            {
                var line = new StackPanel { Orientation = Orientation.Horizontal };
                line.Children.Add(RowLabel(ClockFaceModes.NameOf(face), 200));
                var box = new ComboBox { Width = 110, IsEditable = false };
                foreach (string p in PlaceNames) box.Items.Add(p);
                box.SelectedIndex = (int)modes[face];
                ClockFace captured = face;
                box.SelectionChanged += (s, e) =>
                {
                    ClockFaceModes m = ClockFaceModes.Parse(_settings.ClockFaces);
                    m.Set(captured, (ClockPlace)box.SelectedIndex);
                    _settings.ClockFaces = m.ToString();
                    Dispatcher.BeginInvoke(new Action(buildClockGroup));
                };
                line.Children.Add(box);
                if (face == ClockFace.Calendar)
                {
                    var cal = new ComboBox { Width = 190, IsEditable = false, Margin = new Thickness(8, 0, 0, 0), ToolTip = "The calendar shown beside today's date" };
                    foreach (ClockCalendar c in ClockCalendars.All.Where(c => c.Id != "Gregorian"))
                        cal.Items.Add(new ComboBoxItem { Content = c.Name, Tag = c.Id });
                    cal.SelectedItem = cal.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == _settings.ClockOtherCalendar)
                                       ?? cal.Items[0];
                    cal.SelectionChanged += (s, e) =>
                    {
                        if (cal.SelectedItem is ComboBoxItem item) _settings.ClockOtherCalendar = (string)item.Tag;
                    };
                    line.Children.Add(cal);
                }
                pnlClock.Children.Add(line);
            }
        }

        #endregion

        #region The status panel's big clock (2548C)

        private static readonly string[] BigClockNames = { "Round face and digits", "Round face only", "Digits only" };

        /// <summary>One line: what the big clock in the status panel's block shows (9 Dec 2026). The order is
        /// Roda.Clock.BigClockLook's.</summary>
        private void buildBigClock()
        {
            var header = new TextBlock { Text = "Status panel", FontWeight = FontWeights.SemiBold, Margin = new Thickness(5, 4, 5, 2) };
            header.Inlines.Add(new System.Windows.Documents.Run("  " + "(the block with the big clock, the month view and the tasks)") { FontWeight = FontWeights.Normal });
            pnlStatus.Children.Add(header);
            var line = new StackPanel { Orientation = Orientation.Horizontal };
            line.Children.Add(RowLabel("Big clock", 200));
            var box = new ComboBox { Width = 190, IsEditable = false };
            foreach (string name in BigClockNames) box.Items.Add(name);
            box.SelectedIndex = (int)StatusClock.ParseLook(_settings.StatusPanelBigClock);
            box.SelectionChanged += (s, e) =>
            {
                if (box.SelectedIndex >= 0) _settings.StatusPanelBigClock = ((BigClockLook)box.SelectedIndex).ToString();
            };
            line.Children.Add(box);
            pnlStatus.Children.Add(line);

            // 2554A-2557A (9 Dec 2026): the face, the 24-hour dial tick (every face) and the face's dial. Every face has
            // dials (Erlend, 9 Dec): Plain is light or dark, Dress is silver or dark, Commander has four.
            var faceLine = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 3, 0, 0) };
            faceLine.Children.Add(RowLabel("Face", 200));
            var faceBox = new ComboBox { Width = 190, IsEditable = false };
            foreach (string name in new[] { "Plain", "Dress", "Commander", "Skeleton" }) faceBox.Items.Add(name);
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
            void FillDials()
            {
                filling = true;
                int f = faceBox.SelectedIndex;
                string[] list = DialsOf(f);
                string inUse = f == (int)BigClockFace.Commander ? StatusClock.ParseDial(_settings.StatusPanelCommanderDial)
                    : f == (int)BigClockFace.Dress ? StatusClock.ParseOf(list, _settings.StatusPanelDressDial)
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
                else if (f == (int)BigClockFace.Dress) _settings.StatusPanelDressDial = pick;
                else if (f == (int)BigClockFace.Skeleton) _settings.StatusPanelSkeletonDial = pick;
                else _settings.StatusPanelPlainDial = pick;
            };
            faceBox.SelectionChanged += (s, e) =>
            {
                if (faceBox.SelectedIndex < 0) return;
                _settings.StatusPanelFace = ((BigClockFace)faceBox.SelectedIndex).ToString();
                FillDials();
            };

            var dial24 = new CheckBox { Content = new Label { Content = "24-hour dial" }, IsChecked = _settings.StatusPanelDial24, Margin = new Thickness(200, 3, 0, 0) };
            dial24.Checked += (s, e) => _settings.StatusPanelDial24 = true;
            dial24.Unchecked += (s, e) => _settings.StatusPanelDial24 = false;
            pnlStatus.Children.Add(dial24);
            buildFoldedFormat();   // 10 Dec 2026
            buildTasksFile();
        }

        /// <summary>One line: the file the status panel's task list is kept in (2550A, 9 Dec 2026). It starts as
        /// tasks.md in Roda's settings folder; "Choose..." points it at another file, which need not exist yet.</summary>
        private void buildTasksFile()
        {
            var line = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 3, 0, 0) };
            line.Children.Add(RowLabel("Tasks file", 200));
            var path = new TextBox
            {
                Width = 330, IsReadOnly = true, VerticalContentAlignment = VerticalAlignment.Center,
                Text = Roda.Common.Settings.TasksFileInUse(_settings.TasksFile)
            };
            path.ToolTip = path.Text;
            line.Children.Add(path);
            Button own = null;
            void Show()
            {
                path.Text = Roda.Common.Settings.TasksFileInUse(_settings.TasksFile);
                path.ToolTip = path.Text;
                own.IsEnabled = !string.IsNullOrWhiteSpace(_settings.TasksFile);
            }
            line.Children.Add(SmallButton("Choose...", () =>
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
            }));
            own = SmallButton("Roda's own file", () =>
            {
                _settings.TasksFile = "";
                Show();
            });
            line.Children.Add(own);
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
            ClockSubHeader("Counts", "(count-downs to and count-ups from named dates; also from the clock's menu)");
            var line = new StackPanel { Orientation = Orientation.Horizontal };
            _countList = new ListBox { Width = 340, Height = 90, Margin = new Thickness(5, 0, 5, 0) };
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
                _countList.Items.Add(c == null ? l : c.Describe(now, week) + "   (" + PlaceNames[(int)c.Place].ToLowerInvariant() + ")");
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
            ClockSubHeader("World clocks", "(in the clock's menu and the box; ticked ones also on the bar, dimmer)");
            var list = new ListBox { Width = 340, Height = 80, Margin = new Thickness(5, 0, 5, 0), HorizontalAlignment = HorizontalAlignment.Left };
            void Fill(int select)
            {
                list.Items.Clear();
                foreach (string l in _settings.WorldClocks)
                {
                    WorldClock w = WorldClock.Parse(l);
                    if (w == null) { list.Items.Add(l); continue; }
                    string zone = w.ZoneId;
                    try { zone = TimeZoneInfo.FindSystemTimeZoneById(w.ZoneId).DisplayName; } catch (Exception) { zone += " (unknown to Windows)"; }
                    list.Items.Add(w.Name + "   " + zone + (w.OnBar ? "   (on the bar)" : ""));
                }
                list.SelectedIndex = select;
            }
            Fill(-1);
            pnlClock.Children.Add(list);

            var edit = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };
            var zones = new ComboBox { Width = 250, IsEditable = false, Margin = new Thickness(5, 0, 5, 0) };
            foreach (TimeZoneInfo z in TimeZoneInfo.GetSystemTimeZones())
                zones.Items.Add(new ComboBoxItem { Content = z.DisplayName, Tag = z.Id });
            var name = new TextBox { Width = 110, VerticalContentAlignment = VerticalAlignment.Center, ToolTip = "The name shown, as Tokyo" };
            var onBar = new CheckBox { Content = new Label { Content = "On the bar" }, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 4, 0) };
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
            edit.Children.Add(name);
            edit.Children.Add(onBar);
            pnlClock.Children.Add(edit);

            WorldClock FromRow()
            {
                if (zones.SelectedItem is not ComboBoxItem z) return null;
                string n = string.IsNullOrWhiteSpace(name.Text) ? (string)z.Tag : name.Text.Trim();
                return new WorldClock { Name = n, ZoneId = (string)z.Tag, OnBar = onBar.IsChecked == true };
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
                onBar.IsChecked = w.OnBar;
                zones.SelectedItem = zones.Items.Cast<ComboBoxItem>().FirstOrDefault(z => (string)z.Tag == w.ZoneId);
            };
        }

        #endregion

        #region Working-day line (1913A)

        private void buildWorkingDay()
        {
            ClockSubHeader("Working day");
            var line = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(5, 0, 5, 0) };
            var show = new CheckBox { Content = new Label { Content = "A line under the clock for how far the working day has come" }, IsChecked = _settings.ShowWorkingDayLine, VerticalAlignment = VerticalAlignment.Center };
            show.Click += (s, e) => _settings.ShowWorkingDayLine = show.IsChecked == true;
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
                t.Click += (s, e) =>
                {
                    WorkingWeek w = WorkingWeek.Parse(_settings.WorkingFreeDays);
                    if (t.IsChecked == true) w.FreeDays.Add(captured); else w.FreeDays.Remove(captured);
                    _settings.WorkingFreeDays = string.Join(";", WeekFromMonday.Where(w.FreeDays.Contains).Select(d => d.ToString().Substring(0, 3)));
                };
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
            ClockSubHeader("Calendar files", "(.ics, read only; their days are marked and named in the clock's month view)");
            var line = new StackPanel { Orientation = Orientation.Horizontal };
            var list = new ListBox { Width = 340, Height = 60, Margin = new Thickness(5, 0, 5, 0) };
            foreach (string f in _settings.ClockIcsFiles) list.Items.Add(f);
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
                l.RemoveAt(i);
                _settings.ClockIcsFiles = l.ToArray();
                list.Items.RemoveAt(i);
            }));
            line.Children.Add(buttons);
            pnlClock.Children.Add(line);
        }

        #endregion

        #region Box pin and time-sync check (1916A, 1914A)

        private void buildClockChecks()
        {
            ClockSubHeader("Box and checks");
            var pin = new CheckBox { Content = new Label { Content = "Keep the box beneath the clock open (pinned)" }, IsChecked = _settings.ClockBoxPinned, Margin = new Thickness(5, 1, 5, 1) };
            pin.Click += (s, e) => _settings.ClockBoxPinned = pin.IsChecked == true;
            pnlClock.Children.Add(pin);

            string syncText = "Warn in the action centre when the clock may be wrong (asks Windows' time service every 6 hours)";
#if RODAPE
            syncText += " (not in RodaPE)";
#endif
            var sync = new CheckBox
            {
                Content = new Label { Content = syncText },
                IsChecked = _settings.EnableTimeSyncCheck, Margin = new Thickness(5, 1, 5, 1)
            };
            sync.Click += (s, e) => _settings.EnableTimeSyncCheck = sync.IsChecked == true;
#if RODAPE
            sync.IsEnabled = false;
#endif
            pnlClock.Children.Add(sync);
        }

        #endregion

        #region Timer presets (2182B)

        /// <summary>The action centre's three timer buttons: a length as in the search box, then an optional name
        /// ("25", "4 Tea", "1:30 Bread").</summary>
        private void buildTimerPresets()
        {
            ClockSubHeader("Timer buttons", "the three buttons on the action centre's Timer tab");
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
