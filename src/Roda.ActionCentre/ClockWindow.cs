// Roda addition. Licensed under the Apache License 2.0, like the rest of this tree.
using Roda.Clock;
using Roda.Common;
using Roda.Common.Localization;
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Roda.ActionCentre
{
    /// <summary>
    /// The clock's window (3100, 14 Dec 2026, the owner: "a mockup of what is shown when unfolded. On the side of that, we
    /// want an easy to use picker to change the options"): the time on the bar and the block's clock as they look on the
    /// left, what each shows on the right. Every choice is saved and shows at once.
    /// </summary>
    internal sealed class ClockWindow : Window
    {
        private static ClockWindow _open;

        private readonly IActionCentreOptions _options;
        private readonly BigClockView _big;
        private readonly TextBlock _bar = new TextBlock { FontSize = RodaFonts.MediumSize, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(8, 0, 8, 6) };
        private readonly TextBlock _own = new TextBlock { FontSize = RodaFonts.SmallSize, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0), MaxWidth = 250 };
        private readonly TextBlock _hours24 = new TextBlock(), _hours12 = new TextBlock();
        private readonly List<Action> _marks = new List<Action>();

        /// <summary>Opens the window, or brings the open one forward; <paramref name="panel"/> has the block's icons and
        /// toggle style.</summary>
        public static void Open(ResourceDictionary panel, IActionCentreOptions options)
        {
            if (_open == null)
            {
                _open = new ClockWindow(panel, options);
                _open.Closed += (s, e) => _open = null;
                _open.Show();
            }
            _open.Activate();
        }

        internal ClockWindow(ResourceDictionary panel, IActionCentreOptions options)
        {
            _options = options;
            _big = new BigClockView(options);
            Resources.MergedDictionaries.Add(panel);
            Title = "Clock";
            SetResourceReference(StyleProperty, "RodaDialogWindow");
            SetResourceReference(FontFamilyProperty, "GlobalFontFamily");
            SizeToContent = SizeToContent.WidthAndHeight;
            ResizeMode = ResizeMode.CanMinimize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            KeyDown += (s, e) => { if (e.Key == Key.Escape) Close(); };
            Content = Build();
            Refresh();
            var tick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
            tick.Tick += (s, e) => Refresh();
            tick.Start();
            Closed += (s, e) => tick.Stop();
        }

        /// <summary>The window's content: the bar's and the block's own look, on the bar's ground.</summary>
        private FrameworkElement Build()
        {
            var columns = new Grid();
            columns.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            columns.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var left = new StackPanel { Width = 320 };   // the block's own width beside the rail
            left.Children.Add(_bar);
            left.Children.Add(Card());
            var looks = Choices(new object[] { "Face and time", "Face only", "Time only" }, double.NaN,
                () => (int)_big.Look, i => _options.BigClockLook = ((BigClockLook)i).ToString());
            looks.HorizontalAlignment = HorizontalAlignment.Center;
            looks.Margin = new Thickness(0, 8, 0, 0);
            left.Children.Add(looks);
            columns.Children.Add(left);

            var right = new DockPanel { Margin = new Thickness(14, 0, 0, 0) };
            Grid.SetColumn(right, 1);
            DockPanel.SetDock(_own, Dock.Bottom);
            right.Children.Add(_own);
            var rows = new UniformGrid { Columns = 1 };   // the rows share the preview's height, so no room is left over
            foreach (var (name, part) in new[] { ("Seconds", ClockPart.Seconds), ("Weekday", ClockPart.Weekday), ("Date", ClockPart.Date), ("Year", ClockPart.Year), ("Week number", ClockPart.WeekNumber) })
                rows.Children.Add(Row(name, Choices(new object[] { "Off", BlockName(), "Both" }, 48,
                    () => (int)ClockShows.PlaceOf(part, _options.ClockTimeFormat, _options.BlockClockFormat),
                    i => Choose(part, (ClockPlaces)i))));
            rows.Children.Add(Row("Time format", Choices(new object[] { _hours24, _hours12 }, 72,
                () => ClockShows.Bar(_options.ClockTimeFormat).Hours24 ? 0 : 1, i => SetHours24(i == 0))));
            right.Children.Add(rows);
            columns.Children.Add(right);

            var all = new StackPanel();
            all.Children.Add(columns);
            all.Children.Add(Rule(new Thickness(0, 12, 0, 0)));
            all.Children.Add(Rule(new Thickness(0, 2, 0, 10)));
            var actions = new UniformGrid { Rows = 1 };
            actions.Children.Add(Act("Convert dates...", () => _options.OpenConverter()));
            actions.Children.Add(Act("Synchronise time", () => ActionCentreHost.Instance?.SetTimeNowFromMenu()));
            actions.Children.Add(Act("All clock settings", () => _options.OpenClockSettings()));
            all.Children.Add(actions);

            var ground = new Border { Padding = new Thickness(12), Child = all };
            ground.SetResourceReference(Border.BackgroundProperty, "RodaBarBack");
            ground.SetResourceReference(TextElement.ForegroundProperty, "RodaBarText");
            return ground;
        }

        /// <summary>The block as it is unfolded in the clock view: the view signs, and the clock itself.</summary>
        private FrameworkElement Card()
        {
            var signs = new StackPanel { Orientation = Orientation.Horizontal, IsHitTestVisible = false };
            foreach (string icon in new[] { "IconClock", "IconCalendar", "IconList", "IconStopwatch" })
                signs.Children.Add(Sign(icon, chosen: icon == "IconClock"));
            var fold = Sign("IconFoldUp", chosen: false);
            fold.IsHitTestVisible = false;
            fold.Margin = new Thickness(4, 0, 0, 0);
            DockPanel.SetDock(fold, Dock.Right);
            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            head.Children.Add(fold);
            var frame = Framed(signs);
            DockPanel.SetDock(frame, Dock.Right);
            head.Children.Add(frame);
            head.Children.Add(new TextBlock { Text = StatusClock.HeadPage(StatusBlockView.Clock), FontSize = RodaFonts.LargeSize, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });

            var body = new Grid { Height = 196 };   // the panel's BlockBody: every view of the block has this height
            body.Children.Add(_big);
            var stack = new StackPanel();
            stack.Children.Add(head);
            stack.Children.Add(body);
            var card = new DecoBorder { Padding = new Thickness(12, 10, 12, 10), CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1), Child = stack };
            card.SetResourceReference(Border.BackgroundProperty, "RodaBarRise");
            card.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            return card;
        }

        private Button Sign(string icon, bool chosen)
        {
            var path = new Path { Width = 16, Height = 16, Data = (Geometry)FindResource(icon), Style = (Style)FindResource("IconPath") };
            var sign = new Button { Content = path, Width = 30, Height = 24, Padding = new Thickness(0), Focusable = false, Tag = chosen ? "sel" : null };
            sign.SetResourceReference(StyleProperty, "RodaSegment");
            return sign;
        }

        private static DecoBorder Framed(UIElement child)
        {
            var frame = new DecoBorder { CornerRadius = new CornerRadius(4), Padding = new Thickness(2), BorderThickness = new Thickness(1), VerticalAlignment = VerticalAlignment.Center, Child = child };
            frame.SetResourceReference(Border.BackgroundProperty, "RodaBarBack");
            frame.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            return frame;
        }

        /// <summary>A row of choices in the block's own toggle look; the one in use is marked.</summary>
        private FrameworkElement Choices(object[] names, double width, Func<int> chosen, Action<int> choose)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            for (int i = 0; i < names.Length; i++)
            {
                int index = i;
                var button = new Button { Content = names[i] };
                button.SetResourceReference(StyleProperty, "RodaSegment");
                button.Width = width;
                button.Padding = double.IsNaN(width) ? new Thickness(10, 0, 10, 0) : new Thickness(0, 3, 0, 3);
                if (double.IsNaN(width) && names[i] is string s) button.Content = new TextBlock { Text = s, Margin = new Thickness(10, 0, 10, 0) };
                button.Click += (o, e) => { choose(index); Refresh(); };
                _marks.Add(() =>
                {
                    bool on = chosen() == index;
                    button.Tag = on ? "sel" : null;
                    System.Windows.Automation.AutomationProperties.SetItemStatus(button, on ? Roda.Common.Localization.AutoTranslate.Text("Selected") : "");
                });
                row.Children.Add(button);
            }
            return Framed(row);
        }

        /// <summary>The clock's block: "Block" alone is already the verb in texts.json (blocking a site).</summary>
        private static TextBlock BlockName()
        {
            var name = new TextBlock { Text = AutoTranslate.Exact("Block (clock)") ?? "Block" };
            AutoTranslate.SetKeep(name, true);
            return name;
        }

        private static FrameworkElement Row(string name, FrameworkElement choices)
        {
            var row = new DockPanel { VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(choices, Dock.Right);
            row.Children.Add(choices);
            row.Children.Add(new TextBlock { Text = name, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) });
            return row;
        }

        private static FrameworkElement Rule(Thickness margin)
        {
            var rule = new Border { Height = 1, Margin = margin };
            rule.SetResourceReference(Border.BackgroundProperty, "RodaBarLine");
            return rule;
        }

        private static Button Act(string name, Action click)
        {
            var button = new Button { Content = name, Margin = new Thickness(3, 0, 3, 0), Padding = new Thickness(8, 4, 8, 4) };
            button.Click += (s, e) => click();
            return button;
        }

        private void Choose(ClockPart part, ClockPlaces where)
        {
            var (bar, block) = ClockShows.Choose(part, where, _options.ClockTimeFormat, _options.BlockClockFormat);
            _options.ClockTimeFormat = bar;
            _options.BlockClockFormat = block;
        }

        private void SetHours24(bool hours24)
        {
            ClockFormatOptions bar = ClockShows.Bar(_options.ClockTimeFormat);
            bar.Hours24 = hours24;
            _options.ClockTimeFormat = bar.Compose();
        }

        private void Refresh()
        {
            DateTime now = DateTime.Now;
            string format = _options.ClockTimeFormat;
            _bar.Text = StatusClock.FoldedLine(now, format, StatusClock.Culture);
            _big.Update(now);
            _hours24.Text = StatusClock.Digits(now);
            _hours12.Text = StatusClock.Digits(now, false) + " " + StatusClock.HalfDay(now);
            bool own = ClockFormatOptions.TryParse(format) == null;
            _own.Text = own ? $"The bar has a format of your own: {format}. A choice that changes the bar replaces it." : "";
            _own.Visibility = own ? Visibility.Visible : Visibility.Collapsed;
            foreach (Action mark in _marks) mark();
        }
    }
}
