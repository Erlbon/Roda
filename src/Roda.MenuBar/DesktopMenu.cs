// Roda addition (7 Dec 2026, cards 1822C-1827A, 1848A+B, 2195A, 2197B). Licensed under the Apache License 2.0, like
// the rest of this tree. Desktop build only: the menu bar adds it under #if !RODAPE.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using ManagedShell.Common.Helpers;
using ManagedShell.WindowsTasks;
using Roda.Common;
using Roda.Common.Localization;
using Roda.MenuBar.PutDown;
using Roda.VirtualDesktops;

namespace Roda.MenuBar
{
    /// <summary>
    /// The current desktop on the menu bar's left side (1824B): its icon (filled, 1822C) and its name cut short, the
    /// full name on hover (1848A+B). A click opens the desktop list (2197B): every desktop with its icon, name and how
    /// many windows; a click goes there; then New desktop, Rename this desktop..., Close this desktop (asks first when
    /// windows are on it), every screen with its room choices, and Task View. The mouse wheel over it goes to the next or
    /// previous desktop. The windows of the desktop you are on can be put down under a name, and picked up from the same list
    /// (4253A). Hidden when Windows has no desktops for Roda (neither Explorer nor its app host). In an incoming remote
    /// session, pointing at a row of the list shows a live picture of that desktop's screen to the left of it (2871A).
    /// </summary>
    internal sealed class DesktopMenu
    {
        private readonly MenuItem _root;
        private readonly StackPanel _header;
        private readonly DesktopService _service;
        private readonly Tasks _tasks;
        private readonly string _screenDevice;
        private bool _wanted = true;
        private DateTime _lastWheel = DateTime.MinValue;
        private DesktopPreview _preview;

        public MenuItem Root => _root;

        public DesktopMenu(Roda.Application.Interfaces.ICommandService commands, string screenDevice, FrontProgramMenu front, Tasks tasks)
        {
            _tasks = tasks;
            _screenDevice = screenDevice;
            _commands = commands;
            _front = front;
            _front.Changed += UpdateHeader;
            _service = DesktopService.Start();
            // 16 Dec 2026 (the owner): Show desktop left the rail; a right-click here minimises this screen's windows only
            var showDesktop = new MenuItem { Header = "Show desktop on this screen", ToolTip = "Minimise this screen's windows; click again to bring them back." };
            showDesktop.Click += (s, e) => commands.InvokeCommand("ShowDesktop", ("Screen", screenDevice));
            var rightClick = new ContextMenu();
            rightClick.Items.Add(showDesktop);
            _root = new MenuItem { Name = "DesktopMenu" };
            _root.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);
            _header = new StackPanel { Orientation = Orientation.Horizontal };
            _root.Header = _header;
            _root.ContextMenu = rightClick;
            _root.Items.Add(new MenuItem());   // so it opens as a menu; filled on opening
            _root.ToolTip = _rootTip = new ToolTip();
            // the window title or the button's own tip must not lie over the open list
            _root.ToolTipOpening += (s, e) =>
            {
                if (_root.IsSubmenuOpen && e.OriginalSource is Visual v && (ReferenceEquals(v, _root) || _header.IsAncestorOf(v))) e.Handled = true;
            };
            _root.SubmenuOpened += (s, e) =>
            {
                if (e.OriginalSource != _root) return;
                _rootTip.IsOpen = false;
                if (_pillTip != null) _pillTip.IsOpen = false;
                Build();
            };
            _root.SubmenuClosed += (s, e) => _preview?.HidePicture();
            _root.PreviewMouseWheel += OnWheel;
            _root.Loaded += (s, e) => UpdateHeader();
            _service.Changed += OnChanged;
            ScreenDesktops.Changed += OnChanged;
            UpdateHeader();
        }

        public void Detach()
        {
            _service.Changed -= OnChanged;
            ScreenDesktops.Changed -= OnChanged;
            _front.Changed -= UpdateHeader;
            _preview?.Close();
        }

        private readonly FrontProgramMenu _front;
        private readonly Roda.Application.Interfaces.ICommandService _commands;
        private readonly ToolTip _rootTip;
        private ToolTip _pillTip;

        /// <summary>The tick (EnableDesktopMenu); the item also hides itself while Windows has no desktops.</summary>
        public void SetWanted(bool wanted)
        {
            _wanted = wanted;
            UpdateHeader();
        }

        private void OnChanged(object sender, EventArgs e)
        {
            UpdateHeader();
            if (_root.IsSubmenuOpen) Build();
        }

        private Brush Fore => (_root.TryFindResource("RodaBarText") as Brush) ?? _root.Foreground ?? Brushes.White;
        private Brush Back => (_root.TryFindResource("MenuBarBackground") as Brush) ?? (_root.TryFindResource("RodaSurfaceBack") as Brush) ?? Brushes.Black;

        // 2610C: the button in the middle of the menu bar: an arrow at each end, a small dot for each other desktop on the
        // side where it lies, the coin with the number and the name in a rounded pill. A dot or an arrow goes there
        // (2611A); a left click anywhere else opens the list.
        private const double ButtonHeight = 25;
        private const double NameWidth = 150;   // about 18 characters at 14.5 bold

