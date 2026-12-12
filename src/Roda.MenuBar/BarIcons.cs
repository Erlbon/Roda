// Roda addition (10 Dec 2026, card 2616A). Licensed under the Apache License 2.0, like the rest of this tree. The
// menu bar's left side as icon buttons: about 30 DIP, in a thin box, the name in the tooltip. Desktop build only.
#if !RODAPE
using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using ManagedShell.ShellFolders;
using Roda.Common;

namespace Roda.MenuBar
{
    internal static class BarIcons
    {
        /// <summary>The bar is 29 DIP high; a button is 25 with 2 above and below.</summary>
        public const double ButtonHeight = 25;

        /// <summary>The thin set (12 Dec 2026): these icons are drawn on a 16 grid and shown 1.4 times as large, so the
        /// line is divided by the same to come out at IconLine.Width on the bar.</summary>
        private const double ThinLine = IconLine.Width / 1.4;

        private static readonly Thickness ButtonMargin = new Thickness(BarLayout.IconButtonGap / 2, 2, BarLayout.IconButtonGap / 2, 2);

        /// <summary>Turns a left-side word menu into an icon button: its drawn icon alone (the icon the theme may have
        /// hidden shows now), the name as tooltip and screen-reader name. The menu opens as before.</summary>
        public static void MakeIconButton(MenuItem item, string name)
        {
            if (item == null) return;
            Path icon = FirstPath(item.Header);
            if (icon == null) return;
            if (icon.Parent is Panel parent) parent.Children.Remove(icon);
            icon.ClearValue(UIElement.VisibilityProperty);
            icon.Margin = new Thickness(0);
            icon.LayoutTransform = new ScaleTransform(1.4, 1.4);
            icon.StrokeThickness = ThinLine;   // the thin set (12 Dec 2026)
            // round like the wheel and the gear beside them (11 Dec 2026)
            icon.StrokeLineJoin = PenLineJoin.Round;
            icon.StrokeStartLineCap = icon.StrokeEndLineCap = PenLineCap.Round;
            icon.HorizontalAlignment = HorizontalAlignment.Center;
            icon.VerticalAlignment = VerticalAlignment.Center;
            item.Header = icon;
            StyleButton(item, name);
        }

        /// <summary>The Roda menu's button: the wheel in the menu bar's text colour (MenuItemForeground), like the words. Roda change
        /// (10 Dec 2026, 2593A, replacing 2593B): it was in the highlight colour; Erlend, "I thought the roda icon was
        /// going to turn white?", then "Yes, white". Orange is kept for the things that matter. 11 Dec 2026: the
        /// loading screen's wheel with eight spokes, as large as the icons beside it.</summary>
        public static void MakeWheelButton(MenuItem item, string name)
        {
            if (item == null) return;
            var canvas = new Canvas { Width = 69, Height = 69 };
            var rim = new Ellipse { Width = 69, Height = 69, StrokeThickness = 7 };   // rim's middle at 31
            rim.SetResourceReference(Shape.StrokeProperty, "MenuItemForeground");
            var lines = new GeometryGroup();
            for (int i = 0; i < 8; i++)
            {
                double a = (i + 0.5) * Math.PI / 4;
                lines.Children.Add(new LineGeometry(new Point(34.5 + 5 * Math.Cos(a), 34.5 + 5 * Math.Sin(a)),
                                                    new Point(34.5 + 29 * Math.Cos(a), 34.5 + 29 * Math.Sin(a))));
            }
            var spokes = new Path { Data = lines, StrokeThickness = 4.2 };
            spokes.SetResourceReference(Shape.StrokeProperty, "MenuItemForeground");
            var hub = new Ellipse { Width = 16, Height = 16 };
            hub.SetResourceReference(Shape.FillProperty, "MenuItemForeground");
            Canvas.SetLeft(hub, 26.5); Canvas.SetTop(hub, 26.5);
            canvas.Children.Add(rim); canvas.Children.Add(spokes); canvas.Children.Add(hub);
            item.Header = new Viewbox { Width = 19, Height = 19, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Child = canvas };
            StyleButton(item, name);
        }

        /// <summary>A folder (or drive) on the bar: a folder outline with a mark inside, by 2616A: a page for Documents, an
        /// arrow for Downloads, the first letter for a folder of the user's own.</summary>
        public static void MakeFolderButton(MenuItem item, ShellFolder folder, bool drive)
        {
            if (item == null || folder == null) return;
            string name = folder.DisplayName ?? "";
            item.HeaderTemplate = null;
            item.Header = drive ? DriveIcon() : FolderIcon(BarLayout.MarkFor(folder.Path, name, DocumentsPath, DownloadsPath));
            StyleButton(item, name);
        }

