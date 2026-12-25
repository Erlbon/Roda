// Roda addition (16 Dec 2026, 3150A-3155A). Licensed under the Apache License 2.0, like the rest of this tree.
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;

namespace Roda.Common
{
    /// <summary>
    /// The inside of every flyout (3150A to 3155A): a <see cref="FlyoutTitleStrip"/>, the body, which is the only part that
    /// scrolls, and an optional foot band for buttons. The box round it (cut feet, double line, shadow) is the one the
    /// theme's menu popup already draws, so it is not drawn twice; a flyout in a window of its own puts this in a DecoBorder
    /// with the same look. As tall as the content, up to 70 % of the screen's height (3154A). The width is the popup's:
    /// <see cref="PanelColumn.WidthDip"/>.
    /// </summary>
    [ContentProperty(nameof(Body))]
    public class FlyoutFrame : Border
    {
        public static readonly DependencyProperty IconDataProperty = DependencyProperty.Register(nameof(IconData), typeof(string), typeof(FlyoutFrame),
            new PropertyMetadata(null, (d, e) => ((FlyoutFrame)d)._strip.IconData = (string)e.NewValue));
        public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(nameof(Title), typeof(string), typeof(FlyoutFrame),
            new PropertyMetadata(null, (d, e) => ((FlyoutFrame)d)._strip.Title = (string)e.NewValue));
        public static readonly DependencyProperty TitleEndProperty = DependencyProperty.Register(nameof(TitleEnd), typeof(UIElement), typeof(FlyoutFrame),
            new PropertyMetadata(null, (d, e) => ((FlyoutFrame)d)._strip.End = e.NewValue));
        public static readonly DependencyProperty ShowCloseProperty = DependencyProperty.Register(nameof(ShowClose), typeof(bool), typeof(FlyoutFrame),
            new PropertyMetadata(false, (d, e) => ((FlyoutFrame)d)._strip.ShowClose = (bool)e.NewValue));
        public static readonly DependencyProperty BodyProperty = DependencyProperty.Register(nameof(Body), typeof(UIElement), typeof(FlyoutFrame),
            new PropertyMetadata(null, (d, e) => ((FlyoutFrame)d).PlaceBody()));
        public static readonly DependencyProperty ScrollBodyProperty = DependencyProperty.Register(nameof(ScrollBody), typeof(bool), typeof(FlyoutFrame),
            new PropertyMetadata(true, (d, e) => ((FlyoutFrame)d).PlaceBody()));
        public static readonly DependencyProperty FootProperty = DependencyProperty.Register(nameof(Foot), typeof(UIElement), typeof(FlyoutFrame),
            new PropertyMetadata(null, (d, e) =>
            {
                var frame = (FlyoutFrame)d;
                frame._footHolder.Child = (UIElement)e.NewValue;
                // the band shows while the foot does: a foot that collapses itself (a note that appears only sometimes) takes its band with it
                if (e.NewValue == null) frame._footBand.Visibility = Visibility.Collapsed;
                else frame._footBand.SetBinding(VisibilityProperty, new System.Windows.Data.Binding(nameof(Visibility)) { Source = e.NewValue });
            }));

        public static readonly DependencyProperty CreditProperty = DependencyProperty.Register(nameof(Credit), typeof(UIElement), typeof(FlyoutFrame),
            new PropertyMetadata(null, (d, e) =>
            {
                var frame = (FlyoutFrame)d;
                frame._creditHolder.Child = (UIElement)e.NewValue;
                frame._creditBand.Visibility = e.NewValue == null ? Visibility.Collapsed : Visibility.Visible;
            }));

        public string IconData { get => (string)GetValue(IconDataProperty); set => SetValue(IconDataProperty, value); }
        public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
        /// <summary>What sits at the right end of the title strip: a switch, or nothing.</summary>
        public UIElement TitleEnd { get => (UIElement)GetValue(TitleEndProperty); set => SetValue(TitleEndProperty, value); }
        /// <summary>A close cross at the right end of the title strip, for a flyout with no switch there.</summary>
        public bool ShowClose { get => (bool)GetValue(ShowCloseProperty); set => SetValue(ShowCloseProperty, value); }
        public UIElement Body { get => (UIElement)GetValue(BodyProperty); set => SetValue(BodyProperty, value); }
        /// <summary>True (the default): the frame scrolls the body. False, for a body that is a list with its own scroll
        /// bar and virtualised rows: it gets the room left under the title and above the foot, and scrolls itself.</summary>
        public bool ScrollBody { get => (bool)GetValue(ScrollBodyProperty); set => SetValue(ScrollBodyProperty, value); }
        /// <summary>Buttons, laid out by the flyout (a WrapPanel of <c>FlyoutButton</c>s), or nothing.</summary>
        public UIElement Foot { get => (UIElement)GetValue(FootProperty); set => SetValue(FootProperty, value); }

