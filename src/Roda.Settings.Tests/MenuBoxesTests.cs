// Roda addition (11 Dec 2026): the drop-down menus in rounded boxes (MenuBoxes.cs).
using System;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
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

        private static BoxedMenuPanel Lay(params UIElement[] lines)
        {
            var panel = new BoxedMenuPanel { Boxed = true };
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
        });
    }
}
