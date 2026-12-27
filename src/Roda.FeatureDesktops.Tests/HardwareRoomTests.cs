using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Roda.Common;
using Roda.Common.Localization;
using Xunit;

namespace Roda.FeatureDesktops.Tests
{
    // Roda addition (27 Dec 2026): the Hardware room's rules and its tiles (1967B, 1968A).
    [Collection("Application")]
    public class HardwareRoomTests
    {
        private static SensorReading R(string hardwareKind, string kind, string name, double? value, string id = null, bool isLimit = false) =>
            new SensorReading(id ?? $"/{hardwareKind}/{kind}/{name}", "My " + hardwareKind, hardwareKind, name, kind, value, isLimit);

        [Theory]
        [InlineData("Cpu", "Temperature", 70.4, Heat.Fine)]
        [InlineData("Cpu", "Temperature", 70.6, Heat.Near)]
        [InlineData("Cpu", "Temperature", 85.0, Heat.Over)]
        [InlineData("GpuNvidia", "Temperature", 79.0, Heat.Fine)]
        [InlineData("Storage", "Temperature", 61.0, Heat.Near)]
        [InlineData("Memory", "Load", 96.0, Heat.Over)]
        [InlineData("Cpu", "Load", 100.0, Heat.Fine)]   // a busy processor is doing its work
        [InlineData("Cpu", "Temperature", null, Heat.Fine)]
        public void A_value_is_coloured_as_it_comes_near_its_limit(string hardware, string kind, double? value, Heat expected) =>
            Assert.Equal(expected, HardwareRules.HeatOf(R(hardware, kind, "x", value)));

        [Fact]
        public void The_processors_temperature_is_the_one_for_all_of_it_and_never_the_distance_to_its_limit()
        {
            var cores = new List<SensorReading> { R("Cpu", "Temperature", "CPU Core #1", 60), R("Cpu", "Temperature", "CPU Core #2", 66), R("Cpu", "Temperature", "CPU Core #1 Distance to TjMax", 95) };
            Assert.Equal(66, SincereClient.ProcessorTemperature(cores));
            Assert.Equal(63, SincereClient.ProcessorTemperature(cores.Append(R("Cpu", "Temperature", "CPU Package", 63))));
            Assert.Null(SincereClient.ProcessorTemperature(new[] { R("Cpu", "Temperature", "CPU Package", 0), R("ThermalZone", "Temperature", "TZ00", 28) }));
        }

        [Fact]
        public void The_first_pick_keeps_the_suggested_tiles_and_a_tile_stands_while_its_reading_is_away() => DataRoomTests.OnSta(() =>
        {
            DataRoomTests.UseTheme();
            AutoTranslate.LanguageShown = "en_US";
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            SensorReading load = R("Cpu", "Load", "CPU Total", 12), fan = R("SuperIO", "Fan", "Fan #1", 900), disk = R("Storage", "Temperature", "Temperature", 41), volts = R("Cpu", "Voltage", "CPU Core", 1.2);
            var answer = new SensorAnswer(true, "2.2.0", new[] { load, fan, disk, volts });
            var desktop = new FeatureDesktop { Kind = FeatureKinds.Hardware };
            int saved = 0;
            var room = new HardwareRoomWindow(desktop, () => saved++, _ => Task.FromResult(answer));
            room.Read().GetAwaiter().GetResult();
            Assert.Equal(new[] { "CPU Total 12 %", "Temperature 41 °C", "Fan #1 900 rpm" }, Tiles(room));

            var picker = new HardwarePicker(answer.Readings, desktop, () => saved++);
            CheckBox tick = Under<CheckBox>(picker).Single(c => ((TextBlock)c.Content).Text.StartsWith("CPU Core"));
            Assert.False(tick.IsChecked);
            tick.IsChecked = true;
            Assert.Equal(1, saved);

            // the disk is taken out, and Roda starts again
            var set = new FeatureDesktopSet();
            set.Make("MON-B", "Dell", FeatureKinds.Hardware, new[] { "MON-A", "MON-B" }, "MON-A").Sensors = desktop.Sensors;
            FeatureDesktop again = FeatureDesktopSet.FromText(set.ToText()).ForMonitor("MON-B");
            var later = new HardwareRoomWindow(again, () => { }, _ => Task.FromResult(answer with { Readings = new[] { load, fan, volts } }));
            later.Read().GetAwaiter().GetResult();
            Assert.Equal(new[] { "CPU Total 12 %", "Temperature –", "Fan #1 900 rpm", $"CPU Core {1.2:0.00} V" }, Tiles(later));
        });

        private static string[] Tiles(Window room) => Under<HardwareTile>(room).Select(tile =>
        {
            List<string> words = Under<TextBlock>(tile).Select(t => t.Text).ToList();
            return $"{words[0]} {words[1]} {words[2]}".Trim();
        }).ToArray();

        private static IEnumerable<T> Under<T>(DependencyObject root) where T : DependencyObject =>
            LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>().SelectMany(c => (c is T t ? new[] { t } : Array.Empty<T>()).Concat(Under<T>(c)));
    }
}
