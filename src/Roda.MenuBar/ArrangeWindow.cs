// Roda addition. Licensed under the Apache License 2.0, like the rest of this tree.
using Roda.ActionCentre;
using Roda.Common;
using Roda.Common.Localization;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Roda.MenuBar
{
    /// <summary>
    /// "Arrange the menu bar" (18 Dec 2026, Erlend: the bar's right-click menu was "an atrocity", then "E: arrange", and
    /// "we have ordered the icons into different groups, so we should show the groups"). The icons on the bar, in the
    /// status panel, and the ones that are off, each row split into the rail's groups with a thin double line. A click
    /// moves an icon to the other row; so does dragging it, and dragging a group's heading moves the whole group.
    /// It reads and writes the same switches as the Menu Bar page (<see cref="MenuBarItemSwitches"/>), so they agree.
    /// </summary>
    internal sealed class ArrangeWindow : Window
    {
        private enum Row { Bar, Panel, Hidden }

        private const string ItemFormat = "Roda.ArrangeItem";
        private const string GroupFormat = "Roda.ArrangeGroup";
        private const int BarOnly = 4;   // after the rail's four groups: the clock and the status panel's button

        private static ArrangeWindow _open;

        private readonly Settings _settings;
        private readonly StackPanel _body = new StackPanel { Width = 380 };
        private bool _rebuildQueued;

        public static void Open(Settings settings)
        {
            if (_open == null)
            {
                _open = new ArrangeWindow(settings);
                _open.Closed += (s, e) => _open = null;
                _open.Show();
            }
            _open.Activate();
        }

        private ArrangeWindow(Settings settings)
        {
            _settings = settings;
            Title = AutoTranslate.Text("Arrange the menu bar");
            SetResourceReference(StyleProperty, "RodaDialogWindow");
            SetResourceReference(FontFamilyProperty, "GlobalFontFamily");
            SizeToContent = SizeToContent.WidthAndHeight;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            KeyDown += (s, e) => { if (e.Key == Key.Escape) Close(); };

            var ground = new Border { Padding = new Thickness(12), Child = _body };
            ground.SetResourceReference(Border.BackgroundProperty, "RodaBarBack");
            ground.SetResourceReference(TextElement.ForegroundProperty, "RodaBarText");
            Content = ground;
            Build();

            // the bar and the Menu Bar page change the same settings: the card follows
            _settings.PropertyChanged += OnSettingChanged;
            Closed += (s, e) => _settings.PropertyChanged -= OnSettingChanged;
        }

        private void OnSettingChanged(object sender, PropertyChangedEventArgs e)
        {
            if (_rebuildQueued || !MenuBarItemSwitches.Rebuilds(e.PropertyName)) return;
            _rebuildQueued = true;
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => { _rebuildQueued = false; Build(); }));
        }

        private static Row RowOf(MenuBarItemSwitch sw) => sw.On ? Row.Bar : sw.Kind == MenuBarItemSwitchKind.Place ? Row.Panel : Row.Hidden;

        private static bool CanBeIn(MenuBarItemSwitch sw, Row row) =>
            row == Row.Bar || (row == Row.Panel ? sw.Kind == MenuBarItemSwitchKind.Place : sw.Kind == MenuBarItemSwitchKind.Tick);

        private static int GroupOf(MenuBarItemSwitch sw) =>
            Enum.TryParse(sw.Id, out BarObject o) ? (int)Placements.GroupOf(o) : BarOnly;

        private static string GroupName(int group)
        {
            switch (group)
            {
                case (int)RailGroup.Hardware: return "Hardware";
                case (int)RailGroup.Windows: return "Tools";
                case (int)RailGroup.Tray: return "Program icons";
                case (int)RailGroup.State: return "Alerts";
                default: return "Bar only";
            }
        }

        private void Build()
        {
            _body.Children.Clear();
            var all = MenuBarItemSwitches.For(_settings).Where(sw => sw.Available).ToList();
            AddRow(Row.Bar, "On the menu bar", all);
            if (all.Any(sw => sw.Kind == MenuBarItemSwitchKind.Place)) AddRow(Row.Panel, "In the status panel", all);
            if (all.Any(sw => RowOf(sw) == Row.Hidden)) AddRow(Row.Hidden, "Not shown", all);

            var hint = new TextBlock { Text = AutoTranslate.Text("Click an icon, or drag it to another row. Drag a heading to move its whole group."), TextWrapping = TextWrapping.Wrap, FontSize = 12, Margin = new Thickness(0, 4, 0, 0) };
            hint.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarMuted");
            _body.Children.Add(hint);
        }

        private void AddRow(Row row, string title, List<MenuBarItemSwitch> all)
        {
            var heading = new TextBlock { Text = AutoTranslate.Text(title), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 6) };
            _body.Children.Add(heading);

            var groups = new WrapPanel { MinHeight = 44 };
            foreach (var group in all.Where(sw => RowOf(sw) == row).GroupBy(GroupOf).OrderBy(g => g.Key))
                groups.Children.Add(GroupBlock(group.Key, group.ToList()));

            var zone = new Border { Child = groups, Padding = new Thickness(6, 4, 6, 4), Margin = new Thickness(0, 0, 0, 12), BorderThickness = new Thickness(1), Background = Brushes.Transparent, AllowDrop = true };
            zone.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            zone.PreviewDragOver += (s, e) => { e.Effects = Dragged(e).Any(sw => CanBeIn(sw, row) && RowOf(sw) != row) ? DragDropEffects.Move : DragDropEffects.None; e.Handled = true; };
            zone.PreviewDrop += (s, e) =>
            {
                foreach (MenuBarItemSwitch sw in Dragged(e).Where(sw => CanBeIn(sw, row) && RowOf(sw) != row).ToList())
                    sw.Set(row == Row.Bar);
                e.Handled = true;
            };
            _body.Children.Add(zone);
        }

        /// <summary>The switches a drag carries: one icon, or every icon of the group in the row it was picked up from.</summary>
        private IEnumerable<MenuBarItemSwitch> Dragged(DragEventArgs e)
        {
            var all = MenuBarItemSwitches.For(_settings).Where(sw => sw.Available).ToList();
            if (e.Data.GetDataPresent(ItemFormat))
                return all.Where(sw => sw.Id == (string)e.Data.GetData(ItemFormat));
            if (e.Data.GetDataPresent(GroupFormat) && ((string)e.Data.GetData(GroupFormat)).Split('/') is var key && key.Length == 2)
                return all.Where(sw => GroupOf(sw) == int.Parse(key[0]) && RowOf(sw) == (Row)int.Parse(key[1]));
            return Enumerable.Empty<MenuBarItemSwitch>();
        }

        /// <summary>One group of a row: its name over a thin double line, then its icons.</summary>
        private FrameworkElement GroupBlock(int group, List<MenuBarItemSwitch> items)
        {
            Row row = RowOf(items[0]);
            var name = new TextBlock { Text = AutoTranslate.Text(GroupName(group)), FontSize = 11, Cursor = Cursors.SizeAll, Background = Brushes.Transparent };
            name.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarMuted");
            Point? start = null;
            name.PreviewMouseLeftButtonDown += (s, e) => start = e.GetPosition(null);
            name.PreviewMouseLeftButtonUp += (s, e) => start = null;
            name.PreviewMouseMove += (s, e) =>
            {
                if (start == null || e.LeftButton != MouseButtonState.Pressed || !FarEnough(start.Value, e)) return;
                start = null;
                DragDrop.DoDragDrop(name, new DataObject(GroupFormat, group + "/" + (int)row), DragDropEffects.Move);
            };

            var chips = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };
            foreach (MenuBarItemSwitch sw in items) chips.Children.Add(Chip(sw));

            var block = new StackPanel { Margin = new Thickness(0, 0, 14, 6) };
            block.Children.Add(name);
            block.Children.Add(Line(1));
            block.Children.Add(Line(0));
            block.Children.Add(chips);
            return block;
        }

        private static FrameworkElement Line(double gap)
        {
            var line = new Border { Height = 1, Margin = new Thickness(0, gap, 0, 0) };
            line.SetResourceReference(Border.BackgroundProperty, "RodaBarLine");
            return line;
        }

        private static bool FarEnough(Point start, MouseEventArgs e)
        {
            Vector d = e.GetPosition(null) - start;
            return Math.Abs(d.X) >= SystemParameters.MinimumHorizontalDragDistance || Math.Abs(d.Y) >= SystemParameters.MinimumVerticalDragDistance;
        }

        private FrameworkElement Chip(MenuBarItemSwitch sw)
        {
            var icon = Enum.TryParse(sw.Id, out BarObject o)
                ? BarObjectUi.CreateIcon(o, 20, "RodaBarText")
                : BarObjectUi.CreateIcon(PlainIcon(sw.Id), 20, "RodaBarText");
            var chip = new DecoBorder
            {
                Width = 36, Height = 36, Margin = new Thickness(0, 0, 4, 0), CornerRadius = new CornerRadius(4),
                BorderThickness = new Thickness(1), BorderBrush = Brushes.Transparent, Background = Brushes.Transparent,
                Child = icon, ToolTip = AutoTranslate.Text(sw.Label), Cursor = Cursors.Hand
            };
            // flat at rest, raised under the pointer (2590A)
            chip.MouseEnter += (s, e) => { chip.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine"); chip.SetResourceReference(Border.BackgroundProperty, "RodaBarPanel"); };
            chip.MouseLeave += (s, e) => { chip.BorderBrush = Brushes.Transparent; chip.Background = Brushes.Transparent; };

            Point? start = null;
            chip.PreviewMouseLeftButtonDown += (s, e) => start = e.GetPosition(null);
            chip.PreviewMouseLeftButtonUp += (s, e) =>
            {
                if (start == null) return;
                start = null;
                // a click moves it to the other row: the bar and the panel, or the bar and off
                sw.Set(!sw.On);
            };
            chip.PreviewMouseMove += (s, e) =>
            {
                if (start == null || e.LeftButton != MouseButtonState.Pressed || !FarEnough(start.Value, e)) return;
                start = null;
                DragDrop.DoDragDrop(chip, new DataObject(ItemFormat, sw.Id), DragDropEffects.Move);
            };
            return chip;
        }

        /// <summary>The two items that are not a movable object: the clock, and the status panel's own button.</summary>
        private static string PlainIcon(string id)
        {
            if (id == MenuBarItemOrder.Clock) return "M12 3a9 9 0 1 0 0 18a9 9 0 1 0 0-18z M12 7v5l3 2";
            return "M4 4h16v16H4z M15 4v16 M9 9l3 3-3 3";
        }
    }
}
