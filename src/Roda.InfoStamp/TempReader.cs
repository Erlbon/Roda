using System;
using System.Collections.Generic;
using System.IO.MemoryMappedFiles;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;

namespace Roda.InfoStamp
{
    /// <summary>
    /// 2338B (7 Dec 2026): the temperatures, without Roda installing anything. Windows gives an ordinary program no CPU
    /// temperature, so the CPU's comes only from a sensor program that is already running and shares its readings:
    /// LibreHardwareMonitor (its WMI classes in root\LibreHardwareMonitor) or HWiNFO (its shared memory, when "Shared
    /// Memory Support" is ticked). The graphics card's comes from those too, or else from the card maker's own library that
    /// comes with the driver (AMD's atiadlxx.dll, NVIDIA's nvml.dll). Drive temperatures come from LibreHardwareMonitor;
    /// W11PPI's health file gives them otherwise (StampRows). Reads only. Each source that fails is left alone for a minute.
    /// </summary>
    public sealed class TempReader : IDisposable
    {
        private DateTime _lhmRetry = DateTime.MinValue, _hwinfoRetry = DateTime.MinValue, _gpuRetry = DateTime.MinValue;
        private Adl _adl;
        private bool _nvmlUp;

        /// <summary>Sets CpuTemperature, GpuTemperature, TemperatureSource and the drives' Temperature where known.</summary>
        public void Read(StampFacts f)
        {
            f.CpuTemperature = null;
            f.GpuTemperature = null;
            var sources = new List<string>();

            if (DateTime.Now >= _lhmRetry && !ReadLhm(f, sources)) _lhmRetry = DateTime.Now.AddMinutes(1);
            if ((f.CpuTemperature == null || f.GpuTemperature == null) && DateTime.Now >= _hwinfoRetry && !ReadHwinfo(f, sources))
                _hwinfoRetry = DateTime.Now.AddMinutes(1);
            if (f.GpuTemperature == null && DateTime.Now >= _gpuRetry)
            {
                double? gpu = ReadAmd() ?? ReadNvidia();
                if (gpu.HasValue)
                {
                    f.GpuTemperature = gpu;
                    sources.Add(_adl != null ? "AMD" : "NVIDIA");
                }
                else
                {
                    _gpuRetry = DateTime.Now.AddMinutes(1);
                }
            }
            f.TemperatureSource = sources.Count == 0 ? null : string.Join(", ", sources.Distinct());
        }

        // ------------------------------------------------------------------ LibreHardwareMonitor (WMI)

