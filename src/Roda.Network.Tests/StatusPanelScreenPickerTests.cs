// Roda addition (new file, 31 Dec 2026). Licensed under the Apache License 2.0.
using System;
using System.Linq;
using System.Threading;
using System.Windows.Controls;
using Roda.Common;
using Roda.MenuBar;
using Xunit;

namespace Roda.Network.Tests
{
    public class StatusPanelScreenPickerTests
    {
        [Fact]
        public void The_picked_screen_is_kept_by_its_monitor_also_while_it_is_away()
        {
            Exception failed = null;
            var thread = new Thread(() =>
            {
                try
                {
                    var main = (new ScreenId { Monitor = "laptop", DeviceName = "D1" }, 1, true);
                    var second = (new ScreenId { Monitor = "portable", DeviceName = "D2" }, 2, false);
                    var secondOnAnotherPort = (new ScreenId { Monitor = "portable", DeviceName = "D3" }, 2, false);
                    var other = (new ScreenId { Monitor = "office", DeviceName = "D2" }, 2, false);
                    string saved = "";
                    ComboBox List(params (ScreenId, int, bool)[] screens) =>
                        ((StackPanel)StatusPanelScreenPicker.Create(screens, saved, k => saved = k)).Children.OfType<StackPanel>().Single().Children.OfType<ComboBox>().Single();

                    ComboBox list = List(main, second);
                    Assert.Equal(0, list.SelectedIndex);
                    list.SelectedIndex = 1;
                    Assert.Equal("portable|D2", saved);

                    Assert.Equal(1, List(main, secondOnAnotherPort).SelectedIndex);
                    ComboBox away = List(main, other);
                    Assert.Equal(3, away.Items.Count);
                    Assert.Equal(2, away.SelectedIndex);

                    away.SelectedIndex = 0;
                    Assert.Equal("", saved);
                }
                catch (Exception ex) { failed = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            Assert.Null(failed);
        }
    }
}