        private Brush Accent => (_root.TryFindResource("RodaAccent") as Brush) ?? Fore;

        internal void UpdateHeader()
        {
            // a screen with desktops of its own steps through those; the main screen through Windows' (2344A)
            IReadOnlyList<DesktopInfo> own = ScreenDesktops.Current?.RowFor(_screenDevice);
            IReadOnlyList<DesktopInfo> row = own ?? _service.Desktops;
            DesktopInfo current = row.FirstOrDefault(d => d.IsCurrent);
            _root.Visibility = _wanted && _service.Reach != DesktopReach.None && current != null ? Visibility.Visible : Visibility.Collapsed;
            DesktopButtonModel model = DesktopButtonLogic.Build(row);
            if (current == null || model == null) return;
            DesktopInfo room = ScreenDesktops.Current?.RoomDesktop(_screenDevice);
            _header.Children.Clear();
            _header.Height = ButtonHeight;
            _header.Children.Add(Arrow(left: true, model.CanGoPrevious));
            AddDots(model.Left, model.HiddenLeft);
            _header.Children.Add(Coin(room?.Number ?? model.Number));
            // 3160A, 3161A, 3162A, 3163B: the name part shows the program in front (its own name; the window title is the
            // tooltip) and the desktop's name when none is; a fixed width, cut with an ellipsis. A right-click on it opens
            // the window's menu; a left click opens the list like the rest of the button (16 Dec 2026, the owner).
            string program = _front.Name;
            _name = new TextBlock
            {
                Text = DesktopButtonLogic.NameText(program, room == null ? model.ShortName : DesktopLogic.ShortName(room.DisplayName)),
                FontSize = RodaFonts.LargeSize,
                FontWeight = FontWeights.Bold,
                TextTrimming = TextTrimming.CharacterEllipsis,
                TextAlignment = TextAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
            AutoTranslate.SetKeep(_name, true);
            var pill = new DecoBorder
            {
                Background = Tint(Fore, 0.16),
                CornerRadius = new CornerRadius(6),
                Height = ButtonHeight,
                Width = NameWidth,
                Padding = new Thickness(11, 0, 11, 0),
                Margin = new Thickness(5, 0, 3, 0),
                Child = _name,
            };
            if (!string.IsNullOrWhiteSpace(program))
            {
                string tip = _front.Title ?? program;
                pill.ToolTip = _pillTip = new ToolTip();
                _pillTip.SetBinding(ContentControl.ContentProperty, new Binding { Source = tip });
                AccessibleNames.Say(pill, tip);
                // handled, so the button's own right-click menu (Show desktop) does not open over it
                pill.PreviewMouseRightButtonDown += (s, e) => e.Handled = true;
                pill.PreviewMouseRightButtonUp += (s, e) =>
                {
                    e.Handled = true;
                    _front.OpenMenu(pill, ShowDesktopLine());
                };
            }
            _header.Children.Add(pill);
            AddDots(model.Right, model.HiddenRight);
            _header.Children.Add(Arrow(left: false, model.CanGoNext));
            // with desktops on several screens the numbers are not 1 to N, so "of N" would mislead
            string about = AutoTranslate.Text(room != null
                ? $"{room.DisplayName} (desktop {room.Number}). Turn the mouse wheel here to change the main screen's desktop."
                : ScreenDesktops.Current?.Active == true || _service.Desktops.Any(d => d.Number > _service.Desktops.Count)
                ? $"{current.DisplayName} (desktop {current.Number}). Turn the mouse wheel here to change this screen's desktop."
                : $"{current.DisplayName} (desktop {current.Number} of {_service.Desktops.Count}). Turn the mouse wheel here to change desktop.");
            _rootTip.SetBinding(ContentControl.ContentProperty, new Binding { Source = about });   // bound, so the name in it is not looked up
            AccessibleNames.Say(_root, about);
        }

        private TextBlock _name;

        private static Brush Tint(Brush source, double opacity)
        {
            Color c = source is SolidColorBrush s ? s.Color : Colors.White;
            var b = new SolidColorBrush(Color.FromArgb((byte)Math.Round(255 * opacity), c.R, c.G, c.B));
            b.Freeze();
            return b;
        }

        // the 25 DIP coin: the desktop's number, 15 DIP bold, on the highlight colour (2610C)
        private UIElement Coin(int number)
        {
            Brush accent = Accent;
            Color ac = accent is SolidColorBrush sb ? sb.Color : Colors.Gold;
            double luminance = (0.299 * ac.R + 0.587 * ac.G + 0.114 * ac.B) / 255;
            var grid = new Grid { Width = ButtonHeight, Height = ButtonHeight, VerticalAlignment = VerticalAlignment.Center };
            grid.Children.Add(new Ellipse { Fill = accent });
            grid.Children.Add(new TextBlock
            {
                Text = number.ToString(),
                FontSize = RodaFonts.LargeSize,
                FontWeight = FontWeights.Bold,
                Foreground = luminance > 0.55 ? Brushes.Black : Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            });
            return grid;
        }

        private void AddDots(List<DesktopDot> dots, int hidden)
        {
            foreach (DesktopDot dot in dots)
            {
                var ball = new Ellipse { Width = 7, Height = 7, Opacity = 0.6, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
                ball.SetResourceReference(Shape.FillProperty, "RodaIconInk");
                var hit = new DecoBorder { Width = 12, Height = ButtonHeight, Background = Brushes.Transparent, Cursor = Cursors.Hand, Child = ball };
                string tip = DesktopButtonLogic.DotTip(dot.DisplayName);
                hit.ToolTip = tip;
                AutomationProperties.SetName(hit, tip);
                hit.MouseEnter += (s, e) => { ball.Opacity = 1; ball.Width = ball.Height = 9; };
                hit.MouseLeave += (s, e) => { ball.Opacity = 0.6; ball.Width = ball.Height = 7; };
                Guid id = dot.Id;
                int number = dot.Number;
                Clickable(hit, () =>
                {
                    if (ScreenDesktops.Current?.RowFor(_screenDevice) != null) ScreenDesktops.Current.Show(id);
                    else _service.SwitchTo(number);
                });
                _header.Children.Add(hit);
            }
        }

        private UIElement Arrow(bool left, bool enabled)
        {
            var chevron = new Path
            {
                Data = Geometry.Parse(left ? "M6.5,2 L2,6.5 L6.5,11" : "M2,2 L6.5,6.5 L2,11"),
                StrokeThickness = 1.8,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                Width = 9, Height = 13,
                VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center,
                Opacity = enabled ? 0.85 : IconFrame.DisabledOpacity,
            };
            chevron.SetResourceReference(Shape.StrokeProperty, "RodaIconInk");
            var hit = new DecoBorder { Width = 15, Height = ButtonHeight, Background = Brushes.Transparent, Child = chevron };
            string tip = left ? "Previous desktop" : "Next desktop";
            hit.ToolTip = tip;
            AutomationProperties.SetName(hit, tip);
            if (enabled)
            {
                hit.Cursor = Cursors.Hand;
                hit.MouseEnter += (s, e) => chevron.Opacity = 1;
                hit.MouseLeave += (s, e) => chevron.Opacity = 0.85;
                Clickable(hit, () => Step(left ? -1 : +1));
            }
            else
            {
                // the end of the row: nothing to go to, and a click must not open the list either
                hit.PreviewMouseLeftButtonDown += (s, e) => e.Handled = true;
                hit.PreviewMouseLeftButtonUp += (s, e) => e.Handled = true;
            }
            return hit;
        }

        /// <summary>A part of the button that acts on its own: the click does not open the list (2611A).</summary>
        private static void Clickable(FrameworkElement part, Action action)
        {
            void run()
            {
                try { action(); }
                catch (Exception ex) { ManagedShell.Common.Logging.ShellLogger.Warning("Desktops: " + ex.Message); }
            }
            part.PreviewMouseLeftButtonDown += (s, e) => e.Handled = true;
            part.PreviewMouseLeftButtonUp += (s, e) =>
            {
                e.Handled = true;
                run();
            };
            IconFrame.MakeKeyboardButton(part, run, AutomationProperties.GetName(part));   // 3461: Tab, Enter and Space reach the window menu too
        }

        // 2197B, 2611A: the wheel goes to the next (down) or previous (up) desktop, one step per notch, not faster than
        // Windows' switch animation
        private void OnWheel(object sender, MouseWheelEventArgs e)
        {
            e.Handled = true;
            if (_root.IsSubmenuOpen) return;
            if (DateTime.UtcNow - _lastWheel < TimeSpan.FromMilliseconds(250)) return;
            _lastWheel = DateTime.UtcNow;
            Step(DesktopButtonLogic.WheelStep(e.Delta));
        }

        private void Step(int delta)
        {
            if (ScreenDesktops.Current?.RowFor(_screenDevice) != null) ScreenDesktops.Current.Step(_screenDevice, delta);
            else _service.SwitchBy(delta);
        }

        // ---- the list ----

        private void Build()
        {
            _preview?.HidePicture();
            _root.Items.Clear();
            Dictionary<Guid, int> counts;
            // a screen with desktops of its own counts its windows there, not on Windows' desktops
            try { counts = _service.WindowCounts(h => ScreenDesktops.Current?.RowFor(System.Windows.Forms.Screen.FromHandle(h).DeviceName) == null); }
            catch { counts = new Dictionary<Guid, int>(); }
            Brush fore = (_root.TryFindResource("RodaBarText") as Brush) ?? Brushes.White;

            IReadOnlyList<ScreenDesktopGroup> groups = ScreenDesktops.Current?.Groups(_screenDevice) ?? Array.Empty<ScreenDesktopGroup>();
            if (groups.Count < 2)
            {
                AddWindowsDesktops(counts, fore, false, _screenDevice);
                // 3931: with one desktop for all screens there are no screen blocks, but each screen still has its line, for its room button
                var screens = Roda.ActionCentre.ScreenRoles.Screens?.Invoke();
                if (screens != null && screens.Count > 1)
                {
                    _root.Items.Add(new Separator());
                    foreach (var s in screens)
                        _root.Items.Add(ScreenLine(ScreenText(s.Number, s.Main, string.Equals(s.Device, _screenDevice, StringComparison.OrdinalIgnoreCase)), s.Device, room: !s.Main));
                }
            }
            else
            {
                // 2349B: this screen's desktops first, then the other screens', each under its screen
                // The owner, 21 Dec 2026: the physical screens first, each with the desktop it displays; then, for each screen,
                // "Screen N - Virtual Desktops": the desktops that are active but not displayed there
                var virtualOnes = new List<(string Header, string Device, Action Add, string Blocked, bool Main, List<MenuItem> Rows)>();
                foreach (ScreenDesktopGroup group in groups)
                {
                    string device = group.Device;
                    _root.Items.Add(ScreenLine(ScreenText(group.Screen, group.Main, group.Here), device, room: false));
                    List<MenuItem> others = group.Main ? AddWindowsDesktops(counts, fore, true, device) : AddScreenDesktops(group, fore);
                    // Windows' desktops are shown on no screen until picked, so their list carries no screen's name; the plus on
                    // the line is the place to make a desktop (the owner, 21 Dec 2026)
                    Action add = group.Main ? () => _service.Create(switchTo: true) : () => ScreenDesktops.Current?.New(device);
                    string blocked = group.Main && !_service.CanManage ? $"Not available on this Windows (build {_service.WindowsBuild}) yet" : null;
                    virtualOnes.Add((group.Main ? "Virtual Desktops" : ScreenText(group.Screen, false, false) + " - Virtual Desktops", device, add, blocked, group.Main, others));
                }
                // the plus and the room glyph are both on this line; the main screen cannot be a room (2165A), another screen can
                foreach (var (header, device, add, blocked, main, rows) in virtualOnes)
                {
                    _root.Items.Add(ScreenLine(header, device, add, blocked, room: !main));
                    foreach (MenuItem row in rows) _root.Items.Add(row);
                }
            }

            _root.Items.Add(new Separator());
            // with screen lines the plus on each line makes the desktop; with one list for all screens the row stays
            if (groups.Count < 2)
            {
                AddWindowsActions();
                _root.Items.Add(new Separator());
            }
            AddJobs(fore);
            // 21 Dec 2026 (the owner): Show desktop is also a line in the list, "Restore desktop" while this screen's windows are hidden
            _root.Items.Add(ShowDesktopLine());
            // Explorer's beside Explorer, Roda's own overview as the shell (4321A); once the menu has closed, so the overview gets the keyboard
            _root.Items.Add(Action("Task View", "Win+Tab", true, null, () => _root.Dispatcher.BeginInvoke(new Action(() => _commands.InvokeCommand("TaskView", ("Screen", _screenDevice))))));
        }

        private MenuItem ShowDesktopLine()
        {
            string text = Roda.Taskbar.RodaBar.IsDesktopShownOn(_screenDevice) ? "Restore desktop" : "Show desktop";
            return Action(text, null, Roda.Taskbar.RodaBar.HasBars, "The window bar is off.", () => _commands.InvokeCommand("ShowDesktop", ("Screen", _screenDevice)));
        }

        private static string ScreenText(int number, bool main, bool here) =>
            (main ? $"Screen {number} (main)" : $"Screen {number}") + (here ? " · this screen" : "");

        /// <summary>3931: a screen's line. While it is pointed at, buttons at its right end (Show desktop, a plus for a
        /// new desktop, a room button) act on that screen.</summary>
        private MenuItem ScreenLine(string text, string device, Action add = null, string addBlocked = null, bool room = true)
        {
            var row = new DockPanel { LastChildFill = true, MinWidth = 300 };
            // the room button sits in the same column as the others and opens the room choices at the pointer; the main
            // screen cannot be a room (2165A), so its line has none
            var fillRooms = room ? Roda.ActionCentre.ScreenRoles.FillRooms : null;
            UIElement rooms = null;
            if (fillRooms != null)
            {
                rooms = RoomButton("Rooms for this screen", null, menu => fillRooms(menu, device));
                DockPanel.SetDock(rooms, Dock.Right);
                row.Children.Add(rooms);
            }
            // Show desktop for this screen (the owner, 21 Dec 2026). It is a toggle, so while this screen's windows are hidden the
            // button stays visible, to show that "Restore desktop" is waiting; otherwise it shows on hover like the others
            bool hidden = Roda.Taskbar.RodaBar.IsDesktopShownOn(device);
            UIElement showDesktop = ShowDesktopButton(device, hidden);
            DockPanel.SetDock(showDesktop, Dock.Right);
            row.Children.Add(showDesktop);
            // the only place to make a desktop on a screen (the owner, 21 Dec 2026)
            UIElement plus = null;
            if (add != null)
            {
                plus = RowButton("M6,1 V11 M1,6 H11", "New desktop on this screen", Fore, addBlocked, add);
                DockPanel.SetDock(plus, Dock.Right);
                row.Children.Add(plus);
            }
            row.Children.Add(new TextBlock { Text = text, Opacity = 0.65, FontSize = RodaFonts.NoteSize, FontWeight = FontWeights.Normal, VerticalAlignment = VerticalAlignment.Center });
            var line = new MenuItem { Header = row, StaysOpenOnClick = true };
            WhilePointedAt(line, on =>
            {
                showDesktop.Visibility = on || hidden ? Visibility.Visible : Visibility.Hidden;
                if (plus != null) plus.Visibility = on ? Visibility.Visible : Visibility.Hidden;
                if (rooms != null) rooms.Visibility = on ? Visibility.Visible : Visibility.Hidden;
            });
            return line;
        }

        private UIElement ShowDesktopButton(string device, bool hidden) =>
            RowButton("M1,1.5 H11 V10.5 H1 Z M8,1.5 V10.5", hidden ? "Restore desktop" : "Show desktop", Fore,
                Roda.Taskbar.RodaBar.HasBars ? null : "The window bar is off.", () => _commands.InvokeCommand("ShowDesktop", ("Screen", device)));

        private UIElement RoomButton(string tip, string blocked, Action<ContextMenu> fill) =>
            RowButton("M1,1.5 H11 V8 H1 Z M4,11 H8", tip, Fore, blocked, () =>
            {
                var menu = new ContextMenu { Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint };
                fill(menu);
                if (menu.Items.Count > 0) menu.IsOpen = true;
            });

        /// <summary>One desktop in the list. 3922D: a pencil and a cross at the right end of the row, shown while it is
        /// pointed at, rename and close that desktop; <paramref name="blocked"/> says why it cannot be closed, or is null.
        /// Beside them (the owner, 26 Dec 2026) Show desktop, for the screen the desktop is on, and on Windows' desktops
        /// (<paramref name="rooms"/>) the room button. 3920A: <paramref name="shownThere"/> marks the desktop another screen
        /// shows. 4253A: <paramref name="here"/> is the desktop you are on, which can be put down.</summary>
        private MenuItem Row(DesktopInfo d, int windows, Brush fore, bool shownThere, bool here, Action rename, Action close, string blocked, string device, bool rooms = false)
        {
            var row = new DockPanel { LastChildFill = true, MinWidth = 300 };
            var icon = DesktopIcon.Make(d.Number, d.IsCurrent, "RodaBarText", "MenuBarBackground");
            icon.Margin = new Thickness(0, 0, 8, 0);
            DockPanel.SetDock(icon, Dock.Left);
            row.Children.Add(icon);
            UIElement closeButton = RowButton("M2,2 L10,10 M10,2 L2,10", $"Close {d.DisplayName}", fore, blocked, close);
            UIElement renameButton = RowButton("M2,10 L2.6,7.4 L8.6,1.4 L10.6,3.4 L4.6,9.4 Z", $"Rename {d.DisplayName}...", fore, null, rename);
            DockPanel.SetDock(closeButton, Dock.Right);
            DockPanel.SetDock(renameButton, Dock.Right);
            row.Children.Add(closeButton);
            row.Children.Add(renameButton);
            var buttons = new List<UIElement> { closeButton, renameButton };
            string room = null;
            if (rooms && Roda.ActionCentre.ScreenRoles.DesktopRoom is { } roomOf)
            {
                (room, string noRoom) = roomOf(d.Id);
                buttons.Add(RoomButton("Room on this desktop", noRoom, menu => Roda.ActionCentre.ScreenRoles.FillDesktopRooms(menu, d.Id)));
                DockPanel.SetDock(buttons[^1], Dock.Right);
                row.Children.Add(buttons[^1]);
            }
            bool hidden = d.IsCurrent && Roda.Taskbar.RodaBar.IsDesktopShownOn(device);
            UIElement showDesktop = ShowDesktopButton(device, hidden);
            DockPanel.SetDock(showDesktop, Dock.Right);
            row.Children.Add(showDesktop);
            var count = new TextBlock { Text = DesktopLogic.WindowCountText(windows), Opacity = 0.65, Margin = new Thickness(16, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeights.Normal };
            if (here && windows > 0)
            {
                UIElement putDown = WordButton("Put down...", $"Put down {d.DisplayName}...", fore, () => AskToPutDown(d));
                DockPanel.SetDock(putDown, Dock.Right);
                row.Children.Add(putDown);
            }
            DockPanel.SetDock(count, Dock.Right);
            row.Children.Add(count);
            var name = new StackPanel { Orientation = Orientation.Horizontal };
            name.Children.Add(new TextBlock { Text = d.DisplayName, VerticalAlignment = VerticalAlignment.Center, FontWeight = d.IsCurrent ? FontWeights.SemiBold : FontWeights.Normal, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 260 });
            AutoTranslate.SetKeep(name.Children[0], true);
            foreach (string note in new[] { room, shownThere ? "shown there" : null })
                if (note != null)
                    name.Children.Add(new TextBlock { Text = note, Opacity = 0.65, FontSize = RodaFonts.SmallSize, FontWeight = FontWeights.Normal, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
            row.Children.Add(name);
            var item = new MenuItem { Header = row, Tag = d };
            AccessibleNames.Say(item, d.DisplayName, name.Children.OfType<TextBlock>().Skip(1).Append(count).ToArray());
            AutomationProperties.SetItemStatus(item, d.IsCurrent && !shownThere ? AutoTranslate.Text("Selected") : "");
            // Hidden, not Collapsed: keeps the width, so the row does not jump
            WhilePointedAt(item, on =>
            {
                foreach (UIElement b in buttons) b.Visibility = on ? Visibility.Visible : Visibility.Hidden;
                showDesktop.Visibility = on || hidden ? Visibility.Visible : Visibility.Hidden;
            });
            return item;
        }

        /// <summary>Shows a row's buttons while the pointer or the keyboard is on the row or on one of them (Tab goes to them).</summary>
        private static void WhilePointedAt(MenuItem row, Action<bool> show)
        {
            show(false);
            row.MouseEnter += (s, e) => show(true);
            row.MouseLeave += (s, e) => show(row.IsKeyboardFocusWithin);
            row.IsKeyboardFocusWithinChanged += (s, e) => show(row.IsKeyboardFocusWithin || row.IsMouseOver);
        }

        private UIElement RowButton(string shape, string tip, Brush fore, string blocked, Action action)
        {
            var glyph = new Path { Data = Geometry.Parse(shape), Stroke = fore, StrokeThickness = 1.6, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, Width = 12, Height = 12, Stretch = Stretch.None, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            bool on = blocked == null;
            var hit = new DecoBorder { Width = 24, Height = 22, CornerRadius = new CornerRadius(4), Background = Brushes.Transparent, Cursor = on ? Cursors.Hand : Cursors.Arrow, Child = glyph, Opacity = on ? 0.8 : 0.3, ToolTip = on ? tip : blocked };
            return RowButton(hit, tip, fore, on, action);
        }

        /// <summary>A button on a row that says in words what it does.</summary>
        private UIElement WordButton(string text, string tip, Brush fore, Action action)
        {
            var hit = new DecoBorder
            {
                Height = 22, CornerRadius = new CornerRadius(4), Background = Brushes.Transparent, Cursor = Cursors.Hand, Opacity = 0.8, Padding = new Thickness(8, 0, 8, 0),
                Child = new TextBlock { Text = text, FontWeight = FontWeights.Normal, VerticalAlignment = VerticalAlignment.Center },
            };
            return RowButton(hit, tip, fore, true, action);
        }

        private UIElement RowButton(DecoBorder hit, string tip, Brush fore, bool on, Action action)
        {
            AutomationProperties.SetName(hit, tip);
            hit.MouseEnter += (s, e) => { if (on) { hit.Opacity = 1; hit.Background = Tint(fore, 0.18); } };
            hit.MouseLeave += (s, e) => { if (on) { hit.Opacity = 0.8; hit.Background = Brushes.Transparent; } };
            void run()
            {
                _root.IsSubmenuOpen = false;
                try { action(); }
                catch (Exception ex) { ManagedShell.Common.Logging.ShellLogger.Warning("Desktops: " + tip + ": " + ex.Message); }
            }
            // handled, so the row itself is not clicked (which would switch to the desktop)
            hit.PreviewMouseLeftButtonDown += (s, e) => e.Handled = true;
            hit.PreviewMouseLeftButtonUp += (s, e) =>
            {
                e.Handled = true;
                if (on) run();
            };
            if (on) IconFrame.MakeKeyboardButton(hit, run, tip);
            return hit;
        }

        /// <summary>Adds the desktop the main screen displays (all of them with <paramref name="underScreen"/> false) and
        /// returns the others, which the caller lists under "Virtual Desktops".</summary>
        private List<MenuItem> AddWindowsDesktops(Dictionary<Guid, int> counts, Brush fore, bool underScreen, string device)
        {
            var others = new List<MenuItem>();
            // a room is no place for a job, and a screen with desktops of its own puts down those (4253A)
            bool here = !Roda.ActionCentre.ScreenRoles.IsFeature(_screenDevice) && ScreenDesktops.Current?.RowFor(_screenDevice) == null;
            foreach (DesktopInfo d in _service.Desktops)
            {
                counts.TryGetValue(d.Id, out int n);
                DesktopInfo target = d;
                string blocked = !_service.CanManage ? $"Not available on this Windows (build {_service.WindowsBuild}) yet"
                    : _service.Desktops.Count <= 1 ? "The only desktop cannot be closed" : null;
                MenuItem item = Row(d, n, fore, false, here && d.IsCurrent, () => RenameWindows(target), () => CloseWindows(target, n), blocked, device, rooms: true);
                item.ToolTip = d.IsCurrent ? "The desktop you are on" : DesktopButtonLogic.DotTip(d.DisplayName);
                item.Click += (s, e) => _service.Switch(target);
                // 2871A, 3924B: a row shows what is on its desktop's screen, at the PC as in a remote session
                ShowPictureOver(item, () => ShowPicture(_service.WindowsShownOn(target)));
                // with one desktop list for all screens there is no screen to be displayed on, so all stay rows
                if (d.IsCurrent || !underScreen) _root.Items.Add(item);
                else others.Add(item);
            }
            return others;
        }

        private List<MenuItem> AddScreenDesktops(ScreenDesktopGroup group, Brush fore)
        {
            var others = new List<MenuItem>();
            foreach (ScreenDesktopLine line in group.Desktops)
            {
                DesktopInfo d = line.Desktop;
                ScreenDesktopLine shown = line;
                string blocked = ScreenDesktops.Current?.CloseTarget(d.Id) == null ? "The only desktop on this screen cannot be closed" : null;
                // 3920A: what another screen shows is marked, no longer greyed
                MenuItem item = Row(d, line.Windows, fore, d.IsCurrent && !group.Here, d.IsCurrent && group.Here, () => RenameScreenDesktop(d), () => CloseScreenDesktop(shown), blocked, group.Device);
                item.ToolTip = !d.IsCurrent ? DesktopButtonLogic.DotTip(d.DisplayName) : group.Here ? "The desktop you are on" : "Shown on that screen now";
                item.Click += (s, e) => ScreenDesktops.Current?.Show(d.Id, _screenDevice);
                ShowPictureOver(item, () => ShowPicture(shown.Seen, shown.Screen));
                if (d.IsCurrent) _root.Items.Add(item);
                else others.Add(item);
            }
            return others;
        }

        private void ShowPictureOver(MenuItem item, Action show)
        {
            item.MouseEnter += (s, e) => show();
            item.GotKeyboardFocus += (s, e) => show();
            item.MouseLeave += (s, e) => _preview?.HidePicture();
            item.LostKeyboardFocus += (s, e) => _preview?.HidePicture();
            item.ToolTipOpening += (s, e) => show();
            item.ToolTipClosing += (s, e) => _preview?.HidePicture();
        }

        private void AddWindowsActions()
        {
            bool manage = _service.CanManage;
            string why = manage ? null : $"Not available on this Windows (build {_service.WindowsBuild}) yet";
            // 3922D: rename and close are on each desktop's row
            _root.Items.Add(Action("New desktop", "Win+Ctrl+D", manage, why, () => _service.Create(switchTo: true)));
        }

        // ---- jobs that are put down (4253A) ----

        private void AskToPutDown(DesktopInfo d) => _root.Dispatcher.BeginInvoke(new Action(() =>
        {
            string name = TextPrompt.Ask("Put down", "A name for this job. You pick it up again by this name.", d.DisplayName);
            if (name != null) PutDownWindow.PutDown(name.Trim().Length > 0 ? name.Trim() : d.DisplayName, d, WithProgress);
        }));

        // there is no list when the window bar is switched off
        private List<IntPtr> WithProgress() => (_tasks.GroupedWindows?.SourceCollection.Cast<ApplicationWindow>() ?? Enumerable.Empty<ApplicationWindow>())
            .Where(w => TaskProgress.KindOf((int)w.ProgressState) != ProgressKind.None).Select(w => w.Handle).ToList();

        private void AddJobs(Brush fore)
        {
            List<StoredJob> jobs = JobStore.Rodas.All();
            if (jobs.Count == 0) return;
            _root.Items.Add(new MenuItem { Header = new TextBlock { Text = "Put down", Opacity = 0.65, FontSize = RodaFonts.NoteSize, FontWeight = FontWeights.Normal }, StaysOpenOnClick = true, Focusable = false });
            foreach (StoredJob stored in jobs) _root.Items.Add(JobRow(stored, DateTime.Now, fore));
            _root.Items.Add(new Separator());
        }

        internal MenuItem JobRow(StoredJob stored, DateTime now, Brush fore)
        {
            Job job = stored.Job;
            // the button closes the menu itself; a click on the row does so too
            Action act = job != null ? () => PutDownWindow.PickUp(job)
                : () => ShellHelper.StartProcess("explorer.exe", $"/select,\"{stored.File}\"");
            void afterTheMenu() => _root.Dispatcher.BeginInvoke(act);
            var row = new DockPanel { LastChildFill = true, MinWidth = 300 };
            UIElement button = job != null ? WordButton("Pick up", $"Pick up {job.Name}", fore, afterTheMenu) : WordButton("Show the file", "Show the file", fore, afterTheMenu);
            DockPanel.SetDock(button, Dock.Right);
            row.Children.Add(button);
            var name = new TextBlock { Text = job?.Name ?? "A job that cannot be read", FontWeight = FontWeights.Normal, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 210, HorizontalAlignment = HorizontalAlignment.Left };
            AutoTranslate.SetKeep(name, job != null);
            var when = new TextBlock { Text = JobText.When(stored, now), Opacity = 0.65, FontSize = RodaFonts.NoteSize, FontWeight = FontWeights.Normal };
            row.Children.Add(new StackPanel { Margin = new Thickness(0, 0, 16, 0), Children = { name, when } });
            var item = new MenuItem { Header = row };
            AccessibleNames.Say(item, name.Text, when);
            item.Click += (s, e) => afterTheMenu();
            return item;
        }

        private void RenameScreenDesktop(DesktopInfo d) => _root.Dispatcher.BeginInvoke(new Action(() =>
        {
            string name = TextPrompt.Ask("Rename desktop", $"A name for desktop {d.Number}. Empty gives back \"Desktop {d.Number}\".", d.Name);
            if (name != null) ScreenDesktops.Current?.Rename(d.Id, name);
        }));

        private void CloseScreenDesktop(ScreenDesktopLine line)
        {
            DesktopInfo to = ScreenDesktops.Current?.CloseTarget(line.Desktop.Id);
            if (to != null) AskToClose(DesktopLogic.CloseQuestion(line.Desktop.DisplayName, line.Windows, to.DisplayName), () => ScreenDesktops.Current?.Close(line.Desktop.Id));
        }

        /// <summary>A desktop with windows on it closes after a yes; one without (no question) at once. After the menu has closed.</summary>
        private void AskToClose(string question, Action close) => _root.Dispatcher.BeginInvoke(new Action(() =>
        {
            if (question == null) { close(); return; }
            string title = AutoTranslate.Text("Close desktop");
            RodaMessage.ShowOkCancel(AutoTranslate.Text(question), title, RodaMessageImage.Default, title, null, result => { if (result == true) close(); });
        }));

        private void ShowPicture(IReadOnlyList<IntPtr> windows, System.Windows.Rect? of = null)
        {
            // the list's top left corner: where its first row is
            if (!(_root.Items[0] is MenuItem first) || !first.IsVisible) return;
            try
            {
                _preview ??= new DesktopPreview();
                _preview.ShowBeside(first.PointToScreen(new Point()), first.PointToScreen(new Point(first.ActualWidth, 0)).X, windows, Back,
                    (_root.TryFindResource("RodaBarLine") as Brush) ?? Fore, of);
            }
            catch (Exception ex) { ManagedShell.Common.Logging.ShellLogger.Warning("Desktops: picture: " + ex.Message); }
        }

        private static MenuItem Action(string text, string keys, bool enabled, string why, Action action)
        {
            var mi = new MenuItem { Header = text, InputGestureText = keys ?? "", IsEnabled = enabled };
            if (!enabled && why != null)
            {
                mi.ToolTip = why;
                ToolTipService.SetShowOnDisabled(mi, true);
            }
            mi.Click += (s, e) =>
            {
                try { action(); }
                catch (Exception ex) { ManagedShell.Common.Logging.ShellLogger.Warning("Desktops: " + text + ": " + ex.Message); }
            };
            return mi;
        }

        private void RenameWindows(DesktopInfo d)
        {
            // after the menu has closed, so the prompt takes the keyboard
            _root.Dispatcher.BeginInvoke(new Action(() =>
            {
                string name = TextPrompt.Ask("Rename desktop", $"A name for desktop {d.Number}. It is Windows' own desktop name, so Task View shows it too. Empty gives back \"Desktop {d.Number}\".", d.Name);
                if (name != null) _service.Rename(d, name);
            }));
        }

        private void CloseWindows(DesktopInfo d, int n)
        {
            DesktopInfo to = _service.FallbackFor(d);
            if (to != null) AskToClose(DesktopLogic.CloseQuestion(d.DisplayName, n, to.DisplayName), () => _service.Close(d));
        }

        // ---- developer tools: "/ctl desktops ..." (1804A) ----

        internal object Control(string action, Action open)
        {
            switch ((action ?? "state").ToLowerInvariant())
            {
                case "open": if (!_root.IsSubmenuOpen) open(); break;
                case "close": _root.IsSubmenuOpen = false; break;
                case "state": break;
                default: throw new ArgumentException("desktops menu: open, close or state.");
            }
            long hwnd = 0;
            if (_root.IsSubmenuOpen && _root.Items.Count > 0 && _root.Items[0] is Visual first &&
                PresentationSource.FromVisual(first) is System.Windows.Interop.HwndSource source)
            {
                hwnd = source.Handle.ToInt64();
            }
            return new
            {
                open = _root.IsSubmenuOpen,
                shown = _root.Visibility == Visibility.Visible,
                menuWindow = hwnd,
                header = _name?.Text ?? "",
                lines = _root.Items.OfType<MenuItem>().Select(Text).Where(t => t.Length > 0).ToArray(),
                service = _service.State(),
            };
        }

        private static string Text(MenuItem i)
        {
            if (i.Header is string s) return s;
            if (i.Header is Panel p) return string.Join(" ", p.Children.OfType<TextBlock>().Select(t => t.Text));
            return "";
        }
    }
}
#endif
