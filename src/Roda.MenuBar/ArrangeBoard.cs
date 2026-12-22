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
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Roda.MenuBar
{
    /// <summary>
    /// The menu bar's items in three rows: on the bar, in the status panel, not shown (18 Dec 2026, Erlend: "E: arrange").
    /// Used by the Arrange window (icons only) and by the Menu Bar settings page (names on the chips, 3940B). A click opens a
    /// small box with the choices; dragging moves a chip to another row, or along the bar to a new place (3940B).
    /// Groups (3950A-3952A, 21 Dec 2026): each row shows the groups, a name over a thin double line, then the icons. A click on
    /// the name opens a box (Move left, Move right; Rename and Delete for an own group); dragging the name moves the whole
    /// group. "New group" adds an own group. Reset to Roda's layout, with Undo (3945B). It reads and writes the same
    /// switches as the bar's right-click menu (<see cref="MenuBarItemSwitches"/>), so they agree.
    /// </summary>
    public sealed class ArrangeBoard : StackPanel
    {
        private enum Row { Bar, Panel, Hidden }

        private const string ItemFormat = "Roda.ArrangeItem";
        private const string GroupFormat = "Roda.ArrangeGroup";
        private const string BarOnly = "";   // the key of what is no object: the clock and the status panel's button

        // The bar's layout, not the features behind it: the clipboard history and the screen grabber stay as the person set them.
        private static readonly string[] LayoutSettings =
        {
            nameof(Settings.MenuBarItemOrder), nameof(Settings.ActionCentrePlacements), nameof(Settings.EnableSysTray),
            nameof(Settings.EnableMenuExtraScreenGrab), nameof(Settings.ShowActionCentreButton), nameof(Settings.EnableMenuExtraKeyboardLayout),
            nameof(Settings.EnableMenuExtraMouse), nameof(Settings.EnableMenuExtraMeter), nameof(Settings.EnableMenuExtraClock),
            nameof(Settings.EnableMenuExtraInUse),
            nameof(Settings.EnableMenuExtraSearch), nameof(Settings.EnableMenuExtraNetwork), nameof(Settings.EnableMenuExtraVolume)
        };

        private readonly Settings _settings;
        private readonly bool _showNames;
        private readonly List<(FrameworkElement Chip, string Id, string Key, Row Row)> _chips = new List<(FrameworkElement, string, string, Row)>();
        private readonly List<(FrameworkElement Block, string Key, Row Row)> _blocks = new List<(FrameworkElement, string, Row)>();
        private Placements _placed;
        private Dictionary<string, object> _undo;
        private bool _rebuildQueued;

        public ArrangeBoard(Settings settings, bool showNames)
        {
            _settings = settings;
            _showNames = showNames;
            Loaded += (s, e) =>
            {
                _settings.PropertyChanged -= OnSettingChanged;
                _settings.PropertyChanged += OnSettingChanged;
                Build();
            };
            Unloaded += (s, e) => _settings.PropertyChanged -= OnSettingChanged;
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

        private string KeyOf(MenuBarItemSwitch sw) => _placed.GroupOfItem(sw.Id) ?? BarOnly;

        private int GroupIndex(string key) => key == BarOnly ? int.MaxValue : _placed.IndexOfGroup(key);

        private static string GroupTitle(string key) => key == BarOnly ? "Bar only" : Placements.GroupName(key);

        private static Style Resource(string key) => System.Windows.Application.Current?.TryFindResource(key) as Style;

        private void Save(Placements placed)
        {
            string text = placed.ToString();
            if (text != _settings.ActionCentrePlacements) _settings.ActionCentrePlacements = text;
        }

        private List<MenuBarItemSwitch> Available() => MenuBarItemSwitches.For(_settings).Where(sw => sw.Available).ToList();

        private void Build()
        {
            Children.Clear();
            _chips.Clear();
            _blocks.Clear();
            _placed = Placements.Parse(_settings.ActionCentrePlacements);
            // on the bar an item sits inside its group (3952A); the order inside a group is the saved one
            var all = Available().OrderBy(sw => GroupIndex(KeyOf(sw))).ToList();
            AddRow(Row.Bar, "On the menu bar", all);
            if (all.Any(sw => sw.Kind == MenuBarItemSwitchKind.Place)) AddRow(Row.Panel, "In the status panel", all);
            if (all.Any(sw => RowOf(sw) == Row.Hidden)) AddRow(Row.Hidden, "Not shown", all);
            Children.Add(Tools());

            string how = _showNames
                ? "Click an item for its choices. Drag it along the bar to move it, or to another row. Click a group's name for its choices, or drag the name to move the whole group."
                : "Click an icon for its choices, or drag it to another row. Click a group's name for its choices, or drag the name to move the whole group.";
            var hint = new TextBlock { Text = AutoTranslate.Text(how), TextWrapping = TextWrapping.Wrap, FontSize = 12, Margin = new Thickness(0, 4, 0, 0) };
            hint.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarMuted");
            Children.Add(hint);
        }

        private void AddRow(Row row, string title, List<MenuBarItemSwitch> all)
        {
            Children.Add(new TextBlock { Text = AutoTranslate.Text(title), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 6) });

            var items = all.Where(sw => RowOf(sw) == row).ToList();
            var groups = new WrapPanel { MinHeight = 44 };
            // a group with no item anywhere is kept (3951A); it shows on the bar, so something can be dragged into it
            var keys = _placed.Groups.Where(k => items.Any(sw => KeyOf(sw) == k) || (row == Row.Bar && !all.Any(sw => KeyOf(sw) == k))).ToList();
            if (items.Any(sw => KeyOf(sw) == BarOnly)) keys.Add(BarOnly);
            foreach (string key in keys) groups.Children.Add(GroupBlock(key, row, items.Where(sw => KeyOf(sw) == key).ToList()));

            var zone = new Border { Child = groups, Padding = new Thickness(6, 4, 6, 0), Margin = new Thickness(0, 0, 0, 12), MinHeight = 44, BorderThickness = new Thickness(1), Background = Brushes.Transparent, AllowDrop = true };
            zone.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            zone.PreviewDragOver += (s, e) => { e.Effects = Accepts(zone, e, row) ? DragDropEffects.Move : DragDropEffects.None; e.Handled = true; };
            zone.PreviewDrop += (s, e) => { DropOn(zone, e, row); e.Handled = true; };
            Children.Add(zone);
        }

        #region Dragging

        private static (string Key, Row Row)? GroupDrag(DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(GroupFormat)) return null;
            string[] parts = ((string)e.Data.GetData(GroupFormat)).Split(new[] { ':' }, 2);
            return (parts[1], (Row)int.Parse(parts[0]));
        }

        private bool Accepts(Border zone, DragEventArgs e, Row row)
        {
            var group = GroupDrag(e);
            if (group != null && group.Value.Row == row) return group.Value.Key != BarOnly;
            return Dragged(e).Any(sw => CanBeIn(sw, row) && (RowOf(sw) != row || e.Data.GetDataPresent(ItemFormat)));
        }

        private void DropOn(Border zone, DragEventArgs e, Row row)
        {
            Point p = e.GetPosition(zone);
            var group = GroupDrag(e);
            if (group != null && group.Value.Row == row)
            {
                _placed = Placements.Parse(_settings.ActionCentrePlacements);
                if (_placed.MoveGroupBefore(group.Value.Key, GroupBefore(zone, p, row, group.Value.Key))) Save(_placed);
                return;
            }

            var dragged = Dragged(e).Where(sw => CanBeIn(sw, row)).ToList();
            bool single = e.Data.GetDataPresent(ItemFormat) && dragged.Count == 1;
            string target = single ? TargetBlock(zone, p, row)?.Key : null;
            string before = single && row == Row.Bar && target != null ? BeforeId(zone, p, dragged[0].Id, target) : null;
            foreach (MenuBarItemSwitch sw in dragged.Where(sw => RowOf(sw) != row).ToList()) sw.Set(row == Row.Bar);
            if (!single) return;

            string id = dragged[0].Id;
            if (target != null && target != BarOnly && Enum.TryParse(id, out BarObject o) && o.ToString() == id)
            {
                _placed = Placements.Parse(_settings.ActionCentrePlacements);
                _placed.SetGroup(o, target);
                Save(_placed);
            }
            if (row == Row.Bar && before != id)
                _settings.MenuBarItemOrder = MenuBarItemOrder.MoveBefore(_settings.MenuBarItemOrder, id, before);
        }

        /// <summary>The group block of the row the pointer is in or nearest to.</summary>
        private (FrameworkElement Block, string Key, Row Row)? TargetBlock(Border zone, Point p, Row row)
        {
            (FrameworkElement Block, string Key, Row Row)? best = null;
            double bestDistance = double.MaxValue;
            foreach (var b in _blocks.Where(b => b.Row == row))
            {
                Rect r = b.Block.TransformToAncestor(zone).TransformBounds(new Rect(b.Block.RenderSize));
                double dx = p.X < r.Left ? r.Left - p.X : p.X > r.Right ? p.X - r.Right : 0;
                double dy = p.Y < r.Top ? r.Top - p.Y : p.Y > r.Bottom ? p.Y - r.Bottom : 0;
                double distance = dx * dx + dy * dy * 4;
                if (distance < bestDistance) { best = b; bestDistance = distance; }
            }
            return best;
        }

        /// <summary>The group a dragged group goes before (null = last): left of the middle of the block it is over, or the group after it.</summary>
        private string GroupBefore(Border zone, Point p, Row row, string dragged)
        {
            var shown = _blocks.Where(b => b.Row == row && b.Key != BarOnly).ToList();
            var hit = TargetBlock(zone, p, row);
            if (hit == null || hit.Value.Key == BarOnly) return null;
            Rect r = hit.Value.Block.TransformToAncestor(zone).TransformBounds(new Rect(hit.Value.Block.RenderSize));
            if (p.X < r.Left + r.Width / 2 || p.Y < r.Top) return hit.Value.Key;
            int at = shown.FindIndex(b => b.Key == hit.Value.Key);
            return at + 1 < shown.Count ? shown[at + 1].Key : null;
        }

        /// <summary>The chip of the target group on the bar that the pointer is just before (null = after the last one).</summary>
        private string BeforeId(Border zone, Point p, string draggedId, string key)
        {
            foreach (var (chip, id, chipKey, row) in _chips)
            {
                if (id == draggedId || row != Row.Bar || chipKey != key) continue;
                Rect r = chip.TransformToAncestor(zone).TransformBounds(new Rect(chip.RenderSize));
                if (p.Y <= r.Bottom && p.X < r.Left + r.Width / 2) return id;
            }
            return null;
        }

        /// <summary>The switches a drag carries: one item, or every icon of the group in the row it was picked up from.</summary>
        private IEnumerable<MenuBarItemSwitch> Dragged(DragEventArgs e)
        {
            var all = Available();
            if (e.Data.GetDataPresent(ItemFormat))
                return all.Where(sw => sw.Id == (string)e.Data.GetData(ItemFormat));
            var group = GroupDrag(e);
            if (group != null) return all.Where(sw => KeyOf(sw) == group.Value.Key && RowOf(sw) == group.Value.Row);
            return Enumerable.Empty<MenuBarItemSwitch>();
        }

        private static bool FarEnough(Point start, MouseEventArgs e)
        {
            Vector d = e.GetPosition(null) - start;
            return Math.Abs(d.X) >= SystemParameters.MinimumHorizontalDragDistance || Math.Abs(d.Y) >= SystemParameters.MinimumVerticalDragDistance;
        }

        #endregion

        /// <summary>One group of a row: its name over a thin double line, then its icons.</summary>
        private FrameworkElement GroupBlock(string key, Row row, List<MenuBarItemSwitch> items)
        {
            var name = new TextBlock { Text = AutoTranslate.Text(GroupTitle(key)), FontSize = 11, Background = Brushes.Transparent };
            name.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarMuted");
            if (key != BarOnly)
            {
                name.Cursor = Cursors.Hand;
                Point? start = null;
                // capture keeps the move events coming when the pointer leaves the small name at once
                name.PreviewMouseLeftButtonDown += (s, e) => { start = e.GetPosition(null); name.CaptureMouse(); };
                name.PreviewMouseLeftButtonUp += (s, e) =>
                {
                    name.ReleaseMouseCapture();
                    if (start == null) return;
                    start = null;
                    OpenGroupBox(name, key, row);
                };
                name.PreviewMouseMove += (s, e) =>
                {
                    if (start == null || e.LeftButton != MouseButtonState.Pressed || !FarEnough(start.Value, e)) return;
                    start = null;
                    name.ReleaseMouseCapture();
                    DragDrop.DoDragDrop(name, new DataObject(GroupFormat, (int)row + ":" + key), DragDropEffects.Move);
                };
            }

            var chips = new WrapPanel { Margin = new Thickness(0, 4, 0, 0), MinHeight = _showNames ? 30 : 36 };
            foreach (MenuBarItemSwitch sw in items) chips.Children.Add(Chip(sw, key, row));
            if (items.Count == 0)
            {
                var empty = new TextBlock { Text = AutoTranslate.Text("Empty: drag items here"), FontSize = 11, FontStyle = FontStyles.Italic, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
                empty.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarMuted");
                chips.Children.Add(empty);
            }

            var block = new StackPanel { Margin = new Thickness(0, 0, 14, 6) };
            block.Children.Add(name);
            block.Children.Add(Line(1));
            block.Children.Add(Line(0));
            block.Children.Add(chips);
            _blocks.Add((block, key, row));
            return block;
        }

        private static FrameworkElement Line(double gap)
        {
            var line = new Border { Height = 1, Margin = new Thickness(0, gap, 0, 0) };
            line.SetResourceReference(Border.BackgroundProperty, "RodaBarLine");
            return line;
        }

        private FrameworkElement Chip(MenuBarItemSwitch sw, string key, Row row)
        {
            var icon = Enum.TryParse(sw.Id, out BarObject o)
                ? BarObjectUi.CreateIcon(o, _showNames ? 16 : 20, "RodaBarText")
                : BarObjectUi.CreateIcon(PlainIcon(sw.Id), _showNames ? 16 : 20, "RodaBarText");
            FrameworkElement face = icon;
            if (_showNames)
            {
                var line = new StackPanel { Orientation = Orientation.Horizontal };
                line.Children.Add(icon);
                var text = new TextBlock { Text = AutoTranslate.Text(sw.Label), Margin = new Thickness(6, 0, 0, 0), FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
                text.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");
                line.Children.Add(text);
                face = line;
            }
            var chip = new DecoBorder
            {
                Height = _showNames ? 30 : 36, Margin = new Thickness(0, 0, 4, 4), CornerRadius = new CornerRadius(4),
                BorderThickness = new Thickness(1), BorderBrush = Brushes.Transparent, Background = Brushes.Transparent,
                Child = face, Cursor = Cursors.Hand
            };
            if (_showNames) chip.Padding = new Thickness(8, 0, 10, 0); else chip.Width = 36;
            if (!_showNames) chip.ToolTip = AutoTranslate.Text(sw.Label);
            // flat at rest, raised under the pointer (2590A)
            chip.MouseEnter += (s, e) => { chip.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine"); chip.SetResourceReference(Border.BackgroundProperty, "RodaBarPanel"); };
            chip.MouseLeave += (s, e) => { chip.BorderBrush = Brushes.Transparent; chip.Background = Brushes.Transparent; };
            IconFrame.MakeKeyboardButton(chip, () => OpenBox(chip, sw), AutoTranslate.Text(sw.Label),
                focused => { if (focused) chip.SetResourceReference(Border.BorderBrushProperty, "RodaBarAmber"); else chip.BorderBrush = Brushes.Transparent; });

            _chips.Add((chip, sw.Id, key, row));

            Point? start = null;
            chip.PreviewMouseLeftButtonDown += (s, e) => { start = e.GetPosition(null); chip.CaptureMouse(); };
            chip.PreviewMouseLeftButtonUp += (s, e) =>
            {
                chip.ReleaseMouseCapture();
                if (start == null) return;
                start = null;
                OpenBox(chip, sw);
            };
            chip.PreviewMouseMove += (s, e) =>
            {
                if (start == null || e.LeftButton != MouseButtonState.Pressed || !FarEnough(start.Value, e)) return;
                start = null;
                chip.ReleaseMouseCapture();
                DragDrop.DoDragDrop(chip, new DataObject(ItemFormat, sw.Id), DragDropEffects.Move);
            };
            return chip;
        }

        /// <summary>The items that are not a movable object: the clock, the in-use sign and the status panel's button.</summary>
        private static string PlainIcon(string id)
        {
            if (id == MenuBarItemOrder.Clock) return "M12 3a9 9 0 1 0 0 18a9 9 0 1 0 0-18z M12 7v5l3 2";
            if (id == MenuBarItemOrder.InUse) return "M9 6a3 3 0 0 1 6 0v5a3 3 0 0 1-6 0z M6 11a6 6 0 0 0 12 0 M12 17v4";
            return "M4 4h16v16H4z M15 4v16 M9 9l3 3-3 3";
        }

        #region The box a click on an item opens

        private (Popup Popup, StackPanel Box) NewBox(FrameworkElement target, string heading)
        {
            var popup = new Popup { PlacementTarget = target, Placement = PlacementMode.Bottom, StaysOpen = false, AllowsTransparency = true, PopupAnimation = PopupAnimation.None };
            var box = new StackPanel { Margin = new Thickness(10) };
            var title = new TextBlock { Text = AutoTranslate.Text(heading), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 6) };
            title.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");
            box.Children.Add(title);
            var frame = new DecoBorder { Child = box, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Margin = new Thickness(0, 2, 6, 6) };
            frame.SetResourceReference(Border.BackgroundProperty, "RodaBarBack");
            frame.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            popup.Child = frame;
            return (popup, box);
        }

        private void OpenBox(FrameworkElement chip, MenuBarItemSwitch sw)
        {
            _placed = Placements.Parse(_settings.ActionCentrePlacements);
            var (popup, box) = NewBox(chip, sw.Label);

            var choice = new StackPanel { Orientation = Orientation.Horizontal };
            choice.Children.Add(MakeButton("Segment", "On the bar", sw.On, () => { popup.IsOpen = false; if (!sw.On) sw.Set(true); }));
            string other = sw.Kind == MenuBarItemSwitchKind.Place ? "In the status panel" : "Not shown";
            choice.Children.Add(MakeButton("Segment", other, !sw.On, () => { popup.IsOpen = false; if (sw.On) sw.Set(false); }));
            box.Children.Add(choice);
            if (sw.Note != null)
            {
                var note = new TextBlock { Text = AutoTranslate.Text(sw.Note), TextWrapping = TextWrapping.Wrap, MaxWidth = 260, FontSize = 12, Margin = new Thickness(0, 8, 0, 0) };
                note.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarMuted");
                box.Children.Add(note);
            }

            if (sw.On)
            {
                // the bar as it is drawn: by group, then by the saved order
                var bar = Available().Where(x => x.On).OrderBy(x => GroupIndex(KeyOf(x))).ToList();
                int at = bar.FindIndex(x => x.Id == sw.Id);
                var move = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
                var left = MakeButton("Button", "‹ Move left", false, () => { popup.IsOpen = false; MoveOnBar(bar, at, -1); });
                left.IsEnabled = at > 0 && CanStep(bar, at, -1);
                var right = MakeButton("Button", "Move right ›", false, () => { popup.IsOpen = false; MoveOnBar(bar, at, 1); });
                right.IsEnabled = at < bar.Count - 1 && CanStep(bar, at, 1);
                move.Children.Add(left);
                move.Children.Add(right);
                box.Children.Add(move);
            }
            popup.IsOpen = true;
        }

        /// <summary>A step across a group line joins the next group, which only an object can do: the clock and the status panel's
        /// button stay out of the groups.</summary>
        private bool CanStep(List<MenuBarItemSwitch> bar, int at, int step) =>
            KeyOf(bar[at]) == KeyOf(bar[at + step]) || (KeyOf(bar[at]) != BarOnly && KeyOf(bar[at + step]) != BarOnly);

        private void MoveOnBar(List<MenuBarItemSwitch> bar, int at, int step)
        {
            MenuBarItemSwitch me = bar[at], neighbour = bar[at + step];
            if (KeyOf(me) != KeyOf(neighbour))
            {
                // over a group line: the end of the group before, or the start of the group after
                _placed = Placements.Parse(_settings.ActionCentrePlacements);
                if (Enum.TryParse(me.Id, out BarObject o)) { _placed.SetGroup(o, KeyOf(neighbour)); Save(_placed); }
                _settings.MenuBarItemOrder = MenuBarItemOrder.MoveBefore(_settings.MenuBarItemOrder, me.Id, step < 0 ? null : neighbour.Id);
                return;
            }
            string before = step < 0 ? neighbour.Id : at + 2 < bar.Count && KeyOf(bar[at + 2]) == KeyOf(me) ? bar[at + 2].Id : null;
            _settings.MenuBarItemOrder = MenuBarItemOrder.MoveBefore(_settings.MenuBarItemOrder, me.Id, before);
        }

        /// <summary>A Roda button of one class: "Segment" (flat, one of a set; Tag "sel" marks the chosen one) or "Button".</summary>
        private static Button MakeButton(string kind, string text, bool selected, Action click)
        {
            var b = new Button { Content = AutoTranslate.Text(text), Margin = new Thickness(0, 0, 4, 0), Style = Resource(kind == "Segment" ? "RodaSegment" : "RodaButton") };
            if (selected) b.Tag = "sel";
            b.Click += (s, e) => click();
            return b;
        }

        #endregion

        #region The box a click on a group's name opens (3950A, 3951A)

        private void OpenGroupBox(FrameworkElement name, string key, Row row)
        {
            _placed = Placements.Parse(_settings.ActionCentrePlacements);
            var (popup, box) = NewBox(name, GroupTitle(key));

            var shown = _blocks.Where(b => b.Row == row && b.Key != BarOnly).Select(b => b.Key).ToList();
            int at = shown.IndexOf(key);
            var move = new StackPanel { Orientation = Orientation.Horizontal };
            var left = MakeButton("Button", "‹ Move left", false, () => MoveGroup(popup, key, shown[at - 1]));
            left.IsEnabled = at > 0;
            var right = MakeButton("Button", "Move right ›", false, () => MoveGroup(popup, key, at + 2 < shown.Count ? shown[at + 2] : null));
            right.IsEnabled = at >= 0 && at < shown.Count - 1;
            move.Children.Add(left);
            move.Children.Add(right);
            box.Children.Add(move);

            if (Placements.IsOwnGroup(key))
            {
                var rename = new TextBox { Text = Placements.GroupName(key), MinWidth = 140, Margin = new Thickness(0, 8, 4, 0), MaxLength = 24 };
                rename.SetResourceReference(FrameworkElement.StyleProperty, "RodaTextBox");
                var line = new StackPanel { Orientation = Orientation.Horizontal };
                line.Children.Add(rename);
                var save = MakeButton("Button", "Rename", false, () => { popup.IsOpen = false; ChangeGroups(p => p.RenameGroup(key, rename.Text)); });
                save.Margin = new Thickness(0, 8, 4, 0);
                line.Children.Add(save);
                box.Children.Add(line);
                var delete = MakeButton("Button", "Delete group", false, () => { popup.IsOpen = false; ChangeGroups(p => p.DeleteGroup(key)); });
                delete.Margin = new Thickness(0, 8, 0, 0);
                delete.HorizontalAlignment = HorizontalAlignment.Left;
                box.Children.Add(delete);
                var note = new TextBlock { Text = AutoTranslate.Text("Its items go to the group before it."), FontSize = 11, Margin = new Thickness(0, 4, 0, 0) };
                note.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarMuted");
                box.Children.Add(note);
            }
            popup.IsOpen = true;
        }

        private void MoveGroup(Popup popup, string key, string before)
        {
            popup.IsOpen = false;
            ChangeGroups(p => p.MoveGroupBefore(key, before));
        }

        private void ChangeGroups(Func<Placements, bool> change)
        {
            _placed = Placements.Parse(_settings.ActionCentrePlacements);
            if (change(_placed)) Save(_placed);
        }

        private void OpenNewGroupBox(FrameworkElement button)
        {
            var (popup, box) = NewBox(button, "New group");
            var field = new TextBox { MinWidth = 140, Margin = new Thickness(0, 0, 4, 0), MaxLength = 24 };
            field.SetResourceReference(FrameworkElement.StyleProperty, "RodaTextBox");
            var taken = new TextBlock { Text = AutoTranslate.Text("Choose a name that is not used yet."), FontSize = 11, Visibility = Visibility.Collapsed, Margin = new Thickness(0, 4, 0, 0) };
            taken.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarAmber");
            Action add = () =>
            {
                _placed = Placements.Parse(_settings.ActionCentrePlacements);
                if (_placed.AddGroup(field.Text) == null) { taken.Visibility = Visibility.Visible; return; }
                popup.IsOpen = false;
                Save(_placed);
            };
            field.KeyDown += (s, e) => { if (e.Key == Key.Enter) add(); };
            var line = new StackPanel { Orientation = Orientation.Horizontal };
            line.Children.Add(field);
            line.Children.Add(MakeButton("Button", "Add", false, add));
            box.Children.Add(line);
            box.Children.Add(taken);
            popup.IsOpen = true;
            field.Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() => field.Focus()));
        }

        #endregion

        #region New group, Reset to Roda's layout, with Undo (3951A, 3945B)

        private FrameworkElement Tools()
        {
            var tools = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
            Button add = null;
            add = MakeButton("Button", "New group", false, () => OpenNewGroupBox(add));
            tools.Children.Add(add);
            tools.Children.Add(MakeButton("Button", "Reset to Roda's layout", false, ResetLayout));
            var undo = MakeButton("Button", "↶ Undo", false, UndoReset);
            undo.IsEnabled = _undo != null;
            tools.Children.Add(undo);
            return tools;
        }

        private void ResetLayout()
        {
            var fresh = new Settings();
            _undo = LayoutSettings.ToDictionary(name => name, name => typeof(Settings).GetProperty(name).GetValue(_settings));
            foreach (string name in LayoutSettings)
            {
                var property = typeof(Settings).GetProperty(name);
                property.SetValue(_settings, property.GetValue(fresh));
            }
            Build();
        }

        private void UndoReset()
        {
            foreach (var saved in _undo) typeof(Settings).GetProperty(saved.Key).SetValue(_settings, saved.Value);
            _undo = null;
            Build();
        }

        #endregion
    }
}
