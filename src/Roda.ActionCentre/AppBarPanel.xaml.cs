using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Roda.Common.Localization;

namespace Roda.ActionCentre
{
    /// <summary>
    /// The program panel (1798A): a launcher, as Android's app drawer (2596A): the favourites, the folders and all
    /// programs A to Z, with a search bar (AppBarPanel.Launcher.cs); the open programs are the window bar's. Slides in from
    /// the left edge; never takes focus except while its right-click menu is open.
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
        private readonly IntPtr _hwnd;

        private readonly DispatcherTimer _slideTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(15) };
        private DateTime _slideStart;
        private bool _sliding;
        private bool _slideOpening;
        private System.Drawing.Rectangle _target;
        private readonly PanelSide _side;
        private readonly Func<PinnedProgram, OpenWindow> _running;
        private const int SlideMs = 170;

        private ContextMenu _openMenu;

        public bool IsShown { get; private set; }

        /// <summary>The panel's rectangle in device pixels while it is open (or sliding open).</summary>
        public System.Drawing.Rectangle OpenBounds => _target;

        /// <summary>A right-click menu of the panel is open: the panel must not close under it.</summary>
        public bool MenuOpen => _openMenu != null && _openMenu.IsOpen;

        /// <summary>Raised when the pin is switched on or off (the host widens or narrows the reserved strip, 1796A).</summary>
        public event Action PinChanged;

        /// <param name="side">The edge the panel stands on: the left one, or the right one when the sides are swapped.</param>
        /// <param name="running">The window of a program that runs on this desktop (the one used last), or null; a click goes to it
        /// instead of starting a second copy, as today. Null = a click always starts.</param>
        public AppBarPanel(IAppBarOptions options, IAppBarPrograms programs, PanelSide side = PanelSide.Left, Func<PinnedProgram, OpenWindow> running = null)
        {
            _side = side;
            _running = running;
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
            _hwnd = Native.MakeNoActivate(this);
            Roda.Common.MenuKeyboard.Follow(this);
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
            Native.PlaceSliding(_hwnd, EdgeGeometry.SlideX(_side, _target, 0), _target, opening: false);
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
            Native.PlaceSliding(_hwnd, _target.Left, _target, opening: true);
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
            Native.PlaceSliding(_hwnd, EdgeGeometry.SlideX(_side, _target, shown), _target, _slideOpening);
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

        // ---- Actions ----

        private void GoToOrStart(PinnedProgram program)
        {
            OpenWindow open = _running?.Invoke(program);
            if (open != null) OpenWindows.GoTo(open.Handle);
            else Start(program);
        }

        private void Start(PinnedProgram program)
        {
            try { _programs.Start(program); }
            catch (Exception ex) { Failed($"App bar: could not start {program.Name}", ex, string.Format(Text("Could not start {0}"), program.Name)); }
        }

        private static string Text(string english) => Roda.Common.Localization.AutoTranslate.Text(english);

        /// <summary>Writes a failed action to the log; with <paramref name="tell"/> the user is told too (a click that does nothing says nothing otherwise).</summary>
        private static void Failed(string log, Exception ex, string tell = null)
        {
            ManagedShell.Common.Logging.ShellLogger.Warning(log + ": " + ex.Message);
            if (tell != null) Roda.Common.RodaMessage.Show(tell + Environment.NewLine + ex.Message, "Roda", Roda.Common.RodaMessageImage.Warning);
        }

        private void StartAsOtherUser(PinnedProgram program)
        {
            try { _programs.StartAsOtherUser(program); }
            catch (Exception ex) { Failed($"App bar: run as another user, {program.Name}", ex); }   // also when the box is cancelled, so the user is not told
        }

        /// <summary>868 and the "Run as administrator" line: Windows asks (UAC); answering no is not an error.</summary>
        private void StartAsAdministrator(PinnedProgram program)
        {
            try { _programs.StartAsAdministrator(program); }
            catch (Exception ex) { Failed($"App bar: run as administrator, {program.Name}", ex); }
        }

        private static bool CanRunElevated(PinnedProgram program) => !program.IsStoreApp;

        /// <param name="favourite">Its place among the favourites, or -1 when it is not shown there (it cannot be moved).</param>
        /// <param name="favourites">How many favourites there are.</param>
        private List<object> ProgramMenu(PinnedProgram program, int favourite, int favourites)
        {
            var items = new List<object>
            {
                Item("Start", true, () => Start(program)),
                Item("Run as administrator", CanRunElevated(program), () => StartAsAdministrator(program)),
                Item("Run as another user...", CanRunElevated(program), () => StartAsOtherUser(program)),
                new Separator(),
            };
            if (program.IsPinned)
            {
                items.Add(Item("Unpin from the program panel", true, () => _programs.Unpin(program)));
                if (favourite >= 0)
                {
                    items.Add(Item("Move up", favourite > 0, () => _programs.Move(program, -1)));
                    items.Add(Item("Move down", favourite < favourites - 1, () => _programs.Move(program, +1)));
                }
            }
            else
            {
                string file = program.IsStoreApp ? null : string.IsNullOrEmpty(program.Path) ? program.Target : program.Path;
                string appId = program.IsStoreApp ? program.Target : null;
                items.Add(Item("Pin to the program panel", file != null || appId != null, () => _programs.Pin(file, appId)));
            }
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
            Roda.Common.MenuKeyboard.Take(this);
            _openMenu = menu;
            menu.Closed += (s, e) =>
            {
                if (_openMenu == menu) _openMenu = null;
                RebuildDrawer();   // a change that came while the menu was open
                RebuildLauncher();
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
