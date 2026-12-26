// Roda addition (new file, 26 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
// The boxes of the menus made in code (Files, Machines, Settings, Tasks): the shared heading, which folds its box, and what
// Edit adds to it: moving by the heading or with ▲ ▼, taking off with ×, how the box starts, and "Left out of the menu".
// The Programs menu, made in XAML, has the same (ProgramsMenu.Parts.cs); what is kept is MenuBoxSet's in both.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Roda.Common;
using Roda.Common.Localization;

namespace Roda.MenuBar
{
    /// <summary>Edit's line under a heading: the box starts Open, Folded or As I left it.</summary>
    public sealed class MenuBoxStarts : WrapPanel
    {
        public static readonly DependencyProperty BoxProperty = DependencyProperty.Register(nameof(Box), typeof(string), typeof(MenuBoxStarts), new PropertyMetadata(null, Changed));
        public static readonly DependencyProperty SetProperty = DependencyProperty.Register(nameof(Set), typeof(MenuBoxSet), typeof(MenuBoxStarts), new PropertyMetadata(null, Changed));

        /// <summary>The box's key.</summary>
        public string Box { get => (string)GetValue(BoxProperty); set => SetValue(BoxProperty, value); }
        public MenuBoxSet Set { get => (MenuBoxSet)GetValue(SetProperty); set => SetValue(SetProperty, value); }

        private readonly Dictionary<string, Button> _buttons = new Dictionary<string, Button>();

        public MenuBoxStarts()
        {
            Margin = new Thickness(8, 0, 4, 4);
            ToolTip = AutoTranslate.Text("How the box is each time the menu opens");
            SetValue(TextBlock.FontWeightProperty, FontWeights.Normal);
            SetResourceReference(TextBlock.FontSizeProperty, "SmallFontSize");
            SetResourceReference(TextBlock.FontFamilyProperty, "SmallFontFamily");
            var label = new TextBlock { Text = AutoTranslate.Text("Starts"), Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center };
            label.SetResourceReference(TextBlock.ForegroundProperty, "RodaMuted");
            Children.Add(label);
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            foreach ((string start, string words) in new[] { (MenuBoxSet.Open, "Open"), (MenuBoxSet.Folded, "Folded"), ("", "As I left it") })
            {
                var button = new Button { Content = AutoTranslate.Text(words), Padding = new Thickness(6, 1, 6, 1) };
                button.SetResourceReference(StyleProperty, "RodaSegment");
                button.SetResourceReference(Control.FontSizeProperty, "SmallFontSize");
                button.SetResourceReference(Control.FontFamilyProperty, "SmallFontFamily");
                MenuBoxEditor.Press(button, _ =>
                {
                    Set.StartAs(Box, start);
                    Look();
                });
                _buttons[start] = button;
                row.Children.Add(button);
            }
            var frame = new DecoBorder { Child = row, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4) };
            frame.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            frame.SetResourceReference(Border.BackgroundProperty, "RodaBarActive");
            Children.Add(frame);
        }

        private static void Changed(DependencyObject d, DependencyPropertyChangedEventArgs e) => ((MenuBoxStarts)d).Look();

