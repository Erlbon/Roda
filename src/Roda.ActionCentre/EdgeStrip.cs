using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ManagedShell.AppBar;
using ManagedShell.Interop;

namespace Roda.ActionCentre
{
    /// <summary>
    /// The reserved strip at a free right screen edge (1795A, 1797A): an app bar, so maximised windows stop short of
    /// the edge the way they stop above RodaBar, and the place where the pointer rests to open the action centre.
    /// While the panel is pinned the strip widens to the panel's width (1796A), so programs end at the panel.
    /// The app bar (1798A, 1799A) uses the same strip at the left edge of every screen.
    /// The window spans the screen's full height (app bars on the right edge do), but it only draws between the menu
    /// bar and RodaBar; above and below it is fully transparent, which lets clicks through to those bars.
    /// </summary>
    public sealed class EdgeStrip : AppBarWindow
    {
        public const double StripWidthDip = 10;

        private readonly Border _band;

        public PanelSide Side { get; }

        public EdgeStrip(AppBarManager appBarManager, ExplorerHelper explorerHelper, FullScreenHelper fullScreenHelper, AppBarScreen screen,
            PanelSide side = PanelSide.Right, double restWidthDip = StripWidthDip)
            : base(appBarManager, explorerHelper, fullScreenHelper, screen, side == PanelSide.Left ? AppBarEdge.Left : AppBarEdge.Right, AppBarMode.Normal, restWidthDip)
        {
            Side = side;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowActivated = false;
            Focusable = false;
            ProcessScreenChanges = false;   // the host rebuilds all strips when the screens change

            // the thin line on the inner edge (1794C): the left side of a right strip, the right side of a left one
            _band = new Border { BorderThickness = side == PanelSide.Left ? new Thickness(0, 0, 1, 0) : new Thickness(1, 0, 0, 0) };
            _band.SetResourceReference(Border.BackgroundProperty, "RodaBarBack");
            _band.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            ShowBandFor(restWidthDip);
            Content = _band;
        }

        /// <summary>The strip in device pixels.</summary>
        public System.Drawing.Rectangle Bounds => new System.Drawing.Rectangle(WindowRect.Left, WindowRect.Top, WindowRect.Width, WindowRect.Height);

        /// <summary>The work area of the strip's screen now (between the menu bar, RodaBar and this strip).</summary>
        public System.Drawing.Rectangle WorkArea => System.Windows.Forms.Screen.FromHandle(Handle).WorkingArea;

        /// <summary>Widens the reserved space to the panel (pinned) or back to the strip.</summary>
        public void SetReservedWidth(double dip)
        {
            if (Math.Abs(DesiredWidth - dip) < 0.5) return;
            DesiredWidth = dip;
            ShowBandFor(dip);
            UpdatePosition();
            FitBand();
        }

        // Roda change (7 Dec 2026): wider than the borderline, the strip lies under a panel and draws nothing. The panel is
        // see-through (1878B), so an opaque band behind it showed as a blank light-grey column instead of the desktop.
        private void ShowBandFor(double dip) => _band.Visibility = dip > StripWidthDip + 0.5 ? Visibility.Hidden : Visibility.Visible;

        /// <summary>A file dragged onto the strip opens the panel, so it can be dropped there (the app bar pins a
        /// dropped program, 1820A). Only real drag-and-drop reaches this; moving a window to the edge does not.</summary>
        public void OpenOnDrag(Action<EdgeStrip> open)
        {
            AllowDrop = true;
            DragEnter += (s, e) =>
            {
                e.Effects = DragDropEffects.None;
                e.Handled = true;
                open(this);
            };
        }

