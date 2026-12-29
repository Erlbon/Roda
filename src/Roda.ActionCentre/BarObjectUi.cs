using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Roda.Common;

namespace Roda.ActionCentre
{
    /// <summary>
    /// What is common to the five movable objects (1761, 1765): their icons and names, a stand-in for the objects that
    /// do not exist yet (Bluetooth, brightness), and the way they move: right-click and drag.
    /// </summary>
    public static class BarObjectUi
    {
        public const string DragFormat = "Roda.BarObject";

        public static string Name(BarObject o)
        {
            switch (o)
            {
                case BarObject.WiFi: return "Wi-Fi";
                case BarObject.Volume: return "Volume";
                case BarObject.Battery: return "Battery";
                case BarObject.Bluetooth: return "Bluetooth";
                case BarObject.Keyboard: return "Keyboard layout";
                case BarObject.Mouse: return "Mouse and keyboard";
                case BarObject.PowerPlan: return "Power plan";
                case BarObject.Clipboard: return "Clipboard history";
                case BarObject.LightDark: return "Light/dark";
                case BarObject.Timers: return "Timers";
                case BarObject.Dnd: return "Do not disturb";
                case BarObject.Presenting: return "Presenting";
                case BarObject.Tray: return "Program icons";
                case BarObject.Search: return "Search";
                case BarObject.Camera: return "Screen grabber";
                case BarObject.NowPlaying: return "Now playing";
                case BarObject.Speech: return "Speech";
                default: return "Brightness";
            }
        }

        /// <summary>Outline icon paths on a 24 grid, drawn for Roda in the Tabler outline style.</summary>
        public static string IconData(BarObject o)
        {
            switch (o)
            {
                case BarObject.WiFi: return "M5 12.5a10 10 0 0 1 14 0 M8.5 16a5.5 5.5 0 0 1 7 0 M12 19.5h.01 M2 9a14.5 14.5 0 0 1 20 0";
                case BarObject.Volume: return "M6 15H3V9h3l5-4v14l-5-4z M15.5 8.5a5 5 0 0 1 0 7 M18.5 5.5a9 9 0 0 1 0 13";
                case BarObject.Battery: return "M4 7h13a2 2 0 0 1 2 2v6a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V9a2 2 0 0 1 2-2z M22 11v2 M6 10v4 M9 10v4";
                case BarObject.Bluetooth: return "M7 8l10 8-5 4V4l5 4-10 8";
                // 2891B (13 Dec 2026): the mouse of the bar item (MouseMenu.xaml), without its charge; the wheel drawn in line
                case BarObject.Mouse: return "M12,3.5 C15.6,3.5 18,6 18,9.6 V14.4 C18,18 15.6,20.5 12,20.5 C8.4,20.5 6,18 6,14.4 V9.6 C6,6 8.4,3.5 12,3.5 Z M12,3.5 V11 M12,5.3 C12.6,5.3 13.1,5.8 13.1,6.4 V7.8 C13.1,8.4 12.6,8.9 12,8.9 C11.4,8.9 10.9,8.4 10.9,7.8 V6.4 C10.9,5.8 11.4,5.3 12,5.3 Z";
                // 3833 (18 Dec 2026): the half dial of the power plan item with its knob on Balanced, for the lists and the placeholder
                case BarObject.PowerPlan: return "M2.51 17.50 A9.5 9.5 0 0 1 4.94 11.64 M5.64 10.94 A9.5 9.5 0 0 1 11.50 8.51 M12.50 8.51 A9.5 9.5 0 0 1 18.36 10.94 M19.06 11.64 A9.5 9.5 0 0 1 21.49 17.50 M17.2 18 A5.2 5.2 0 1 0 6.8 18 A5.2 5.2 0 1 0 17.2 18 M12 18 L10.39 14.12";
                // 1643A, 2920A (13 Dec 2026): clipboard outline icon on a 24 grid
                case BarObject.Clipboard: return "M9 5H7a2 2 0 0 0 -2 2v12a2 2 0 0 0 2 2h10a2 2 0 0 0 2 -2V7a2 2 0 0 0 -2 -2h-2 M9 3h6a1 1 0 0 1 1 1v2a1 1 0 0 1 -1 1H9a1 1 0 0 1 -1 -1V4a1 1 0 0 1 1 -1z M9 12h6 M9 16h4";
                case BarObject.NowPlaying: return Roda.Common.StatusIcons.NowPlaying;
                case BarObject.Speech: return Roda.Common.StatusIcons.MicrophonePath(muted: false);
                case BarObject.Keyboard: return "M4 6h16a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2z M6 10h.01 M10 10h.01 M14 10h.01 M18 10h.01 M8 14h8";
                // 2553A (10 Dec 2026): the panel's three buttons, the same drawings as IconLightDark, IconStopwatch and
                // IconBellOff in PanelWindow.xaml
                case BarObject.LightDark: return "M12 3a9 9 0 1 0 0 18a9 9 0 1 0 0-18z M12 21a4.5 4.5 0 0 1 0-9a4.5 4.5 0 0 0 0-9 M12 15.5a1 1 0 1 0 .01 0z M12 6.5a1 1 0 1 0 .01 0z";
                case BarObject.Timers: return "M12 6a7.5 7.5 0 1 0 0 15 7.5 7.5 0 0 0 0-15z M12 10v3.5l2.5 1.8 M10 2.5h4 M12 2.5V6 M18.5 6.5l1.3-1.3";
                case BarObject.Dnd: return "M8.5 5.2a6 6 0 0 1 9.5 4.8v6 M6 11v6l-1.5 1.5h13 M10 21h4 M3 3l18 18";
                // 3055A: a screen on a stand with a rising line (Tabler's presentation)
                case BarObject.Presenting: return "M3 4h18 M4 4v10a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V4 M12 16v4 M9 20h6 M8 12l3-3 2 2 3-3";
                // 12 Dec 2026: placeholders only, for an item whose own switch is off; the live items draw their own
                case BarObject.Tray: return "M4 4h6v6H4z M14 4h6v6h-6z M4 14h6v6H4z M14 14h6v6h-6z";
                case BarObject.Search: return Roda.Common.StatusIcons.Search;
                case BarObject.Camera: return "M4 8h3l2-3h6l2 3h3v11H4z M12 10a3.5 3.5 0 1 0 0 7a3.5 3.5 0 1 0 0-7z";
                default: return "M12 8a4 4 0 1 0 0 8 4 4 0 0 0 0-8z M12 2v2 M12 20v2 M4.9 4.9l1.4 1.4 M17.7 17.7l1.4 1.4 M2 12h2 M20 12h2 M4.9 19.1l1.4-1.4 M17.7 6.3l1.4-1.4";
            }
        }

