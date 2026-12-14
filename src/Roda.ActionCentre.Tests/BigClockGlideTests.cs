using System;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Xunit;

namespace Roda.ActionCentre.Tests
{
    // 14 Dec 2026 (W10): the big clock's hands glide 20 times a second only while it is on the screen. Closed, the panel
    // window stays shown for the rail, so the face must be hidden for its glide timer to stop.
    public class BigClockGlideTests
    {
        [Fact]
        public void ClosedPanel_hidesTheFace_keepingItsPlace()
        {
            Assert.Equal(Visibility.Hidden, PanelWindow.BigClockVisibility(clockView: true, onScreen: false));
        }

        [Fact]
        public void OpenOrSlidingPanel_showsTheFace()
        {
            Assert.Equal(Visibility.Visible, PanelWindow.BigClockVisibility(clockView: true, onScreen: true));
        }

        [Fact]
        public void OtherView_collapsesTheFace()
        {
            Assert.Equal(Visibility.Collapsed, PanelWindow.BigClockVisibility(clockView: false, onScreen: true));
            Assert.Equal(Visibility.Collapsed, PanelWindow.BigClockVisibility(clockView: false, onScreen: false));
        }

        private sealed class CountingFace : FrameworkElement, IBigFace
        {
            public int Updates;
            public void Update(DateTime t) => Updates++;
        }

        [Fact]
        public void Glide_ticksWhileTheFaceIsVisible_andStopsWhileItIsHidden()
        {
            int shown = 0, hidden = 0, again = 0;
            Exception error = null;
            var thread = new Thread(() =>
            {
                try
                {
                    var face = new CountingFace();
                    face.GlideAt(20);
                    // off the screen and see-through: the test never shows a window to the person at the PC
                    var window = new Window
                    {
                        Content = face, Left = -20000, Top = -20000, Width = 40, Height = 40, WindowStyle = WindowStyle.None,
                        AllowsTransparency = true, Opacity = 0, ShowActivated = false, ShowInTaskbar = false
                    };
                    window.Show();
                    Pump(400);
                    shown = face.Updates;
                    face.Visibility = Visibility.Hidden;
                    Pump(100);
                    // The old timer kept waking the thread and only skipped the update: count the timer jobs, not the
                    // updates. A DispatcherTimer posts each next tick at Inactive priority; Pump's own timer posts one.
                    int timerJobs = 0;
                    Dispatcher.CurrentDispatcher.Hooks.OperationPosted += (s, e) => { if (e.Operation.Priority == DispatcherPriority.Inactive) timerJobs++; };
                    face.Updates = 0;
                    Pump(400);
                    hidden = face.Updates + timerJobs - 1;
                    face.Visibility = Visibility.Visible;
                    Pump(400);
                    again = face.Updates;
                    window.Close();
                }
                catch (Exception ex) { error = ex; }
                finally { Dispatcher.CurrentDispatcher.InvokeShutdown(); }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            Assert.Null(error);
            Assert.True(shown > 0, "no tick while the face was visible");
            Assert.Equal(0, hidden);
            Assert.True(again > 0, "no tick after the face was shown again");
        }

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
