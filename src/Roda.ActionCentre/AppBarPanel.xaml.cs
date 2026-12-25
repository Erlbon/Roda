using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Roda.Common.Localization;

namespace Roda.ActionCentre
{
    /// <summary>
    /// The app bar's panel (1798A): the pinned programs, then the open ones, each with its windows' titles under it
    /// (1816A). Slides in from the left edge; never takes focus except while its right-click menu is open.
    /// </summary>
    public partial class AppBarPanel : Window
    {
        public const double PanelWidthDip = 260;   // 1819A

        // 2665A (11 Dec 2026): 260 DIP; 440 for the Phone room's Apps view (12 Dec 2026; the Android room is 260 again since 18 Dec); while the
        // phone's screen is docked, as wide as the screen at the room's height (14 Dec 2026; PhoneRoomRules.PanelWidth)
        private double _widthDip = PanelWidthDip;

        /// <summary>The panel's width now, in DIP.</summary>
        public double WidthDip => _widthDip;

        /// <summary>The width changed: the host places the panel again (and the space it keeps while pinned).</summary>
        public event Action WidthChanged;

        private void SetWidth(double dip)
        {
            if (_widthDip == dip) return;
            _widthDip = dip;
            WidthChanged?.Invoke();
        }

        private readonly IAppBarOptions _options;
        private readonly IAppBarPrograms _programs;
        private readonly Func<ProgramLine, OpenWindow> _pickWindow;
        private readonly IntPtr _hwnd;

        private readonly DispatcherTimer _slideTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(15) };
        private DateTime _slideStart;
        private bool _sliding;
        private bool _slideOpening;
        private System.Drawing.Rectangle _target;
        private readonly PanelSide _side;
        private const int SlideMs = 170;

        private string _signature;
        private ContextMenu _openMenu;

        public bool IsShown { get; private set; }

        /// <summary>The panel's rectangle in device pixels while it is open (or sliding open).</summary>
        public System.Drawing.Rectangle OpenBounds => _target;

        /// <summary>A right-click menu of the panel is open: the panel must not close under it.</summary>
        public bool MenuOpen => _openMenu != null && _openMenu.IsOpen;

        /// <summary>Raised when the pin is switched on or off (the host widens or narrows the reserved strip, 1796A).</summary>
        public event Action PinChanged;

        /// <param name="pickWindow">The window a click on a running program brings forward (the one used last, 1817A).</param>
        /// <param name="side">The edge the panel stands on: the left one, or the right one when the sides are swapped.</param>
        public AppBarPanel(IAppBarOptions options, IAppBarPrograms programs, Func<ProgramLine, OpenWindow> pickWindow, PanelSide side = PanelSide.Left)
        {
            _side = side;
#if !RODAPE
            // 1878B (6 Dec 2026): see-through at the theme's step, blur behind (SurfaceGlass); the PE build stays solid
            AllowsTransparency = true;
            SurfaceGlass.Follow(this);
#endif
            InitializeComponent();
            if (_side == PanelSide.Right)
            {
                PanelFrame.BorderThickness = new Thickness(1, 0, 0, 0);
                PanelFrame.RuleEdge = Dock.Left;
            }
            _options = options;
            _programs = programs;
            _pickWindow = pickWindow;
            _hwnd = Native.MakeNoActivate(this);
            Native.CoverTitleBarPins(_hwnd);   // a window's title-bar pin must not float over the open app bar
            _slideTimer.Tick += SlideTick;
            Drop += OnDrop;
            DragOver += (s, e) =>
            {
                e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Link : DragDropEffects.None;
                e.Handled = true;
            };
            UpdatePinLook();
            SetupRooms();   // 2662A: the tab row and the Android room
        }

        // ---- Sliding (as the action centre, from the left) ----

        public void SlideIn(System.Drawing.Rectangle target)
        {
            if (IsShown) return;
            _target = target;
            IsShown = true;
            if (!IsVisible) Show();
            _slideOpening = true;
            _slideStart = DateTime.UtcNow;
            _sliding = true;
            Native.PlaceTopmost(_hwnd, EdgeGeometry.SlideX(_side, _target, 0), _target.Top, _target.Width, _target.Height);
            _slideTimer.Start();
            OnOpenedRooms();
        }

