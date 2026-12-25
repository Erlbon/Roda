// Roda addition (new file, 9 Dec 2026). Licensed under the Apache License 2.0.
// The "Screen grabs" block: while the panel is pinned open, a copied grab lands here instead of in the corner picture
// (PanelGrabs.cs has the rules). Each entry: a thumbnail, the program's name and the time, "Save..." (the grabber's
// Save As box, 923), "Copy text" (the text extractor, where Windows has a reader) and an x. The last 3, newest on top; "Clear" empties the block, which hides when empty. Kept only
// while Roda runs. Colours are the theme's brushes only.

using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Shapes;
using Roda.Common.Localization;

namespace Roda.ActionCentre
{
    public partial class PanelWindow
    {
        private const double GrabThumbWidth = 112, GrabThumbHeight = 63;

        private readonly List<PanelGrab> _grabs = new List<PanelGrab>();

        /// <summary>Puts a grab on top of the block; the oldest beyond 3 leaves (and is released).</summary>
        public void AddGrab(PanelGrab grab)
        {
            if (grab == null) return;
            foreach (PanelGrab old in PanelGrabRules.AddNewest(_grabs, grab)) old.Release();
            RefreshGrabs();
        }

        /// <summary>Releases every grab (Clear, or the panel closing for good when Roda ends).</summary>
        public void ClearGrabs()
        {
            foreach (PanelGrab g in _grabs) g.Release();
            _grabs.Clear();
            RefreshGrabs();
        }

        private void RemoveGrab(PanelGrab grab)
        {
            if (!_grabs.Remove(grab)) return;
            grab.Release();
            RefreshGrabs();
        }

        private void RefreshGrabs()
        {
            if (_grabs.Count == 0)
            {
                GrabsHost.Child = null;
                GrabsHost.Visibility = Visibility.Collapsed;
                return;
            }

            var stack = new StackPanel();

            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 6), LastChildFill = true };
            var clear = new Button { Content = "Clear", ToolTip = "Remove the screen grabs from the panel" };
            clear.SetResourceReference(StyleProperty, "RodaLinkButton");
            clear.Click += (s, e) => ClearGrabs();
            DockPanel.SetDock(clear, Dock.Right);
            head.Children.Add(clear);
            var title = new TextBlock { Text = "Screen grabs", FontSize = Roda.Common.RodaFonts.NoteSize, VerticalAlignment = VerticalAlignment.Center };
            title.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarMuted");
            head.Children.Add(title);
            stack.Children.Add(head);

            DateTime now = DateTime.Now;
            for (int i = 0; i < _grabs.Count; i++)
                stack.Children.Add(GrabRow(_grabs[i], now, last: i == _grabs.Count - 1));

            GrabsHost.Child = stack;
            GrabsHost.Visibility = Visibility.Visible;
        }

        private UIElement GrabRow(PanelGrab grab, DateTime now, bool last)
        {
            var row = new DockPanel { Margin = new Thickness(0, 0, 0, last ? 0 : 8), LastChildFill = true };

            var frame = new Border
            {
                Width = GrabThumbWidth, Height = GrabThumbHeight, BorderThickness = new Thickness(1),
                VerticalAlignment = VerticalAlignment.Top,
                Child = new Image { Source = grab.Thumb, Stretch = Stretch.Uniform }
            };
            frame.SetBinding(ToolTipProperty, new Binding { Source = grab.Name });
            frame.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            frame.SetResourceReference(Border.BackgroundProperty, "RodaBarBack");
            if (grab.CopyUncompressed != null || grab.SaveAs != null)
            {
                var menu = new ContextMenu();
                if (grab.CopyUncompressed != null)
                {
                    var copyRaw = new MenuItem { Header = "Copy uncompressed" };
                    copyRaw.Click += (s, e) => grab.CopyUncompressed?.Invoke();
                    menu.Items.Add(copyRaw);
                }
                if (grab.SaveAs != null)
                {
                    if (menu.Items.Count > 0) menu.Items.Add(new Separator());
                    foreach (var (label, format) in new[] { ("Save as JPG...", "jpg"), ("Save as PNG...", "png"), ("Save as WebP...", "webp") })
                    {
                        string fmt = format;
                        var item = new MenuItem { Header = label };
                        item.Click += (s, e) => grab.SaveAs?.Invoke(fmt);
                        menu.Items.Add(item);
                    }
                }
                frame.ContextMenu = menu;
            }
            RenderOptions.SetBitmapScalingMode(frame.Child, BitmapScalingMode.HighQuality);
            DockPanel.SetDock(frame, Dock.Left);
            row.Children.Add(frame);

            var remove = new Button { Width = 28, Height = 28, VerticalAlignment = VerticalAlignment.Top, ToolTip = "Remove" };
            remove.SetResourceReference(StyleProperty, "StripButton");
            var x = new Path { Data = (Geometry)FindResource("IconClose"), Width = 12, Height = 12 };
            x.SetResourceReference(StyleProperty, "IconPath");
            remove.Content = x;
            remove.Click += (s, e) => RemoveGrab(grab);
            DockPanel.SetDock(remove, Dock.Right);
            row.Children.Add(remove);

            var text = new StackPanel { Margin = new Thickness(10, 0, 4, 0), VerticalAlignment = VerticalAlignment.Top };
            text.Children.Add(new TextBlock
            {
                Text = string.IsNullOrWhiteSpace(grab.Name) ? AutoTranslate.Text("Screen grab") : grab.Name,
                FontSize = Roda.Common.RodaFonts.MediumSize, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = grab.Name
            });
            AutoTranslate.SetKeep(text.Children[0], true);
            var when = new TextBlock { Text = PanelGrabRules.WhenText(grab.Taken, now), FontSize = Roda.Common.RodaFonts.SmallSize, FontFamily = Roda.Common.RodaFonts.Small, Margin = new Thickness(0, 1, 0, 0) };
            when.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarMuted");
            text.Children.Add(when);
            // Save... and (9 Dec 2026, the text extractor) Copy text, side by side
            var links = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };
            if (grab.Save != null)
            {
                var save = new Button { Content = "Save..." };
                save.SetResourceReference(StyleProperty, "RodaLinkButton");
                save.Click += (s, e) => grab.Save?.Invoke();
                links.Children.Add(save);
            }
            if (grab.CopyText != null)
            {
                var copy = new Button
                {
                    Content = "Copy text", ToolTip = "Windows reads the text in this grab and Roda copies it to the clipboard",
                    Margin = new Thickness(links.Children.Count > 0 ? 12 : 0, 0, 0, 0)
                };
                copy.SetResourceReference(StyleProperty, "RodaLinkButton");
                copy.Click += (s, e) => grab.CopyText?.Invoke();
                links.Children.Add(copy);
            }
            if (links.Children.Count > 0) text.Children.Add(links);
            row.Children.Add(text);
            return row;
        }
    }
}
