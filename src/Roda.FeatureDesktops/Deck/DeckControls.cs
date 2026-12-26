// Roda addition (26 Dec 2026, 4346A-4348B). Licensed under the Apache License 2.0. The drawn parts of the Media room's
// deck: walnut side cheeks, brushed aluminum faceplate and keys, machined knobs, backlit blue VU meters, cassette and
// CD bays, and the illuminated receiver dial. Roda's own drawing, in the colours of a 1970s silver-face receiver,
// whatever the theme.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Roda.Common;
using Roda.Common.Localization;

namespace Roda.FeatureDesktops.Deck
{
    internal static class DeckPaint
    {
        public static SolidColorBrush Solid(string colour)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(colour));
            brush.Freeze();
            return brush;
        }

        public static LinearGradientBrush Gradient(double angle, params (string Colour, double At)[] stops)
        {
            var brush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = angle == 0 ? new Point(1, 0) : new Point(0, 1),
            };
            foreach (var (colour, at) in stops)
                brush.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(colour), at));
            brush.Freeze();
            return brush;
        }

        public static LinearGradientBrush DiagGradient(Point start, Point end, params (string Colour, double At)[] stops)
        {
            var brush = new LinearGradientBrush { StartPoint = start, EndPoint = end };
            foreach (var (colour, at) in stops)
                brush.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(colour), at));
            brush.Freeze();
            return brush;
        }

        public static Pen Pen(string colour, double thickness)
        {
            var pen = new Pen(Solid(colour), thickness);
            pen.Freeze();
            return pen;
        }

        private static DrawingBrush MakeBrushedGrain()
        {
            var group = new DrawingGroup();
            var light = Solid("#12FFFFFF");
            var dark = Solid("#0E000000");
            var faint = Solid("#08FFFFFF");
            double[] ly = { 0.5, 3.5, 7.5, 11.5, 14.5 };
            double[] dy = { 2.0, 5.5, 9.0, 13.0 };
            foreach (double y in ly) group.Children.Add(new GeometryDrawing(light, null, new RectangleGeometry(new Rect(0, y, 160, 0.7))));
            foreach (double y in dy) group.Children.Add(new GeometryDrawing(dark, null, new RectangleGeometry(new Rect(0, y, 160, 0.6))));
            group.Children.Add(new GeometryDrawing(faint, null, new RectangleGeometry(new Rect(0, 6.2, 90, 0.5))));
            group.Children.Add(new GeometryDrawing(faint, null, new RectangleGeometry(new Rect(70, 10.2, 90, 0.5))));
            var brush = new DrawingBrush(group)
            {
                TileMode = TileMode.Tile,
                Viewport = new Rect(0, 0, 160, 16),
                ViewportUnits = BrushMappingMode.Absolute,
            };
            brush.Freeze();
            return brush;
        }

        public static readonly Brush SilverTop = Gradient(90, ("#EAE8E2", 0), ("#DFDDD6", 0.55), ("#D3D1CA", 1));
        public static readonly Brush SilverLower = Gradient(90, ("#E5E3DC", 0), ("#D6D4CC", 0.45), ("#C9C7BF", 0.88), ("#B6B4AC", 1));
        public static readonly Brush BrushedGrain = MakeBrushedGrain();
        public static readonly Brush WoodTopLip = Gradient(90, ("#6D3E1F", 0), ("#4D2A13", 0.65), ("#2D1608", 1));
        public static readonly Brush GlassBack = Gradient(90, ("#070A0D", 0), ("#0C1318", 0.52), ("#080B0E", 1));
        public static readonly Brush GlassSheen = Gradient(90, ("#16FFFFFF", 0), ("#06FFFFFF", 0.55), ("#00FFFFFF", 1));
        public static readonly Brush GlassChrome = Gradient(90, ("#F3F2EC", 0), ("#CBC9C2", 0.5), ("#A4A29B", 1));
        public static readonly Brush GlassBezel = Solid("#14171A");
        public static readonly Brush ChassisBottom = Solid("#3B3A36");
        public static readonly Brush Blue = Solid("#98F0FF");
        public static readonly Brush BlueSoft = Solid("#64CBE8");
        public static readonly Brush BlueScale = Solid("#49D7FA");
        public static readonly Brush BlueDim = Solid("#3F7C94");
        public static readonly Brush Pointer = Solid("#FF9430");
        public static readonly Brush PointerCore = Solid("#FFE6AE");
        public static readonly Brush Ink = Solid("#1E1D1A");
        public static readonly Brush InkMuted = Solid("#4D4B45");
        public static readonly Brush Paper = Gradient(90, ("#EFE7CF", 0), ("#E4D9BC", 0.65), ("#D8CAAA", 1));
        public static readonly Brush PaperInk = Solid("#183278");
        public static readonly Brush WellDark = Solid("#141619");
        public static readonly Brush WellHighlight = Solid("#EAE8E2");

        public static readonly Typeface Face = new Typeface(RodaFonts.Small, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        public static readonly Typeface FaceBold = new Typeface(RodaFonts.Small, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
        public static readonly Typeface Mono = new Typeface(RodaFonts.Mono, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        public static readonly Typeface MonoBold = new Typeface(RodaFonts.Mono, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

        public static void Text(DrawingContext dc, Visual on, string text, double size, Brush brush, Point at, double maxWidth,
            TextAlignment align = TextAlignment.Left, bool bold = false, bool mono = false)
        {
            if (string.IsNullOrEmpty(text) || maxWidth <= 0) return;
            Typeface face = mono ? (bold ? MonoBold : Mono) : (bold ? FaceBold : Face);
            var t = new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, face, size, brush, VisualTreeHelper.GetDpi(on).PixelsPerDip)
            {
                MaxTextWidth = maxWidth,
                MaxLineCount = 1,
                Trimming = TextTrimming.CharacterEllipsis,
                TextAlignment = align,
            };
            dc.DrawText(t, align == TextAlignment.Center ? new Point(at.X - maxWidth / 2, at.Y)
                : align == TextAlignment.Right ? new Point(at.X - maxWidth, at.Y) : at);
        }

        /// <summary>A downward arrow pointing onto a base shelf: unmistakably "fold down / stow away", never a drop-down.</summary>
        public static Geometry FoldIcon()
        {
            var g = new StreamGeometry();
            using (StreamGeometryContext ctx = g.Open())
            {
                ctx.BeginFigure(new Point(6, 1.5), false, false);
                ctx.LineTo(new Point(6, 7.6), true, false);
                ctx.BeginFigure(new Point(2.8, 4.8), false, false);
                ctx.LineTo(new Point(6, 8.0), true, false);
                ctx.LineTo(new Point(9.2, 4.8), true, false);
                ctx.BeginFigure(new Point(1.5, 10.6), false, false);
                ctx.LineTo(new Point(10.5, 10.6), true, false);
            }
            g.Freeze();
            return g;
        }
    }

    /// <summary>Custom WPF styles for every interactive button and band switch on the receiver, with zero stock Windows chrome.</summary>
    internal static class DeckStyles
    {
        public static readonly Style TransportKey = BuildTransportKey();
        public static readonly Style ListKey = BuildListKey();
        public static readonly Style FoldKey = BuildFoldKey();
        public static readonly Style BandSwitch = BuildBandSwitch();
        public static readonly Style SlotButton = BuildSlotButton();
        public static readonly Style GlassAction = BuildGlassAction();

        private static Style BuildTransportKey()
        {
            var style = new Style(typeof(Button));
            style.Setters.Add(new Setter(Control.CursorProperty, Cursors.Hand));
            style.Setters.Add(new Setter(Control.SnapsToDevicePixelsProperty, true));

            var template = new ControlTemplate(typeof(Button));
            var outer = new FrameworkElementFactory(typeof(Border)) { Name = "outer" };
            outer.SetValue(Border.CornerRadiusProperty, new CornerRadius(2));
            outer.SetValue(Border.BorderThicknessProperty, new Thickness(1, 1, 1, 2));
            outer.SetValue(Border.BorderBrushProperty, DeckPaint.Gradient(90, ("#FFFFFF", 0), ("#86847D", 0.5), ("#484641", 1)));
            outer.SetValue(Border.BackgroundProperty, DeckPaint.Gradient(90, ("#F5F4EE", 0), ("#E2E0D9", 0.22), ("#CFCBC3", 0.80), ("#B2B0A8", 1)));

            var inner = new FrameworkElementFactory(typeof(Border)) { Name = "inner" };
            inner.SetValue(Border.CornerRadiusProperty, new CornerRadius(1));
            inner.SetValue(Border.BorderThicknessProperty, new Thickness(0, 1, 0, 0));
            inner.SetValue(Border.BorderBrushProperty, DeckPaint.Solid("#88FFFFFF"));

            var presenter = new FrameworkElementFactory(typeof(ContentPresenter)) { Name = "content" };
            presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            presenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            inner.AppendChild(presenter);
            outer.AppendChild(inner);
            template.VisualTree = outer;

            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BackgroundProperty, DeckPaint.Gradient(90, ("#FCFBF7", 0), ("#EBE9E2", 0.28), ("#D8D6CE", 0.82), ("#BFBDB5", 1)), "outer"));
            template.Triggers.Add(hover);

            var pressed = new Trigger { Property = ButtonBase.IsPressedProperty, Value = true };
            pressed.Setters.Add(new Setter(Border.BackgroundProperty, DeckPaint.Gradient(90, ("#B2B0A8", 0), ("#C4C2BA", 0.35), ("#CFCBC3", 1)), "outer"));
            pressed.Setters.Add(new Setter(Border.BorderThicknessProperty, new Thickness(1, 2, 1, 1), "outer"));
            pressed.Setters.Add(new Setter(Border.BorderBrushProperty, DeckPaint.Solid("#44423D"), "outer"));
            pressed.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(0, 1, 0, 0), "content"));
            template.Triggers.Add(pressed);

            style.Setters.Add(new Setter(Control.TemplateProperty, template));
            return style;
        }

        private static Style BuildListKey()
        {
            var style = new Style(typeof(Button));
            style.Setters.Add(new Setter(Control.CursorProperty, Cursors.Hand));
            style.Setters.Add(new Setter(Control.ForegroundProperty, DeckPaint.Solid("#EAE8E1")));
            style.Setters.Add(new Setter(Control.FontFamilyProperty, RodaFonts.Small));
            style.Setters.Add(new Setter(Control.FontSizeProperty, RodaFonts.SmallSize));
            style.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.SemiBold));
            style.Setters.Add(new Setter(Control.SnapsToDevicePixelsProperty, true));

            var template = new ControlTemplate(typeof(Button));
            var well = new FrameworkElementFactory(typeof(Border));
            well.SetValue(Border.BackgroundProperty, DeckPaint.WellDark);
            well.SetValue(Border.CornerRadiusProperty, new CornerRadius(3));
            well.SetValue(Border.PaddingProperty, new Thickness(2));
            well.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            well.SetValue(Border.BorderBrushProperty, DeckPaint.Gradient(90, ("#7C7A74", 0), ("#EFECE5", 1)));

            var cap = new FrameworkElementFactory(typeof(Border)) { Name = "cap" };
            cap.SetValue(Border.CornerRadiusProperty, new CornerRadius(2));
            cap.SetValue(Border.BorderThicknessProperty, new Thickness(1, 1, 1, 2));
            cap.SetValue(Border.BorderBrushProperty, DeckPaint.Gradient(90, ("#5A5F66", 0), ("#191C1F", 1)));
            cap.SetValue(Border.BackgroundProperty, DeckPaint.Gradient(90, ("#3E4247", 0), ("#2A2D31", 0.55), ("#1E2024", 1)));

            var presenter = new FrameworkElementFactory(typeof(ContentPresenter)) { Name = "content" };
            presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            presenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            cap.AppendChild(presenter);
            well.AppendChild(cap);
            template.VisualTree = well;

            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BackgroundProperty, DeckPaint.Gradient(90, ("#4B5056", 0), ("#35393E", 0.55), ("#26292E", 1)), "cap"));
            hover.Setters.Add(new Setter(Border.BorderBrushProperty, DeckPaint.Solid("#7E868F"), "cap"));
            template.Triggers.Add(hover);

            var pressed = new Trigger { Property = ButtonBase.IsPressedProperty, Value = true };
            pressed.Setters.Add(new Setter(Border.BackgroundProperty, DeckPaint.Gradient(90, ("#1F2226", 0), ("#2A2E33", 1)), "cap"));
            pressed.Setters.Add(new Setter(Border.BorderThicknessProperty, new Thickness(1, 2, 1, 1), "cap"));
            pressed.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(0, 1, 0, 0), "content"));
            template.Triggers.Add(pressed);

            style.Setters.Add(new Setter(Control.TemplateProperty, template));
            return style;
        }

        private static Style BuildFoldKey()
        {
            var style = new Style(typeof(Button));
            style.Setters.Add(new Setter(Control.CursorProperty, Cursors.Hand));
            style.Setters.Add(new Setter(Control.ForegroundProperty, DeckPaint.Ink));
            style.Setters.Add(new Setter(Control.FontFamilyProperty, RodaFonts.Small));
            style.Setters.Add(new Setter(Control.FontSizeProperty, RodaFonts.SmallSize));
            style.Setters.Add(new Setter(Control.SnapsToDevicePixelsProperty, true));

            var template = new ControlTemplate(typeof(Button));
            var outer = new FrameworkElementFactory(typeof(Border)) { Name = "outer" };
            outer.SetValue(Border.CornerRadiusProperty, new CornerRadius(2.5));
            outer.SetValue(Border.PaddingProperty, new Thickness(8, 0, 8, 0));
            outer.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            outer.SetValue(Border.BorderBrushProperty, DeckPaint.Gradient(90, ("#9A9890", 0), ("#7C7A73", 1)));
            outer.SetValue(Border.BackgroundProperty, DeckPaint.Gradient(90, ("#E8E6DF", 0), ("#D3D1C9", 0.65), ("#C2C0B8", 1)));

            var presenter = new FrameworkElementFactory(typeof(ContentPresenter)) { Name = "content" };
            presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            presenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            outer.AppendChild(presenter);
            template.VisualTree = outer;

            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BackgroundProperty, DeckPaint.Gradient(90, ("#F5F4EE", 0), ("#E2E0D9", 0.7), ("#D2D0C8", 1)), "outer"));
            hover.Setters.Add(new Setter(Border.BorderBrushProperty, DeckPaint.Solid("#5E5C56"), "outer"));
            template.Triggers.Add(hover);

            var pressed = new Trigger { Property = ButtonBase.IsPressedProperty, Value = true };
            pressed.Setters.Add(new Setter(Border.BackgroundProperty, DeckPaint.Gradient(90, ("#B7B5AD", 0), ("#C8C6BE", 1)), "outer"));
            pressed.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(0, 1, 0, 0), "content"));
            template.Triggers.Add(pressed);

            style.Setters.Add(new Setter(Control.TemplateProperty, template));
            return style;
        }

        private static Style BuildBandSwitch()
        {
            var style = new Style(typeof(RadioButton));
            style.Setters.Add(new Setter(Control.CursorProperty, Cursors.Hand));
            style.Setters.Add(new Setter(Control.ForegroundProperty, DeckPaint.Solid("#7B8E9B")));
            style.Setters.Add(new Setter(Control.FontFamilyProperty, RodaFonts.Small));
            style.Setters.Add(new Setter(Control.FontSizeProperty, RodaFonts.SmallSize));
            style.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.SemiBold));
            style.Setters.Add(new Setter(Control.SnapsToDevicePixelsProperty, true));

            var template = new ControlTemplate(typeof(RadioButton));
            var outer = new FrameworkElementFactory(typeof(Border)) { Name = "outer" };
            outer.SetValue(Border.CornerRadiusProperty, new CornerRadius(2));
            outer.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            outer.SetValue(Border.BorderBrushProperty, DeckPaint.Solid("#2C343B"));
            outer.SetValue(Border.BackgroundProperty, DeckPaint.Gradient(90, ("#1D2227", 0), ("#13171B", 0.65), ("#0E1114", 1)));
            outer.SetValue(Border.PaddingProperty, new Thickness(6, 0, 6, 0));

            var row = new FrameworkElementFactory(typeof(DockPanel));
            var ledHalo = new FrameworkElementFactory(typeof(Border)) { Name = "ledHalo" };
            ledHalo.SetValue(DockPanel.DockProperty, Dock.Left);
            ledHalo.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            ledHalo.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 6, 0));
            ledHalo.SetValue(Border.CornerRadiusProperty, new CornerRadius(2.5));
            ledHalo.SetValue(Border.PaddingProperty, new Thickness(1));
            ledHalo.SetValue(Border.BackgroundProperty, Brushes.Transparent);

            var led = new FrameworkElementFactory(typeof(Border)) { Name = "led" };
            led.SetValue(FrameworkElement.WidthProperty, 9.0);
            led.SetValue(FrameworkElement.HeightProperty, 4.5);
            led.SetValue(Border.CornerRadiusProperty, new CornerRadius(1.5));
            led.SetValue(Border.BackgroundProperty, DeckPaint.Solid("#252D33"));
            ledHalo.AppendChild(led);
            row.AppendChild(ledHalo);

            var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            row.AppendChild(presenter);

            outer.AppendChild(row);
            template.VisualTree = outer;

            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BorderBrushProperty, DeckPaint.Solid("#4C5E6B"), "outer"));
            hover.Setters.Add(new Setter(Control.ForegroundProperty, DeckPaint.Solid("#B2D6E6")));
            template.Triggers.Add(hover);

            var active = new Trigger { Property = ToggleButton.IsCheckedProperty, Value = true };
            active.Setters.Add(new Setter(Border.BorderBrushProperty, DeckPaint.Solid("#3FA4C4"), "outer"));
            active.Setters.Add(new Setter(Border.BackgroundProperty, DeckPaint.Gradient(90, ("#172A33", 0), ("#0E1D24", 1)), "outer"));
            active.Setters.Add(new Setter(Border.BackgroundProperty, DeckPaint.Solid("#444EE882"), "ledHalo"));
            active.Setters.Add(new Setter(Border.BackgroundProperty, DeckPaint.Solid("#58F28D"), "led"));
            active.Setters.Add(new Setter(Control.ForegroundProperty, DeckPaint.Solid("#B8F4FF")));
            template.Triggers.Add(active);

            style.Setters.Add(new Setter(Control.TemplateProperty, template));
            return style;
        }

        private static Style BuildSlotButton()
        {
            var style = new Style(typeof(Button));
            style.Setters.Add(new Setter(Control.CursorProperty, Cursors.Hand));
            style.Setters.Add(new Setter(Control.SnapsToDevicePixelsProperty, true));

            var template = new ControlTemplate(typeof(Button));
            var frame = new FrameworkElementFactory(typeof(Border)) { Name = "frame" };
            frame.SetValue(Border.CornerRadiusProperty, new CornerRadius(3));
            frame.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            frame.SetValue(Border.BorderBrushProperty, DeckPaint.Gradient(90, ("#7E7C76", 0), ("#F2F0EA", 1)));
            frame.SetValue(Border.BackgroundProperty, DeckPaint.WellDark);
            frame.SetValue(Border.PaddingProperty, new Thickness(1));

            var presenter = new FrameworkElementFactory(typeof(ContentPresenter)) { Name = "content" };
            frame.AppendChild(presenter);
            template.VisualTree = frame;

            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BorderBrushProperty, DeckPaint.Solid("#4EA8C6"), "frame"));
            template.Triggers.Add(hover);

            var pressed = new Trigger { Property = ButtonBase.IsPressedProperty, Value = true };
            pressed.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(0, 1, 0, -1), "content"));
            template.Triggers.Add(pressed);

            style.Setters.Add(new Setter(Control.TemplateProperty, template));
            return style;
        }

        private static Style BuildGlassAction()
        {
            var style = new Style(typeof(Button));
            style.Setters.Add(new Setter(Control.CursorProperty, Cursors.Hand));
            style.Setters.Add(new Setter(Control.ForegroundProperty, DeckPaint.Blue));
            style.Setters.Add(new Setter(Control.FontFamilyProperty, RodaFonts.Small));
            style.Setters.Add(new Setter(Control.FontSizeProperty, RodaFonts.SmallSize));

            var template = new ControlTemplate(typeof(Button));
            var outer = new FrameworkElementFactory(typeof(Border)) { Name = "outer" };
            outer.SetValue(Border.CornerRadiusProperty, new CornerRadius(2));
            outer.SetValue(Border.PaddingProperty, new Thickness(8, 1, 8, 1));
            outer.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            outer.SetValue(Border.BorderBrushProperty, DeckPaint.Solid("#3FA4C4"));
            outer.SetValue(Border.BackgroundProperty, DeckPaint.Solid("#122630"));

            var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            outer.AppendChild(presenter);
            template.VisualTree = outer;

            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BackgroundProperty, DeckPaint.Solid("#1B3B4A"), "outer"));
            template.Triggers.Add(hover);

            style.Setters.Add(new Setter(Control.TemplateProperty, template));
            return style;
        }
    }

    /// <summary>Solid walnut wood side cheek framing the brushed-aluminum receiver faceplate, like the 1970s cabinet.</summary>
    internal sealed class WoodCheek : FrameworkElement
    {
        private readonly bool _left;

        public WoodCheek(bool left)
        {
            _left = left;
            Width = 26;
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight;
            if (w <= 0 || h <= 0) return;

            var wood = _left
                ? DeckPaint.Gradient(0, ("#87542F", 0), ("#704120", 0.14), ("#5E3418", 0.52), ("#492610", 0.86), ("#2E1608", 1))
                : DeckPaint.Gradient(0, ("#2E1608", 0), ("#492610", 0.14), ("#5E3418", 0.48), ("#704120", 0.86), ("#87542F", 1));
            dc.DrawRectangle(wood, null, new Rect(0, 0, w, h));

            // organic vertical walnut grain streaks
            dc.PushClip(new RectangleGeometry(new Rect(0, 0, w, h)));
            var darkGrain = DeckPaint.Pen("#26120400", 1.2);
            var deepGrain = DeckPaint.Pen("#341B0A02", 0.9);
            var warmGrain = DeckPaint.Pen("#20B57A4A", 1.1);
            double[] xs = { 3.5, 6.8, 9.4, 12.2, 15.6, 18.4, 21.2, 23.4 };
            for (int i = 0; i < xs.Length; i++)
            {
                double x = _left ? xs[i] : w - xs[i];
                double sway = (i % 2 == 0 ? 1.4 : -1.2);
                var g = new StreamGeometry();
                using (StreamGeometryContext ctx = g.Open())
                {
                    ctx.BeginFigure(new Point(x, 0), false, false);
                    ctx.BezierTo(new Point(x + sway, h * 0.33), new Point(x - sway * 0.7, h * 0.67), new Point(x + sway * 0.4, h), true, false);
                }
                g.Freeze();
                dc.DrawGeometry(null, i % 3 == 0 ? warmGrain : i % 2 == 0 ? darkGrain : deepGrain, g);
            }
            // subtle vertical shading from top light
            dc.DrawRectangle(DeckPaint.Gradient(90, ("#18FFFFFF", 0), ("#00FFFFFF", 0.2), ("#00000000", 0.75), ("#26000000", 1)), null, new Rect(0, 0, w, h));
            // outer chamfer highlight and inner seam shadow
            double outerX = _left ? 0.5 : w - 0.5;
            double innerX = _left ? w - 0.5 : 0.5;
            dc.DrawLine(DeckPaint.Pen("#35D69E6B", 1), new Point(outerX, 0), new Point(outerX, h));
            dc.DrawLine(DeckPaint.Pen("#90120702", 1), new Point(innerX, 0), new Point(innerX, h));
            dc.Pop();
        }
    }

    /// <summary>A glowing backlit indicator lamp inside the blackout glass (STEREO in ruby-red, active band in emerald).</summary>
    internal sealed class IndicatorLamp : FrameworkElement
    {
        private string _text;
        private bool _lit;
        private readonly Color _onColor, _offColor;

        public IndicatorLamp(string text, string onHex, string offHex, double width)
        {
            _text = text;
            _onColor = (Color)ColorConverter.ConvertFromString(onHex);
            _offColor = (Color)ColorConverter.ConvertFromString(offHex);
            Width = width;
            Height = 16;
            VerticalAlignment = VerticalAlignment.Center;
        }

        public void Set(bool lit, string text = null)
        {
            bool changed = lit != _lit || (text != null && text != _text);
            _lit = lit;
            if (text != null) _text = text;
            if (changed) InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = Width, h = Height;
            if (_lit)
            {
                var glow = new RadialGradientBrush(Color.FromArgb(0x55, _onColor.R, _onColor.G, _onColor.B), Color.FromArgb(0, _onColor.R, _onColor.G, _onColor.B));
                dc.DrawRoundedRectangle(glow, null, new Rect(-2, -1, w + 4, h + 2), 6, 6);
            }
            var brush = new SolidColorBrush(_lit ? _onColor : _offColor);
            brush.Freeze();
            DeckPaint.Text(dc, this, _text, RodaFonts.SmallSize, brush, new Point(w / 2, 1), w, TextAlignment.Center, bold: true);
        }
    }

    /// <summary>A physical front-loading compact cassette bay: shows a cassette shell with paper label and tape reels when loaded,
    /// or a dark recessed cassette well with empty drive spindles when empty.</summary>
    internal sealed class CassetteSlotFace : FrameworkElement
    {
        private string _title = "TAPE";
        private bool _loaded;

        public CassetteSlotFace()
        {
            Width = 148;
            Height = 46;
        }

        public void SetState(string title, bool loaded)
        {
            if (title == _title && loaded == _loaded) return;
            _title = title;
            _loaded = loaded;
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = Width, h = Height;
            // recessed cassette bay interior
            dc.DrawRoundedRectangle(DeckPaint.Gradient(90, ("#0B0D0F", 0), ("#15181C", 0.35), ("#1A1D21", 1)), null, new Rect(0, 0, w, h), 2, 2);

            if (_loaded)
            {
                // compact cassette shell seated inside the bay
                var shell = new Rect(3, 3, w - 6, h - 6);
                dc.DrawRoundedRectangle(DeckPaint.Gradient(90, ("#32353A", 0), ("#25282C", 0.55), ("#1C1E22", 1)),
                    DeckPaint.Pen("#464A50", 0.8), shell, 2.5, 2.5);

                // cream/ivory cassette paper label with vintage stripe
                var label = new Rect(shell.Left + 4, shell.Top + 3, shell.Width - 8, 17);
                dc.DrawRoundedRectangle(DeckPaint.Paper, DeckPaint.Pen("#B9AD8E", 0.6), label, 1.2, 1.2);
                dc.DrawRectangle(DeckPaint.Solid("#C75A2A"), null, new Rect(label.Left + 1, label.Top + 1, label.Width - 2, 1.5));
                DeckPaint.Text(dc, this, _title, RodaFonts.SmallSize, DeckPaint.PaperInk, new Point(label.Left + 4, label.Top + 2.2), label.Width - 8, bold: true);

                // smoked acrylic tape window + two visible toothed reel hubs & coiled magnetic tape
                var win = new Rect(shell.Left + 18, label.Bottom + 2.5, shell.Width - 36, 13.5);
                dc.DrawRoundedRectangle(DeckPaint.Solid("#0D0F12"), DeckPaint.Pen("#3D4148", 0.7), win, 2, 2);
                dc.PushClip(new RectangleGeometry(win, 2, 2));
                double cy = win.Top + win.Height / 2;
                double leftX = win.Left + 17, rightX = win.Right - 17;
                // dark brown magnetic tape pack coiled around each reel
                dc.DrawEllipse(DeckPaint.Solid("#2C1E16"), null, new Point(leftX, cy), 11.5, 11.5);
                dc.DrawEllipse(DeckPaint.Solid("#2C1E16"), null, new Point(rightX, cy), 9.5, 9.5);
                DrawReelHub(dc, new Point(leftX, cy));
                DrawReelHub(dc, new Point(rightX, cy));
                // center tape window scale tick marks
                var scalePen = DeckPaint.Pen("#5A626B", 0.7);
                for (int i = -2; i <= 2; i++)
                {
                    double tx = win.Left + win.Width / 2 + i * 5;
                    dc.DrawLine(scalePen, new Point(tx, win.Top + 2.5), new Point(tx, win.Top + (i == 0 ? 6.5 : 4.5)));
                }
                // subtle window glass reflection
                dc.DrawRectangle(DeckPaint.Gradient(90, ("#18FFFFFF", 0), ("#00FFFFFF", 1)), null, new Rect(win.Left, win.Top, win.Width, win.Height * 0.45));
                dc.Pop();

                // tiny bottom head-bridge trapezoid hints on left/right of cassette bottom
                var screw = DeckPaint.Solid("#555A62");
                dc.DrawEllipse(screw, null, new Point(shell.Left + 5, shell.Bottom - 4), 1.1, 1.1);
                dc.DrawEllipse(screw, null, new Point(shell.Right - 5, shell.Bottom - 4), 1.1, 1.1);
            }
            else
            {
                // empty recessed cassette well with two drive spindles & side guide rails
                dc.DrawRectangle(DeckPaint.Solid("#202429"), null, new Rect(3, 6, 3, h - 12));
                dc.DrawRectangle(DeckPaint.Solid("#202429"), null, new Rect(w - 6, 6, 3, h - 12));
                double cy = h / 2 + 1;
                DrawEmptySpindle(dc, new Point(w * 0.30, cy));
                DrawEmptySpindle(dc, new Point(w * 0.70, cy));
                // recessed bay lip at bottom
                dc.DrawRectangle(DeckPaint.Solid("#090B0D"), null, new Rect(14, h - 5, w - 28, 3));
                DeckPaint.Text(dc, this, _title, RodaFonts.SmallSize, DeckPaint.Solid("#8D939B"), new Point(w / 2, h / 2 - 7), w - 16, TextAlignment.Center, bold: true);
            }

            // top recessed inner shadow
            dc.DrawRectangle(DeckPaint.Gradient(90, ("#55000000", 0), ("#00000000", 1)), null, new Rect(0, 0, w, 6));
        }

        private static void DrawReelHub(DrawingContext dc, Point c)
        {
            dc.DrawEllipse(DeckPaint.Solid("#DCDAD2"), DeckPaint.Pen("#7A7972", 0.7), c, 5.2, 5.2);
            dc.DrawEllipse(DeckPaint.Solid("#121417"), null, c, 2.7, 2.7);
            var tooth = DeckPaint.Pen("#DCDAD2", 0.9);
            for (int i = 0; i < 6; i++)
            {
                double a = i * Math.PI / 3;
                var v = new Vector(Math.Cos(a), Math.Sin(a));
                dc.DrawLine(tooth, c + v * 1.4, c + v * 3.0);
            }
        }

        private static void DrawEmptySpindle(DrawingContext dc, Point c)
        {
            dc.DrawEllipse(DeckPaint.Solid("#16191D"), DeckPaint.Pen("#2E333A", 1), c, 7.5, 7.5);
            dc.DrawEllipse(DeckPaint.Solid("#262B31"), null, c, 3.2, 3.2);
            dc.DrawEllipse(DeckPaint.Solid("#0D0F12"), null, c, 1.3, 1.3);
        }
    }

    /// <summary>A physical slot-loading compact disc bay: brushed gunmetal faceplate, chamfered horizontal felt-lined disc
    /// slit with center notch, glowing DISC status LED, and crisp title strip underneath.</summary>
    internal sealed class DiscSlotFace : FrameworkElement
    {
        private string _title = "CD";
        private bool _loaded;

        public DiscSlotFace()
        {
            Width = 138;
            Height = 46;
        }

        public void SetState(string title, bool loaded)
        {
            if (title == _title && loaded == _loaded) return;
            _title = title;
            _loaded = loaded;
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = Width, h = Height;
            // dark brushed gunmetal CD mechanism faceplate
            dc.DrawRoundedRectangle(DeckPaint.Gradient(90, ("#2C3035", 0), ("#212428", 0.55), ("#191C20", 1)), null, new Rect(0, 0, w, h), 2, 2);

            // chamfered aluminum throat surrounding the horizontal disc slot
            var throat = new Rect(10, 9, w - 20, 11);
            dc.DrawRoundedRectangle(DeckPaint.Gradient(90, ("#14161A", 0), ("#484E56", 0.45), ("#7C828B", 1)),
                DeckPaint.Pen("#42474F", 0.6), throat, 3.5, 3.5);

            // black felt-lined horizontal disc insertion slit
            var slit = new Rect(13, 12, w - 26, 4.8);
            dc.DrawRoundedRectangle(DeckPaint.Solid("#050607"), DeckPaint.Pen("#181B1F", 0.6), slit, 2, 2);
            // subtle center finger-clearance notch below the slit
            dc.DrawRoundedRectangle(DeckPaint.Solid("#131619"), null, new Rect(w / 2 - 11, slit.Bottom - 0.5, 22, 2.5), 1.2, 1.2);

            if (_loaded)
            {
                // subtle iridescent metallic disc edge catching light inside the slit
                var glint = DeckPaint.Gradient(0, ("#00A8E8FF", 0), ("#88C8F4FF", 0.35), ("#CCFFFFFF", 0.52), ("#7798E0FF", 0.68), ("#00A8E8FF", 1));
                dc.DrawRectangle(glint, null, new Rect(slit.Left + 8, slit.Top + 1.5, slit.Width - 16, 1.3));
            }

            // small DISC indicator LED at top-right of the slot bezel
            var ledPos = new Point(w - 13, 5.5);
            if (_loaded)
            {
                dc.DrawEllipse(DeckPaint.Solid("#4449D7FA"), null, ledPos, 4.5, 4.5);
                dc.DrawEllipse(DeckPaint.Solid("#68EEFF"), null, ledPos, 2.1, 2.1);
            }
            else
            {
                dc.DrawEllipse(DeckPaint.Solid("#1A1D21"), DeckPaint.Pen("#3A3F47", 0.7), ledPos, 2.0, 2.0);
            }

            // recessed title readout strip below the disc slot
            var readout = new Rect(8, 25, w - 16, 16);
            dc.DrawRoundedRectangle(DeckPaint.Solid("#121518"), DeckPaint.Pen("#343940", 0.7), readout, 1.5, 1.5);
            Brush textBrush = _loaded ? DeckPaint.Blue : DeckPaint.Solid("#8D939B");
            DeckPaint.Text(dc, this, _title, RodaFonts.SmallSize, textBrush,
                new Point(_loaded ? readout.Left + 5 : w / 2, readout.Top + 0.5), readout.Width - 10,
                _loaded ? TextAlignment.Left : TextAlignment.Center, bold: _loaded);
        }
    }

    /// <summary>A round machined aluminum knob, 0 to 1: drag up and down, the wheel, the arrow keys; a double click puts it
    /// in the middle. Dimmed when it cannot work just now (4348B).</summary>
    internal sealed class Knob : FrameworkElement
    {
        private double _value = 0.5, _from, _grabbed;
        private bool _hover;

        /// <summary>The person turned it.</summary>
        public event Action<double> Turned;

        /// <summary>Set for a knob that turns round and round (tuning): each step is -1 or 1, and it has no value.</summary>
        public Action<int> Step { get; set; }

        /// <summary>True when mounted on the dark blackout glass (tuning flywheel) rather than the silver faceplate.</summary>
        public bool OnGlass { get; set; }

        public Knob(string name, double size)
        {
            Width = Height = size;
            Focusable = true;
            Cursor = Cursors.Hand;
            AutomationProperties.SetName(this, name);
            ToolTip = name;
            IsEnabledChanged += (s, e) => Opacity = IsEnabled ? 1 : 0.35;
            System.Windows.Controls.ToolTipService.SetShowOnDisabled(this, true);
        }

        public double Value
        {
            get => _value;
            set
            {
                value = Math.Clamp(value, 0, 1);
                if (value == _value) return;
                _value = value;
                InvalidateVisual();
            }
        }

        private void Turn(double by)
        {
            if (Step != null)
            {
                Step(by > 0 ? 1 : -1);
                _value = (_value + (by > 0 ? 0.04 : -0.04) + 1) % 1;   // the dimple goes round with it
                InvalidateVisual();
                return;
            }
            Value = _value + by;
            Turned?.Invoke(_value);
        }

        protected override void OnMouseEnter(MouseEventArgs e) { _hover = true; InvalidateVisual(); }
        protected override void OnMouseLeave(MouseEventArgs e) { _hover = false; InvalidateVisual(); }
        protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e) => InvalidateVisual();
        protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e) => InvalidateVisual();

        protected override void OnMouseWheel(MouseWheelEventArgs e)
        {
            Turn(e.Delta > 0 ? 0.04 : -0.04);
            e.Handled = true;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.Key == Key.Up || e.Key == Key.Right) Turn(0.04);
            else if (e.Key == Key.Down || e.Key == Key.Left) Turn(-0.04);
            else return;
            e.Handled = true;
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            e.Handled = true;
            if (e.ClickCount == 2 && Step == null)
            {
                Turn(0.5 - _value);
                return;
            }
            _from = e.GetPosition(this).Y;
            _grabbed = _value;
            CaptureMouse();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (!IsMouseCaptured) return;
            double moved = (_from - e.GetPosition(this).Y) / 120;
            if (Step == null) Turn(_grabbed + moved - _value);
            else if (Math.Abs(moved) >= 0.1)
            {
                Turn(moved);
                _from = e.GetPosition(this).Y;
            }
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) => ReleaseMouseCapture();

        protected override AutomationPeer OnCreateAutomationPeer() => new FrameworkElementAutomationPeer(this);

        protected override void OnRender(DrawingContext dc)
        {
            double r = Width / 2;
            var c = new Point(r, r);

            // cast shadow onto the aluminum panel or dark glass
            var shadowOuter = new SolidColorBrush(Color.FromArgb(OnGlass ? (byte)0xA8 : (byte)0x42, 0, 0, 0));
            var shadowTight = new SolidColorBrush(Color.FromArgb(OnGlass ? (byte)0xCC : (byte)0x5C, 0, 0, 0));
            dc.DrawEllipse(shadowOuter, null, new Point(c.X + 2.2, c.Y + 3.0), r - 0.5, r - 0.5);
            dc.DrawEllipse(shadowTight, null, new Point(c.X + 0.9, c.Y + 1.3), r - 0.8, r - 0.8);

            // outer machined knurled skirt
            double outerR = r - 1.2;
            var skirt = DeckPaint.DiagGradient(new Point(0.15, 0.1), new Point(0.85, 0.9),
                ("#ECEAE3", 0), ("#B7B5AD", 0.35), ("#7C7A73", 0.72), ("#4A4843", 1));
            dc.DrawEllipse(skirt, DeckPaint.Pen(OnGlass ? "#252729" : "#52504A", 0.9), c, outerR, outerR);

            // fine radial knurling flutes around the skirt edge
            int flutes = Width >= 50 ? 48 : 36;
            double bevelR = outerR - (Width >= 50 ? 3.2 : 2.5);
            var fluteLight = DeckPaint.Pen("#46FFFFFF", 0.8);
            var fluteDark = DeckPaint.Pen("#48000000", 0.8);
            for (int i = 0; i < flutes; i++)
            {
                double a = (i * 360.0 / flutes) * Math.PI / 180;
                var dir = new Vector(Math.Sin(a), -Math.Cos(a));
                dc.DrawLine(i % 2 == 0 ? fluteLight : fluteDark, c + dir * bevelR, c + dir * (outerR - 0.4));
            }

            // bright chamfered silver bevel ring catching top-left light
            var chamfer = DeckPaint.DiagGradient(new Point(0.12, 0.12), new Point(0.88, 0.88),
                ("#FFFFFF", 0), ("#E7E5DE", 0.32), ("#9B9991", 0.72), ("#5E5C56", 1));
            dc.DrawEllipse(chamfer, null, c, bevelR, bevelR);

            // turned/spun aluminum front cap with authentic conical hourglass light sheen
            double capR = bevelR - (Width >= 50 ? 2.4 : 1.9);
            var capBase = DeckPaint.DiagGradient(new Point(0.18, 0.15), new Point(0.85, 0.85),
                (_hover ? "#FAF9F5" : "#F0EEE8", 0), ("#D2D0C8", 0.48), ("#B4B2AA", 0.84), ("#9A9890", 1));
            dc.DrawEllipse(capBase, DeckPaint.Pen("#75736C", 0.7), c, capR, capR);

            dc.PushClip(new EllipseGeometry(c, capR - 0.4, capR - 0.4));
            // anisotropic conical reflections (two bright lobes at 10:30 & 4:30, two shaded lobes at 1:30 & 7:30)
            DrawSheenWedge(dc, c, capR, -155, -85, Color.FromArgb(0x68, 0xFF, 0xFF, 0xFF));
            DrawSheenWedge(dc, c, capR, 25, 95, Color.FromArgb(0x52, 0xFF, 0xFF, 0xFF));
            DrawSheenWedge(dc, c, capR, -60, 10, Color.FromArgb(0x28, 0x20, 0x1E, 0x1A));
            DrawSheenWedge(dc, c, capR, 120, 190, Color.FromArgb(0x32, 0x20, 0x1E, 0x1A));
            // fine concentric lathe-turned micro-rings
            var ringPen = DeckPaint.Pen("#0C000000", 0.5);
            for (double rr = capR * 0.28; rr < capR; rr += 3.4)
                dc.DrawEllipse(null, ringPen, c, rr, rr);
            dc.Pop();

            // inner bright rim catch on the cap
            dc.DrawEllipse(null, DeckPaint.Pen("#44FFFFFF", 0.8), c, capR - 0.5, capR - 0.5);

            // pointer mark: machined groove for value knobs, subtle rotating finger-dimple for the tuning flywheel
            if (Step != null)
            {
                double a = (_value * 360 - 90) * Math.PI / 180;
                var dimplePos = c + new Vector(Math.Cos(a), Math.Sin(a)) * (capR * 0.56);
                double dr = Math.Max(3.6, capR * 0.18);
                var dimpleFill = DeckPaint.DiagGradient(new Point(0.15, 0.15), new Point(0.85, 0.85),
                    ("#8F8D85", 0), ("#C2C0B8", 0.55), ("#F4F3ED", 1));
                dc.DrawEllipse(dimpleFill, DeckPaint.Pen("#8C8A82", 0.6), dimplePos, dr, dr);
            }
            else
            {
                double angle = (-135 + 270 * _value) * Math.PI / 180;
                var way = new Vector(Math.Sin(angle), -Math.Cos(angle));
                var side = new Vector(-way.Y, way.X);
                Point p0 = c + way * (capR * 0.28);
                Point p1 = c + way * (capR - 0.5);
                dc.DrawLine(DeckPaint.Pen("#90FFFFFF", 1.0), p0 + side * 0.9, p1 + side * 0.9);
                dc.DrawLine(DeckPaint.Pen("#141310", 2.2), p0, p1);
            }

            if (IsKeyboardFocused)
                dc.DrawEllipse(null, DeckPaint.Pen("#3FA4C4", 1.4), c, outerR + 0.6, outerR + 0.6);
        }

        private static void DrawSheenWedge(DrawingContext dc, Point c, double r, double startDeg, double endDeg, Color peak)
        {
            double a0 = startDeg * Math.PI / 180, a1 = endDeg * Math.PI / 180, mid = (a0 + a1) / 2;
            var g = new StreamGeometry();
            using (StreamGeometryContext ctx = g.Open())
            {
                ctx.BeginFigure(c, true, true);
                ctx.LineTo(c + new Vector(Math.Cos(a0), Math.Sin(a0)) * (r * 1.15), false, false);
                ctx.LineTo(c + new Vector(Math.Cos(mid), Math.Sin(mid)) * (r * 1.15), false, false);
                ctx.LineTo(c + new Vector(Math.Cos(a1), Math.Sin(a1)) * (r * 1.15), false, false);
            }
            g.Freeze();
            var brush = new RadialGradientBrush(Color.FromArgb((byte)(peak.A / 2), peak.R, peak.G, peak.B), peak)
            {
                Center = new Point(0.5, 0.5),
                GradientOrigin = new Point(0.5, 0.5),
            };
            brush.Freeze();
            dc.DrawGeometry(brush, null, g);
        }
    }

    /// <summary>Engraved radial scale ticks on the brushed-aluminum faceplate around a lower control knob, plus its silkscreen label.</summary>
    internal sealed class KnobStation : Grid
    {
        private sealed class DialScale : FrameworkElement
        {
            private readonly bool _centered;
            private readonly double _knobSize;

            public DialScale(double knobSize, bool centered)
            {
                _knobSize = knobSize;
                _centered = centered;
                IsHitTestVisible = false;
            }

            protected override void OnRender(DrawingContext dc)
            {
                double cx = ActualWidth / 2;
                double cy = _knobSize / 2 + 4;
                double rIn = _knobSize / 2 + 2.2;
                var finePen = DeckPaint.Pen("#464540", 1.0);
                var majorPen = DeckPaint.Pen("#1E1D1A", 1.3);

                for (int i = 0; i <= 10; i++)
                {
                    double deg = -135 + 27 * i;
                    double rad = deg * Math.PI / 180;
                    var dir = new Vector(Math.Sin(rad), -Math.Cos(rad));
                    bool major = i == 0 || i == 5 || i == 10;
                    double len = major ? 4.0 : 2.4;
                    if (_centered && i == 5)
                    {
                        dc.DrawEllipse(DeckPaint.Ink, null, new Point(cx, cy) + dir * (rIn + 2.0), 1.6, 1.6);
                    }
                    else
                    {
                        dc.DrawLine(major ? majorPen : finePen, new Point(cx, cy) + dir * rIn, new Point(cx, cy) + dir * (rIn + len));
                    }
                }
            }
        }

        public KnobStation(string label, Knob knob, bool centered)
        {
            Width = 68;
            Height = 64;
            VerticalAlignment = VerticalAlignment.Center;

            Children.Add(new DialScale(knob.Width, centered));

            knob.HorizontalAlignment = HorizontalAlignment.Center;
            knob.VerticalAlignment = VerticalAlignment.Top;
            knob.Margin = new Thickness(0, 4, 0, 0);
            Children.Add(knob);

            Children.Add(new TextBlock
            {
                Text = label,
                Foreground = DeckPaint.Ink,
                FontFamily = RodaFonts.Small,
                FontSize = RodaFonts.SmallSize,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 0, 0),
            });
        }
    }

    /// <summary>A glowing cyan-blue backlit analog VU meter with graduated dB scale, crimson overdrive zone and damped
    /// needle, fed a level 0 to 1 many times a second.</summary>
    internal sealed class Meter : FrameworkElement
    {
        private double _needle;
        private readonly string _side;
        private DrawingGroup _face;
        private double _faceDpi;

        public Meter(string side)
        {
            _side = side;
            Width = 112;
            Height = 66;
            AutomationProperties.SetName(this, $"Sound level, {side}");
        }

        public void Feed(double level)
        {
            // the ear hears ratios: a quiet passage still moves the needle
            double target = level <= 0.001 ? 0 : Math.Clamp(1 + Math.Log10(level) / 2, 0, 1);
            double next = target > _needle ? _needle + (target - _needle) * 0.62 : _needle + (target - _needle) * 0.14;
            if (target == 0 && next < 0.003) next = 0;
            if (Math.Abs(next - _needle) < 0.0015 && (next != 0 || _needle == 0)) return;
            _needle = next;
            InvalidateVisual();
        }

        private DrawingGroup Face()
        {
            double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            if (_face != null && _faceDpi == dpi) return _face;
            _faceDpi = dpi;
            double w = Width, h = Height;
            var group = new DrawingGroup();
            using (DrawingContext dc = group.Open())
            {
                // soft cyan light spill onto the blackout glass surround
                dc.DrawRoundedRectangle(DeckPaint.Solid("#2634D4FF"), null, new Rect(-2.5, -2.5, w + 5, h + 5), 4, 4);
                // recessed dark frame
                var faceRect = new Rect(1, 1, w - 2, h - 2);
                dc.DrawRoundedRectangle(DeckPaint.Solid("#040709"), DeckPaint.Pen("#2E3E48", 0.9), new Rect(0, 0, w, h), 2.5, 2.5);

                // backlit cyan-ice lamp glow
                var glow = new RadialGradientBrush
                {
                    Center = new Point(0.5, 0.34),
                    GradientOrigin = new Point(0.5, 0.24),
                    RadiusX = 0.78,
                    RadiusY = 0.88,
                };
                glow.GradientStops.Add(new GradientStop(Color.FromRgb(0xB4, 0xF8, 0xFF), 0));
                glow.GradientStops.Add(new GradientStop(Color.FromRgb(0x60, 0xDF, 0xFA), 0.45));
                glow.GradientStops.Add(new GradientStop(Color.FromRgb(0x28, 0xB4, 0xDF), 0.84));
                glow.GradientStops.Add(new GradientStop(Color.FromRgb(0x13, 0x7E, 0xA8), 1));
                glow.Freeze();
                dc.DrawRoundedRectangle(glow, null, faceRect, 1.5, 1.5);

                dc.PushClip(new RectangleGeometry(faceRect, 1.5, 1.5));

                // subtle recessed top & side shadow inside the meter window
                dc.DrawRectangle(DeckPaint.Gradient(90, ("#48001A28", 0), ("#00001A28", 1)), null, new Rect(faceRect.Left, faceRect.Top, faceRect.Width, 9));
                dc.DrawRectangle(DeckPaint.Gradient(0, ("#32001A28", 0), ("#00001A28", 0.12), ("#00001A28", 0.88), ("#32001A28", 1)), null, faceRect);

                var pivot = new Point(w / 2, h + 26);
                double arcR = h - 7;
                const double startDeg = -41, endDeg = 41, zeroFrac = 0.72;
                double zeroDeg = startDeg + (endDeg - startDeg) * zeroFrac;

                // curved normal arc (-20 to 0 dB) and bold crimson peak arc (0 to +3 dB)
                DrawArc(dc, pivot, arcR, startDeg, zeroDeg, DeckPaint.Pen("#072D3F", 1.2));
                DrawArc(dc, pivot, arcR + 0.6, zeroDeg, endDeg, DeckPaint.Pen("#C62024", 2.6));

                // graduated dB ticks along the arc
                var normTick = DeckPaint.Pen("#072D3F", 1.0);
                var majorTick = DeckPaint.Pen("#052230", 1.3);
                var redTick = DeckPaint.Pen("#C62024", 1.2);
                int steps = 14;
                for (int i = 0; i <= steps; i++)
                {
                    double frac = (double)i / steps;
                    double a = (startDeg + (endDeg - startDeg) * frac) * Math.PI / 180;
                    var dir = new Vector(Math.Sin(a), -Math.Cos(a));
                    bool isRed = frac > zeroFrac - 0.01;
                    bool major = i == 0 || i == 5 || i == 10 || i == steps;
                    double inner = arcR - (major ? 3.5 : 2.0);
                    double outer = arcR + (major ? 4.2 : 2.6);
                    dc.DrawLine(isRed ? redTick : (major ? majorTick : normTick), pivot + dir * inner, pivot + dir * outer);
                }

                // crisp VU scale markings positioned cleanly above the arc with zero tick collision
                var inkBrush = DeckPaint.Solid("#06293A");
                var redBrush = DeckPaint.Solid("#B8181D");
                DeckPaint.Text(dc, this, "-20", RodaFonts.SmallSize, inkBrush, new Point(6, 15), 26, TextAlignment.Left, bold: true);
                DeckPaint.Text(dc, this, "0", RodaFonts.SmallSize, inkBrush, new Point(w * 0.69, 9), 16, TextAlignment.Center, bold: true);
                DeckPaint.Text(dc, this, "+3", RodaFonts.SmallSize, redBrush, new Point(w - 6, 15), 22, TextAlignment.Right, bold: true);
                DeckPaint.Text(dc, this, _side, RodaFonts.SmallSize, inkBrush, new Point(w / 2, h - 22), 36, TextAlignment.Center, bold: true);
                dc.Pop();
            }
            group.Freeze();
            return _face = group;
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = Width, h = Height;
            dc.DrawDrawing(Face());

            var faceRect = new Rect(1, 1, w - 2, h - 2);
            dc.PushClip(new RectangleGeometry(faceRect, 1.5, 1.5));

            var pivot = new Point(w / 2, h + 26);
            double arcR = h - 7;
            const double startDeg = -41, endDeg = 41;

            // needle with soft drop shadow on the backlit card
            double needleDeg = startDeg + (endDeg - startDeg) * _needle;
            double needleRad = needleDeg * Math.PI / 180;
            var way = new Vector(Math.Sin(needleRad), -Math.Cos(needleRad));
            var perp = new Vector(-way.Y, way.X);
            Point tip = pivot + way * (arcR + 3.2);

            var shadowOffset = new Vector(1.6, 1.4);
            dc.DrawLine(DeckPaint.Pen("#32001824", 2.0), pivot + shadowOffset, tip + shadowOffset);

            var needleGeo = new StreamGeometry();
            using (StreamGeometryContext ctx = needleGeo.Open())
            {
                ctx.BeginFigure(pivot + perp * 1.4, true, true);
                ctx.LineTo(tip + perp * 0.45, true, false);
                ctx.LineTo(tip - perp * 0.45, true, false);
                ctx.LineTo(pivot - perp * 1.4, true, false);
            }
            needleGeo.Freeze();
            dc.DrawGeometry(DeckPaint.Solid("#121518"), null, needleGeo);

            // dark metallic pivot cap peeking at bottom center
            dc.DrawEllipse(DeckPaint.Gradient(90, ("#3A4046", 0), ("#0E1114", 1)), null, new Point(w / 2, h + 1), 11, 7);

            // faint glass reflection along upper edge
            dc.DrawRectangle(DeckPaint.Gradient(90, ("#26FFFFFF", 0), ("#00FFFFFF", 1)), null, new Rect(faceRect.Left, faceRect.Top, faceRect.Width, 16));
            dc.Pop();
        }

        private static void DrawArc(DrawingContext dc, Point pivot, double r, double startDeg, double endDeg, Pen pen)
        {
            double a0 = startDeg * Math.PI / 180, a1 = endDeg * Math.PI / 180;
            var p0 = pivot + new Vector(Math.Sin(a0), -Math.Cos(a0)) * r;
            var p1 = pivot + new Vector(Math.Sin(a1), -Math.Cos(a1)) * r;
            var g = new StreamGeometry();
            using (StreamGeometryContext ctx = g.Open())
            {
                ctx.BeginFigure(p0, false, false);
                ctx.ArcTo(p1, new Size(r, r), 0, false, SweepDirection.Clockwise, true, false);
            }
            g.Freeze();
            dc.DrawGeometry(null, pen, g);
        }
    }

    /// <summary>The illuminated vintage receiver dial scale with glowing cyan numerals, fine graduated ticks, station/channel
    /// names or track clock, and a warm amber vertical needle (4345C).</summary>
    internal sealed class Dial : FrameworkElement
    {
        private const double LeftInset = 42, RightInset = 40;
        private static readonly string[] FmMarks = { "88", "90", "92", "94", "96", "98", "100", "102", "104", "106", "108" };
        private static readonly string[] TvMarks = { "2", "4", "6", "8", "10", "12", "20", "30", "40", "50", "60" };
        private static readonly string[] TapeCounter = { "000", "100", "200", "300", "400", "500", "600", "700", "800", "900", "1000" };

        private IReadOnlyList<string> _names = Array.Empty<string>();
        private DialBand _band = DialBand.Tape;
        private int _current = -1;
        private double _position, _length;
        private bool _byName, _dragging, _hasMedia;
        private string _empty;

        /// <summary>A point of the scale was chosen on a position dial: the seconds there.</summary>
        public event Action<double> Wound;

        /// <summary>A name was clicked: its index in the list.</summary>
        public event Action<int> Tuned;

        public Dial()
        {
            Height = 52;
            Cursor = Cursors.Hand;
            AutomationProperties.SetName(this, "Dial");
        }

        public void ShowPosition(double position, double length, bool canWind, string empty, bool hasMedia = false)
        {
            _band = DialBand.Tape;
            _byName = false;
            _position = position;
            _length = length;
            _empty = empty;
            _hasMedia = hasMedia;
            Cursor = canWind && length > 0 ? Cursors.Hand : Cursors.Arrow;
            IsHitTestVisible = canWind && length > 0;
            InvalidateVisual();
        }

        public void ShowNames(DialBand band, IReadOnlyList<string> names, int current, string empty)
        {
            _band = band;
            _byName = true;
            _names = names;
            _current = current;
            _empty = empty;
            _hasMedia = names.Count > 0;
            Cursor = Cursors.Hand;
            IsHitTestVisible = names.Count > 0;
            InvalidateVisual();
        }

        private double Along(MouseEventArgs e) => Math.Clamp((e.GetPosition(this).X - LeftInset) / Math.Max(1, ActualWidth - LeftInset - RightInset), 0, 1);

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            e.Handled = true;
            if (_byName)
            {
                var (first, shown) = DeckRules.DialWindow(_names.Count, _current);
                int at = DeckRules.Station(Along(e), shown);
                if (at >= 0) Tuned?.Invoke(first + at);
                return;
            }
            _dragging = CaptureMouse();
            _position = Along(e) * _length;
            InvalidateVisual();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (!_dragging) return;
            _position = Along(e) * _length;
            InvalidateVisual();
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            if (!_dragging) return;
            _dragging = false;
            ReleaseMouseCapture();
            Wound?.Invoke(_position);
        }

        /// <summary>True while the pointer is held: the song's own position does not move it then.</summary>
        public bool Held => _dragging;

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth;
            double scale = Math.Max(1, w - LeftInset - RightInset);
            double railY = 26;
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, Height));

            // soft cyan phosphor glow behind the dial rail
            var halo = DeckPaint.Gradient(90, ("#0038D8FF", 0), ("#1B38D8FF", 0.5), ("#0038D8FF", 1));
            dc.DrawRectangle(halo, null, new Rect(LeftInset - 8, railY - 12, scale + 16, 24));

            // band units on left and right of the scale (like FM / MHz on the receiver)
            string leftUnit = _band == DialBand.Radio ? "FM" : _band == DialBand.Tv ? "TV" : "TAPE";
            string rightUnit = _band == DialBand.Radio ? "MHz" : _band == DialBand.Tv ? "CH" : (_length > 0 ? "TIME" : "CNT");
            DeckPaint.Text(dc, this, leftUnit, RodaFonts.SmallSize, DeckPaint.BlueScale, new Point(LeftInset - 8, railY - 7), LeftInset - 10, TextAlignment.Right, bold: true);
            DeckPaint.Text(dc, this, rightUnit, RodaFonts.SmallSize, DeckPaint.BlueDim, new Point(w - RightInset + 8, railY - 7), RightInset - 10, TextAlignment.Left, bold: true);

            // glowing horizontal cyan dial rail
            dc.DrawLine(DeckPaint.Pen("#3642DCFF", 4.0), new Point(LeftInset, railY), new Point(LeftInset + scale, railY));
            dc.DrawLine(DeckPaint.Pen("#6BE6FF", 1.2), new Point(LeftInset, railY), new Point(LeftInset + scale, railY));

            // fine graduated tick marks along the scale (50 subdivisions -> authentic tuner precision)
            var majorTick = DeckPaint.Pen("#7CEBFF", 1.15);
            var midTick = DeckPaint.Pen("#46B8DA", 0.95);
            var fineTick = DeckPaint.Pen("#267A98", 0.8);
            const int majorDivs = 10, subPerMajor = 5;
            int totalTicks = majorDivs * subPerMajor;
            for (int i = 0; i <= totalTicks; i++)
            {
                double x = LeftInset + scale * i / totalTicks;
                bool major = i % subPerMajor == 0;
                bool half = !major && (i % subPerMajor == 2 || i % subPerMajor == 3);
                double top = major ? railY - 6.5 : half ? railY - 4.0 : railY - 2.6;
                double bot = major ? railY + 4.5 : railY + 2.0;
                dc.DrawLine(major ? majorTick : half ? midTick : fineTick, new Point(x, top), new Point(x, bot));
            }

            // compute dial pointer position first so its warm shaft glides behind the glass numerals
            double? pointer = null;
            (int First, int Shown) window = default;
            if (_byName)
            {
                window = DeckRules.DialWindow(_names.Count, _current);
                for (int i = 0; i < window.Shown; i++)
                    if (window.First + i == _current) pointer = LeftInset + DeckRules.StationAt(i, window.Shown) * scale;
            }
            else if (_length > 0)
            {
                pointer = LeftInset + scale * Math.Clamp(_position / _length, 0, 1);
            }
            else if (_hasMedia)
            {
                pointer = LeftInset;
            }

            // upper needle glow behind the silkscreened cyan scale numbers (like a real backlit glass dial)
            if (pointer is double pBack)
            {
                dc.DrawLine(DeckPaint.Pen("#38FF7A18", 6.0), new Point(pBack, 2), new Point(pBack, railY));
                dc.DrawLine(DeckPaint.Pen("#88FF942E", 2.2), new Point(pBack, 2), new Point(pBack, railY));
            }

            // upper glowing cyan scale numbers (FM frequencies, TV channels, or Tape time/counter)
            int labelStep = scale < 460 ? 2 : 1;
            if (_band == DialBand.Radio || _band == DialBand.Tv)
            {
                string[] marks = _band == DialBand.Radio ? FmMarks : TvMarks;
                for (int i = 0; i < marks.Length; i += labelStep)
                {
                    double x = LeftInset + scale * i / (marks.Length - 1);
                    DeckPaint.Text(dc, this, marks[i], RodaFonts.SmallSize, DeckPaint.Blue, new Point(x, 3), 34, TextAlignment.Center, bold: true, mono: true);
                }
            }
            else if (_length > 0)
            {
                int timeStops = scale < 520 ? 4 : 8;
                for (int i = 0; i <= timeStops; i++)
                {
                    double frac = (double)i / timeStops;
                    double x = LeftInset + scale * frac;
                    TextAlignment align = i == 0 ? TextAlignment.Left : i == timeStops ? TextAlignment.Right : TextAlignment.Center;
                    DeckPaint.Text(dc, this, DeckRules.Clock(_length * frac), RodaFonts.SmallSize, DeckPaint.Blue, new Point(x, 3), 52, align, bold: true, mono: true);
                }
            }
            else
            {
                for (int i = 0; i < TapeCounter.Length; i += labelStep)
                {
                    double x = LeftInset + scale * i / (TapeCounter.Length - 1);
                    DeckPaint.Text(dc, this, TapeCounter[i], RodaFonts.SmallSize, DeckPaint.BlueSoft, new Point(x, 3), 38, TextAlignment.Center, bold: true, mono: true);
                }
            }

            // lower strip: station/channel names, or elapsed/total clock on Tape
            if (_byName)
            {
                var dropPen = DeckPaint.Pen("#46B8DA", 1.0);
                for (int i = 0; i < window.Shown; i++)
                {
                    double x = LeftInset + DeckRules.StationAt(i, window.Shown) * scale;
                    bool selected = window.First + i == _current;
                    dc.DrawLine(selected ? DeckPaint.Pen("#FFAA4C", 1.4) : dropPen, new Point(x, railY), new Point(x, railY + 7));
                    DeckPaint.Text(dc, this, _names[window.First + i], RodaFonts.NoteSize,
                        selected ? DeckPaint.Solid("#E2FAFF") : DeckPaint.BlueSoft,
                        new Point(x, 34), Math.Max(20, scale / window.Shown - 8), TextAlignment.Center, bold: selected);
                }
            }
            else if (_length > 0 && pointer is double pProg)
            {
                // illuminated progress trace along the cyan rail up to the needle
                dc.DrawLine(DeckPaint.Pen("#7064ECFF", 3.2), new Point(LeftInset, railY), new Point(pProg, railY));
                DeckPaint.Text(dc, this, DeckRules.Clock(_position), RodaFonts.NoteSize, DeckPaint.Solid("#D4F8FF"), new Point(LeftInset, 34), 90, TextAlignment.Left, bold: true, mono: true);
                DeckPaint.Text(dc, this, DeckRules.Clock(_length), RodaFonts.NoteSize, DeckPaint.BlueSoft, new Point(LeftInset + scale, 34), 90, TextAlignment.Right, mono: true);
            }

            if (_byName ? _names.Count == 0 : _length <= 0)
            {
                if (!string.IsNullOrEmpty(_empty))
                    DeckPaint.Text(dc, this, DisplayString.Translate(_empty), RodaFonts.NoteSize, DeckPaint.BlueSoft, new Point(LeftInset + scale / 2, 34), scale, TextAlignment.Center, mono: !_byName);
            }

            // incandescent warm-amber pointer tip & jewel bead on the rail
            if (pointer is double p)
            {
                dc.DrawLine(DeckPaint.Pen("#48FF7A18", 6.5), new Point(p, railY - 6), new Point(p, railY + 9));
                dc.DrawLine(DeckPaint.Pen("#CCFF942E", 2.8), new Point(p, railY - 6), new Point(p, railY + 8));
                dc.DrawLine(DeckPaint.Pen("#FFE7B0", 1.3), new Point(p, railY - 5), new Point(p, railY + 7));
                dc.DrawEllipse(DeckPaint.PointerCore, DeckPaint.Pen("#FF8820", 1.2), new Point(p, railY), 2.5, 2.5);
            }
        }
    }
}
#endif
