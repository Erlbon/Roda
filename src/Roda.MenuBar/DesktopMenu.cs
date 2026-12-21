// Roda addition (7 Dec 2026, cards 1822C-1827A, 1848A+B, 2195A, 2197B). Licensed under the Apache License 2.0, like
// the rest of this tree. Desktop build only: the menu bar adds it under #if !RODAPE.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using ManagedShell.Common.Helpers;
using Roda.Common;
using Roda.VirtualDesktops;

namespace Roda.MenuBar
{
    /// <summary>
    /// The current desktop on the menu bar's left side (1824B): its icon (filled, 1822C) and its name cut short, the
    /// full name on hover (1848A+B). A click opens the desktop list (2197B): every desktop with its icon, name and how
    /// many windows; a click goes there; then New desktop, Rename this desktop..., Close this desktop (asks first when
    /// windows are on it), every screen with its room choices, and Task View. The mouse wheel over it goes to the next or
    /// previous desktop. Hidden when Windows has no desktops for Roda (neither Explorer nor its app host). In an incoming remote
    /// session, pointing at a row of the list shows a live picture of that desktop's screen to the left of it (2871A).
    /// </summary>
    internal sealed class DesktopMenu
    {
        private readonly MenuItem _root;
        private readonly StackPanel _header;
        private readonly DesktopService _service;
        private readonly string _screenDevice;
        private bool _wanted = true;
        private DateTime _lastWheel = DateTime.MinValue;
        private DesktopPreview _preview;

        public MenuItem Root => _root;

