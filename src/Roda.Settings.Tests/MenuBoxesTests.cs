// Roda addition (11 Dec 2026): the drop-down menus in rounded boxes (MenuBoxes.cs).
using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    public class MenuBoxesTests
    {
        private static Separator Title(string text)
        {
            var s = new Separator();
            MenuBoxes.SetTitle(s, text);
            return s;
        }

        private static Border Line(bool shown = true) => new Border { Width = 100, Height = 20, Visibility = shown ? Visibility.Visible : Visibility.Collapsed };

        private static BoxedMenuPanel Lay(params UIElement[] lines) => Lay(0, lines);

        private static BoxedMenuPanel Lay(int columns, params UIElement[] lines)
        {
            var panel = new BoxedMenuPanel { Boxed = true, Columns = columns, Room = 1000 };
            foreach (UIElement e in lines) panel.Children.Add(e);
            panel.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            panel.Arrange(new Rect(panel.DesiredSize));
            return panel;
        }

        private static void OnSta(Action act)
        {
            Exception failed = null;
            var thread = new Thread(() => { try { act(); } catch (Exception ex) { failed = ex; } });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            Assert.True(thread.Join(TimeSpan.FromSeconds(60)), "the panel test hung");
            if (failed != null) throw failed;
        }

        [Fact]
        public void Each_run_of_lines_is_one_box_inside_the_panel() => OnSta(() =>
        {
            var p = Lay(Title("A"), Line(), Line(), Title("B"), Line(), new Separator(), Line());
            Assert.Equal(3, p.Boxes.Count);
            for (int i = 1; i < 3; i++) Assert.True(p.Boxes[i].Top > p.Boxes[i - 1].Bottom);
            Assert.True(p.Boxes.Last().Bottom < p.DesiredSize.Height);
            Assert.All(p.Boxes, b => Assert.True(b.Left > 0 && b.Right < p.DesiredSize.Width));
        });

        [Fact]
        public void A_foot_line_runs_under_the_boxes_whatever_its_place_in_the_list() => OnSta(() =>
        {
            Border foot = Line();
            MenuBoxes.SetFoot(foot, true);
            var p = Lay(2, Title("A"), Line(), Title("B"), Line(), foot);
            Assert.Equal(2, p.Boxes.Count);
            Assert.True(foot.TranslatePoint(new Point(0, 0), p).Y > p.Boxes.Max(b => b.Bottom));
        });

        [Fact]
        public void A_box_with_no_visible_line_is_not_drawn_and_takes_no_room() => OnSta(() =>
        {
            var p = Lay(Title("Empty"), Title("A"), Line(false), new Separator(), Title("B"), Line(), new Separator());
            Assert.Single(p.Boxes);
            Assert.Equal(Lay(Title("B"), Line()).DesiredSize.Height, p.DesiredSize.Height);
        });

        [Fact]
        public void A_plain_line_is_in_no_box_and_a_menu_of_one_is_a_plain_stack() => OnSta(() =>
        {
            Border search = Line();
            MenuBoxes.SetPlain(search, true);
            Assert.Single(Lay(search, Line(), Line()).Boxes);

            Border only = Line();
            MenuBoxes.SetPlain(only, true);
            var p = Lay(only);
            Assert.Empty(p.Boxes);
            Assert.Equal(20, p.DesiredSize.Height);

            // a popup too small for it: the one line is told, so what scrolls in it can (the Programs menu)
            var scroller = new ScrollViewer { Content = new Border { Height = 500 } };
            MenuBoxes.SetPlain(scroller, true);
            var capped = new BoxedMenuPanel { Boxed = true };
            capped.Children.Add(scroller);
            capped.Measure(new Size(double.PositiveInfinity, 300));
            Assert.Equal(300, scroller.DesiredSize.Height);
        });

        [Fact]
        public void One_chosen_column_is_one_list_that_fits_the_room_and_keeps_its_headings() => OnSta(() =>
        {
            Separator folded = Title("Folded");
            MenuBoxes.SetFolded(folded, true);
            var lines = new UIElement[] { folded, Title("A") }.Concat(Enumerable.Range(0, 80).Select(_ => (UIElement)Line())).ToArray();
            var p = Lay(1, lines);
            Assert.Equal(2, p.Boxes.Count);
            Assert.True(p.Boxes[1].Top > p.Boxes[0].Bottom);
            Rect heading = LayoutInformation.GetLayoutSlot((FrameworkElement)lines[1]), line = LayoutInformation.GetLayoutSlot((FrameworkElement)lines[2]);
            Assert.True(p.Boxes[1].Contains(heading) && p.Boxes[1].Contains(line));
            Assert.True(p.DesiredSize.Height <= 1000);
            Assert.True(LayoutInformation.GetLayoutSlot((FrameworkElement)lines[2]).Height > 0);
            Assert.Equal(0, LayoutInformation.GetLayoutSlot((FrameworkElement)lines[81]).Height);   // below the fold: scrolled to
        });

        [Fact]
        public void Boxes_too_many_for_the_columns_allowed_scroll_instead_of_running_off_the_menu() => OnSta(() =>
        {
            var panel = new BoxedMenuPanel { Boxed = true, Columns = 2, MaxColumns = 2, Room = 400 };
            for (int i = 0; i < 60; i++) foreach (UIElement e in new UIElement[] { Title("Box " + i), Line(), Line(), Line(), Line(), Line(), Line() }) panel.Children.Add(e);
            panel.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Assert.True(panel.DesiredSize.Height <= SystemParameters.WorkArea.Height);
            panel.Children.Insert(9, new Border { Width = 100, Height = 5000 });
            panel.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            panel.Arrange(new Rect(panel.DesiredSize));
            Assert.Equal(0, LayoutInformation.GetLayoutSlot((FrameworkElement)panel.Children[10]).Height);   // not under a gap where the tall line should be
        });

        [Fact]
        public void In_columns_the_boxes_stand_side_by_side_and_end_on_one_line() => OnSta(() =>
        {
            Border search = Line();
            MenuBoxes.SetPlain(search, true);
            var p = Lay(2, search, Title("Recent"), Line(), Line(), Line(), Title("Downloads"), Line(), Title("Documents"), Line());
            Assert.Equal(3, p.Boxes.Count);
            Rect first = p.Boxes[0], second = p.Boxes[1], third = p.Boxes[2];
            Assert.True(second.Left > first.Right, "the second box starts a column of its own");
            Assert.True(third.Top > second.Bottom && third.Left == second.Left, "the third goes under it");
            Assert.Equal(first.Bottom, third.Bottom);
            Assert.True(first.Top >= 20, "the plain line runs across the top");

            // more boxes than fit the room: more columns, never past it
            var tall = Lay(2, Enumerable.Range(0, 12).SelectMany(i => new UIElement[] { Title("B" + i) }.Concat(Enumerable.Range(0, 8).Select(_ => (UIElement)Line()))).ToArray());
            Assert.True(tall.Boxes.Select(b => b.Left).Distinct().Count() > 2);
            Assert.True(tall.DesiredSize.Height <= 1000);
        });

        [Fact]
        public void A_folded_box_is_its_heading_alone_and_still_drawn_in_its_column() => OnSta(() =>
        {
            Separator folded = Title("Folded");
            MenuBoxes.SetFolded(folded, true);
            var p = Lay(2, Title("A"), Line(), Line(), folded, Title("Hidden empty"), Line(false), Title("B"), Line());
            Assert.Equal(3, p.Boxes.Count);   // A, the folded box and B; the empty unfolded one draws nothing
            var open = Lay(2, Title("A"), Line(), Line(), Title("Open"), Line(), Line(), Title("B"), Line());
            Assert.True(p.DesiredSize.Height < open.DesiredSize.Height);
        });

        [DllImport("user32.dll")]
        private static extern bool SetKeyboardState(byte[] keys);

        [Fact]
        public void A_heading_made_a_key_stop_takes_the_keyboard_and_the_mouse_still_passes_it_by() => OnSta(() =>
        {
            Separator heading = Title("B");
            MenuBoxes.SetEditing(heading, true);
            MenuBoxes.MakeKeyStop(heading);
            var above = new MenuItem { Header = "a line" };
            var panel = new FrameworkElementFactory(typeof(BoxedMenuPanel));
            panel.SetValue(BoxedMenuPanel.BoxedProperty, true);
            panel.SetValue(BoxedMenuPanel.ColumnsProperty, 2);
            panel.SetValue(BoxedMenuPanel.FillProperty, Brushes.White);   // the box the click lands on
            var menu = new Menu { ItemsPanel = new ItemsPanelTemplate(panel) };
            menu.Items.Add(above);
            menu.Items.Add(heading);
            menu.Items.Add(new MenuItem { Header = "a line under it" });
            menu.Resources.MergedDictionaries.Add(IconFrameTests.Theme("Default.xaml"));
            HwndSource window = IconFrameTests.KeyWindow(menu);
            try
            {
                menu.UpdateLayout();
                above.Focus();
                Assert.True(above.IsHighlighted);
                above.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, window, 0, Key.Down) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
                Assert.True(heading.IsKeyboardFocused, "Down reached the heading");
                Assert.False(above.IsHighlighted);

                // with Ctrl the arrows are the heading's own (it moves its box), not a step in the walk
                var keys = new byte[256];
                keys[0x11] = keys[0xA2] = 0x80;   // Ctrl and left Ctrl down, for this thread only
                SetKeyboardState(keys);
                var ctrlDown = new KeyEventArgs(Keyboard.PrimaryDevice, window, 0, Key.Down) { RoutedEvent = Keyboard.PreviewKeyDownEvent };
                heading.RaiseEvent(ctrlDown);
                SetKeyboardState(new byte[256]);
                Assert.False(ctrlDown.Handled);
                Assert.True(heading.IsKeyboardFocused);

                // a click still lands on the panel, which hands it on once; the Edit mode's parts are still found under it
                var host = (BoxedMenuPanel)VisualTreeHelper.GetParent(heading);
                var remove = (FrameworkElement)heading.Template.FindName("editRemove", heading);
                Point middle = new Point(remove.ActualWidth / 2, remove.ActualHeight / 2);
                Assert.Same(host, host.InputHitTest(remove.TranslatePoint(middle, host)));
                var hit = VisualTreeHelper.HitTest(heading, remove.TranslatePoint(middle, heading))?.VisualHit;
                Assert.Equal("editRemove", (hit as FrameworkElement)?.Name);
            }
            finally { window.Dispose(); }
        });

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);

        /// <summary>A bar has the keyboard while one of its menus is open. Closed by Alt+F4, it would be gone until Roda starts again.</summary>
        [Fact]
        public void Alt_F4_closes_no_bar() => OnSta(() =>
        {
            var bar = new Window();   // never shown
            IntPtr own = new WindowInteropHelper(bar).EnsureHandle();
            bool closed = false;
            bar.Closed += (s, e) => closed = true;
            MenuKeyboard.Follow(bar);
            SendMessage(own, 0x21 /* WM_MOUSEACTIVATE */, own, IntPtr.Zero);   // a press on the bar: without it, and with no window open, Alt+F4 asks to shut down
            SendMessage(own, 0x112 /* WM_SYSCOMMAND */, (IntPtr)0xF060 /* SC_CLOSE */, IntPtr.Zero);
            Assert.False(closed);
            bar.Close();
        });

        [Fact]
        public void A_line_with_a_tick_does_its_work_once_each_time_the_tick_changes() => OnSta(() =>
        {
            int works = 0;
            var line = new MenuItem { IsCheckable = true, IsChecked = true };
            line.OnTick(() => works++);
            AutomationPeer reader = UIElementAutomationPeer.CreatePeerForElement(line);
            static void Settle() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

            ((IToggleProvider)reader.GetPattern(PatternInterface.Toggle)).Toggle();   // a screen reader's own: no Click
            Assert.Equal(0, works);   // a click's work waits until the menu has closed, so this does too
            Settle();
            Assert.Equal(1, works);
            Assert.False(line.IsChecked);

            ((IInvokeProvider)reader.GetPattern(PatternInterface.Invoke)).Invoke();   // the way of a click and Enter
            Settle();
            Assert.Equal(2, works);
            Assert.True(line.IsChecked);
        });
}
}