        private void Look()
        {
            if (Set == null || Box == null) return;   // the two are set one after the other
            foreach (KeyValuePair<string, Button> b in _buttons) b.Value.Tag = Set.StartOf(Box) == b.Key ? "sel" : null;
        }
    }

    /// <summary>A menu calls <see cref="Begin"/> before it draws itself anew and <see cref="End"/> after; the headings do the rest.</summary>
    internal sealed class MenuBoxEditor
    {
        private const string LeftOutKey = "*leftout";

        private readonly MenuBoxSet _set;
        private readonly Func<IReadOnlyList<string>> _all;
        private readonly Action<string, bool> _takeOff;
        private readonly Action _draw;
        private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;

        private readonly Dictionary<string, Separator> _headings = new Dictionary<string, Separator>();
        private readonly List<string> _movable = new List<string>();   // the boxes Edit moves, as they stand
        private readonly List<(FrameworkElement Part, string Box)> _parts = new List<(FrameworkElement, string)>();
        private string _pressed, _focus;
        private DispatcherTimer _drag;

        /// <param name="all">Every box the menu can have, in the menu's own order.</param>
        /// <param name="takeOff">Takes a box off the menu, or (false) puts it back.</param>
        /// <param name="draw">Draws the menu anew.</param>
        public MenuBoxEditor(MenuBoxSet set, Func<IReadOnlyList<string>> all, Action<string, bool> takeOff, Action draw)
        {
            _set = set;
            _all = all;
            _takeOff = takeOff;
            _draw = draw;
        }

        /// <summary>A box is being carried: the menu is not drawn anew under it, and the press coming up is the drop, not a click.</summary>
        public bool IsCarrying { get; private set; }

        public void Begin()
        {
            _focus ??= _headings.FirstOrDefault(h => h.Value.IsKeyboardFocused).Key;
            _headings.Clear();
            _movable.Clear();
            _parts.Clear();
        }

        /// <summary>The heading that had the keyboard has it again: made anew, it has lost it.</summary>
        public void End()
        {
            string key = _focus;
            _focus = null;
            if (key == null) return;
            _dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
            {
                if (!_headings.TryGetValue(key, out Separator heading)) return;
                heading.Focus();
                Keyboard.Focus(heading);
            }));
        }

        /// <summary>A box's heading. <paramref name="button"/> is one more thing at its right, with what a press on it, or Enter on the heading, does.
        /// <paramref name="ownName"/>: the title is the user's (a folder's name), never translated.</summary>
        public Separator Heading(string key, string title, bool editing, (UIElement Look, Action Press) button = default, bool ownName = false)
        {
            bool folded = _set.IsFolded(key);
            var heading = new Separator { Tag = key, ToolTip = AutoTranslate.Text(folded ? "Show the lines" : "Fold the box") };
            AutoTranslate.SetKeep(heading, ownName && !editing);   // Edit's own parts have hover texts to translate
            MenuBoxes.MakeKeyStop(heading);
            MenuBoxes.SetTitle(heading, title);
            MenuBoxes.SetFoldable(heading, true);
            MenuBoxes.SetFolded(heading, folded);
            MenuBoxes.SetEditing(heading, editing);
            MenuBoxes.SetHeadingButton(heading, button.Look);
            // a name set by hand is looked up again, and "Fold sammen System" fits "Fold {0}"
            AccessibleNames.Say(heading, string.Format(AutoTranslate.Text(editing ? "{0} box: Ctrl+Up or Ctrl+Down moves it, Delete takes it off the menu"
                : button.Press != null ? "{0}: Enter opens the folder, Space folds or shows the box" : folded ? "Show {0}" : "Fold {0}"), title));
            heading.PreviewMouseLeftButtonDown += (s, e) =>
            {
                e.Handled = true;   // the menu must not take the press and close
                _pressed = key;
                if (editing && MenuBoxes.PartAt(heading, e) is not ("editUp" or "editDown" or "editRemove") && !IsOver(heading, button.Look, e)) WatchDrag(heading, key);
            };
            heading.PreviewMouseLeftButtonUp += (s, e) =>
            {
                e.Handled = true;
                bool pressedHere = _pressed == key;   // not where "Put it back" moved the boxes under the pointer
                _pressed = null;
                if (IsCarrying || !pressedHere) return;
                if (IsOver(heading, button.Look, e))
                {
                    button.Press();
                    return;
                }
                switch (MenuBoxes.PartAt(heading, e))
                {
                    case "editUp": Move(key, Beside(key, -1)); break;
                    case "editDown": Move(key, Beside(key, 1)); break;
                    case "editRemove": TakeOff(key, true); break;
                    default: Fold(key); break;
                }
            };
            heading.KeyDown += (s, e) =>
            {
                if (e.Key == Key.Enter && button.Press != null) button.Press();
                else if (e.Key == Key.Enter || e.Key == Key.Space) Fold(key);
                else if (editing && e.Key == Key.Delete)
                {
                    _focus = Beside(key, 1) ?? Beside(key, -1);
                    TakeOff(key, true);
                }
                else if (editing && Keyboard.Modifiers == ModifierKeys.Control && (e.Key == Key.Up || e.Key == Key.Down)) Move(key, Beside(key, e.Key == Key.Up ? -1 : 1));
                else return;
                e.Handled = true;
            };
            _headings[key] = heading;
            if (editing) _movable.Add(key);
            return Part(heading, key);
        }

        /// <summary>The same heading outside <see cref="BoxedMenuPanel"/>, which would give it its look and hand it the clicks.</summary>
        public Separator HeadingInPanel(string key, string title, bool editing)
        {
            Separator heading = Heading(key, title, editing);
            heading.IsHitTestVisible = true;
            heading.SetResourceReference(FrameworkElement.StyleProperty, MenuItem.SeparatorStyleKey);
            MenuBoxes.SetInBox(heading, true);
            return heading;
        }

        /// <summary>A part of a box: another box can be dropped on it.</summary>
        public T Part<T>(T part, string box) where T : FrameworkElement
        {
            _parts.Add((part, box));
            return part;
        }

        public MenuBoxStarts Starts(string key) => new MenuBoxStarts { Set = _set, Box = key };

        /// <summary>The last box in Edit: a button for each box taken off, which puts it back in its old place.</summary>
        public (Separator Heading, FrameworkElement Inside) LeftOut(IEnumerable<(string Key, string Title)> taken, bool inPanel = false)
        {
            string title = AutoTranslate.Text("Left out of the menu");
            Separator heading = inPanel ? HeadingInPanel(LeftOutKey, title, false) : Heading(LeftOutKey, title, false);
            if (_set.IsFolded(LeftOutKey)) return (heading, null);
            var buttons = new WrapPanel { Margin = new Thickness(8, 0, 2, 0), MaxWidth = 420, HorizontalAlignment = HorizontalAlignment.Left };
            foreach ((string key, string name) in taken)
            {
                var words = new StackPanel { Orientation = Orientation.Horizontal };
                words.Children.Add(new TextBlock { Text = "+", Margin = new Thickness(0, 0, 6, 0) });
                var text = new TextBlock { Text = name };
                AutoTranslate.SetKeep(text, true);   // in the chosen language already, or a folder's own name
                words.Children.Add(text);
                var button = new Button { Content = words, Padding = new Thickness(9, 2, 9, 2), Margin = new Thickness(0, 2, 6, 4), ToolTip = AutoTranslate.Text("Put it back") };
                button.SetResourceReference(FrameworkElement.StyleProperty, "RodaButton");
                System.Windows.Automation.AutomationProperties.SetName(button, name);
                Press(button, byKeys =>
                {
                    if (byKeys) _focus = key;
                    TakeOff(key, false);
                });
                buttons.Children.Add(button);
            }
            if (buttons.Children.Count > 0) return (heading, buttons);
            var hint = new TextBlock { Text = AutoTranslate.Text("Boxes you take off come here. Press one to put it back."), Margin = new Thickness(10, 1, 8, 4), FontSize = RodaFonts.NoteSize, TextWrapping = TextWrapping.Wrap, MaxWidth = 420, HorizontalAlignment = HorizontalAlignment.Left };
            hint.SetResourceReference(TextBlock.ForegroundProperty, "RodaMuted");
            return (heading, hint);
        }

        /// <summary>A menu line that only holds something, for a menu whose boxes are lines.</summary>
        public static MenuItem Line(FrameworkElement held)
        {
            var line = new MenuItem { Header = held, StaysOpenOnClick = true, Focusable = false };
            line.SetValue(TextBlock.FontWeightProperty, FontWeights.Normal);
            return line;
        }

        /// <summary>The box itself, for a menu that is a panel; parts that are null are left out.</summary>
        public static DecoBorder Frame(params UIElement[] parts)
        {
            var stack = new StackPanel();
            foreach (UIElement part in parts.Where(p => p != null)) stack.Children.Add(part);
            var frame = new DecoBorder { Child = stack, CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1), Padding = new Thickness(4, 4, 4, 6), Margin = new Thickness(4, 0, 4, 8) };
            frame.SetResourceReference(Border.BackgroundProperty, "RodaBarRise");
            frame.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            return frame;
        }

        /// <summary>The menu item around takes the mouse, so the click is made here; Enter and Space come through Click (true).
        /// The action waits for the button to come up: on the press, the boxes would move and the line then under the pointer
        /// would take the release for its own click.</summary>
        internal static void Press(ButtonBase button, Action<bool> act)
        {
            button.PreviewMouseLeftButtonDown += (s, e) => e.Handled = true;
            button.PreviewMouseLeftButtonUp += (s, e) => { e.Handled = true; act(false); };
            button.Click += (s, e) => { e.Handled = true; act(true); };
        }

        private static bool IsOver(Visual owner, UIElement part, MouseEventArgs e)
        {
            DependencyObject hit = part == null ? null : VisualTreeHelper.HitTest(owner, e.GetPosition((IInputElement)owner))?.VisualHit;
            return hit != null && (hit == part || part.IsAncestorOf(hit));
        }

        public void Fold(string key)
        {
            _set.Fold(key, !_set.IsFolded(key));
            Draw();
        }

        private string Beside(string key, int by) => _movable.ElementAtOrDefault(_movable.IndexOf(key) + by);

        private void Move(string key, string target)
        {
            if (target == null || target == key) return;
            _focus = key;   // moved with the mouse too: the keyboard's frame shows where it went, and a list that scrolls follows it
            _set.Move(_all(), key, target);
            Draw();
        }

        private void TakeOff(string key, bool off)
        {
            _takeOff(key, off);
            Draw();
        }

        // not inside the click: a line taken out of the menu under the pointer would close the menu
        private void Draw() => _dispatcher.BeginInvoke(_draw);

        /// <summary>The menu holds the mouse, so a heading hears the press but not the moves: a timer follows the pointer while
        /// the button is down, marks where the box would land, and moves it when the button comes up. Windows' drag and drop is
        /// not used: it takes the mouse from the menu, and a menu that loses the mouse closes.</summary>
        private void WatchDrag(Separator heading, string key)
        {
            _drag?.Stop();
            Point from = Mouse.GetPosition(heading);
            string target = null;
            var drag = _drag = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(30) };
            drag.Tick += (s, e) =>
            {
                if (Mouse.LeftButton != MouseButtonState.Pressed)
                {
                    drag.Stop();
                    if (!IsCarrying) return;
                    heading.Opacity = 1;
                    Mark(null, null);
                    Mouse.OverrideCursor = null;
                    _dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => IsCarrying = false));   // after the button's own event
                    Move(key, target);
                    return;
                }
                if (!IsCarrying)
                {
                    Vector moved = Mouse.GetPosition(heading) - from;
                    if (Math.Abs(moved.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(moved.Y) < SystemParameters.MinimumVerticalDragDistance) return;
                    IsCarrying = true;
                    heading.Opacity = 0.4;
                    Mouse.OverrideCursor = Cursors.SizeAll;
                }
                target = BoxUnderPointer();
                Mark(key, target);
            };
            drag.Start();
        }

        private string BoxUnderPointer()
        {
            foreach ((FrameworkElement part, string box) in _parts)
            {
                if (!part.IsVisible || !_movable.Contains(box)) continue;
                Point at = Mouse.GetPosition(part);
                if (at.X >= 0 && at.Y >= 0 && at.X < part.ActualWidth && at.Y < part.ActualHeight) return box;
            }
            return null;
        }

        /// <summary>A bar at the heading the carried box would land before or after.</summary>
        private void Mark(string carried, string target)
        {
            foreach (KeyValuePair<string, Separator> h in _headings)
                MenuBoxes.SetDropMark(h.Value, h.Key != target || target == carried ? DropMark.None
                    : _movable.IndexOf(carried) < _movable.IndexOf(target) ? DropMark.Below : DropMark.Above);
        }
    }
}
