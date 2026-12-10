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
            PanelSide side = PanelSide.Right)
            : base(appBarManager, explorerHelper, fullScreenHelper, screen, side == PanelSide.Left ? AppBarEdge.Left : AppBarEdge.Right, AppBarMode.Normal, StripWidthDip)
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
            // Roda change (7 Dec 2026): widened under a pinned panel the strip draws nothing. The panel is see-through
            // (1878B), so an opaque band behind it showed as a blank light-grey column instead of the desktop.
            _band.Visibility = dip > StripWidthDip + 0.5 ? Visibility.Hidden : Visibility.Visible;
            UpdatePosition();
            FitBand();
        }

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

        public void CloseStrip()
        {
            AllowClose = true;
            Close();
        }

        protected override void OnSourceInitialized(object sender, EventArgs e)
        {
            base.OnSourceInitialized(sender, e);
            Native.AddNoActivate(Handle);
            if (FollowScreenScale()) base.UpdatePosition();
            FitBand();
        }

        public override bool UpdatePosition()
        {
            FollowScreenScale();
            return base.UpdatePosition();
        }

        // Roda change (10 Dec 2026): ManagedShell starts every bar at the main screen's scaling and counts on
        // WM_DPICHANGED to correct it, which on Windows 11 does not reach these bars. So a strip on a 125% screen beside a
        // 175% one kept 175% and reserved 17 px instead of 12. The strip reads its own screen's scaling instead, before
        // every placing (RodaBar does the same). True when it changed.
        private bool FollowScreenScale()
        {
            if (Screen == null) return false;
            double scale = Native.ScreenScale(Screen.HMonitor, DpiScale);
            if (Math.Abs(scale - DpiScale) < 0.001) return false;
            DpiScale = scale;
            return true;
        }

        protected override IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == (int)NativeMethods.WM.SETTINGCHANGE && wParam == (IntPtr)NativeMethods.SPI.SETWORKAREA)
            {
                Dispatcher.BeginInvoke(new Action(FitBand));
            }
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
