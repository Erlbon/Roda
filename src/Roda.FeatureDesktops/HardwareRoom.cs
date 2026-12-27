// Roda addition (new file, 27 Dec 2026, cards 1967B, 1968A). Licensed under the Apache License 2.0.
// The Hardware room's plain rules: which readings can be a tile, which ones stand there until the person picks, how a value
// is written, how high it stands in its graph, and when it comes near its limit. The limits are the processor's of card
// 1770 and Ianitor's for the other parts. Pure, so it is tested without windows; the window is HardwareRoomWindow. Not in RodaPE.

#if !RODAPE
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Roda.Common;

namespace Roda.FeatureDesktops
{
    public enum Heat { Fine, Near, Over }

    /// <summary>A reading on a tile, with its names, so that the tile stands also while it does not come.</summary>
    public sealed record PickedSensor(string Id, string Hardware, string Name, string Kind)
    {
        [JsonIgnore] public string Key => Id + "|" + Name;

        public static PickedSensor Of(SensorReading r) => new PickedSensor(r.Id, r.Hardware, r.Name, r.Kind);
    }

    public static class HardwareRules
    {
        /// <summary>The saved tiles; null while the person has not picked, or when the setting is broken.</summary>
        public static List<PickedSensor> Picked(string setting)
        {
            try { return string.IsNullOrEmpty(setting) ? null : JsonSerializer.Deserialize<List<PickedSensor>>(setting); }
            catch (JsonException) { return null; }
        }

        /// <summary>A reading each second one, for five minutes.</summary>
        public const int SecondsBetween = 2, History = 150;

        /// <summary>The readings a tile can show: not a drive's own limits, and not the graphics card's many engines.</summary>
        public static bool CanBeATile(SensorReading r) => !r.IsLimit && !(r.Kind == "Load" && r.Name.StartsWith("D3D", StringComparison.Ordinal) && r.Name.Trim() != "D3D 3D");

        /// <summary>The tiles until the person picks: how warm and how busy the PC is.</summary>
        public static IReadOnlyList<SensorReading> Suggested(IReadOnlyList<SensorReading> all)
        {
            SensorReading First(string kind, string hardware, string name = null) =>
                all.FirstOrDefault(r => r.Kind == kind && r.HardwareKind.StartsWith(hardware, StringComparison.Ordinal) && !r.IsLimit && (name == null || r.Name == name));
            return new[]
            {
                SincereClient.ProcessorTemperatureSensor(all) ?? First("Temperature", "ThermalZone"),
                First("Load", "Cpu", "CPU Total"),
                all.FirstOrDefault(r => r.Id == "/ram/load/0"),
                First("Temperature", "Gpu", "GPU Core"),
                First("Load", "Gpu", "GPU Core") ?? First("Load", "Gpu", "D3D 3D"),
                First("Temperature", "Storage"),
                all.FirstOrDefault(r => r.Kind == "Fan"),
            }.Where(r => r != null).ToList();
        }

        /// <summary>The readings to show: the person's own, in the order they were picked, or the suggested ones. A picked one that
        /// does not come now (its disk is out, the helper is off) keeps its place without a value.</summary>
        public static IReadOnlyList<SensorReading> Shown(IReadOnlyList<PickedSensor> picked, IReadOnlyList<SensorReading> all) =>
            picked == null ? Suggested(all) : picked.Select(p => all.FirstOrDefault(r => r.Key == p.Key) ?? new SensorReading(p.Id, p.Hardware, "", p.Name, p.Kind, null)).ToList();

        private static (double Near, double Over)? LimitsOf(SensorReading r)
        {
            if (r.Kind == "Temperature")
                return r.HardwareKind switch
                {
                    "Cpu" or "ThermalZone" => (71, 85),
                    "Storage" => (60, 70),
                    "Memory" or "Motherboard" or "SuperIO" or "EmbeddedController" => (70, 85),
                    "Battery" => (50, 60),
                    _ => (80, 90),
                };
            if (r.Kind == "Load" && r.HardwareKind == "Memory") return (85, 95);
            if (r.Kind == "Load" && r.HardwareKind == "Storage" && r.Name == "Used Space") return (85, 95);
            return null;
        }

        public static Heat HeatOf(SensorReading r)
        {
            if (LimitsOf(r) is not var (near, over) || r.Value is not double value) return Heat.Fine;
            double shown = Math.Round(value, MidpointRounding.AwayFromZero);
            return shown >= over ? Heat.Over : shown >= near ? Heat.Near : Heat.Fine;
        }

        public static string UnitOf(string kind) => kind switch
        {
            "Temperature" => "°C",
            "Fan" => "rpm",
            "Voltage" => "V",
            "Current" => "A",
            "Power" => "W",
            "Clock" => "MHz",
            "SmallData" => "MB",
            _ => "%",
        };

        public static string NumberOf(SensorReading r) => r.Value is not double v ? "–" : v.ToString(r.Kind switch { "Voltage" or "Current" => "0.00", "Power" => "0.0", _ => "0" });

        /// <summary>The graph's heights, 0 to 1. A percentage and a temperature stand on a fixed scale of 100, so that a cool PC has a
        /// low line; the others fill the graph with their highest.</summary>
        public static double[] Heights(string kind, IReadOnlyCollection<double> values)
        {
            double top = UnitOf(kind) is "%" or "°C" ? 100 : Math.Max(values.DefaultIfEmpty(0).Max() * 1.1, double.Epsilon);
            return values.Select(v => Math.Clamp(v / top, 0, 1)).ToArray();
        }
    }
}
#endif
