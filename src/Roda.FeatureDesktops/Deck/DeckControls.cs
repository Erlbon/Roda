// Roda addition (26 Dec 2026, 4346A-4348B). Licensed under the Apache License 2.0. The drawn parts of the Media room's
// deck: photorealistic walnut side cheeks, brushed-aluminum faceplate and lever keys, lathe-turned aluminum knobs,
// backlit cyan VU meters with 60 fps needles, cassette and slot-loading CD bays, and the illuminated receiver dial.
// Keeps the 1970s silver-face receiver aesthetic in every theme.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Roda.Common;
using Roda.Common.Localization;

namespace Roda.FeatureDesktops.Deck
{
    internal static class DeckAssets
    {
        private static BitmapImage Load(string file)
        {
            using Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Roda.FeatureDesktops.Deck.Assets." + file);
            if (s == null) return null;
            var img = new BitmapImage();
            img.BeginInit();
            img.CacheOption = BitmapCacheOption.OnLoad;
            img.StreamSource = s;
            img.EndInit();
            img.Freeze();
            return img;
        }

        public static readonly BitmapImage WalnutCheek = Load("walnut-cheek.jpg");
        public static readonly BitmapImage BrushedSilver = Load("brushed-silver.jpg");
        public static readonly BitmapImage VuMeter = Load("vu-meter.jpg");
        public static readonly BitmapImage KnobMetal = Load("knob-metal.png");
        public static readonly BitmapImage CassetteLoaded = Load("cassette-loaded.jpg");
        public static readonly BitmapImage CassetteEmpty = Load("cassette-empty.jpg");
        public static readonly BitmapImage CdSlot = Load("cd-slot.jpg");
    }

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

        private static Brush MakeBrushedPlate()
        {
            if (DeckAssets.BrushedSilver == null) return Gradient(90, ("#EAE8E2", 0), ("#CFCBC3", 1));
            var brush = new ImageBrush(DeckAssets.BrushedSilver)
            {
                TileMode = TileMode.Tile,
                Viewport = new Rect(0, 0, 560, 140),
                ViewportUnits = BrushMappingMode.Absolute,
                Stretch = Stretch.Fill,
            };
            RenderOptions.SetBitmapScalingMode(brush, BitmapScalingMode.HighQuality);
            brush.Freeze();
            return brush;
        }

        public static readonly Brush BrushedPlate = MakeBrushedPlate();
        public static readonly Brush SilverTopOverlay = Gradient(90, ("#26FFFFFF", 0), ("#08FFFFFF", 0.5), ("#14000000", 1));
        public static readonly Brush SilverLowerOverlay = Gradient(90, ("#18FFFFFF", 0), ("#00FFFFFF", 0.35), ("#16000000", 0.85), ("#34000000", 1));
        public static readonly Brush WoodTopLip = Gradient(90, ("#6D3E1F", 0), ("#4D2A13", 0.65), ("#2A1407", 1));
        public static readonly Brush GlassBack = Gradient(90, ("#06090B", 0), ("#0B1217", 0.52), ("#070A0D", 1));
        public static readonly Brush GlassSheen = Gradient(90, ("#18FFFFFF", 0), ("#06FFFFFF", 0.55), ("#00FFFFFF", 1));
        public static readonly Brush GlassChrome = Gradient(90, ("#F6F5F0", 0), ("#CECCC5", 0.45), ("#9B9992", 1));
        public static readonly Brush GlassBezel = Solid("#121518");
        public static readonly Brush ChassisBottom = Solid("#2C2B28");
        public static readonly Brush Blue = Solid("#9CF2FF");
        public static readonly Brush BlueSoft = Solid("#66CEE9");
        public static readonly Brush BlueScale = Solid("#49D7FA");
        public static readonly Brush BlueDim = Solid("#3F7C94");
        public static readonly Brush Pointer = Solid("#FF9430");
        public static readonly Brush PointerCore = Solid("#FFE6AE");
        public static readonly Brush Ink = Solid("#1C1B18");
        public static readonly Brush InkMuted = Solid("#42403B");
        public static readonly Brush PaperInk = Solid("#172F72");
        public static readonly Brush WellDark = Solid("#111316");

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
            outer.SetValue(Border.BorderBrushProperty, DeckPaint.Gradient(90, ("#FFFFFF", 0), ("#84827B", 0.5), ("#3D3B37", 1)));
            outer.SetValue(Border.BackgroundProperty, DeckPaint.BrushedPlate);

