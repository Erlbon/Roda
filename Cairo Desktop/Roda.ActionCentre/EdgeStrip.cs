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
    /// The window spans the screen's full height (app bars on the right edge do), but it only draws between the menu
    /// bar and RodaBar; above and below it is fully transparent, which lets clicks through to those bars.
    /// </summary>
    public sealed class EdgeStrip : AppBarWindow
    {
        public const double StripWidthDip = 10;

        private readonly Border _band;

        public EdgeStrip(AppBarManager appBarManager, ExplorerHelper explorerHelper, FullScreenHelper fullScreenHelper, AppBarScreen screen)
            : base(appBarManager, explorerHelper, fullScreenHelper, screen, AppBarEdge.Right, AppBarMode.Normal, StripWidthDip)
        {
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowActivated = false;
            Focusable = false;
            ProcessScreenChanges = false;   // the host rebuilds all strips when the screens change

            _band = new Border { BorderThickness = new Thickness(1, 0, 0, 0) };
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
            UpdatePosition();
            FitBand();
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