        /// <summary>Slides in at the left edge of the primary screen's work area (no reserved strip: the preview rig).</summary>
        public void SlideIn()
        {
            System.Drawing.Rectangle wa = System.Windows.Forms.Screen.PrimaryScreen.WorkingArea;
            double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
            int w = (int)Math.Round(_widthDip * scale);
            SlideIn(new System.Drawing.Rectangle(_side == PanelSide.Right ? wa.Right - w : wa.Left, wa.Top, w, wa.Height));
        }

        public void MoveTo(System.Drawing.Rectangle target)
        {
            if (!IsShown || target == _target) return;
            _target = target;   // while sliding, the slide uses the new place
            if (_sliding) return;
            Native.PlaceTopmost(_hwnd, _target.Left, _target.Top, _target.Width, _target.Height);
            OnPanelPlaced();
        }

        public void SlideOut()
        {
            if (!IsShown) return;
            if (MenuOpen) _openMenu.IsOpen = false;
            IsShown = false;
            OnClosedRooms();
            _slideOpening = false;
            _slideStart = DateTime.UtcNow;
            _sliding = true;
            _slideTimer.Start();
        }

        private void SlideTick(object sender, EventArgs e)
        {
            double t = Math.Min(1, (DateTime.UtcNow - _slideStart).TotalMilliseconds / SlideMs);
            double eased = 1 - Math.Pow(1 - t, 3);
            double shown = _slideOpening ? eased : 1 - eased;
            Native.PlaceTopmost(_hwnd, EdgeGeometry.SlideX(_side, _target, shown), _target.Top, _target.Width, _target.Height);
            if (t >= 1)
            {
                _slideTimer.Stop();
                _sliding = false;
                if (!_slideOpening) Hide();
                else OnPanelPlaced();
            }
        }

        // ---- The pin ----

        private void UpdatePinLook()
        {
            PanelWindow.SetPinLook(PinIcon, _options.Pinned);
            Roda.Common.IconFrame.SetSelected(PinButton, _options.Pinned);
            PinButton.ToolTip = _options.Pinned ? "Unpin: close when the pointer leaves" : "Keep the program panel open";
        }

        private void Pin_Click(object sender, RoutedEventArgs e) => SetPinned(!_options.Pinned);

        /// <summary>The pin button, or the control channel (1804A).</summary>
        public void SetPinned(bool pinned)
        {
            if (_options.Pinned == pinned) return;
            _options.Pinned = pinned;
            UpdatePinLook();
            PinChanged?.Invoke();
        }

        // ---- The lines ----

        /// <summary>Shows the lines; rebuilds only when something visible changed, and never under an open menu.</summary>
        /// <param name="foreground">The window in front (its line is marked), or zero.</param>
        public void SetLines(IReadOnlyList<ProgramLine> lines, IntPtr foreground)
        {
            if (MenuOpen) return;
            UpdateDesktopsRow();
            string sig = Signature(lines, foreground) + DesktopSignature();
            if (sig == _signature) return;
            _signature = sig;

            Lines.Children.Clear();
            bool seenUnpinned = false;
            foreach (ProgramLine line in lines)
            {
                if (!line.IsPinned && !seenUnpinned)
                {
                    seenUnpinned = true;
                    if (Lines.Children.Count > 0)
                    {
                        var rule = new Border { Height = 1, Margin = new Thickness(6, 6, 6, 6) };
                        rule.SetResourceReference(Border.BackgroundProperty, "RodaBarLine");
                        Lines.Children.Add(rule);
                    }
                }
                bool active = foreground != IntPtr.Zero && line.Windows.Any(w => w.Handle == foreground);
                Lines.Children.Add(MakeProgramLine(line, active));
                foreach (OpenWindow w in line.Windows) Lines.Children.Add(MakeWindowLine(line, w));
            }
            if (lines.Count == 0)
            {
                var none = new TextBlock
                {
                    Text = "No programs yet. Drop a program or a shortcut here to pin it.",
                    TextWrapping = TextWrapping.Wrap, FontSize = 13, Margin = new Thickness(6, 8, 6, 0),
                };
                none.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarMuted");
                Lines.Children.Add(none);
            }
        }