        /// <summary>3935A (21 Dec 2026): a thin amber tab on the borderline, so a new user can see the panel is there. A click
        /// or Enter/Space opens the panel; hovering the strip still does.</summary>
        public void ShowHandle(Action<EdgeStrip> open, string name)
        {
            var handle = new Roda.Common.DecoBorder
            {
                Width = StripWidthDip - 2,
                Height = 36,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = Side == PanelSide.Left ? HorizontalAlignment.Left : HorizontalAlignment.Right,
                CornerRadius = Side == PanelSide.Left ? new CornerRadius(0, 3, 3, 0) : new CornerRadius(3, 0, 0, 3),
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = name,
                Focusable = true,
                Press = () => open(this),
            };
            handle.SetResourceReference(Border.BackgroundProperty, "RodaBarAmber");
            handle.SetResourceReference(Border.BorderBrushProperty, "RodaBarText");
            System.Windows.Input.KeyboardNavigation.SetIsTabStop(handle, true);
            System.Windows.Automation.AutomationProperties.SetName(handle, name);
            handle.MouseLeftButtonUp += (s, e) => { e.Handled = true; open(this); };
            handle.KeyDown += (s, e) =>
            {
                if (e.Key == System.Windows.Input.Key.Enter || e.Key == System.Windows.Input.Key.Space)
                {
                    e.Handled = true;
                    open(this);
                }
            };
            handle.GotKeyboardFocus += (s, e) => handle.BorderThickness = new Thickness(1);
            handle.LostKeyboardFocus += (s, e) => handle.BorderThickness = new Thickness(0);
            _band.Child = handle;
        }

        /// <summary>The pointer came into the strip (2690A, 11 Dec 2026). The host then runs its fast edge check while the
        /// pointer stays or a panel is open; until then nothing polls the pointer. Raised only where the strip is
        /// drawn: above and below the band the window is fully transparent and clicks (and the pointer) pass through.</summary>
        public event Action<EdgeStrip> PointerEntered;

        protected override void OnMouseEnter(System.Windows.Input.MouseEventArgs e)
        {
            base.OnMouseEnter(e);
            PointerEntered?.Invoke(this);
        }

        public void CloseStrip()
        {
            AllowClose = true;
            Close();
        }

        protected override void OnSourceInitialized(object sender, EventArgs e)
        {
            base.OnSourceInitialized(sender, e);
            Native.AddNoActivate(Handle);
            FitBand();
            Roda.Common.AppBars.StartAside(this, _fullScreenHelper, OnFullScreenEnter);
        }

        protected override void OnFullScreenEnter(FullScreenApp app) => Roda.Common.AppBars.StepAside(this, _fullScreenHelper, app, blurred: false, () => base.OnFullScreenEnter(app));

        protected override void OnFullScreenLeave() => Roda.Common.AppBars.ComeBack(this, Handle, blurred: false);

        protected override IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == (int)NativeMethods.WM.SETTINGCHANGE && wParam == (IntPtr)NativeMethods.SPI.SETWORKAREA)
            {
                Dispatcher.BeginInvoke(new Action(FitBand));
            }
            Roda.Common.AppBars.RegisterWithNewExplorer(this, _appBarManager, msg);
            Roda.Common.AppBars.InsistOnTopmost(msg, lParam);
            return base.WndProc(hwnd, msg, wParam, lParam, ref handled);
        }

        // ManagedShell would follow a primary-screen change itself; the host rebuilds every strip instead
        // (SystemEvents.DisplaySettingsChanged). A DPI change only needs the strip's own size redone.
        protected override void SetScreenProperties(ScreenSetupReason reason)
        {
            if (reason != ScreenSetupReason.DpiChange) return;
            UpdatePosition();
            FitBand();
        }

        /// <summary>Draws the band only between the menu bar and RodaBar.</summary>
        private void FitBand()
        {
            if (Handle == IntPtr.Zero) return;
            System.Drawing.Rectangle wa = WorkArea;
            double scale = DpiScale > 0 ? DpiScale : 1;
            double top = Math.Max(0, wa.Top - WindowRect.Top) / scale;
            double bottom = Math.Max(0, WindowRect.Bottom - wa.Bottom) / scale;
            _band.Margin = new Thickness(0, top, 0, bottom);
        }
    }
}
