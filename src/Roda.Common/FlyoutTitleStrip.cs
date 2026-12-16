// Roda addition (16 Dec 2026, 3150A). Licensed under the Apache License 2.0, like the rest of this tree.
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Roda.Common.Localization;

namespace Roda.Common
{
    /// <summary>
    /// The title strip of a flyout: 38 high, the icon, the name, at the right end a switch, a close cross or nothing, and a
    /// thin line under it. <see cref="FlyoutFrame"/> has one; a flyout that is a real menu (the screen grabber) puts one at
    /// the top of its items.
    /// </summary>
    public class FlyoutTitleStrip : StackPanel
    {
        private readonly Path _icon = new Path { StrokeThickness = 1.6, StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, Width = 24, Height = 24, Stretch = Stretch.None };
        private readonly TextBlock _title = new TextBlock { VerticalAlignment = VerticalAlignment.Center, FontSize = 15, FontWeight = FontWeights.SemiBold };
        private readonly ContentPresenter _end = new ContentPresenter { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) };
        private object _custom;
        private bool _close;

        public FlyoutTitleStrip()
        {
            Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new System.Uri("pack://application:,,,/Roda.Common;component/Flyout.xaml") });
            _icon.SetResourceReference(Shape.StrokeProperty, "RodaBarText");
            _title.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");
            _title.SetResourceReference(TextBlock.FontFamilyProperty, "GlobalFontFamily");

            var strip = new Grid { Height = 38 };
            strip.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            strip.ColumnDefinitions.Add(new ColumnDefinition());
            strip.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(_title, 1);
            Grid.SetColumn(_end, 2);
            strip.Children.Add(new Viewbox { Width = 18, Height = 18, Child = _icon, Margin = new Thickness(14, 0, 10, 0) });
            strip.Children.Add(_title);
            strip.Children.Add(_end);
            Children.Add(strip);
            var line = new Border { Height = 1 };
            line.SetResourceReference(Border.BackgroundProperty, "RodaBarLine");
            Children.Add(line);
        }

        /// <summary>The icon's drawing on a 24 grid (the same path data the rail button uses).</summary>
        public string IconData { set => _icon.Data = value == null ? null : Geometry.Parse(value); }
        public string Title { set => _title.Text = AutoTranslate.Text(value); }
        /// <summary>A switch, or whatever else belongs at the right end.</summary>
        public object End { set { _custom = value; Show(); } }
        /// <summary>A close cross at the right end, for a flyout with no switch there. It closes the menu or popup the strip is in.</summary>
        public bool ShowClose { set { _close = value; Show(); } }

        private void Show()
        {
            if (!_close) { _end.Content = _custom; return; }
            var cross = new Button { Style = (Style)FindResource("FlyoutClose") };
            System.Windows.Automation.AutomationProperties.SetName(cross, AutoTranslate.Text("Close"));
            cross.Click += (s, e) => CloseHost();
            _end.Content = cross;
        }

        private void CloseHost()
        {
            for (DependencyObject up = LogicalTreeHelper.GetParent(this) ?? VisualTreeHelper.GetParent(this); up != null;
                 up = LogicalTreeHelper.GetParent(up) ?? VisualTreeHelper.GetParent(up))
            {
                if (up is MenuItem item) { item.IsSubmenuOpen = false; return; }
                if (up is System.Windows.Controls.Primitives.Popup popup) { popup.IsOpen = false; return; }
            }
        }
    }
}
