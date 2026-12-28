using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using Roda.AppGrabber;
using Roda.Places;
using Roda.Search.Shell;
using Xunit;

namespace Roda.Network.Tests
{
    public class SearchEnterTests
    {
        [Theory]
        [InlineData(true)]    // after the typing pause, with the rows in the list
        [InlineData(false)]   // before it, with no rows yet
        public void EnterStartsTheMatchingProgram(bool afterThePause)
        {
            string started = null;
            string data = Path.Combine(Path.GetTempPath(), "RodaSearchEnter-" + Guid.NewGuid().ToString("N"));
            OnStaThread(() =>
            {
                RodaFolder.DataOverride = data;
                var programs = DispatchProxy.Create<IAppGrabber, Programs>();
                ((Programs)(object)programs).Started = app => started = app.Name;
                var field = new TextBox();
                var list = new ListView();
                bool open = true;
                using var session = new SearchSession(programs, null, field, list, () => open, () => open = false, 5, 10, "Test");
                field.TextChanged += (s, e) => session.TextChanged();
                session.Opened();
                Pump(TimeSpan.FromSeconds(1));   // the Programs list is read in the background

                field.Text = "qzxv";
                if (afterThePause) Pump(TimeSpan.FromSeconds(1));
                Assert.Equal(afterThePause, list.Items.Count > 0);

                using var source = new HwndSource(0, 0, 0, 0, 0, "", IntPtr.Zero);
                session.PreviewKeyDown(new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, Key.Return) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
                Assert.False(open);
            }, () =>
            {
                RodaFolder.DataOverride = null;
                if (Directory.Exists(data)) Directory.Delete(data, true);
            });
            Assert.Equal("Qzxvtool", started);
        }

        public class Programs : DispatchProxy
        {
            public Action<ApplicationInfo> Started;

            protected override object Invoke(MethodInfo method, object[] args)
            {
                if (method.Name == nameof(IAppGrabber.GetInstalledApps))
                    return new[] { "Another program", "Qzxvtool" }.Select(n => new ApplicationInfo { Name = n, Path = @"C:\none\" + n + ".lnk" }).ToList();
                if (method.Name == nameof(IAppGrabber.LaunchProgram)) Started((ApplicationInfo)args[0]);
                return null;
            }
        }

        private static void Pump(TimeSpan time)
        {
            var frame = new DispatcherFrame();
            var timer = new DispatcherTimer(time, DispatcherPriority.Background, (s, e) => frame.Continue = false, Dispatcher.CurrentDispatcher);
            Dispatcher.PushFrame(frame);
            timer.Stop();
        }

        private static void OnStaThread(Action test, Action cleanUp)
        {
            Exception failed = null;
            var thread = new Thread(() =>
            {
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
                try { test(); }
                catch (Exception ex) { failed = ex; }
                finally { cleanUp(); }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            Assert.True(thread.Join(TimeSpan.FromSeconds(60)), "the test hung");
            Assert.Null(failed);
        }
    }
}
