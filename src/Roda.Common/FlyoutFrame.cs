// Roda addition (16 Dec 2026, 3150A-3155A). Licensed under the Apache License 2.0, like the rest of this tree.
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shapes;
using Roda.Common.Localization;

namespace Roda.Common
{
    /// <summary>
    /// The inside of every flyout (3150A to 3155A): a 38 high title strip (icon, name, at the right end a switch or a close
    /// cross), the body, which is the only part that scrolls, and an optional foot band for buttons. The box round it
    /// (cut feet, double line, shadow) is the one the theme's menu popup already draws, so it is not drawn twice; a
    /// flyout in a window of its own puts this in a DecoBorder with the same look. As tall as the content, up to 70 % of
    /// the screen's height (3154A). The width is the popup's: <see cref="PanelColumn.WidthDip"/>.
    /// </summary>
    [ContentProperty(nameof(Body))]
    public class FlyoutFrame : Border
    {
        public static readonly DependencyProperty IconDataProperty = DependencyProperty.Register(nameof(IconData), typeof(string), typeof(FlyoutFrame),
            new PropertyMetadata(null, (d, e) => ((FlyoutFrame)d)._icon.Data = e.NewValue == null ? null : Geometry.Parse((string)e.NewValue)));
        public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(nameof(Title), typeof(string), typeof(FlyoutFrame),
            new PropertyMetadata(null, (d, e) => ((FlyoutFrame)d)._title.Text = AutoTranslate.Text((string)e.NewValue)));
        public static readonly DependencyProperty TitleEndProperty = DependencyProperty.Register(nameof(TitleEnd), typeof(UIElement), typeof(FlyoutFrame),
            new PropertyMetadata(null, (d, e) => ((FlyoutFrame)d)._end.Content = e.NewValue));
        public static readonly DependencyProperty BodyProperty = DependencyProperty.Register(nameof(Body), typeof(UIElement), typeof(FlyoutFrame),
            new PropertyMetadata(null, (d, e) => ((FlyoutFrame)d)._scroll.Content = e.NewValue));
        public static readonly DependencyProperty FootProperty = DependencyProperty.Register(nameof(Foot), typeof(UIElement), typeof(FlyoutFrame),
            new PropertyMetadata(null, (d, e) =>
            {
                var frame = (FlyoutFrame)d;
                frame._footHolder.Child = (UIElement)e.NewValue;
                frame._footBand.Visibility = e.NewValue == null ? Visibility.Collapsed : Visibility.Visible;
            }));

        /// <summary>The icon's drawing on a 24 grid (the same path data the rail button uses).</summary>
        public string IconData { get => (string)GetValue(IconDataProperty); set => SetValue(IconDataProperty, value); }
        public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
        /// <summary>What sits at the right end of the title strip: a switch, a close cross, or nothing.</summary>
        public UIElement TitleEnd { get => (UIElement)GetValue(TitleEndProperty); set => SetValue(TitleEndProperty, value); }
        public UIElement Body { get => (UIElement)GetValue(BodyProperty); set => SetValue(BodyProperty, value); }
        /// <summary>Buttons, laid out by the flyout (a WrapPanel of <c>FlyoutButton</c>s), or nothing.</summary>
        public UIElement Foot { get => (UIElement)GetValue(FootProperty); set => SetValue(FootProperty, value); }

        private readonly Path _icon = new Path { StrokeThickness = 1.6, StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, Width = 24, Height = 24, Stretch = Stretch.None };
        private readonly TextBlock _title = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
        private readonly ContentPresenter _end = new ContentPresenter { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) };
        private readonly ScrollViewer _scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        private readonly Border _footHolder = new Border { Padding = new Thickness(14, 8, 8, 2) };
        private readonly StackPanel _footBand = new StackPanel { Visibility = Visibility.Collapsed };

        public FlyoutFrame()
        {
            MaxHeight = SystemParameters.PrimaryScreenHeight * 0.7;
            SetResourceReference(BackgroundProperty, "RodaBarPanel");

            _icon.SetResourceReference(Shape.StrokeProperty, "RodaBarText");
            _title.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");
            _title.SetResourceReference(TextBlock.FontFamilyProperty, "GlobalFontFamily");
            _title.FontSize = 15;
            _title.FontWeight = FontWeights.SemiBold;

            var strip = new Grid { Height = 38 };
            strip.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            strip.ColumnDefinitions.Add(new ColumnDefinition());
            strip.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var icon = new Viewbox { Width = 18, Height = 18, Child = _icon, Margin = new Thickness(14, 0, 10, 0) };
            Grid.SetColumn(_title, 1);
            Grid.SetColumn(_end, 2);
            strip.Children.Add(icon);
            strip.Children.Add(_title);
            strip.Children.Add(_end);
            var title = new StackPanel();
            title.Children.Add(strip);
            title.Children.Add(Line());

            _footBand.SetResourceReference(Panel.BackgroundProperty, "RodaBarBack");
            _footBand.Children.Add(Line());
            _footBand.Children.Add(_footHolder);

            var dock = new DockPanel();
            DockPanel.SetDock(title, Dock.Top);
            DockPanel.SetDock(_footBand, Dock.Bottom);
            dock.Children.Add(title);
            dock.Children.Add(_footBand);
            dock.Children.Add(_scroll);
            Child = dock;

            // the theme's popup frame pads its content 3 DIP top and bottom; the title strip and the foot band go edge to edge
            Loaded += (s, e) =>
            {
                for (DependencyObject up = VisualTreeHelper.GetParent(this); up != null; up = VisualTreeHelper.GetParent(up))
                    if (up is DecoBorder box) { box.Padding = new Thickness(0); break; }
            };
        }

        private static Border Line()
        {
            var line = new Border { Height = 1 };
            line.SetResourceReference(BackgroundProperty, "RodaBarLine");
            return line;
        }
    }
}
