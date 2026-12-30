// Roda addition (new file, 30 Dec 2026, 2354C). Licensed under the Apache License 2.0.
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Controls;
using Roda.Machines;
using Roda.MenuBar;
using Xunit;

namespace Roda.Network.Tests
{
    public class MachineScreensPanelTests
    {
        [Fact]
        public void A_machine_keeps_the_screen_it_is_given_also_while_that_screen_is_away()
        {
            string folder = Path.Combine(Path.GetTempPath(), "roda-machine-screens-" + Guid.NewGuid().ToString("N"));
            string file = Path.Combine(folder, "machines.json");
            Exception failed = null;
            var thread = new Thread(() =>
            {
                try
                {
                    var machines = new[] { new Machine { Id = "hyperv:1", Kind = MachineKind.HyperV, InternalName = "build01" } };
                    ComboBox List(params (string, string)[] screens)
                    {
                        var panel = new StackPanel();
                        MachineScreensPanel.Fill(panel, new MachinesStore(file), machines, screens);
                        return panel.Children.OfType<StackPanel>().Single().Children.OfType<ComboBox>().Single();
                    }
                    var main = ("monitor-a", "Screen 1 (main)");
                    var second = ("monitor-b", "Screen 2");

                    List(main, second).SelectedIndex = 2;
                    Assert.Equal("monitor-b", new MachinesStore(file).Data.Screens["hyperv:1"]);

                    ComboBox away = List(main);
                    Assert.Equal(3, away.Items.Count);
                    Assert.Equal(2, away.SelectedIndex);
                    Assert.Equal("Screen 2", List(main, second).SelectedItem);

                    List(main, second).SelectedIndex = 0;
                    Assert.Empty(new MachinesStore(file).Data.Screens);
                }
                catch (Exception ex) { failed = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            Directory.Delete(folder, true);
            Assert.Null(failed);
        }
    }
}