        private readonly FlyoutTitleStrip _strip = new FlyoutTitleStrip();
        /// <summary>A <see cref="CreditLine"/> for code the flyout's feature took from another project, or nothing. It sits under the foot.</summary>
        public UIElement Credit { get => (UIElement)GetValue(CreditProperty); set => SetValue(CreditProperty, value); }

        private readonly ScrollViewer _scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
        private readonly Border _bodyHost = new Border();
        private readonly Border _footHolder = new Border { Padding = new Thickness(14, 8, 8, 2) };
        private readonly StackPanel _footBand = new StackPanel { Visibility = Visibility.Collapsed };
        private readonly Border _creditHolder = new Border { Padding = new Thickness(14, 5, 8, 6) };
        private readonly StackPanel _creditBand = new StackPanel { Visibility = Visibility.Collapsed };

        public FlyoutFrame()
        {
            Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new System.Uri("pack://application:,,,/Roda.Common;component/Flyout.xaml") });
            MaxHeight = SystemParameters.PrimaryScreenHeight * 0.7;
            UseLayoutRounding = true;   // without it a body that fits by a hair (124.25 of 124.14) shows a scroll bar
            SetResourceReference(BackgroundProperty, "RodaBarPanel");

            _footBand.SetResourceReference(Panel.BackgroundProperty, "RodaBarBack");
            var footLine = new Border { Height = 1 };
            footLine.SetResourceReference(BackgroundProperty, "RodaBarLine");
            _footBand.Children.Add(footLine);
            _footBand.Children.Add(_footHolder);

            _creditBand.SetResourceReference(Panel.BackgroundProperty, "RodaBarBack");
            var creditLine = new Border { Height = 1 };
            creditLine.SetResourceReference(BackgroundProperty, "RodaBarLine");
            _creditBand.Children.Add(creditLine);
            _creditBand.Children.Add(_creditHolder);

            var dock = new DockPanel();
            DockPanel.SetDock(_strip, Dock.Top);
            DockPanel.SetDock(_footBand, Dock.Bottom);
            DockPanel.SetDock(_creditBand, Dock.Bottom);
            dock.Children.Add(_strip);
            dock.Children.Add(_creditBand);   // first at the bottom: the credit is the lowest band
            dock.Children.Add(_footBand);
            dock.Children.Add(_bodyHost);
            Child = dock;

            // the theme's popup frame pads its content 3 DIP top and bottom; the title strip and the foot band go edge to edge
            Loaded += (s, e) =>
            {
                for (DependencyObject up = VisualTreeHelper.GetParent(this); up != null; up = VisualTreeHelper.GetParent(up))
                    if (up is DecoBorder box) { box.Padding = new Thickness(0); break; }
            };
            // the menu round a flyout closes on any click that nothing in it has taken: on a name, beside a slider, on an empty part
            MouseLeftButtonUp += (s, e) => e.Handled = true;
#if !RODAPE
            // in a menu, a WPF button hands the keyboard to the window after a click (after a key: IconFrame.InstallKeys): back into the menu, to the item round the flyout
            LostMouseCapture += (s, e) =>
            {
                if (e.OriginalSource is not ButtonBase || Keyboard.FocusedElement is not Visual window || VisualTreeHelper.GetParent(window) != null) return;
                DependencyObject up = this;
                while (up != null && up is not MenuItem) up = VisualTreeHelper.GetParent(up);
                (up as MenuItem)?.Focus();
            };
#endif
        }

        /// <summary>A button that acts when the mouse is released. A pressed button takes the mouse, and inside a menu's flyout that closes the flyout before the click
        /// completes, so the button never fires. The keyboard still presses it.</summary>
        public static void OnRelease(Button button, System.Action act)
        {
            button.PreviewMouseLeftButtonDown += (s, e) => e.Handled = true;
            button.PreviewMouseLeftButtonUp += (s, e) => { e.Handled = true; act(); };
            button.Click += (s, e) => act();
        }

        /// <summary>The flyout that a menu's line or a pop-up's box holds, by itself or in a control of its own.</summary>
        internal static FlyoutFrame In(object holder) => holder switch
        {
            FlyoutFrame flyout => flyout,
            HeaderedItemsControl line => In(line.Header),
            ContentControl control => In(control.Content),
            Decorator box => In(box.Child),
            _ => null
        };

        /// <summary>The keyboard to the body's first or last row; false where no row takes it.</summary>
        internal bool ToRows(bool last) => Body?.MoveFocus(new TraversalRequest(last ? FocusNavigationDirection.Last : FocusNavigationDirection.First)) == true;

        /// <summary>Up and Down in the title strip or the foot go to the rows; in the rows, the scroll area moves over them (3153A).</summary>
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (!e.Handled && e.Key is Key.Down or Key.Up) e.Handled = ToRows(last: e.Key == Key.Up);
        }

        private void PlaceBody()
        {
            _scroll.Content = null;
            _bodyHost.Child = null;
            if (ScrollBody) { _scroll.Content = Body; _bodyHost.Child = _scroll; }
            else _bodyHost.Child = Body;
        }
    }
}
