using System;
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
            Width = 600;
            MinWidth = 0;
            MinHeight = 0;
            MaxHeight = SystemParameters.WorkArea.Height * 0.85;
            SizeToContent = SizeToContent.Height;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Loaded += (s, e) =>
            {
                var toDip = PresentationSource.FromVisual(this)?.CompositionTarget?.TransformFromDevice ?? System.Windows.Media.Matrix.Identity;
                Point at = toDip.Transform(new Point(mouse.X, mouse.Y));
                Point topLeft = toDip.Transform(new Point(area.Left, area.Top));
                Point bottomRight = toDip.Transform(new Point(area.Right, area.Bottom));
                double left = at.X + 12 + ActualWidth <= bottomRight.X ? at.X + 12 : at.X - 12 - ActualWidth;
                Left = Math.Max(topLeft.X, left);
                Top = Math.Max(topLeft.Y, Math.Min(at.Y - 20, bottomRight.Y - ActualHeight));
            };
            Show();
            Activate();
        }
    }
}
