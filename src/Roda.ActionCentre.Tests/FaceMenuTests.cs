// Roda addition. Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using Xunit;

namespace Roda.ActionCentre.Tests
{
    /// <summary>The big clock's face menu (22 Dec 2026): the way from a face to its dials crosses the lines below it.</summary>
    public class FaceMenuTests
    {
        private sealed class Lines : MenuBase { }

        [Fact]
        public void OpenDials_stayWhileThePointerCrossesAnotherLine_andSwitchWhenItRests()
        {
            bool crossed = false, restedOld = true, restedNew = false;
            Exception error = null;
            var thread = new Thread(() =>
            {
                try
                {
                    MenuItem first = Line(), second = Line();
                    var menu = new Lines { Items = { first, second } };
                    // off the screen, and lines without a popup: nothing shows to the person at the PC
                    var window = new Window
                    {
                        Content = menu, Left = -20000, Top = -20000, Width = 40, Height = 40, WindowStyle = WindowStyle.None,
                        AllowsTransparency = true, Opacity = 0, ShowActivated = false, ShowInTaskbar = false
                    };
                    window.Show();
                    Pump(100);
                    first.IsSubmenuOpen = true;
                    Pointer(first, Mouse.MouseLeaveEvent);
                    Pointer(second, Mouse.MouseEnterEvent);
                    Pump(100);
                    Pointer(second, Mouse.MouseLeaveEvent);
                    Pump(600);
                    crossed = first.IsSubmenuOpen && !second.IsSubmenuOpen;
                    Pointer(second, Mouse.MouseEnterEvent);
                    Pump(1000);
                    restedOld = first.IsSubmenuOpen;
                    restedNew = second.IsSubmenuOpen;
                    window.Close();
                }
                catch (Exception ex) { error = ex; }
                finally { Dispatcher.CurrentDispatcher.InvokeShutdown(); }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            Assert.Null(error);
            Assert.True(crossed, "crossing a line closed the open dials");
            Assert.False(restedOld, "the first line's dials stayed after the pointer rested on the second");
            Assert.True(restedNew, "resting on a line did not open its dials");
        }

        private static MenuItem Line() => new BigClockView.FaceLine
        {
            Header = "face", Items = { new MenuItem { Header = "dial" } },
            Template = new ControlTemplate(typeof(MenuItem)) { VisualTree = new FrameworkElementFactory(typeof(Border)) }
        };

        private static void Pointer(MenuItem line, RoutedEvent what) =>
            line.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, Environment.TickCount) { RoutedEvent = what });

        private static void Pump(int ms)
        {
            var frame = new DispatcherFrame();
            var stop = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
            stop.Tick += (s, e) => { stop.Stop(); frame.Continue = false; };
            stop.Start();
            Dispatcher.PushFrame(frame);
        }
    }
}