            var sheen = new FrameworkElementFactory(typeof(Border)) { Name = "sheen" };
            sheen.SetValue(Border.CornerRadiusProperty, new CornerRadius(1));
            sheen.SetValue(Border.BackgroundProperty, DeckPaint.Gradient(90, ("#55FFFFFF", 0), ("#14FFFFFF", 0.25), ("#16000000", 0.78), ("#42000000", 1)));

            var presenter = new FrameworkElementFactory(typeof(ContentPresenter)) { Name = "content" };
            presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            presenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            sheen.AppendChild(presenter);
            outer.AppendChild(sheen);
            template.VisualTree = outer;

            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BackgroundProperty, DeckPaint.Gradient(90, ("#78FFFFFF", 0), ("#2EFFFFFF", 0.35), ("#0C000000", 0.85), ("#2C000000", 1)), "sheen"));
            template.Triggers.Add(hover);

            var pressed = new Trigger { Property = ButtonBase.IsPressedProperty, Value = true };
            pressed.Setters.Add(new Setter(Border.BackgroundProperty, DeckPaint.Gradient(90, ("#3E000000", 0), ("#1E000000", 0.45), ("#08000000", 1)), "sheen"));
            pressed.Setters.Add(new Setter(Border.BorderThicknessProperty, new Thickness(1, 2, 1, 1), "outer"));
            pressed.Setters.Add(new Setter(Border.BorderBrushProperty, DeckPaint.Solid("#3C3A36"), "outer"));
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
            well.SetValue(Border.BorderBrushProperty, DeckPaint.Gradient(90, ("#7C7A74", 0), ("#F2F0EA", 1)));

            var cap = new FrameworkElementFactory(typeof(Border)) { Name = "cap" };
            cap.SetValue(Border.CornerRadiusProperty, new CornerRadius(2));
            cap.SetValue(Border.BorderThicknessProperty, new Thickness(1, 1, 1, 2));
            cap.SetValue(Border.BorderBrushProperty, DeckPaint.Gradient(90, ("#5F656D", 0), ("#16191C", 1)));
            cap.SetValue(Border.BackgroundProperty, DeckPaint.Gradient(90, ("#40444A", 0), ("#292C30", 0.55), ("#1A1C20", 1)));

            var presenter = new FrameworkElementFactory(typeof(ContentPresenter)) { Name = "content" };
            presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            presenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            cap.AppendChild(presenter);
            well.AppendChild(cap);
            template.VisualTree = well;

            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BackgroundProperty, DeckPaint.Gradient(90, ("#4E535A", 0), ("#35393E", 0.55), ("#24272C", 1)), "cap"));
            hover.Setters.Add(new Setter(Border.BorderBrushProperty, DeckPaint.Solid("#7E868F"), "cap"));
            template.Triggers.Add(hover);

            var pressed = new Trigger { Property = ButtonBase.IsPressedProperty, Value = true };
            pressed.Setters.Add(new Setter(Border.BackgroundProperty, DeckPaint.Gradient(90, ("#1D2024", 0), ("#292D32", 1)), "cap"));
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
            outer.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            outer.SetValue(Border.BorderBrushProperty, DeckPaint.Gradient(90, ("#8C8A83", 0), ("#686660", 1)));
            outer.SetValue(Border.BackgroundProperty, DeckPaint.BrushedPlate);

            var sheen = new FrameworkElementFactory(typeof(Border)) { Name = "sheen" };
            sheen.SetValue(Border.CornerRadiusProperty, new CornerRadius(1.5));
            sheen.SetValue(Border.PaddingProperty, new Thickness(8, 0, 8, 0));
            sheen.SetValue(Border.BackgroundProperty, DeckPaint.Gradient(90, ("#40FFFFFF", 0), ("#08FFFFFF", 0.55), ("#26000000", 1)));

            var presenter = new FrameworkElementFactory(typeof(ContentPresenter)) { Name = "content" };
            presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            presenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            sheen.AppendChild(presenter);
            outer.AppendChild(sheen);
            template.VisualTree = outer;

            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BackgroundProperty, DeckPaint.Gradient(90, ("#68FFFFFF", 0), ("#28FFFFFF", 0.65), ("#12000000", 1)), "sheen"));
            hover.Setters.Add(new Setter(Border.BorderBrushProperty, DeckPaint.Solid("#504E48"), "outer"));
            template.Triggers.Add(hover);

            var pressed = new Trigger { Property = ButtonBase.IsPressedProperty, Value = true };
            pressed.Setters.Add(new Setter(Border.BackgroundProperty, DeckPaint.Gradient(90, ("#32000000", 0), ("#14000000", 1)), "sheen"));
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
            outer.SetValue(Border.BackgroundProperty, DeckPaint.Gradient(90, ("#1E2328", 0), ("#13171B", 0.65), ("#0E1114", 1)));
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
            frame.SetValue(Border.CornerRadiusProperty, new CornerRadius(2.5));
            frame.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            frame.SetValue(Border.BorderBrushProperty, DeckPaint.Gradient(90, ("#6A6862", 0), ("#F2F0EA", 1)));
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

    /// <summary>Photorealistic oiled American walnut wood side cheek framing the brushed-aluminum receiver faceplate.</summary>
    internal sealed class WoodCheek : FrameworkElement
    {
        private readonly bool _left;

        public WoodCheek(bool left)
        {
            _left = left;
            Width = 28;
            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight;
            if (w <= 0 || h <= 0) return;

            var rect = new Rect(0, 0, w, h);
            if (DeckAssets.WalnutCheek != null)
            {
                if (_left)
                {
                    dc.DrawImage(DeckAssets.WalnutCheek, rect);
                }
                else
                {
                    dc.PushTransform(new ScaleTransform(-1, 1, w / 2, 0));
                    dc.DrawImage(DeckAssets.WalnutCheek, rect);
                    dc.Pop();
                }
            }
            else
            {
                dc.DrawRectangle(DeckPaint.Solid("#5E3418"), null, rect);
            }

            // Studio depth shading: warm outer highlight, recessed inner shadow seam meeting the silver bezel
            var sideShade = _left
                ? DeckPaint.Gradient(0, ("#24FFE0B8", 0), ("#00000000", 0.25), ("#14000000", 0.78), ("#680C0502", 1))
                : DeckPaint.Gradient(0, ("#680C0502", 0), ("#14000000", 0.22), ("#00000000", 0.75), ("#24FFE0B8", 1));
            dc.DrawRectangle(sideShade, null, rect);
            dc.DrawRectangle(DeckPaint.Gradient(90, ("#1EFFFFFF", 0), ("#00FFFFFF", 0.18), ("#00000000", 0.75), ("#34000000", 1)), null, rect);

            double outerX = _left ? 0.5 : w - 0.5;
            double innerX = _left ? w - 0.5 : 0.5;
            dc.DrawLine(DeckPaint.Pen("#3CE2AE7C", 1), new Point(outerX, 0), new Point(outerX, h));
            dc.DrawLine(DeckPaint.Pen("#A8100602", 1), new Point(innerX, 0), new Point(innerX, h));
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

    /// <summary>Photorealistic front-loading compact cassette bay: real photographed cassette with dynamic title on the
    /// cream paper label when loaded, or the photographed recessed metal transport bay when empty.</summary>
    internal sealed class CassetteSlotFace : FrameworkElement
    {
        private string _title = "TAPE";
        private bool _loaded;

        public CassetteSlotFace()
        {
            Width = 132;
            Height = 52;
            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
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
            var rect = new Rect(0, 0, w, h);
            BitmapImage photo = _loaded ? DeckAssets.CassetteLoaded : DeckAssets.CassetteEmpty;
            if (photo != null)
            {
                dc.DrawImage(photo, rect);
            }
            else
            {
                dc.DrawRectangle(DeckPaint.WellDark, null, rect);
            }

            if (_loaded)
            {
                // Print the loaded tape's name cleanly centered onto the real cream paper cassette label strip
                DeckPaint.Text(dc, this, _title, RodaFonts.SmallSize, DeckPaint.PaperInk,
                    new Point(w * 0.18, h * 0.145), w * 0.64, TextAlignment.Left, bold: true);
            }
            else
            {
                // Subtle etched bay label when empty
                DeckPaint.Text(dc, this, _title, RodaFonts.SmallSize, DeckPaint.Solid("#B2B8C0"),
                    new Point(w / 2, h * 0.72), w - 20, TextAlignment.Center, bold: true);
            }

            // Soft recessed top bezel shadow
            dc.DrawRectangle(DeckPaint.Gradient(90, ("#52000000", 0), ("#00000000", 1)), null, new Rect(0, 0, w, 5));
        }
    }

    /// <summary>Photorealistic slot-loading compact disc bay: brushed gunmetal bezel, chamfered metal throat with black
    /// felt-lined disc slit, glowing cyan status LED, and dynamic readout inside the real smoked-glass window.</summary>
    internal sealed class DiscSlotFace : FrameworkElement
    {
        private string _title = "CD";
        private bool _loaded;

        public DiscSlotFace()
        {
            Width = 138;
            Height = 52;
            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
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
            var rect = new Rect(0, 0, w, h);
            if (DeckAssets.CdSlot != null)
            {
                dc.DrawImage(DeckAssets.CdSlot, rect);
            }
            else
            {
                dc.DrawRectangle(DeckPaint.Solid("#222528"), null, rect);
            }

            if (_loaded)
            {
                // Subtle iridescent metallic disc edge glinting inside the real felt-lined slot
                var glint = DeckPaint.Gradient(0, ("#00A8E8FF", 0), ("#88C8F4FF", 0.35), ("#CCFFFFFF", 0.52), ("#7798E0FF", 0.68), ("#00A8E8FF", 1));
                dc.DrawRectangle(glint, null, new Rect(w * 0.18, h * 0.275, w * 0.64, 1.3));

                // Glowing cyan DISC indicator LED above the right corner of the slot throat
                var ledPos = new Point(w - 11, 5.5);
                dc.DrawEllipse(DeckPaint.Solid("#5049D7FA"), null, ledPos, 4.2, 4.2);
                dc.DrawEllipse(DeckPaint.Solid("#74F2FF"), null, ledPos, 2.0, 2.0);
            }

            // Crisp title inside the photographed smoked-glass lower display window
            Brush textBrush = _loaded ? DeckPaint.Blue : DeckPaint.Solid("#8D959E");
            DeckPaint.Text(dc, this, _title, RodaFonts.SmallSize, textBrush,
                new Point(_loaded ? w * 0.13 : w / 2, h * 0.61), w * 0.74,
                _loaded ? TextAlignment.Left : TextAlignment.Center, bold: _loaded);
        }
    }

    /// <summary>A photorealistic machined solid-aluminum hi-fi rotary knob, 0 to 1: drag up and down, the wheel, the arrow
    /// keys; a double click puts it in the middle. Dimmed when it cannot work just now (4348B).</summary>
    internal sealed class Knob : FrameworkElement
    {
        private double _value = 0.5, _fromX, _fromY, _grabbed;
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
            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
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
                _value = (_value + (by > 0 ? 0.04 : -0.04) + 1) % 1;   // the dimple orbits round with it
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
            Point pos = e.GetPosition(this);
            _fromX = pos.X;
            _fromY = pos.Y;
            _grabbed = _value;
            CaptureMouse();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (!IsMouseCaptured) return;
            Point pos = e.GetPosition(this);
            // Drag up or right to turn clockwise, down or left to turn counter-clockwise
            double moved = ((_fromY - pos.Y) + (pos.X - _fromX)) / 140.0;
            if (Step == null) Turn(_grabbed + moved - _value);
            else if (Math.Abs(moved) >= 0.1)
            {
                Turn(moved);
                _fromX = pos.X;
                _fromY = pos.Y;
            }
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) => ReleaseMouseCapture();

        protected override AutomationPeer OnCreateAutomationPeer() => new FrameworkElementAutomationPeer(this);

        protected override void OnRender(DrawingContext dc)
        {
            double r = Width / 2;
            var c = new Point(r, r);

            // Multi-layered studio cast shadow onto the brushed aluminum faceplate or blackout glass
            var softShadow = new SolidColorBrush(Color.FromArgb(OnGlass ? (byte)0xB0 : (byte)0x44, 0, 0, 0));
            var tightShadow = new SolidColorBrush(Color.FromArgb(OnGlass ? (byte)0xD8 : (byte)0x68, 0, 0, 0));
            dc.DrawEllipse(softShadow, null, new Point(c.X + 2.4, c.Y + 3.4), r - 0.6, r - 0.6);
            dc.DrawEllipse(tightShadow, null, new Point(c.X + 0.9, c.Y + 1.4), r - 1.0, r - 1.0);

            // Photorealistic studio-photographed lathe-turned aluminum knob
            if (DeckAssets.KnobMetal != null)
            {
                dc.DrawImage(DeckAssets.KnobMetal, new Rect(0.5, 0.5, Width - 1, Height - 1));
            }
            else
            {
                dc.DrawEllipse(DeckPaint.Solid("#C8C6BE"), DeckPaint.Pen("#55534D", 1), c, r - 1, r - 1);
            }

            if (_hover)
                dc.DrawEllipse(DeckPaint.Solid("#1AFFFFFF"), null, c, r - 2.5, r - 2.5);

            // Rotating indicator: machined finger-dimple on tuning flywheel, recessed dark milled index groove on value knobs
            double capR = r * 0.72;
            if (Step != null)
            {
                double a = (_value * 360 - 90) * Math.PI / 180;
                var dimplePos = c + new Vector(Math.Cos(a), Math.Sin(a)) * (capR * 0.58);
                double dr = Math.Max(3.6, capR * 0.21);
                var dimpleFill = DeckPaint.DiagGradient(new Point(0.15, 0.15), new Point(0.85, 0.85),
                    ("#727068", 0), ("#B6B4AC", 0.52), ("#F4F3EE", 1));
                dc.DrawEllipse(dimpleFill, DeckPaint.Pen("#6E6C65", 0.6), dimplePos, dr, dr);
            }
            else
            {
                double angle = (-135 + 270 * _value) * Math.PI / 180;
                var way = new Vector(Math.Sin(angle), -Math.Cos(angle));
                var side = new Vector(-way.Y, way.X);
                Point p0 = c + way * (capR * 0.28);
                Point p1 = c + way * (capR * 1.02);
                dc.DrawLine(DeckPaint.Pen("#99FFFFFF", 1.0), p0 + side * 0.9, p1 + side * 0.9);
                dc.DrawLine(DeckPaint.Pen("#181714", 2.2), p0, p1);
            }

            if (IsKeyboardFocused)
                dc.DrawEllipse(null, DeckPaint.Pen("#3FA4C4", 1.4), c, r - 0.5, r - 0.5);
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

    /// <summary>A photorealistic backlit cyan-blue analog VU meter with a live 60 fps damped needle and soft shadow.</summary>
    internal sealed class Meter : FrameworkElement
    {
        private double _needle;
        private readonly string _side;

        public Meter(string side)
        {
            _side = side;
            Width = 114;
            Height = 68;
            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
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

        protected override void OnRender(DrawingContext dc)
        {
            double w = Width, h = Height;
            // Soft cyan light spill onto the blackout glass surround
            dc.DrawRoundedRectangle(DeckPaint.Solid("#2C34D4FF"), null, new Rect(-2.5, -2.5, w + 5, h + 5), 4, 4);

            // Photorealistic backlit cyan analog VU meter housing & printed dB scale
            if (DeckAssets.VuMeter != null)
            {
                dc.DrawImage(DeckAssets.VuMeter, new Rect(0, 0, w, h));
            }
            else
            {
                dc.DrawRoundedRectangle(DeckPaint.Solid("#44C8EA"), null, new Rect(0, 0, w, h), 2, 2);
            }

            // Inner glass window clip for the live sweeping needle + channel indicator
            var inner = new Rect(6, 5, w - 12, h - 10);
            dc.PushClip(new RectangleGeometry(inner, 1.5, 1.5));

            // Subtle L / R channel badge tucked cleanly in the bottom-left corner of the illuminated face
            DeckPaint.Text(dc, this, _side, RodaFonts.SmallSize, DeckPaint.Solid("#072C3E"),
                new Point(10, h - 20), 20, TextAlignment.Left, bold: true);

            // Live tapered dark needle pivoting from the real chrome dome at bottom-center across -20 dB .. +3 dB
            var pivot = new Point(w * 0.5, h + 16);
            double needleDeg = -37.5 + 75.0 * _needle;
            double needleRad = needleDeg * Math.PI / 180;
            var way = new Vector(Math.Sin(needleRad), -Math.Cos(needleRad));
            var perp = new Vector(-way.Y, way.X);
            Point tip = pivot + way * (h - 2.5);

            // Soft drop shadow cast onto the glowing cyan card behind the needle
            var shadowOffset = new Vector(1.8, 1.5);
            dc.DrawLine(DeckPaint.Pen("#3A001824", 2.1), pivot + shadowOffset, tip + shadowOffset);

            // Razor-crisp tapered matte-black needle
            var needleGeo = new StreamGeometry();
            using (StreamGeometryContext ctx = needleGeo.Open())
            {
                ctx.BeginFigure(pivot + perp * 1.45, true, true);
                ctx.LineTo(tip + perp * 0.45, true, false);
                ctx.LineTo(tip - perp * 0.45, true, false);
                ctx.LineTo(pivot - perp * 1.45, true, false);
            }
            needleGeo.Freeze();
            dc.DrawGeometry(DeckPaint.Solid("#101418"), null, needleGeo);

            // Re-cover the very bottom center pivot cap cleanly so the needle emerges from behind the chrome dome
            dc.DrawEllipse(DeckPaint.Gradient(90, ("#48525A", 0), ("#14181C", 1)), DeckPaint.Pen("#182026", 0.6), new Point(w / 2, h - 5), 8.5, 5.0);
            dc.Pop();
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
            var halo = DeckPaint.Gradient(90, ("#0038D8FF", 0), ("#2038D8FF", 0.5), ("#0038D8FF", 1));
            dc.DrawRectangle(halo, null, new Rect(LeftInset - 8, railY - 12, scale + 16, 24));

            // band units on left and right of the scale (like FM / MHz on the receiver)
            string leftUnit = _band == DialBand.Radio ? "FM" : _band == DialBand.Tv ? "TV" : "TAPE";
            string rightUnit = _band == DialBand.Radio ? "MHz" : _band == DialBand.Tv ? "CH" : (_length > 0 ? "TIME" : "CNT");
            DeckPaint.Text(dc, this, leftUnit, RodaFonts.SmallSize, DeckPaint.BlueScale, new Point(LeftInset - 8, railY - 7), LeftInset - 10, TextAlignment.Right, bold: true);
            DeckPaint.Text(dc, this, rightUnit, RodaFonts.SmallSize, DeckPaint.BlueDim, new Point(w - RightInset + 8, railY - 7), RightInset - 10, TextAlignment.Left, bold: true);

            // glowing horizontal cyan dial rail
            dc.DrawLine(DeckPaint.Pen("#3A42DCFF", 4.2), new Point(LeftInset, railY), new Point(LeftInset + scale, railY));
            dc.DrawLine(DeckPaint.Pen("#6EE8FF", 1.2), new Point(LeftInset, railY), new Point(LeftInset + scale, railY));

            // fine graduated tick marks along the scale (50 subdivisions)
            var majorTick = DeckPaint.Pen("#80EEFF", 1.15);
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

            // upper needle glow behind the silkscreened cyan scale numbers
            if (pointer is double pBack)
            {
                dc.DrawLine(DeckPaint.Pen("#38FF7A18", 6.0), new Point(pBack, 2), new Point(pBack, railY));
                dc.DrawLine(DeckPaint.Pen("#88FF942E", 2.2), new Point(pBack, 2), new Point(pBack, railY));
            }

            // upper glowing cyan scale numbers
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
