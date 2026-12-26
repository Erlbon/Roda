using Roda.Clock;
using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Roda.ActionCentre
{
    // Roda addition (10 Dec 2026, 2637B): the timer block's fourth tab, Counts. The retired menu bar clock's
    // count-downs and count-ups (1919B), listed with ClockCount.Describe; added and changed in the same window as
    // Settings' list (ClockCountDialog, through IActionCentreOptions.AskCount), which Settings keeps too.
    public partial class PanelWindow
    {
        private bool _askingCount;   // the count window is open: the panel stays (IsTyping)

        private void BuildCountsTab()
        {
            string[] lines = _options.ClockCounts ?? new string[0];
            WorkingWeek week = _options.WorkingWeek;
            if (lines.Length == 0) _tabContent.Children.Add(Label("No counts.", Roda.Common.RodaFonts.MediumSize, "RodaBarMuted", new Thickness(0, 2, 0, 4)));
            bool first = true;
            foreach (string line in lines)
            {
                ClockCount count = ClockCount.Parse(line);
                var row = new Border { Padding = new Thickness(0, 5, 0, 5), Background = Brushes.Transparent };
                if (!first)
                {
                    row.BorderThickness = new Thickness(0, 1, 0, 0);
                    row.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
                }
                first = false;

                var text = new StackPanel();
                var top = new StackPanel { Orientation = Orientation.Horizontal };
                var value = Label("", Roda.Common.RodaFonts.MediumTitleSize, "RodaBarText", new Thickness(0));
                top.Children.Add(value);
                if (count != null && count.Name.Length > 0)
                    top.Children.Add(Label(count.Name, Roda.Common.RodaFonts.MediumSize, "RodaBarText", new Thickness(10, 0, 0, 0)));
                text.Children.Add(top);
                if (count != null) text.Children.Add(Label(When(count), Roda.Common.RodaFonts.SmallSize, "RodaBarMuted", new Thickness(0)));
                row.Child = text;

                if (count != null)
                {
                    // the count's words, kept up to date while the panel shows (days-hours-minutes near the end)
                    string shown = null;
                    void Tick()
                    {
                        string now = count.Value(DateTime.Now, week);
                        if (now == shown) return;
                        shown = now;
                        value.Text = now;
                    }
                    Tick();
                    _tickers.Add(Tick);
                    row.Cursor = Cursors.Hand;
                    row.ToolTip = "Click to change, right-click to remove";
                    text.MouseLeftButtonUp += (s, e) => EditCount(line);
                }
                else
                {
                    value.Text = line;   // a line that does not read as a count: shown as it is, so it can be removed
                }

                var menu = new ContextMenu();
                if (count != null)
                {
                    var edit = new MenuItem { Header = "Edit..." };
                    edit.Click += (s, e) => EditCount(line);
                    menu.Items.Add(edit);
                }
                var remove = new MenuItem { Header = "Remove" };
                remove.Click += (s, e) => RemoveCount(line);
                menu.Items.Add(remove);
                row.ContextMenu = menu;
                _tabContent.Children.Add(row);
            }

            var adds = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            foreach (bool up in new[] { false, true })
            {
                var add = new Button { Content = up ? "+ Add count-up..." : "+ Add count-down...", Margin = new Thickness(0, 0, 14, 0) };
                add.SetResourceReference(StyleProperty, "RodaLinkButton");
                bool countUp = up;
                add.Click += (s, e) => AddCount(countUp);
                adds.Children.Add(add);
            }
            _tabContent.Children.Add(adds);
        }

        /// <summary>The line under a count: its date (and time), every year, working days.</summary>
        private static string When(ClockCount count)
        {
            string s = count.Moment.ToString(count.HasTime ? "yyyy-MM-dd HH:mm" : "yyyy-MM-dd", CultureInfo.InvariantCulture);
            if (count.Yearly) s += " · every year";
            if (count.Mode == CountMode.Working) s += " · working days";
            return s;
        }

        private void AddCount(bool countUp)
        {
            ClockCount added = AskCount(null, countUp);
            if (added == null) return;
            _options.ClockCounts = (_options.ClockCounts ?? new string[0]).Concat(new[] { added.ToString() }).ToArray();
            RefreshTimers();
        }

        private void EditCount(string line)
        {
            ClockCount old = ClockCount.Parse(line);
            if (old == null) return;
            ClockCount changed = AskCount(old, !old.IsCountDown(DateTime.Now));
            if (changed == null) return;
            // read again: Settings' list may have changed while the window was open
            var list = (_options.ClockCounts ?? new string[0]).ToList();
            int i = list.IndexOf(line);
            if (i >= 0) list[i] = changed.ToString();
            else list.Add(changed.ToString());
            _options.ClockCounts = list.ToArray();
            RefreshTimers();
        }

        private void RemoveCount(string line)
        {
            var list = (_options.ClockCounts ?? new string[0]).ToList();
            if (!list.Remove(line)) return;
            _options.ClockCounts = list.ToArray();
            RefreshTimers();
        }

        private ClockCount AskCount(ClockCount old, bool countUp)
        {
            _askingCount = true;
            try { return _options.AskCount(old, countUp); }
            finally { _askingCount = false; }
        }
    }
}
