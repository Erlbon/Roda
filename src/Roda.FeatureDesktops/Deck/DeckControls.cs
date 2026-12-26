// Roda addition (26 Dec 2026, 4346A-4348B). Licensed under the Apache License 2.0. The drawn parts of the Media room's
// deck: photorealistic walnut side cheeks, brushed-aluminum bezel, backlit cyan VU meters with 60 fps needles,
// lathe-turned aluminum master volume wheel, sleek dark-anodized 1970s under-glass push-bars, and the illuminated
// receiver dial. Keeps the 1970s silver-face receiver aesthetic in every theme.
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
        public static readonly Brush SilverTopOverlay = Gradient(90, ("#28FFFFFF", 0), ("#08FFFFFF", 0.5), ("#16000000", 1));
        public static readonly Brush SilverChinOverlay = Gradient(90, ("#20FFFFFF", 0), ("#08FFFFFF", 0.35), ("#10000000", 0.72), ("#2E000000", 1));
        public static readonly Brush WoodTopLip = Gradient(90, ("#6D3E1F", 0), ("#4D2A13", 0.65), ("#2A1407", 1));
        public static readonly Brush GlassBack = Gradient(90, ("#06090B", 0), ("#0B1217", 0.52), ("#070A0D", 1));
        public static readonly Brush GlassSheen = Gradient(90, ("#18FFFFFF", 0), ("#06FFFFFF", 0.55), ("#00FFFFFF", 1));
        public static readonly Brush GlassChrome = Gradient(90, ("#F6F5F0", 0), ("#CECCC5", 0.45), ("#929089", 1));
        public static readonly Brush GlassBezel = Solid("#111417");
        public static readonly Brush StripLegend = Gradient(90, ("#3A3E44", 0), ("#2B2F34", 0.52), ("#202328", 1));
        public static readonly Brush StripBack = Gradient(90, ("#191C20", 0), ("#13161A", 0.55), ("#0E1013", 1));
        public static readonly Brush ChassisBottom = Solid("#2A2926");
        public static readonly Brush Blue = Solid("#9CF2FF");
        public static readonly Brush BlueSoft = Solid("#66CEE9");
        public static readonly Brush BlueScale = Solid("#49D7FA");
        public static readonly Brush BlueDim = Solid("#3F7C94");
        public static readonly Brush Pointer = Solid("#FF9430");
        public static readonly Brush PointerCore = Solid("#FFE6AE");
        public static readonly Brush Ink = Solid("#1C1B18");
        public static readonly Brush InkMuted = Solid("#42403B");
        public static readonly Brush StripInk = Solid("#D6D5CE");
        public static readonly Brush StripInkDim = Solid("#9BA5AE");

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

        /// <summary>Crisp silkscreened 1970s hi-fi stereo transport glyphs drawn as pixel-sharp vector geometry (never font emoji).</summary>
        public static Geometry TransportGlyph(string kind)
        {
            var g = new StreamGeometry();
            using (StreamGeometryContext c = g.Open())
            {
                void TriLeft(double tipX, double baseX)
                {
                    c.BeginFigure(new Point(tipX, 4), true, true);
                    c.LineTo(new Point(baseX, 0.5), true, false);
                    c.LineTo(new Point(baseX, 7.5), true, false);
                }
                void TriRight(double baseX, double tipX)
                {
                    c.BeginFigure(new Point(baseX, 0.5), true, true);
                    c.LineTo(new Point(tipX, 4), true, false);
                    c.LineTo(new Point(baseX, 7.5), true, false);
                }
                void Rect(double x, double y, double w, double h)
                {
                    c.BeginFigure(new Point(x, y), true, true);
                    c.LineTo(new Point(x + w, y), true, false);
                    c.LineTo(new Point(x + w, y + h), true, false);
                    c.LineTo(new Point(x, y + h), true, false);
                }
                switch (kind)
                {
                    case "prev":
                        Rect(0, 0.5, 1.8, 7);
                        TriLeft(2.4, 7.8);
                        TriLeft(8.2, 13.6);
                        break;
                    case "rew":
                        TriLeft(0, 5.8);
                        TriLeft(6.2, 12.0);
                        break;
                    case "stop":
                        Rect(0.5, 0.5, 7, 7);
                        break;
                    case "playpause":
                        TriRight(0, 6.2);
                        Rect(8.4, 0.5, 2.0, 7);
                        Rect(11.6, 0.5, 2.0, 7);
                        break;
                    case "ff":
                        TriRight(0, 5.8);
                        TriRight(6.2, 12.0);
                        break;
                    case "next":
                        TriRight(0, 5.4);
                        TriRight(5.8, 11.2);
                        Rect(11.8, 0.5, 1.8, 7);
                        break;
                }
            }
            g.Freeze();
            return g;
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

    /// <summary>Custom WPF styles for the 1970s dark-anodized under-glass push-bars, illuminated band selectors, and
    /// brushed-silver fold button (zero stock Windows chrome).</summary>
    internal static class DeckStyles
    {
        public static readonly Style PushBar = BuildPushBar(loadAccent: false);
        public static readonly Style LoadPushBar = BuildPushBar(loadAccent: true);
        public static readonly Style BandPushBar = BuildBandPushBar();
        public static readonly Style FoldKey = BuildFoldKey();
        public static readonly Style GlassAction = BuildGlassAction();

        /// <summary>1970s sleek under-glass dark-anodized horizontal push-bar: silkscreen legend on the upper brushed
        /// gunmetal shelf, chamfered low-profile key bar recessed below, and clean dark breathing apron beneath.</summary>
        private static Style BuildPushBar(bool loadAccent)
        {
            var style = new Style(typeof(Button));
            style.Setters.Add(new Setter(Control.CursorProperty, Cursors.Hand));
            style.Setters.Add(new Setter(Control.ForegroundProperty, DeckPaint.StripInk));
            style.Setters.Add(new Setter(Control.FontFamilyProperty, RodaFonts.Small));
            style.Setters.Add(new Setter(Control.FontSizeProperty, RodaFonts.SmallSize));
            style.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.SemiBold));
            style.Setters.Add(new Setter(Control.SnapsToDevicePixelsProperty, true));

            var template = new ControlTemplate(typeof(Button));
            var root = new FrameworkElementFactory(typeof(DockPanel));
            root.SetValue(FrameworkElement.MarginProperty, new Thickness(0.5, 0, 0.5, 0));

            // Top silkscreen legend centered vertically inside the 18 DIP upper gunmetal legend shelf
            var legendBand = new FrameworkElementFactory(typeof(Border));
            legendBand.SetValue(DockPanel.DockProperty, Dock.Top);
            legendBand.SetValue(FrameworkElement.HeightProperty, 18.0);
            var labelHost = new FrameworkElementFactory(typeof(ContentPresenter)) { Name = "label" };
            labelHost.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            labelHost.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            legendBand.AppendChild(labelHost);
            root.AppendChild(legendBand);

            // Recessed key well + protruding chamfered dark anodized push-bar (sits cleanly above the 10 DIP lower breathing apron)
            var slot = new FrameworkElementFactory(typeof(Border));
            slot.SetValue(DockPanel.DockProperty, Dock.Top);
            slot.SetValue(Border.BackgroundProperty, DeckPaint.Solid("#060709"));
            slot.SetValue(Border.CornerRadiusProperty, new CornerRadius(1.5));
            slot.SetValue(Border.PaddingProperty, new Thickness(1));
            slot.SetValue(FrameworkElement.HeightProperty, 15.0);
            slot.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 1, 0, 0));

            var bar = new FrameworkElementFactory(typeof(Border)) { Name = "bar" };
            bar.SetValue(Border.CornerRadiusProperty, new CornerRadius(1.0));
            bar.SetValue(Border.BorderThicknessProperty, new Thickness(0.8, 1, 0.8, 1.5));
            bar.SetValue(Border.BorderBrushProperty, loadAccent
                ? DeckPaint.Gradient(90, ("#8AA2B0", 0), ("#2D3840", 0.55), ("#0E1216", 1))
                : DeckPaint.Gradient(90, ("#707780", 0), ("#2E3238", 0.55), ("#0C0E10", 1)));
            bar.SetValue(Border.BackgroundProperty, loadAccent
                ? DeckPaint.Gradient(90, ("#434E57", 0), ("#2E363D", 0.45), ("#1B2126", 1))
                : DeckPaint.Gradient(90, ("#3E434A", 0), ("#2A2E33", 0.48), ("#181B1E", 1)));
            slot.AppendChild(bar);
            root.AppendChild(slot);

            // Transparent filler so the whole 44 DIP column (including breathing room below) stays cleanly clickable
            var apron = new FrameworkElementFactory(typeof(Border));
            apron.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            root.AppendChild(apron);
            template.VisualTree = root;

            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Control.ForegroundProperty, DeckPaint.Solid("#F4F8FA")));
            hover.Setters.Add(new Setter(Border.BackgroundProperty, loadAccent
                ? DeckPaint.Gradient(90, ("#566672", 0), ("#3D4852", 0.5), ("#273038", 1))
                : DeckPaint.Gradient(90, ("#50565E", 0), ("#393E45", 0.5), ("#25292E", 1)), "bar"));
            hover.Setters.Add(new Setter(Border.BorderBrushProperty, DeckPaint.Solid("#959FA9"), "bar"));
            template.Triggers.Add(hover);

            var pressed = new Trigger { Property = ButtonBase.IsPressedProperty, Value = true };
            pressed.Setters.Add(new Setter(Border.BackgroundProperty, DeckPaint.Gradient(90, ("#16191D", 0), ("#24282E", 1)), "bar"));
            pressed.Setters.Add(new Setter(Border.BorderThicknessProperty, new Thickness(0.8, 1.8, 0.8, 0.6), "bar"));
            pressed.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(0, 1, 0, 0), "bar"));
            template.Triggers.Add(pressed);

            style.Setters.Add(new Setter(Control.TemplateProperty, template));
            return style;
        }

        /// <summary>Illuminated 1970s RadioButton push-bar for RADIO / FILE / TV: silkscreen label + jewel emerald pilot
        /// lamp on the upper gunmetal shelf, chamfered dark push-bar below, and breathing space underneath. Reacts to Checked.</summary>
        private static Style BuildBandPushBar()
        {
            var style = new Style(typeof(RadioButton));
            style.Setters.Add(new Setter(Control.CursorProperty, Cursors.Hand));
            style.Setters.Add(new Setter(Control.ForegroundProperty, DeckPaint.StripInkDim));
            style.Setters.Add(new Setter(Control.FontFamilyProperty, RodaFonts.Small));
            style.Setters.Add(new Setter(Control.FontSizeProperty, RodaFonts.SmallSize));
            style.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.SemiBold));
            style.Setters.Add(new Setter(Control.SnapsToDevicePixelsProperty, true));

            var template = new ControlTemplate(typeof(RadioButton));
            var root = new FrameworkElementFactory(typeof(DockPanel));
            root.SetValue(FrameworkElement.MarginProperty, new Thickness(0.5, 0, 0.5, 0));

            // Top row inside the 18 DIP upper gunmetal legend shelf: circular bezel pilot lamp + crisp silkscreen label
            var legendBand = new FrameworkElementFactory(typeof(Border));
            legendBand.SetValue(DockPanel.DockProperty, Dock.Top);
            legendBand.SetValue(FrameworkElement.HeightProperty, 18.0);

            var topRow = new FrameworkElementFactory(typeof(StackPanel));
            topRow.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
            topRow.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            topRow.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);

            var halo = new FrameworkElementFactory(typeof(Border)) { Name = "ledHalo" };
            halo.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            halo.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 5, 0));
            halo.SetValue(Border.CornerRadiusProperty, new CornerRadius(4.5));
            halo.SetValue(Border.PaddingProperty, new Thickness(1));
            halo.SetValue(Border.BackgroundProperty, Brushes.Transparent);

            var dot = new FrameworkElementFactory(typeof(Border)) { Name = "led" };
            dot.SetValue(FrameworkElement.WidthProperty, 5.5);
            dot.SetValue(FrameworkElement.HeightProperty, 5.5);
            dot.SetValue(Border.CornerRadiusProperty, new CornerRadius(2.75));
            dot.SetValue(Border.BorderThicknessProperty, new Thickness(0.7));
            dot.SetValue(Border.BorderBrushProperty, DeckPaint.Solid("#555D66"));
            dot.SetValue(Border.BackgroundProperty, DeckPaint.Solid("#23282D"));
            halo.AppendChild(dot);
            topRow.AppendChild(halo);

            var labelHost = new FrameworkElementFactory(typeof(ContentPresenter));
            labelHost.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            topRow.AppendChild(labelHost);
            legendBand.AppendChild(topRow);
            root.AppendChild(legendBand);

            // Recessed slot + dark anodized push-bar (latches subtly inward with emerald/cyan edge when active)
            var slot = new FrameworkElementFactory(typeof(Border));
            slot.SetValue(DockPanel.DockProperty, Dock.Top);
            slot.SetValue(Border.BackgroundProperty, DeckPaint.Solid("#060709"));
            slot.SetValue(Border.CornerRadiusProperty, new CornerRadius(1.5));
            slot.SetValue(Border.PaddingProperty, new Thickness(1));
            slot.SetValue(FrameworkElement.HeightProperty, 15.0);
            slot.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 1, 0, 0));

            var bar = new FrameworkElementFactory(typeof(Border)) { Name = "bar" };
            bar.SetValue(Border.CornerRadiusProperty, new CornerRadius(1.0));
            bar.SetValue(Border.BorderThicknessProperty, new Thickness(0.8, 1, 0.8, 1.5));
            bar.SetValue(Border.BorderBrushProperty, DeckPaint.Gradient(90, ("#707780", 0), ("#2E3238", 0.55), ("#0C0E10", 1)));
            bar.SetValue(Border.BackgroundProperty, DeckPaint.Gradient(90, ("#3E434A", 0), ("#2A2E33", 0.48), ("#181B1E", 1)));
            slot.AppendChild(bar);
            root.AppendChild(slot);

            var apron = new FrameworkElementFactory(typeof(Border));
            apron.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            root.AppendChild(apron);
            template.VisualTree = root;

            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Control.ForegroundProperty, DeckPaint.Solid("#E6F2F8")));
            hover.Setters.Add(new Setter(Border.BackgroundProperty, DeckPaint.Gradient(90, ("#50565E", 0), ("#393E45", 0.5), ("#25292E", 1)), "bar"));
            template.Triggers.Add(hover);

            var active = new Trigger { Property = ToggleButton.IsCheckedProperty, Value = true };
            active.Setters.Add(new Setter(Control.ForegroundProperty, DeckPaint.Solid("#E2FAFF")));
            active.Setters.Add(new Setter(Border.BackgroundProperty, DeckPaint.Solid("#5550F088"), "ledHalo"));
            active.Setters.Add(new Setter(Border.BackgroundProperty, DeckPaint.Solid("#5CF28E"), "led"));
            active.Setters.Add(new Setter(Border.BorderBrushProperty, DeckPaint.Solid("#9CFFB9"), "led"));
            active.Setters.Add(new Setter(Border.BackgroundProperty, DeckPaint.Gradient(90, ("#1B2B33", 0), ("#24353E", 0.55), ("#19252C", 1)), "bar"));
            active.Setters.Add(new Setter(Border.BorderThicknessProperty, new Thickness(0.8, 1.6, 0.8, 0.8), "bar"));
            active.Setters.Add(new Setter(Border.BorderBrushProperty, DeckPaint.Solid("#49A8C6"), "bar"));
            template.Triggers.Add(active);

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
            var dotCenter = new Point(5.5, h / 2);
            if (_lit)
            {
                var dotGlow = new RadialGradientBrush(Color.FromArgb(0x88, _onColor.R, _onColor.G, _onColor.B), Color.FromArgb(0, _onColor.R, _onColor.G, _onColor.B));
                dc.DrawEllipse(dotGlow, null, dotCenter, 6.0, 6.0);
                var dotFill = new SolidColorBrush(_onColor);
                dotFill.Freeze();
                dc.DrawEllipse(dotFill, null, dotCenter, 2.4, 2.4);
            }
            else
            {
                var dotOff = new SolidColorBrush(_offColor);
                dotOff.Freeze();
                dc.DrawEllipse(dotOff, DeckPaint.Pen("#263038", 0.6), dotCenter, 2.2, 2.2);
            }
            var brush = new SolidColorBrush(_lit ? Color.FromRgb(0xD4, 0xE6, 0xEE) : _offColor);
            brush.Freeze();
            DeckPaint.Text(dc, this, _text, RodaFonts.SmallSize, brush, new Point(12, 1), Math.Max(1, w - 12), TextAlignment.Left, bold: true);
        }
    }

    /// <summary>A photorealistic machined solid-aluminum hi-fi rotary knob, 0 to 1: drag up/down or left/right, the wheel,
    /// the arrow keys; a double click puts it in the middle. Dimmed when it cannot work just now (4348B).</summary>
    internal sealed class Knob : FrameworkElement
    {
        private double _value = 0.5, _fromX, _fromY, _grabbed;
        private bool _hover;

        /// <summary>The person turned it.</summary>
        public event Action<double> Turned;

        /// <summary>Set for a knob that turns round and round: each step is -1 or 1.</summary>
        public Action<int> Step { get; set; }

        /// <summary>True when mounted on the dark blackout glass rather than the silver faceplate.</summary>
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
                _value = (_value + (by > 0 ? 0.04 : -0.04) + 1) % 1;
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
            double angleDeg = -135 + 270 * _value;

            // Multi-layered stationary studio cast shadow onto the blackout glass / panel
            var softShadow = new SolidColorBrush(Color.FromArgb(OnGlass ? (byte)0xB0 : (byte)0x44, 0, 0, 0));
            var tightShadow = new SolidColorBrush(Color.FromArgb(OnGlass ? (byte)0xD8 : (byte)0x68, 0, 0, 0));
            dc.DrawEllipse(softShadow, null, new Point(c.X + 2.4, c.Y + 3.4), r - 0.6, r - 0.6);
            dc.DrawEllipse(tightShadow, null, new Point(c.X + 0.9, c.Y + 1.4), r - 1.0, r - 1.0);

            // Rotate the entire knurled machined-aluminum knob cylinder + milled index groove as one rigid solid
            dc.PushTransform(new RotateTransform(angleDeg, c.X, c.Y));
            if (DeckAssets.KnobMetal != null)
                dc.DrawImage(DeckAssets.KnobMetal, new Rect(0.5, 0.5, Width - 1, Height - 1));
            else
                dc.DrawEllipse(DeckPaint.Solid("#C8C6BE"), DeckPaint.Pen("#55534D", 1), c, r - 1, r - 1);

            double capR = r * 0.72;
            var p0 = new Point(c.X, c.Y - capR * 0.28);
            var p1 = new Point(c.X, c.Y - capR * 1.02);
            dc.DrawLine(DeckPaint.Pen("#99FFFFFF", 1.0), new Point(p0.X + 0.9, p0.Y), new Point(p1.X + 0.9, p1.Y));
            dc.DrawLine(DeckPaint.Pen("#181714", 2.2), p0, p1);
            dc.Pop();

            // Stationary overhead studio lighting veil so light stays grounded from top-left while the knurled metal spins
            var lightVeil = DeckPaint.DiagGradient(new Point(0.15, 0.1), new Point(0.88, 0.9),
                ("#26FFFFFF", 0), ("#00FFFFFF", 0.45), ("#00000000", 0.58), ("#2A000000", 1));
            dc.DrawEllipse(lightVeil, null, c, r - 0.8, r - 0.8);

            if (_hover)
                dc.DrawEllipse(DeckPaint.Solid("#1AFFFFFF"), null, c, r - 2.5, r - 2.5);

            if (IsKeyboardFocused)
                dc.DrawEllipse(null, DeckPaint.Pen("#3FA4C4", 1.4), c, r - 0.5, r - 0.5);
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
            Width = 112;
            Height = 58;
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
            dc.DrawRoundedRectangle(DeckPaint.Solid("#2C34D4FF"), null, new Rect(-2.5, -2.5, w + 5, h + 5), 4, 4);

            if (DeckAssets.VuMeter != null)
                dc.DrawImage(DeckAssets.VuMeter, new Rect(0, 0, w, h));
            else
                dc.DrawRoundedRectangle(DeckPaint.Solid("#44C8EA"), null, new Rect(0, 0, w, h), 2, 2);

            var inner = new Rect(6, 5, w - 12, h - 10);
            dc.PushClip(new RectangleGeometry(inner, 1.5, 1.5));

            var pivot = new Point(w * 0.5, h + 15);
            double needleDeg = -37.5 + 75.0 * _needle;
            double needleRad = needleDeg * Math.PI / 180;
            var way = new Vector(Math.Sin(needleRad), -Math.Cos(needleRad));
            var perp = new Vector(-way.Y, way.X);
            Point tip = pivot + way * (h - 2.5);

            var shadowOffset = new Vector(1.8, 1.5);
            dc.DrawLine(DeckPaint.Pen("#3A001824", 2.1), pivot + shadowOffset, tip + shadowOffset);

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

            dc.DrawEllipse(DeckPaint.Gradient(90, ("#48525A", 0), ("#14181C", 1)), DeckPaint.Pen("#182026", 0.6), new Point(w / 2, h - 5), 8.5, 5.0);
            dc.Pop();
        }
    }

    /// <summary>The illuminated vintage receiver dial scale with glowing cyan numerals, fine graduated ticks, station/channel
    /// names or track clock, and a warm amber vertical needle (4345C).</summary>
    internal sealed class Dial : FrameworkElement
    {
        private const double LeftInset = 44, RightInset = 56;
        private static readonly string[] FileCounter = { "000", "100", "200", "300", "400", "500", "600", "700", "800", "900", "1000" };

        private IReadOnlyList<string> _names = Array.Empty<string>();
        private DialBand _band = DialBand.Tape;
        private int _current = -1;
        private int? _dragIndex;
        private double? _hoverAlong;
        private double _position, _length, _signal;
        private bool _byName, _dragging, _hasMedia, _isPlaying;
        private string _empty;

        /// <summary>A point of the scale was chosen on a position dial: the seconds there.</summary>
        public event Action<double> Wound;

        /// <summary>A station or channel was tuned on the neon dial: its index in the list.</summary>
        public event Action<int> Tuned;

        /// <summary>Mouse wheel fine-tuning over the neon dial: -1 or +1 step.</summary>
        public event Action<int> Stepped;

        public Dial()
        {
            Height = 48;
            Cursor = Cursors.Hand;
            AutomationProperties.SetName(this, "Dial");
        }

        public void FeedSignal(double level)
        {
            if (!_byName || !_isPlaying)
            {
                if (_signal > 0) { _signal = 0; InvalidateVisual(); }
                return;
            }
            double target = level <= 0.002 ? 0.15 : Math.Clamp(0.2 + 0.8 * (1 + Math.Log10(level) / 2), 0.15, 1);
            if (Math.Abs(target - _signal) < 0.04) return;
            _signal = _signal + (target - _signal) * 0.35;
            InvalidateVisual();
        }

        public void ShowPosition(double position, double length, bool canWind, string empty, bool hasMedia = false)
        {
            _band = DialBand.Tape;
            _byName = false;
            _isPlaying = false;
            _position = position;
            _length = length;
            _empty = empty;
            _hasMedia = hasMedia;
            Cursor = canWind && length > 0 ? Cursors.Hand : Cursors.Arrow;
            IsHitTestVisible = canWind && length > 0;
            InvalidateVisual();
        }

        public void ShowNames(DialBand band, IReadOnlyList<string> names, int current, string empty, bool isPlaying = false)
        {
            _band = band;
            _byName = true;
            _names = names;
            _current = current;
            _empty = empty;
            _hasMedia = names.Count > 0;
            _isPlaying = isPlaying;
            Cursor = names.Count > 0 ? Cursors.Hand : Cursors.Arrow;
            IsHitTestVisible = names.Count > 0;
            InvalidateVisual();
        }

        private double Along(MouseEventArgs e) => Math.Clamp((e.GetPosition(this).X - LeftInset) / Math.Max(1, ActualWidth - LeftInset - RightInset), 0, 1);

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            e.Handled = true;
            if (_byName)
            {
                if (_names.Count == 0) return;
                _dragging = CaptureMouse();
                _dragIndex = DeckRules.BandIndex(Along(e), _names.Count);
                InvalidateVisual();
                return;
            }
            _dragging = CaptureMouse();
            _position = Along(e) * _length;
            InvalidateVisual();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            double along = Along(e);
            if (_dragging)
            {
                if (_byName) _dragIndex = DeckRules.BandIndex(along, _names.Count);
                else _position = along * _length;
                _hoverAlong = along;
                InvalidateVisual();
                return;
            }
            _hoverAlong = along;
            InvalidateVisual();
        }

        protected override void OnMouseLeave(MouseEventArgs e)
        {
            if (!_dragging && _hoverAlong != null)
            {
                _hoverAlong = null;
                InvalidateVisual();
            }
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            if (!_dragging) return;
            _dragging = false;
            ReleaseMouseCapture();
            if (_byName)
            {
                int target = _dragIndex ?? DeckRules.BandIndex(Along(e), _names.Count);
                _dragIndex = null;
                InvalidateVisual();
                if (target >= 0) Tuned?.Invoke(target);
                return;
            }
            Wound?.Invoke(_position);
        }

        protected override void OnMouseWheel(MouseWheelEventArgs e)
        {
            if (!_byName && _length <= 0) return;
            if (_byName && _names.Count == 0) return;
            Stepped?.Invoke(e.Delta > 0 ? 1 : -1);
            e.Handled = true;
        }

        /// <summary>True while the pointer is held: the song's own position does not move it then.</summary>
        public bool Held => _dragging;

        private static string IndexMark(string name)
        {
            if (string.IsNullOrEmpty(name)) return "·";
            char ch = char.ToUpperInvariant(name[0]);
            return char.IsLetter(ch) ? ch.ToString() : char.IsDigit(ch) ? "0-9" : "·";
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth;
            double scale = Math.Max(1, w - LeftInset - RightInset);
            double railY = 24;
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, Height));

            var halo = DeckPaint.Gradient(90, ("#0038D8FF", 0), ("#2038D8FF", 0.5), ("#0038D8FF", 1));
            dc.DrawRectangle(halo, null, new Rect(LeftInset - 8, railY - 12, scale + 16, 24));

            int activeIndex = _byName && _names.Count > 0
                ? Math.Clamp(_dragIndex ?? _current, 0, _names.Count - 1)
                : -1;

            string leftUnit = _band == DialBand.Radio ? "FM" : _band == DialBand.Tv ? "TV" : "FILE";
            string rightUnit = _byName
                ? (_names.Count > 0 ? $"{activeIndex + 1}/{_names.Count}" : (_band == DialBand.Tv ? "IPTV" : "IPRD"))
                : (_length > 0 ? "TIME" : "CNT");
            DeckPaint.Text(dc, this, leftUnit, RodaFonts.SmallSize, DeckPaint.BlueScale, new Point(LeftInset - 8, railY - 7), LeftInset - 10, TextAlignment.Right, bold: true);
            DeckPaint.Text(dc, this, rightUnit, RodaFonts.SmallSize, DeckPaint.BlueSoft, new Point(w - RightInset + 8, railY - 7), RightInset - 10, TextAlignment.Left, bold: true, mono: _byName && _names.Count > 0);

            // Neon cyan rail
            dc.DrawLine(DeckPaint.Pen("#3A42DCFF", 4.2), new Point(LeftInset, railY), new Point(LeftInset + scale, railY));
            dc.DrawLine(DeckPaint.Pen("#6EE8FF", 1.2), new Point(LeftInset, railY), new Point(LeftInset + scale, railY));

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
                double top = major ? railY - 6.0 : half ? railY - 3.8 : railY - 2.4;
                double bot = major ? railY + 4.2 : railY + 2.0;
                dc.DrawLine(major ? majorTick : half ? midTick : fineTick, new Point(x, top), new Point(x, bot));
            }

            double? pointer = null;
            if (_byName && activeIndex >= 0)
            {
                pointer = LeftInset + DeckRules.BandPosition(activeIndex, _names.Count) * scale;
            }
            else if (!_byName && _length > 0)
            {
                pointer = LeftInset + scale * Math.Clamp(_position / _length, 0, 1);
            }
            else if (!_byName && _hasMedia)
            {
                pointer = LeftInset;
            }

            // Live carrier-lock glow around the tuned spot on RADIO / TV while playing
            if (_byName && _isPlaying && pointer is double pSig)
            {
                double span = 18 + 26 * _signal;
                double x0 = Math.Max(LeftInset, pSig - span);
                double x1 = Math.Min(LeftInset + scale, pSig + span);
                dc.DrawLine(DeckPaint.Pen("#554EF2B8", 5.2), new Point(x0, railY), new Point(x1, railY));
                dc.DrawLine(DeckPaint.Pen("#B096FFDC", 1.8), new Point(x0, railY), new Point(x1, railY));
            }

            // Amber vertical needle upper shaft behind scale numerals
            if (pointer is double pBack)
            {
                dc.DrawLine(DeckPaint.Pen("#38FF7A18", 6.0), new Point(pBack, 1), new Point(pBack, railY));
                dc.DrawLine(DeckPaint.Pen("#88FF942E", 2.2), new Point(pBack, 1), new Point(pBack, railY));
            }

            // Upper scale markings: real data on every band
            int labelStep = scale < 460 ? 2 : 1;
            if (_byName)
            {
                if (_names.Count > 0)
                {
                    int stops = Math.Min(majorDivs, Math.Max(1, _names.Count - 1));
                    for (int i = 0; i <= stops; i += labelStep)
                    {
                        double frac = stops == 0 ? 0.5 : (double)i / stops;
                        int idx = DeckRules.BandIndex(frac, _names.Count);
                        double x = LeftInset + scale * frac;
                        string mark = _band == DialBand.Radio && _names.Count > 12
                            ? IndexMark(_names[idx])
                            : (idx + 1).ToString();
                        DeckPaint.Text(dc, this, mark, RodaFonts.SmallSize, DeckPaint.Blue, new Point(x, 2), 40, TextAlignment.Center, bold: true, mono: true);
                    }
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
                    DeckPaint.Text(dc, this, DeckRules.Clock(_length * frac), RodaFonts.SmallSize, DeckPaint.Blue, new Point(x, 2), 52, align, bold: true, mono: true);
                }
            }
            else
            {
                for (int i = 0; i < FileCounter.Length; i += labelStep)
                {
                    double x = LeftInset + scale * i / (FileCounter.Length - 1);
                    DeckPaint.Text(dc, this, FileCounter[i], RodaFonts.SmallSize, DeckPaint.BlueSoft, new Point(x, 2), 38, TextAlignment.Center, bold: true, mono: true);
                }
            }

            // Hover hairline cursor when scanning along the neon line
            if (!_dragging && _hoverAlong is double hAlong && (_byName ? _names.Count > 0 : _length > 0))
            {
                double hx = LeftInset + scale * hAlong;
                dc.DrawLine(DeckPaint.Pen("#66A8F4FF", 1.2), new Point(hx, railY - 8), new Point(hx, railY + 8));
            }

            // Lower dial readout: live drag/hover preview OR neighboring stations / elapsed & total clock
            if (_byName && _names.Count > 0)
            {
                int? previewIdx = _dragging ? _dragIndex : (_hoverAlong is double ha ? DeckRules.BandIndex(ha, _names.Count) : (int?)null);
                if (previewIdx is int pi && pi >= 0 && pi < _names.Count)
                {
                    double px = LeftInset + scale * (_dragging ? DeckRules.BandPosition(pi, _names.Count) : _hoverAlong.Value);
                    string prefix = _band == DialBand.Tv ? $"CH {pi + 1}" : $"#{pi + 1}";
                    string label = $"{prefix} · {_names[pi]}";
                    double boxW = Math.Min(scale, 280);
                    double cx = Math.Clamp(px, LeftInset + boxW / 2, LeftInset + scale - boxW / 2);
                    dc.DrawLine(DeckPaint.Pen(_dragging ? "#FFAA4C" : "#6EE8FF", 1.2), new Point(px, railY), new Point(px, railY + 6));
                    DeckPaint.Text(dc, this, label, RodaFonts.NoteSize,
                        _dragging ? DeckPaint.PointerCore : DeckPaint.Solid("#E2FAFF"),
                        new Point(cx, 31), boxW, TextAlignment.Center, bold: true);
                }
                else
                {
                    var (first, shown) = DeckRules.DialWindow(_names.Count, activeIndex);
                    var dropPen = DeckPaint.Pen("#46B8DA", 1.0);
                    for (int i = 0; i < shown; i++)
                    {
                        double x = LeftInset + DeckRules.StationAt(i, shown) * scale;
                        bool selected = first + i == activeIndex;
                        dc.DrawLine(selected ? DeckPaint.Pen("#FFAA4C", 1.4) : dropPen, new Point(x, railY), new Point(x, railY + 6));
                        DeckPaint.Text(dc, this, _names[first + i], RodaFonts.NoteSize,
                            selected ? DeckPaint.Solid("#E2FAFF") : DeckPaint.BlueSoft,
                            new Point(x, 31), Math.Max(20, scale / shown - 8), TextAlignment.Center, bold: selected);
                    }
                }
            }
            else if (!_byName && _length > 0 && pointer is double pProg)
            {
                dc.DrawLine(DeckPaint.Pen("#7064ECFF", 3.2), new Point(LeftInset, railY), new Point(pProg, railY));
                DeckPaint.Text(dc, this, DeckRules.Clock(_position), RodaFonts.NoteSize, DeckPaint.Solid("#D4F8FF"), new Point(LeftInset, 31), 90, TextAlignment.Left, bold: true, mono: true);
                DeckPaint.Text(dc, this, DeckRules.Clock(_length), RodaFonts.NoteSize, DeckPaint.BlueSoft, new Point(LeftInset + scale, 31), 90, TextAlignment.Right, mono: true);
                if (!_dragging && _hoverAlong is double ha)
                {
                    double hx = LeftInset + scale * ha;
                    double cx = Math.Clamp(hx, LeftInset + 84, LeftInset + scale - 84);
                    DeckPaint.Text(dc, this, DeckRules.Clock(ha * _length), RodaFonts.NoteSize, DeckPaint.PointerCore, new Point(cx, 31), 64, TextAlignment.Center, bold: true, mono: true);
                }
            }

            if (_byName ? _names.Count == 0 : _length <= 0)
            {
                if (!string.IsNullOrEmpty(_empty))
                    DeckPaint.Text(dc, this, DisplayString.Translate(_empty), RodaFonts.NoteSize, DeckPaint.BlueSoft, new Point(LeftInset + scale / 2, 31), scale, TextAlignment.Center, mono: !_byName);
            }

            // Glowing amber needle head on top of the neon rail
            if (pointer is double p)
            {
                dc.DrawLine(DeckPaint.Pen("#48FF7A18", 6.5), new Point(p, railY - 6), new Point(p, railY + 8));
                dc.DrawLine(DeckPaint.Pen("#CCFF942E", 2.8), new Point(p, railY - 6), new Point(p, railY + 7));
                dc.DrawLine(DeckPaint.Pen("#FFE7B0", 1.3), new Point(p, railY - 5), new Point(p, railY + 6));
                dc.DrawEllipse(DeckPaint.PointerCore, DeckPaint.Pen("#FF8820", 1.2), new Point(p, railY), 2.5, 2.5);
            }
        }
    }
}
#endif
