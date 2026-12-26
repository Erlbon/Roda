using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;
using Roda.Common;
using Roda.MenuBar;
using Xunit;

namespace Roda.Network.Tests
{
    /// <summary>The menu bar's stick button (4319C). No drive is asked: the test is Windows.</summary>
    [Collection(nameof(RailTrayTests))]
    public class StickButtonTests
    {
        [Fact]
        public void The_button_comes_with_a_stick_and_goes_with_it_and_two_partitions_are_taken_out_once() => RailTrayTests.OnSta(() =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            var drives = new Dictionary<string, DriveLine>
            {
                [@"C:\"] = new DriveLine(@"C:\") { State = DriveAnswer.Ready },
                [@"F:\"] = new DriveLine(@"F:\") { State = DriveAnswer.Empty, Device = "a card reader" },
            };
            var list = new DriveList(() => drives.Keys.ToArray(), root => drives[root]);
            var button = new StickButton(list, _ => { }) { Wanted = true };

            void Read(Visibility expected)
            {
                list.Read();
                for (int i = 0; i < 500 && (button.Root.Visibility != expected || list.Drives.Any(d => d.State == DriveAnswer.Asked)); i++)
                {
                    Thread.Sleep(10);
                    Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.Background);
                }
                Assert.Equal(expected, button.Root.Visibility);
            }
            Read(Visibility.Collapsed);

            drives[@"D:\"] = new DriveLine(@"D:\") { State = DriveAnswer.Ready, Label = "ONE", Device = "stick" };
            drives[@"E:\"] = new DriveLine(@"E:\") { State = DriveAnswer.Unreadable, Label = "TWO", Device = "stick" };
            Read(Visibility.Visible);
            Assert.Equal(new[] { "Open ONE D:", "Open TWO E:", "Take out ONE" }, button.Root.Items.OfType<MenuItem>().Select(AutomationProperties.GetName));

            drives.Remove(@"D:\");
            drives.Remove(@"E:\");
            Read(Visibility.Collapsed);
        });
    }
}