        private static string Signature(IReadOnlyList<ProgramLine> lines, IntPtr foreground)
        {
            var sb = new StringBuilder();
            sb.Append(foreground.ToInt64()).Append('|');
            foreach (ProgramLine l in lines)
            {
                sb.Append(l.Key).Append(';').Append(l.Name).Append(';').Append(l.IsPinned).Append(';').Append(l.Icon != null).Append('[');
                foreach (OpenWindow w in l.Windows) sb.Append(w.Handle.ToInt64()).Append(':').Append(w.Title).Append(':').Append(w.DesktopId).Append(w.OnEveryDesktop ? "*" : "").Append(',');
                sb.Append(']');
            }
            return sb.ToString();
        }

        private Button MakeProgramLine(ProgramLine line, bool active)
        {
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var icon = new Image { Width = 22, Height = 22, Source = line.Icon as ImageSource, Margin = new Thickness(0, 0, 10, 0) };
            RenderOptions.SetBitmapScalingMode(icon, BitmapScalingMode.HighQuality);
            if (icon.Source == null)
            {
                // no icon (yet): a plain cut-corner square, so the names stay in line
                var square = new Roda.Common.DecoBorder { Width = 22, Height = 22, CornerRadius = new CornerRadius(5), Margin = new Thickness(0, 0, 10, 0), BorderThickness = new Thickness(1) };
                square.SetResourceReference(Border.BackgroundProperty, "RodaBarRise");
                square.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
                grid.Children.Add(square);
            }
            else grid.Children.Add(icon);
            if (line.IsPinned && line.Pinned.IsAndroid) grid.Children.Add(AndroidMark(new Thickness(0, 0, 8, 0)));   // 2650A

            var name = new TextBlock { Text = line.Name, FontSize = 14, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
            AutoTranslate.SetKeep(name, true);   // not the button, whose menu would stay English
            name.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");
            Grid.SetColumn(name, 1);
            grid.Children.Add(name);

            if (line.IsRunning)
            {
                var end = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                AddDesktopMarks(end, line);   // 1824B, 2200A
                // the "running" mark on the line's inner end
                var mark = new Rectangle { Width = 4, Height = 16, RadiusX = 2, RadiusY = 2, Margin = new Thickness(8, 0, 2, 0) };
                mark.SetResourceReference(Shape.FillProperty, "RodaBarAmber");
                end.Children.Add(mark);
                Grid.SetColumn(end, 2);
                grid.Children.Add(end);
            }

            var b = new Button { Style = (Style)FindResource("LineButton"), Content = grid, Tag = line, Padding = new Thickness(8, 5, 8, 5), Margin = new Thickness(0, 1, 0, 1) };
            if (active) b.SetResourceReference(BackgroundProperty, "RodaBarRise");
            b.SetBinding(ToolTipProperty, new Binding { Source = ToolTipFor(line) });   // bound, so the name in it is not looked up
            Roda.Common.Localization.AccessibleNames.Say(b, line.Name);   // not the numbers of the desktops, drawn at its end
            System.Windows.Automation.AutomationProperties.SetItemStatus(b, active ? Text("In front") : line.IsRunning ? Text("Running") : "");
            b.Click += (s, e) =>
            {
                // 868: Ctrl+Shift+click starts a copy as administrator, as on Windows' own taskbar
                if (Roda.Common.RunAsAdministrator.IsRequested(Keyboard.Modifiers) && CanRunAsAdministrator(line)) StartAsAdministrator(line);
                else ClickProgram(line, (Keyboard.Modifiers & ModifierKeys.Shift) != 0);
            };
            b.PreviewMouseUp += (s, e) =>
            {
                if (e.ChangedButton == MouseButton.Middle) { e.Handled = true; ClickProgram(line, newCopy: true); }
            };
            b.MouseRightButtonUp += (s, e) => { e.Handled = true; ShowMenu(b, ProgramMenu(line)); };
            return b;
        }

        private static string ToolTipFor(ProgramLine line) =>
            string.Format(Text(line.IsRunning ? "{0}: click to go to it, Shift+click for a new copy" : "{0} (pinned)"), line.Name);

        private Button MakeWindowLine(ProgramLine line, OpenWindow w)
        {
            var text = new TextBlock { Text = string.IsNullOrEmpty(w.Title) ? Text("(no title)") : w.Title, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis };
            AutoTranslate.SetKeep(text, true);
            text.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarMuted");
            var b = new Button { Style = (Style)FindResource("LineButton"), Content = text, Tag = w,
                                 Padding = new Thickness(40, 2, 8, 2), Margin = new Thickness(0, 0, 0, 1) };
            b.SetBinding(ToolTipProperty, new Binding { Source = w.Title });
            Roda.Common.Localization.AccessibleNames.Say(b, w.Title);
            b.Click += (s, e) => GoTo(w);
            b.MouseRightButtonUp += (s, e) => { e.Handled = true; ShowMenu(b, WindowMenu(w)); };
            return b;
        }

        // ---- Actions ----

        private void ClickProgram(ProgramLine line, bool newCopy)
        {
            switch (AppBarLines.ClickOn(line, newCopy))
            {
                case ClickAction.BringForward:
                    OpenWindow w = _pickWindow(line);
                    if (w != null) GoTo(w);
                    break;
                case ClickAction.Start:
                    Start(line);
                    break;
            }
        }

        private void Start(ProgramLine line)
        {
            try
            {
                if (line.IsPinned) _programs.Start(line.Pinned);
                else if (!string.IsNullOrEmpty(line.AppId)) ManagedShell.Common.Helpers.ShellHelper.ActivateApplication(line.AppId);
                else if (!string.IsNullOrEmpty(line.ExePath)) Process.Start(new ProcessStartInfo(line.ExePath) { UseShellExecute = true });
            }
            catch (Exception ex) { Failed($"App bar: could not start {line.Name}", ex, string.Format(Text("Could not start {0}"), line.Name)); }
        }

        private static string Text(string english) => Roda.Common.Localization.AutoTranslate.Text(english);

        /// <summary>Writes a failed action to the log; with <paramref name="tell"/> the user is told too (a click that does nothing says nothing otherwise).</summary>
        private static void Failed(string log, Exception ex, string tell = null)
        {
            ManagedShell.Common.Logging.ShellLogger.Warning(log + ": " + ex.Message);
            if (tell != null) Roda.Common.RodaMessage.Show(tell + Environment.NewLine + ex.Message, "Roda", Roda.Common.RodaMessageImage.Warning);
        }

        private void StartAsOtherUser(ProgramLine line)
        {
            try
            {
                if (line.IsPinned) _programs.StartAsOtherUser(line.Pinned);
                else if (!string.IsNullOrEmpty(line.ExePath))
                    Process.Start(new ProcessStartInfo(line.ExePath) { UseShellExecute = true, Verb = "runasuser" });
            }
            catch (Exception ex) { Failed($"App bar: run as another user, {line.Name}", ex); }   // also when the box is cancelled, so the user is not told
        }

        private bool CanRunAsOtherUser(ProgramLine line) =>
            line.IsPinned ? !line.Pinned.IsStoreApp : string.IsNullOrEmpty(line.AppId) && !string.IsNullOrEmpty(line.ExePath);

        /// <summary>868 and the "Run as administrator" line: Windows asks (UAC); answering no is not an error.</summary>
        private void StartAsAdministrator(ProgramLine line)
        {
            try
            {
                if (line.IsPinned) _programs.StartAsAdministrator(line.Pinned);
                else Roda.Common.RunAsAdministrator.Start(line.ExePath);
            }
            catch (Exception ex) { Failed($"App bar: run as administrator, {line.Name}", ex); }
        }

        private bool CanRunAsAdministrator(ProgramLine line) =>
            line.IsPinned ? !line.Pinned.IsStoreApp : string.IsNullOrEmpty(line.AppId) && Roda.Common.RunAsAdministrator.CanRun(line.ExePath);

        private List<object> ProgramMenu(ProgramLine line)
        {
            var items = new List<object>();
            bool canStart = line.IsPinned || line.ExePath != null || line.AppId != null;
            items.Add(Item(line.IsRunning ? "Start a new copy" : "Start", canStart, () => Start(line)));
            items.Add(Item("Run as administrator", CanRunAsAdministrator(line), () => StartAsAdministrator(line)));
            items.Add(Item("Run as another user...", CanRunAsOtherUser(line), () => StartAsOtherUser(line)));
            items.Add(new Separator());
            if (line.IsPinned)
            {
                List<PinnedProgram> pins = _programs.Pinned.ToList();
                int i = pins.IndexOf(line.Pinned);
                items.Add(Item("Unpin from the program panel", true, () => _programs.Unpin(line.Pinned)));
                items.Add(Item("Move up", i > 0, () => _programs.Move(line.Pinned, -1)));
                items.Add(Item("Move down", i >= 0 && i < pins.Count - 1, () => _programs.Move(line.Pinned, +1)));
            }
            else
            {
                items.Add(Item("Pin to the program panel", line.ExePath != null || line.AppId != null, () => _programs.Pin(line.ExePath, line.AppId)));
            }
            if (line.IsRunning) AddDesktopItems(items, line.Windows.ToList(), line.Name);   // 2200A, 2201A
            if (line.IsRunning)
            {
                items.Add(new Separator());
                List<OpenWindow> windows = line.Windows.ToList();
                items.Add(Item(windows.Count == 1 ? "Close window" : $"Close all {windows.Count} windows", true,
                    () => { foreach (OpenWindow w in windows) WindowWatcher.Close(w.Handle); }));
            }
            return items;
        }

        private List<object> WindowMenu(OpenWindow w)
        {
            var items = new List<object>
            {
                Item("Bring forward", true, () => GoTo(w)),
                Item("Minimise", true, () => WindowWatcher.Minimize(w.Handle)),
            };
            AddDesktopItems(items, new List<OpenWindow> { w }, null);   // 2200A, 2201A
            items.Add(new Separator());
            items.Add(Item("Close", true, () => WindowWatcher.Close(w.Handle)));
            return items;
        }

        private static MenuItem Item(string text, bool enabled, Action action)
        {
            var mi = new MenuItem { Header = text, IsEnabled = enabled };
            mi.Click += (s, e) =>
            {
                try { action(); }
                catch (Exception ex) { Failed($"App bar: {text}", ex); }
            };
            return mi;
        }

        private void ShowMenu(UIElement at, List<object> items)
        {
            var menu = new ContextMenu { PlacementTarget = at, Placement = PlacementMode.MousePoint };
            foreach (object i in items) menu.Items.Add(i);
            // A menu of a window that never takes focus only closes on an outside click if the window has the focus.
            Native.TakeFocus(_hwnd);
            _openMenu = menu;
            menu.Closed += (s, e) =>
            {
                if (_openMenu == menu) _openMenu = null;
                RebuildDrawer();   // a change that came while the menu was open
            };
            menu.IsOpen = true;
        }

        // ---- Dropping a program or shortcut pins it (1820A) ----

        private void OnDrop(object sender, DragEventArgs e)
        {
            if (!(e.Data.GetData(DataFormats.FileDrop) is string[] files) || files.Length == 0) return;
            e.Handled = true;
            files = TakeApks(files);   // 2652B: APKs are added to the Android room, the rest pinned
            if (files.Length == 0) return;
            try { _programs.PinFiles(files); }
            catch (Exception ex) { Failed("App bar: pinning dropped files", ex, Text("Could not pin the dropped files")); }
        }
    }
}