        public static void StyleButton(MenuItem item, string name)
        {
            item.ToolTip = name;
            AutomationProperties.SetName(item, name);
            item.Width = BarLayout.IconButtonWidth;
            item.MinWidth = BarLayout.IconButtonWidth;   // a minimum: flat needs room (Erlend, 11 Dec 2026)
            item.Height = ButtonHeight;
            item.Padding = new Thickness(0);
            item.Margin = ButtonMargin;
            item.HorizontalContentAlignment = HorizontalAlignment.Center;
            item.VerticalContentAlignment = VerticalAlignment.Center;
            FlatMenuButton.Box(item);
        }

        private static Path FirstPath(object header)
        {
            if (header is Path p) return p;
            if (header is Panel panel)
                foreach (UIElement child in panel.Children)
                    if (child is Path found) return found;
            return null;
        }

        private static void BindStroke(Shape shape)
        {
            shape.SetBinding(Shape.StrokeProperty, new System.Windows.Data.Binding("Foreground")
            {
                RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.FindAncestor, typeof(MenuItem), 1),
            });
        }

        private const string FolderOutline = "M2.7,3.5 h2.9 q0.5,0 0.85,0.35 l1.15,1.15 h5.7 a1.2,1.2 0 0 1 1.2,1.2 v6.1 a1.2,1.2 0 0 1 -1.2,1.2 h-10.6 a1.2,1.2 0 0 1 -1.2,-1.2 v-7.6 a1.2,1.2 0 0 1 1.2,-1.2 z";

        private static UIElement FolderIcon(FolderMark mark)
        {
            var grid = new Grid { Width = 23, Height = 21, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var outline = new Path { Data = Geometry.Parse(FolderOutline), StrokeThickness = ThinLine, Width = 16, Height = 16, Stretch = Stretch.None, SnapsToDevicePixels = true, LayoutTransform = new ScaleTransform(1.4, 1.4), StrokeLineJoin = PenLineJoin.Round };
            BindStroke(outline);
            grid.Children.Add(outline);
            switch (mark.Kind)
            {
                case FolderMarkKind.Page:
                    grid.Children.Add(MarkPath("M5.7,6.6 h3.2 l1.6,1.6 v3.9 h-4.8 z", 1.0));
                    break;
                case FolderMarkKind.Arrow:
                    grid.Children.Add(MarkPath("M8,6.7 v4.9 M6,9.9 l2,2 l2,-2", 1.2));
                    break;
                default:
                    var letter = new TextBlock
                    {
                        Text = mark.Letter,
                        FontSize = 11,
                        FontFamily = RodaFonts.Small,
                        FontWeight = FontWeights.Bold,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(0, 3, 0, 0),
                    };
                    letter.SetBinding(TextBlock.ForegroundProperty, new System.Windows.Data.Binding("Foreground")
                    {
                        RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.FindAncestor, typeof(MenuItem), 1),
                    });
                    grid.Children.Add(letter);
                    break;
            }
            return grid;
        }

        private static Path MarkPath(string data, double thickness)
        {
            var p = new Path { Data = Geometry.Parse(data), StrokeThickness = ThinLine, Width = 16, Height = 16, Stretch = Stretch.None, SnapsToDevicePixels = true, LayoutTransform = new ScaleTransform(1.4, 1.4), StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
            BindStroke(p);
            return p;
        }

        private static UIElement DriveIcon()
        {
            Path p = MarkPath("M2,10 h12 v3.5 h-12 z M2,10 l1.8,-5.5 h8.4 l1.8,5.5 M11.5,11.7 h.01", 1.2);
            p.HorizontalAlignment = HorizontalAlignment.Center;
            p.VerticalAlignment = VerticalAlignment.Center;
            return p;
        }

        // ---- this user's Documents and Downloads, to tell which folder gets the page and the arrow ----

        public static string DocumentsPath { get; } = SafeKnown(() => Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));

        public static string DownloadsPath { get; } = SafeKnown(() =>
        {
            Guid id = new Guid("374DE290-123F-4565-9164-39C4925E467B");
            return SHGetKnownFolderPath(ref id, 0, IntPtr.Zero, out string path) == 0 ? path : "";
        });

        private static string SafeKnown(Func<string> read)
        {
            try { return read() ?? ""; } catch { return ""; }
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SHGetKnownFolderPath(ref Guid rfid, uint dwFlags, IntPtr hToken, [MarshalAs(UnmanagedType.LPWStr)] out string ppszPath);
    }
}
#endif
