using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace Roda
{
    // 3010A (13 Dec 2026): "each part's right-click ends with its settings, in a card beside it". The card is a second
    // SettingsUI showing one part's page alone: no list, no search, titled with the part's name, as tall as the page
    // and placed beside the mouse. SettingsUIService.ShowCard makes it.
    public partial class SettingsUI
    {
        internal void ShowAsCard(TabItem tab)
        {
            BindingOperations.GetBindingExpression(tab, HeaderedContentControl.HeaderProperty)?.UpdateTarget();
            Title = Convert.ToString(tab.Header);
            var page = tab.Content as UIElement;
            tab.Content = null;
            pnlTop.Visibility = Visibility.Collapsed;
            SettingsTabs.Visibility = Visibility.Collapsed;
            var scroller = new ScrollViewer { Content = page, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(8, 6, 8, 10) };
            scroller.SetResourceReference(BackgroundProperty, "SettingsContentBackground");
            Grid.SetRow(scroller, 1);
            ((Grid)SettingsTabs.Parent).Children.Add(scroller);

            var mouse = System.Windows.Forms.Cursor.Position;
            var area = System.Windows.Forms.Screen.FromPoint(mouse).WorkingArea;
            // beside the window it was opened from when that is a narrow one (the status panel, which puts itself back
            // on top of the card); beside the mouse on a bar or the desktop
            int fromLeft = mouse.X, fromRight = mouse.X;
            if (GetWindowRect(GetAncestor(WindowFromPoint(mouse), 2 /* GA_ROOT */), out var from) && from.Right - from.Left < area.Width / 2)
                (fromLeft, fromRight) = (from.Left, from.Right);
            Width = 600;
            MinWidth = 0;
            MinHeight = 0;
            SizeToContent = SizeToContent.Height;
            WindowStartupLocation = WindowStartupLocation.Manual;
            // wholly on the mouse's screen, placed again while the page settles its height
            void Place()
            {
                var toDip = PresentationSource.FromVisual(this)?.CompositionTarget?.TransformFromDevice ?? System.Windows.Media.Matrix.Identity;
                Point at = toDip.Transform(new Point(mouse.X, mouse.Y));
                double besideLeft = toDip.Transform(new Point(fromLeft, 0)).X, besideRight = toDip.Transform(new Point(fromRight, 0)).X;
                Point topLeft = toDip.Transform(new Point(area.Left, area.Top));
                Point bottomRight = toDip.Transform(new Point(area.Right, area.Bottom));
                MaxHeight = (bottomRight.Y - topLeft.Y) * 0.85;
                double left = besideRight + 12 + ActualWidth <= bottomRight.X ? besideRight + 12 : besideLeft - 12 - ActualWidth;
                // never under the status panel, which is always on top (14 Dec 2026: the card opened under it)
                System.Drawing.Rectangle rail = ActionCentre.ActionCentreHost.Instance?.RailBounds ?? System.Drawing.Rectangle.Empty;
                if (!rail.IsEmpty && Roda.Common.StatusColumn.OnLeft)
                {
                    if (rail.Right >= area.Left && rail.Right < area.Right)
                        left = Math.Max(left, toDip.Transform(new Point(rail.Right, 0)).X + 12);
                }
                else if (!rail.IsEmpty && rail.Left > area.Left && rail.Left <= area.Right)
                    left = Math.Min(left, toDip.Transform(new Point(rail.Left, 0)).X - 12 - ActualWidth);
                Left = Math.Max(topLeft.X, Math.Min(left, bottomRight.X - ActualWidth));   // the work area leaves out the pinned panel
                Top = Math.Max(topLeft.Y, Math.Min(at.Y - 20, bottomRight.Y - ActualHeight));
            }
            Loaded += (s, e) => Place();
            SizeChanged += (s, e) => { if (SizeToContent != SizeToContent.Manual) Place(); };   // until the user sizes it
            Show();
            Activate();
        }

        /// <summary>The card's height limit is for the height it takes from its page. Kept on a card that is maximised, Windows no longer
        /// fits it to the work area: it lay under the status panel (26 Dec 2026).</summary>
        protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
        {
            base.OnPropertyChanged(e);
            if (e.Property == SizeToContentProperty && SizeToContent == SizeToContent.Manual) MaxHeight = double.PositiveInfinity;
        }

        [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }
        [DllImport("user32.dll")] private static extern IntPtr WindowFromPoint(System.Drawing.Point point);
        [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
    }
}
