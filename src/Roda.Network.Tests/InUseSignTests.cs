using Roda.Common;
using Roda.MenuBarExtensions;
using System;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using Xunit;

namespace Roda.Network.Tests
{
    public class InUseSignTests
    {
        [Fact]
        public void The_signs_sit_in_the_middle_of_the_menu_bar()
        {
            Exception error = null;
            double[] middles = null;
            var thread = new Thread(() =>
            {
                try
                {
                    var sign = new InUseSign { Visibility = Visibility.Visible };
                    Button[] buttons = ((StackPanel)sign.Content).Children.OfType<Button>().ToArray();
                    foreach (Button button in buttons) button.Visibility = Visibility.Visible;
                    var bar = new StackPanel { Orientation = Orientation.Horizontal, Height = StatusColumn.MenuBarHeight, Children = { sign } };
                    bar.Measure(new Size(1000, StatusColumn.MenuBarHeight));
                    bar.Arrange(new Rect(bar.DesiredSize));
                    middles = buttons.Select(b => (FrameworkElement)b.Content)
                        .Select(icon => icon.TranslatePoint(new Point(0, icon.ActualHeight / 2), bar).Y).ToArray();
                }
                catch (Exception ex) { error = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            Assert.Null(error);
            Assert.Equal(4, middles.Length);
            Assert.All(middles, y => Assert.Equal(StatusColumn.MenuBarHeight / 2, y, 1.0));
        }
    }
}
