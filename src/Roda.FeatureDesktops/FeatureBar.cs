// Roda addition (new file, 7 Dec 2026, 2152B). Licensed under the Apache License 2.0.
// The feature desktop's own bar, docked under the menu bar on the room's screen; what it holds is RoomBar.

using System;
using System.Windows.Media;
using ManagedShell.AppBar;

namespace Roda.FeatureDesktops
{
    public sealed class FeatureBar : AppBarWindow
    {
        public RoomBar Bar { get; }

        public FeatureDesktop Desktop => Bar.Desktop;

        public FeatureBar(AppBarManager appBarManager, ExplorerHelper explorerHelper, FullScreenHelper fullScreenHelper,
            AppBarScreen screen, FeatureDesktop desktop)
            : base(appBarManager, explorerHelper, fullScreenHelper, screen, AppBarEdge.Top, AppBarMode.Normal, RoomBar.HeightDip)
        {
            Bar = new RoomBar(desktop);
            ShowActivated = false;
            ProcessScreenChanges = false;   // the host rebuilds the bars when the screens change
            Title = "Roda " + FeatureKinds.DisplayName(desktop.Kind) + " bar";
            SourceInitialized += (s, e) =>
            {
                Roda.Common.MenuKeyboard.Follow(this);
                // ManagedShell gives it the main screen's scale as it last heard it: the old one while that scale changes
                DpiScale = VisualTreeHelper.GetDpi(this).DpiScaleX;
                UpdatePosition();
            };
            ContentRendered += (s, e) => Roda.Common.AppBars.RepaintLater(this);
            Content = Bar;
        }

        public void CloseBar()
        {
            AllowClose = true;
            Close();
        }

        protected override void OnSourceInitialized(object sender, EventArgs e)
        {
            base.OnSourceInitialized(sender, e);
            Roda.Common.AppBars.StartAside(this, _fullScreenHelper, OnFullScreenEnter);
        }

        protected override void OnFullScreenEnter(FullScreenApp app) => Roda.Common.AppBars.StepAside(this, _fullScreenHelper, app, blurred: false, () => base.OnFullScreenEnter(app));

        protected override void OnFullScreenLeave() => Roda.Common.AppBars.ComeBack(this, Handle, blurred: false);

        protected override IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            Roda.Common.AppBars.RegisterWithNewExplorer(this, _appBarManager, msg);
            Roda.Common.AppBars.InsistOnTopmost(msg, lParam);
            return base.WndProc(hwnd, msg, wParam, lParam, ref handled);
        }

        // the host rebuilds the bars on screen changes; a DPI change only needs the bar's own size redone
        protected override void SetScreenProperties(ScreenSetupReason reason)
        {
            if (reason == ScreenSetupReason.DpiChange) UpdatePosition();
        }
    }
}