        private static bool ReadLhm(StampFacts f, List<string> sources)
        {
            try
            {
                var scope = new ManagementScope(@"root\LibreHardwareMonitor");
                scope.Connect();
                var hardware = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                using (var hw = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT Identifier, Name FROM Hardware")))
                    foreach (ManagementObject o in hw.Get()) using (o) hardware[o["Identifier"] as string ?? ""] = o["Name"] as string ?? "";

                var temps = new List<(string Parent, string Name, double Value)>();
                using (var s = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT Name, Value, Parent FROM Sensor WHERE SensorType='Temperature'")))
                {
                    foreach (ManagementObject o in s.Get()) using (o)
                    {
                        if (o["Value"] == null) continue;
                        temps.Add((o["Parent"] as string ?? "", o["Name"] as string ?? "", Convert.ToDouble(o["Value"])));
                    }
                }
                if (temps.Count == 0) return true;

                double? cpu = Pick(temps.Where(t => t.Parent.Contains("cpu", StringComparison.OrdinalIgnoreCase)).Select(t => (t.Name, t.Value)),
                    "Tctl/Tdie", "Package", "Tdie", "Tctl", "Core Average", "Core Max");
                double? gpu = Pick(temps.Where(t => t.Parent.StartsWith("/gpu", StringComparison.OrdinalIgnoreCase)).Select(t => (t.Name, t.Value)),
                    "GPU Core", "Core");
                if (cpu.HasValue) f.CpuTemperature = cpu;
                if (gpu.HasValue) f.GpuTemperature = gpu;
                foreach (DriveFact d in f.Drives ?? new List<DriveFact>())
                {
                    var mine = temps.Where(t => hardware.TryGetValue(t.Parent, out string n) && string.Equals(n.Trim(), d.Name?.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
                    if (mine.Count > 0) d.Temperature = mine[0].Value;
                }
                if (cpu.HasValue || gpu.HasValue) sources.Add("LibreHardwareMonitor");
                return true;
            }
            catch (Exception) { return false; }   // not installed, or not running
        }

        /// <summary>The first reading whose name holds one of the words, in the words' order; else the highest.</summary>
        public static double? Pick(IEnumerable<(string Name, double Value)> readings, params string[] words)
        {
            var list = readings.Where(r => r.Value > 0 && r.Value < 150).ToList();
            if (list.Count == 0) return null;
            foreach (string w in words)
            {
                var hit = list.FirstOrDefault(r => r.Name.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0);
                if (hit.Name != null) return hit.Value;
            }
            return list.Max(r => r.Value);
        }

        // ------------------------------------------------------------------ HWiNFO (shared memory)

        private static bool ReadHwinfo(StampFacts f, List<string> sources)
        {
            try
            {
                using var mmf = MemoryMappedFile.OpenExisting(@"Global\HWiNFO_SENS_SM2", MemoryMappedFileRights.Read);
                using var view = mmf.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read);
                List<(string Sensor, string Label, double Value)> temps = HwinfoTemperatures(view);
                if (temps == null) return false;
                double? cpu = Pick(temps.Where(t => t.Label.StartsWith("CPU", StringComparison.OrdinalIgnoreCase)).Select(t => (t.Label, t.Value)),
                    "Tctl/Tdie", "Package", "Tdie", "Tctl");
                double? gpu = Pick(temps.Where(t => t.Label.StartsWith("GPU", StringComparison.OrdinalIgnoreCase)).Select(t => (t.Label, t.Value)),
                    "GPU Temperature");
                if (f.CpuTemperature == null && cpu.HasValue) f.CpuTemperature = cpu;
                if (f.GpuTemperature == null && gpu.HasValue) f.GpuTemperature = gpu;
                if (cpu.HasValue || gpu.HasValue) sources.Add("HWiNFO");
                return true;
            }
            catch (Exception) { return false; }   // HWiNFO not running, or its shared memory is off
        }

        /// <summary>
        /// HWiNFO's shared memory, as its SDK describes it (packed, ANSI strings): a header with where the sensors and the
        /// readings are, then the readings, each with its type (1 = temperature), label, unit and value. Null when the
        /// memory is not HWiNFO's or is marked dead (HWiNFO closed).
        /// </summary>
        public static List<(string Sensor, string Label, double Value)> HwinfoTemperatures(UnmanagedMemoryAccessorLike view)
        {
            const uint Signature = 0x53695748;   // "HWiS"
            if (view.ReadUInt32(0) != Signature) return null;
            uint sensorOffset = view.ReadUInt32(20), sensorSize = view.ReadUInt32(24), sensorCount = view.ReadUInt32(28);
            uint readingOffset = view.ReadUInt32(32), readingSize = view.ReadUInt32(36), readingCount = view.ReadUInt32(40);
            if (readingSize < 316 || readingCount > 100000) return null;
            var list = new List<(string, string, double)>();
            for (uint i = 0; i < readingCount; i++)
            {
                long at = readingOffset + (long)i * readingSize;
                if (view.ReadUInt32(at) != 1) continue;   // SENSOR_TYPE_TEMP
                uint sensorIndex = view.ReadUInt32(at + 4);
                string label = Ansi(view, at + 140, 128);
                if (label.Length == 0) label = Ansi(view, at + 12, 128);
                string unit = Ansi(view, at + 268, 16);
                double value = view.ReadDouble(at + 284);
                if (unit.IndexOf('F') >= 0) value = (value - 32) * 5 / 9;
                string sensor = sensorIndex < sensorCount ? Ansi(view, sensorOffset + (long)sensorIndex * sensorSize + 8, 128) : "";
                list.Add((sensor, label, value));
            }
            return list;
        }

        private static List<(string Sensor, string Label, double Value)> HwinfoTemperatures(MemoryMappedViewAccessor view)
            => HwinfoTemperatures(new UnmanagedMemoryAccessorLike(view.ReadUInt32, view.ReadDouble, view.ReadByte));

        private static string Ansi(UnmanagedMemoryAccessorLike view, long at, int length)
        {
            var bytes = new List<byte>();
            for (int i = 0; i < length; i++)
            {
                byte b = view.ReadByte(at + i);
                if (b == 0) break;
                bytes.Add(b);
            }
            return Encoding.Latin1.GetString(bytes.ToArray()).Trim();
        }

        // ------------------------------------------------------------------ AMD (ADL, comes with AMD's driver)

        private double? ReadAmd()
        {
            try
            {
                _adl ??= Adl.Open();
                return _adl?.EdgeTemperature();
            }
            catch (Exception)
            {
                _adl = null;
                return null;
            }
        }

        // ------------------------------------------------------------------ NVIDIA (NVML, comes with NVIDIA's driver)

        [DllImport("nvml.dll")] private static extern int nvmlInit_v2();
        [DllImport("nvml.dll")] private static extern int nvmlShutdown();
        [DllImport("nvml.dll")] private static extern int nvmlDeviceGetHandleByIndex_v2(uint index, out IntPtr device);
        [DllImport("nvml.dll")] private static extern int nvmlDeviceGetTemperature(IntPtr device, int sensor, out uint celsius);

        private double? ReadNvidia()
        {
            try
            {
                if (!_nvmlUp)
                {
                    if (nvmlInit_v2() != 0) return null;
                    _nvmlUp = true;
                }
                if (nvmlDeviceGetHandleByIndex_v2(0, out IntPtr dev) != 0) return null;
                return nvmlDeviceGetTemperature(dev, 0, out uint c) == 0 && c > 0 ? c : null;
            }
            catch (Exception) { return null; }   // no NVIDIA card or driver
        }

        public void Dispose()
        {
            _adl?.Dispose();
            _adl = null;
            if (_nvmlUp)
            {
                try { nvmlShutdown(); } catch (Exception) { }
                _nvmlUp = false;
            }
        }

        /// <summary>AMD's ADL: one context, the first adapter that reports an edge temperature.</summary>
        private sealed class Adl : IDisposable
        {
            private const int PmlogTemperatureEdge = 8;   // ADLSensorType.PMLOG_TEMPERATURE_EDGE
            private const int SensorCount = 256;

            [UnmanagedFunctionPointer(CallingConvention.StdCall)]
            private delegate IntPtr AllocCallback(int size);

            [DllImport("atiadlxx.dll")] private static extern int ADL2_Main_Control_Create(AllocCallback alloc, int enumConnectedAdapters, out IntPtr context);
            [DllImport("atiadlxx.dll")] private static extern int ADL2_Main_Control_Destroy(IntPtr context);
            [DllImport("atiadlxx.dll")] private static extern int ADL2_Adapter_NumberOfAdapters_Get(IntPtr context, out int count);
            [DllImport("atiadlxx.dll")] private static extern int ADL2_New_QueryPMLogData_Get(IntPtr context, int adapter, IntPtr output);

            private static readonly AllocCallback Alloc = size => Marshal.AllocHGlobal(size);
            private IntPtr _context;
            private int _adapter = -1;
            private IntPtr _buffer = Marshal.AllocHGlobal(4 + SensorCount * 8);

            public static Adl Open()
            {
                if (ADL2_Main_Control_Create(Alloc, 1, out IntPtr ctx) != 0 || ctx == IntPtr.Zero) return null;
                var adl = new Adl { _context = ctx };
                if (ADL2_Adapter_NumberOfAdapters_Get(ctx, out int count) == 0)
                {
                    for (int i = 0; i < count && adl._adapter < 0; i++)
                        if (adl.Query(i).HasValue) adl._adapter = i;
                }
                if (adl._adapter < 0)
                {
                    adl.Dispose();
                    return null;
                }
                return adl;
            }

            public double? EdgeTemperature() => _adapter < 0 ? null : Query(_adapter);

            /// <summary>ADLPMLogDataOutput: int size, then 256 sensors of (int supported, int value).</summary>
            private double? Query(int adapter)
            {
                Marshal.WriteInt32(_buffer, 4 + SensorCount * 8);
                if (ADL2_New_QueryPMLogData_Get(_context, adapter, _buffer) != 0) return null;
                int at = 4 + PmlogTemperatureEdge * 8;
                bool supported = Marshal.ReadInt32(_buffer, at) != 0;
                int value = Marshal.ReadInt32(_buffer, at + 4);
                return supported && value > 0 && value < 150 ? value : null;
            }

            public void Dispose()
            {
                if (_context != IntPtr.Zero)
                {
                    try { ADL2_Main_Control_Destroy(_context); } catch (Exception) { }
                    _context = IntPtr.Zero;
                }
                if (_buffer != IntPtr.Zero)
                {
                    Marshal.FreeHGlobal(_buffer);
                    _buffer = IntPtr.Zero;
                }
            }
        }
    }

    /// <summary>The three reads HWiNFO's layout needs, so the parser can be tested on a plain byte array.</summary>
    public sealed class UnmanagedMemoryAccessorLike
    {
        public UnmanagedMemoryAccessorLike(Func<long, uint> readUInt32, Func<long, double> readDouble, Func<long, byte> readByte)
        {
            ReadUInt32 = readUInt32;
            ReadDouble = readDouble;
            ReadByte = readByte;
        }

        public Func<long, uint> ReadUInt32 { get; }
        public Func<long, double> ReadDouble { get; }
        public Func<long, byte> ReadByte { get; }

        /// <summary>Over a byte array (tests).</summary>
        public static UnmanagedMemoryAccessorLike Of(byte[] b)
            => new UnmanagedMemoryAccessorLike(at => BitConverter.ToUInt32(b, (int)at), at => BitConverter.ToDouble(b, (int)at), at => b[(int)at]);
    }
}