        public DesktopMenu(Roda.Application.Interfaces.ICommandService commands, string screenDevice, FrontProgramMenu front)
        {
            _screenDevice = screenDevice;
            _commands = commands;
            _front = front;
            _front.Changed += UpdateHeader;
            _service = DesktopService.Start();
            // 16 Dec 2026 (Erlend): Show desktop left the rail; a right-click here minimises this screen's windows only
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
            _root.SubmenuOpened += (s, e) => { if (e.OriginalSource == _root) Build(); };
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

        private void UpdateHeader()
        {
            // a screen with desktops of its own steps through those; the main screen through Windows' (2344A)
            IReadOnlyList<DesktopInfo> own = ScreenDesktops.Current?.RowFor(_screenDevice);
            IReadOnlyList<DesktopInfo> row = own ?? _service.Desktops;
            DesktopInfo current = row.FirstOrDefault(d => d.IsCurrent);
            _root.Visibility = _wanted && _service.Reach != DesktopReach.None && current != null ? Visibility.Visible : Visibility.Collapsed;
            DesktopButtonModel model = DesktopButtonLogic.Build(row);
            if (current == null || model == null) return;
            _header.Children.Clear();
            _header.Height = ButtonHeight;
            _header.Children.Add(Arrow(left: true, model.CanGoPrevious));
            AddDots(model.Left, model.HiddenLeft);
            _header.Children.Add(Coin(model.Number));
            // 3160A, 3161A, 3162A, 3163B: the name part shows the program in front (its own name; the window title is the
            // tooltip) and the desktop's name when none is; a fixed width, cut with an ellipsis. A right-click on it opens
            // the window's menu; a left click opens the list like the rest of the button (16 Dec 2026, Erlend).
            string program = _front.Name;
            _name = new TextBlock
            {
                Text = DesktopButtonLogic.NameText(program, model.ShortName),
                FontSize = 14.5,
                FontWeight = FontWeights.Bold,
                TextTrimming = TextTrimming.CharacterEllipsis,
                TextAlignment = TextAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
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
                pill.ToolTip = tip;
                AutomationProperties.SetName(pill, tip);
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
            string about = ScreenDesktops.Current?.Active == true
                ? $"{current.DisplayName} (desktop {current.Number}). Turn the mouse wheel here to change this screen's desktop."
                : $"{current.DisplayName} (desktop {current.Number} of {_service.Desktops.Count}). Turn the mouse wheel here to change desktop.";
            _root.ToolTip = about;
            AutomationProperties.SetName(_root, about);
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
                FontSize = 15,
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
                var ball = new Ellipse { Width = 7, Height = 7, Fill = Tint(Fore, 0.6), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
                var hit = new Border { Width = 12, Height = ButtonHeight, Background = Brushes.Transparent, Cursor = Cursors.Hand, Child = ball };
                string tip = DesktopButtonLogic.DotTip(dot.DisplayName);
                hit.ToolTip = tip;
                AutomationProperties.SetName(hit, tip);
                hit.MouseEnter += (s, e) => { ball.Fill = Fore; ball.Width = ball.Height = 9; };
                hit.MouseLeave += (s, e) => { ball.Fill = Tint(Fore, 0.6); ball.Width = ball.Height = 7; };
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
                Stroke = Fore,
                StrokeThickness = 1.8,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                Width = 9, Height = 13,
                VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center,
                Opacity = enabled ? 0.85 : IconFrame.DisabledOpacity,
            };
            var hit = new Border { Width = 15, Height = ButtonHeight, Background = Brushes.Transparent, Child = chevron };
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
            Brush back = (_root.TryFindResource("MenuBarBackground") as Brush) ?? Brushes.Black;

            IReadOnlyList<ScreenDesktopGroup> groups = ScreenDesktops.Current?.Groups(_screenDevice) ?? Array.Empty<ScreenDesktopGroup>();
            if (groups.Count < 2) AddWindowsDesktops(counts, fore, back);
            else
            {
                // 2349B: this screen's desktops first, then the other screens', each under its screen
                foreach (ScreenDesktopGroup group in groups)
                {
                    _root.Items.Add(new MenuItem { Header = group.Main ? $"Screen {group.Screen} (main)" : $"Screen {group.Screen}", IsEnabled = false });
                    if (group.Main) AddWindowsDesktops(counts, fore, back);
                    else AddScreenDesktops(group, fore, back);
                }
            }

            _root.Items.Add(new Separator());
            if (groups.FirstOrDefault(g => g.Here && !g.Main) is { } here) AddScreenActions(here);
            else AddWindowsActions(counts);
            if (groups.Count > 0) _root.Items.Add(EachScreen(true));
            else if (ScreenDesktops.Current is { Enabled: false } && System.Windows.Forms.Screen.AllScreens.Length > 1) _root.Items.Add(EachScreen(false));
            _root.Items.Add(new Separator());
            if (Roda.ActionCentre.ScreenRoles.FillScreenList is { } screens)
            {
                screens(_root, _screenDevice);
                _root.Items.Add(new Separator());
            }
            // 21 Dec 2026 (Erlend): Show desktop is also a line in the list, "Restore desktop" while this screen's windows are hidden
            _root.Items.Add(ShowDesktopLine());
            // Task View is Explorer's; Roda only opens it
            _root.Items.Add(Action("Task View", "Win+Tab", !EnvironmentHelper.IsAppRunningAsShell, null, () => ShellHelper.ShowWindowSwitcher()));
        }

        private MenuItem ShowDesktopLine()
        {
            string text = Roda.Taskbar.RodaBar.IsDesktopShownOn(_screenDevice) ? "Restore desktop" : "Show desktop";
            return Action(text, null, Roda.Taskbar.RodaBar.HasBars, "The window bar is off.", () => _commands.InvokeCommand("ShowDesktop", ("Screen", _screenDevice)));
        }

        private MenuItem Row(DesktopInfo d, int windows, Brush fore, Brush back)
        {
            var row = new DockPanel { LastChildFill = true, MinWidth = 230 };
            var icon = DesktopIcon.Make(d.Number, d.IsCurrent, fore, back);
            icon.Margin = new Thickness(0, 0, 8, 0);
            DockPanel.SetDock(icon, Dock.Left);
            row.Children.Add(icon);
            var count = new TextBlock { Text = DesktopLogic.WindowCountText(windows), Opacity = 0.65, Margin = new Thickness(16, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeights.Normal };
            DockPanel.SetDock(count, Dock.Right);
            row.Children.Add(count);
            row.Children.Add(new TextBlock { Text = d.DisplayName, VerticalAlignment = VerticalAlignment.Center, FontWeight = d.IsCurrent ? FontWeights.SemiBold : FontWeights.Normal, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 260 });
            return new MenuItem { Header = row, Tag = d };
        }

        private void AddWindowsDesktops(Dictionary<Guid, int> counts, Brush fore, Brush back)
        {
            foreach (DesktopInfo d in _service.Desktops)
            {
                counts.TryGetValue(d.Id, out int n);
                MenuItem item = Row(d, n, fore, back);
                item.ToolTip = d.IsCurrent ? "The desktop you are on" : DesktopButtonLogic.DotTip(d.DisplayName);
                DesktopInfo target = d;
                item.Click += (s, e) => _service.Switch(target);
                // 2871A: the PC's screens are desktops in a remote session, so a row shows what is on its screen
                if (System.Windows.Forms.SystemInformation.TerminalServerSession)
                {
                    ShowPictureOver(item, () => ShowPicture(_service.WindowsShownOn(target)));
                }
                _root.Items.Add(item);
            }
        }

        private void AddScreenDesktops(ScreenDesktopGroup group, Brush fore, Brush back)
        {
            foreach (ScreenDesktopLine line in group.Desktops)
            {
                DesktopInfo d = line.Desktop;
                MenuItem item = Row(d, line.Windows, fore, back);
                // 2355C: what another screen shows is greyed
                item.IsEnabled = group.Here || !d.IsCurrent;
                item.ToolTip = !d.IsCurrent ? DesktopButtonLogic.DotTip(d.DisplayName) : group.Here ? "The desktop you are on" : "Shown on that screen now";
                ToolTipService.SetShowOnDisabled(item, true);
                item.Click += (s, e) => ScreenDesktops.Current?.Show(d.Id, _screenDevice);
                ScreenDesktopLine shown = line;
                ShowPictureOver(item, () => ShowPicture(shown.Seen, shown.Screen));
                _root.Items.Add(item);
            }
        }

        private void ShowPictureOver(MenuItem item, Action show)
        {
            item.MouseEnter += (s, e) => show();
            item.GotKeyboardFocus += (s, e) => show();
            item.MouseLeave += (s, e) => _preview?.HidePicture();
            item.LostKeyboardFocus += (s, e) => _preview?.HidePicture();
            // a greyed row gets no mouse or focus events, only its tooltip (ShowOnDisabled)
            item.ToolTipOpening += (s, e) => show();
            item.ToolTipClosing += (s, e) => _preview?.HidePicture();
        }

        private void AddWindowsActions(Dictionary<Guid, int> counts)
        {
            bool manage = _service.CanManage;
            string why = manage ? null : $"Not available on this Windows (build {_service.WindowsBuild}) yet";
            DesktopInfo current = _service.Current;
            _root.Items.Add(Action("New desktop", "Win+Ctrl+D", manage, why, () => _service.Create(switchTo: true)));
            _root.Items.Add(Action("Rename this desktop...", null, manage && current != null, why, () => RenameCurrent()));
            _root.Items.Add(Action("Close this desktop", "Win+Ctrl+F4", manage && _service.Desktops.Count > 1, why ?? (_service.Desktops.Count <= 1 ? "The only desktop cannot be closed" : null), () => CloseCurrent(counts)));
        }

        private void AddScreenActions(ScreenDesktopGroup here)
        {
            ScreenDesktopLine shown = here.Desktops.First(l => l.Desktop.IsCurrent);
            DesktopInfo to = ScreenDesktops.Current.CloseTarget(_screenDevice);
            _root.Items.Add(Action("New desktop on this screen", null, true, null, () => ScreenDesktops.Current?.New(_screenDevice)));
            _root.Items.Add(Action("Rename this desktop...", null, true, null, () => RenameScreenDesktop(shown.Desktop)));
            _root.Items.Add(Action("Close this desktop", null, to != null, "The only desktop cannot be closed", () => CloseScreenDesktop(shown, to)));
        }

        /// <summary>The way out, and back: one desktop for all screens, as before.</summary>
        private static MenuItem EachScreen(bool on)
        {
            var item = Action("A desktop for each screen", null, true, null, () => ScreenDesktops.Current.Enabled = !on);
            item.IsChecked = on;
            return item;
        }

        private void RenameScreenDesktop(DesktopInfo d) => _root.Dispatcher.BeginInvoke(new Action(() =>
        {
            string name = TextPrompt.Ask("Rename desktop", $"A name for desktop {d.Number}. Empty gives back \"Desktop {d.Number}\".", d.Name);
            if (name != null) ScreenDesktops.Current?.Rename(d.Id, name);
        }));

        private void CloseScreenDesktop(ScreenDesktopLine shown, DesktopInfo to)
        {
            string question = DesktopLogic.CloseQuestion(shown.Desktop.DisplayName, shown.Windows, to.DisplayName);
            _root.Dispatcher.BeginInvoke(new Action(() =>
            {
                if (question != null && MessageBox.Show(question, "Close desktop", MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return;
                ScreenDesktops.Current?.Close(_screenDevice);
            }));
        }

        private void ShowPicture(IReadOnlyList<IntPtr> windows, System.Windows.Rect? of = null)
        {
            // the list's top left corner: where its first row is
            if (!(_root.Items[0] is MenuItem first) || !first.IsVisible) return;
            try
            {
                _preview ??= new DesktopPreview();
                _preview.ShowBeside(first.PointToScreen(new Point()), windows, Back,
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

        private void RenameCurrent()
        {
            DesktopInfo d = _service.Current;
            if (d == null) return;
            // after the menu has closed, so the prompt takes the keyboard
            _root.Dispatcher.BeginInvoke(new Action(() =>
            {
                string name = TextPrompt.Ask("Rename desktop", $"A name for desktop {d.Number}. It is Windows' own desktop name, so Task View shows it too. Empty gives back \"Desktop {d.Number}\".", d.Name);
                if (name != null) _service.Rename(d, name);
            }));
        }

        private void CloseCurrent(Dictionary<Guid, int> counts)
        {
            DesktopInfo d = _service.Current;
            DesktopInfo to = d == null ? null : _service.FallbackFor(d);
            if (to == null) return;
            counts.TryGetValue(d.Id, out int n);
            string question = DesktopLogic.CloseQuestion(d.DisplayName, n, to.DisplayName);
            _root.Dispatcher.BeginInvoke(new Action(() =>
            {
                if (question != null && MessageBox.Show(question, "Close desktop", MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return;
                _service.Close(d);
            }));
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