        private static Style _stripButton;

        /// <summary>The rail's button look for a button that may sit on the menu bar, where EdgePanelStyles is not merged:
        /// asked for by name there it found no style (16 Dec 2026).</summary>
        public static void UseStripStyle(Button button)
        {
            _stripButton ??= (Style)new ResourceDictionary { Source = new Uri("pack://application:,,,/Roda.ActionCentre;component/EdgePanelStyles.xaml") }["StripButton"];
            button.Style = _stripButton;
        }

        public static Path CreateIcon(BarObject o, double size, string brushKey) => CreateIcon(IconData(o), size, brushKey);

        public static Path CreateIcon(string pathData, double size, string brushKey)
        {
            var p = new Path
            {
                Data = Geometry.Parse(pathData),
                StrokeThickness = Roda.Common.IconLine.For(1.7),   // the thin set (12 Dec 2026)
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                Width = size,
                Height = size,
                Stretch = Stretch.Uniform,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            p.SetResourceReference(Shape.StrokeProperty, brushKey);
            return p;
        }

        /// <summary>The stand-in for an object that is not built yet: a dimmed icon that still moves.</summary>
        public static FrameworkElement CreatePlaceholder(BarObject o, double size, string brushKey)
        {
            Path icon = CreateIcon(o, size, brushKey);
            var b = new Border
            {
                Background = Brushes.Transparent,
                Opacity = 0.45,
                MinWidth = size + 16,
                Child = icon,
                ToolTip = $"{Name(o)} (not available yet)"
            };
            return b;
        }

        /// <summary>
        /// Gives an element the two ways to move (1765): a right-click menu and dragging. Moving never happens by
        /// itself: it asks the host, which saves the place and rebuilds both bars.
        /// </summary>
        /// <param name="innerFirst">The element holds things with clicks of their own (the program icons, 13 Dec 2026):
        /// they keep them, and the move is taken from the space around them.</param>
        /// <param name="ownMenu">The object's own right-click menu (the themes, for the light/dark button, 16 Dec 2026); the
        /// move line goes at its end.</param>
        public static void AttachMoving(FrameworkElement element, BarObject o, Func<BarPlace> currentPlace, Action<BarObject, BarPlace> move,
                                        bool innerFirst = false, Func<ContextMenu> ownMenu = null)
        {
            Point? start = null;

            MouseButtonEventHandler rightUp = (s, e) =>
            {
                BarPlace now = currentPlace();
                var item = new MenuItem { Header = now == BarPlace.Panel ? "Move to the menu bar" : "Move to the status panel" };
                item.Click += (s2, e2) => move(o, now == BarPlace.Panel ? BarPlace.MenuBar : BarPlace.Panel);
                ContextMenu menu = ownMenu?.Invoke() ?? new ContextMenu();
                // 3150A: the title strip first (the theme choice menu has its own); a line between the object's own items and "Move"
                bool titled = menu.Items.Count > 0 && menu.Items[0] is MenuItem first && first.Header is FlyoutTitleStrip;
                bool hasItems = menu.Items.Count > (titled ? 1 : 0);
                if (!titled) menu.Items.Insert(0, FlyoutTitleStrip.AsMenuItem(IconData(o), Name(o)));
                if (hasItems) menu.Items.Add(new Separator());
                menu.Items.Add(item);
                PanelColumn.Fit(menu, element);
                MenuKeyboard.Take(Window.GetWindow(element));
                menu.IsOpen = true;
                e.Handled = true;
            };
            // relative to the element, not null: with a menu open the press arrives through the menu's window, so null measures
            // the press and the move from two windows, and a plain click became a drag (which holds the mouse)
            MouseButtonEventHandler leftDown = (s, e) => start = e.GetPosition(element);
            MouseButtonEventHandler leftUp = (s, e) => start = null;
            MouseEventHandler mouseMove = (s, e) =>
            {
                if (start == null || e.LeftButton != MouseButtonState.Pressed) return;
                Vector d = e.GetPosition(element) - start.Value;
                if (Math.Abs(d.X) < SystemParameters.MinimumHorizontalDragDistance * 2 &&
                    Math.Abs(d.Y) < SystemParameters.MinimumVerticalDragDistance * 2) return;
                start = null;

                // 2789C: the rail is always on screen and takes the drop itself
                DragDrop.DoDragDrop(element, new DataObject(DragFormat, o.ToString()), DragDropEffects.Move);
            };

            if (innerFirst)
            {
                element.MouseRightButtonUp += rightUp;
                element.MouseLeftButtonDown += leftDown;
                element.MouseLeftButtonUp += leftUp;
                element.MouseMove += mouseMove;
            }
            else
            {
                element.PreviewMouseRightButtonUp += rightUp;
                element.PreviewMouseLeftButtonDown += leftDown;
                element.PreviewMouseLeftButtonUp += leftUp;
                element.PreviewMouseMove += mouseMove;
            }
        }

        /// <summary>Makes a window accept a dragged object and move it to <paramref name="place"/>. With
        /// <paramref name="railSpot"/> (the status panel), a drop on the rail puts the object where it was let go.</summary>
        public static void AcceptDrops(UIElement target, BarPlace place, Func<DragEventArgs, (bool inRail, BarObject? before)> railSpot = null)
        {
            target.AllowDrop = true;
            target.PreviewDragOver += (s, e) =>
            {
                e.Effects = e.Data.GetDataPresent(DragFormat) ? DragDropEffects.Move : DragDropEffects.None;
                e.Handled = true;
            };
            target.PreviewDrop += (s, e) =>
            {
                if (!e.Data.GetDataPresent(DragFormat)) return;
                if (Enum.TryParse((string)e.Data.GetData(DragFormat), out BarObject o))
                {
                    var spot = railSpot?.Invoke(e) ?? (false, null);
                    if (spot.inRail) ActionCentreHost.Instance?.MoveObjectBefore(o, spot.before);
                    else ActionCentreHost.Instance?.MoveObject(o, place);
                }
                e.Handled = true;
            };
        }
    }
}
