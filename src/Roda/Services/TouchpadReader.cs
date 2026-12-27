#if !RODAPE
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Threading;
using Roda.Common;

namespace Roda.Services
{
    /// <summary>
    /// Roda addition (27 Dec 2026, 4279A): reads where the fingers are on a precision touchpad, through Windows' raw input, whichever program
    /// is in front. The pointer, the clicks and the scrolling stay Windows' own. Made after ThreeFingerDragOnWindows and WinRust (both MIT).
    /// </summary>
    internal sealed class TouchpadReader : IDisposable
    {
        private const int WM_INPUT = 0x00FF, WM_INPUT_DEVICE_CHANGE = 0x00FE, WM_SETTINGCHANGE = 0x001A;
        private const int GIDC_REMOVAL = 2;
        private const uint RID_INPUT = 0x10000003, RIDI_PREPARSEDDATA = 0x20000005, RIM_TYPEHID = 2;
        private const uint RIDEV_REMOVE = 0x1, RIDEV_INPUTSINK = 0x100, RIDEV_DEVNOTIFY = 0x2000;
        private const ushort GenericPage = 0x01, X = 0x30, Y = 0x31;
        private const ushort DigitizerPage = 0x0D, Touchpad = 0x05, Tip = 0x42, ContactCount = 0x54;
        private const int HIDP_STATUS_SUCCESS = 0x00110000;
        /// <summary>For a pad that does not say how large it is.</summary>
        private const double CommonWidthMillimetres = 100;

        private readonly HwndSource _window;
        private readonly Dictionary<IntPtr, Pad> _pads = new();   // null: a device whose reports cannot be read
        // a pad reports as long as a finger touches it. Quiet this long, the report that the fingers are up was lost
        private readonly DispatcherTimer _quiet = new() { Interval = TimeSpan.FromMilliseconds(250) };
        private byte[] _buffer = new byte[256];

        public event Action<TouchpadSwipe> Swiped;

        /// <summary>Windows tells every program that a setting changed; the text says which.</summary>
        public event Action<string> WindowsSettingChanged;

        /// <summary>On a thread with a dispatcher, which then gets the events.</summary>
        public TouchpadReader()
        {
            // a top-level window that is never shown: a message-only one is not told of changed settings
            _window = new HwndSource(new HwndSourceParameters(nameof(TouchpadReader)) { WindowStyle = 0, Width = 0, Height = 0 });
            _window.AddHook(Hook);
            _quiet.Tick += (s, e) =>
            {
                _quiet.Stop();
                foreach (Pad pad in _pads.Values.Where(p => p != null)) pad.Lift();
            };
            if (!Register(RIDEV_INPUTSINK | RIDEV_DEVNOTIFY, _window.Handle))
            {
                int error = Marshal.GetLastWin32Error();
                _window.Dispose();
                throw new Win32Exception(error);
            }
        }

        public void Dispose()
        {
            _quiet.Stop();
            Register(RIDEV_REMOVE, IntPtr.Zero);
            foreach (Pad pad in _pads.Values) pad?.Dispose();
            _pads.Clear();
            _window.Dispose();
        }

        private static bool Register(uint flags, IntPtr window) =>
            RegisterRawInputDevices(new[] { new RAWINPUTDEVICE { UsagePage = DigitizerPage, Usage = Touchpad, Flags = flags, Target = window } }, 1, (uint)Marshal.SizeOf<RAWINPUTDEVICE>());

        private IntPtr Hook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            switch (msg)
            {
                case WM_INPUT:
                    Read(lParam);
                    break;
                case WM_INPUT_DEVICE_CHANGE when wParam.ToInt64() == GIDC_REMOVAL && _pads.Remove(lParam, out Pad gone):
                    gone?.Dispose();
                    break;
                case WM_SETTINGCHANGE when lParam != IntPtr.Zero:
                    WindowsSettingChanged?.Invoke(Marshal.PtrToStringUni(lParam));
                    break;
            }
            return IntPtr.Zero;
        }

        private void Read(IntPtr input)
        {
            uint header = (uint)Marshal.SizeOf<RAWINPUTHEADER>(), size = 0;
            GetRawInputData(input, RID_INPUT, null, ref size, header);
            if (size > _buffer.Length) _buffer = new byte[size];
            uint read = GetRawInputData(input, RID_INPUT, _buffer, ref size, header);
            if (read == uint.MaxValue || read < header + 8) return;
            RAWINPUTHEADER from = MemoryMarshal.Read<RAWINPUTHEADER>(_buffer);
            if (from.Type != RIM_TYPEHID) return;

            // RAWHID: the length of a report, how many there are, and then the reports
            int length = BitConverter.ToInt32(_buffer, (int)header), count = BitConverter.ToInt32(_buffer, (int)header + 4), start = (int)header + 8;
            if (length <= 0 || (long)length * count > read - start) return;
            if (!_pads.TryGetValue(from.Device, out Pad pad)) _pads[from.Device] = pad = Pad.Open(from.Device);
            if (pad == null) return;

            for (int i = 0; i < count; i++)
                if (pad.Report(_buffer.AsSpan(start + i * length, length).ToArray()) is TouchpadSwipe swipe) Swiped?.Invoke(swipe);
            _quiet.Stop();
            if (pad.Busy) _quiet.Start();
        }

        private readonly record struct Axis(int Min, double Millimetres)
        {
            public double At(uint value) => (value - (double)Min) * Millimetres;
        }

        /// <summary>One touchpad: how its reports are laid out, and what the fingers on it are doing.</summary>
        private sealed class Pad : IDisposable
        {
            private readonly IntPtr _layout;
            private readonly List<(ushort Link, Axis X, Axis Y)> _fingers;
            private readonly TouchFrames _frames = new();
            private readonly SwipeTracker _tracker = new();

            private Pad(IntPtr layout, List<(ushort, Axis, Axis)> fingers) => (_layout, _fingers) = (layout, fingers);

            public bool Busy => _tracker.Busy;

            public void Lift() => _tracker.Frame(Array.Empty<(double, double)>());

            public void Dispose() => Marshal.FreeHGlobal(_layout);

            public static Pad Open(IntPtr device)
            {
                uint size = 0;
                GetRawInputDeviceInfo(device, RIDI_PREPARSEDDATA, IntPtr.Zero, ref size);
                if (size == 0) return null;
                IntPtr layout = Marshal.AllocHGlobal((int)size);
                List<(ushort, Axis, Axis)> fingers = GetRawInputDeviceInfo(device, RIDI_PREPARSEDDATA, layout, ref size) == uint.MaxValue ? new() : Fingers(layout);
                if (fingers.Count > 0) return new Pad(layout, fingers);
                Marshal.FreeHGlobal(layout);
                return null;
            }

            private static List<(ushort, Axis, Axis)> Fingers(IntPtr layout)
            {
                var fingers = new List<(ushort, Axis, Axis)>();
                if (HidP_GetCaps(layout, out HIDP_CAPS caps) != HIDP_STATUS_SUCCESS || caps.NumberInputValueCaps == 0) return fingers;
                ushort count = caps.NumberInputValueCaps;
                var values = new HIDP_VALUE_CAPS[count];
                if (HidP_GetValueCaps(0, values, ref count, layout) != HIDP_STATUS_SUCCESS) return fingers;

                foreach (HIDP_VALUE_CAPS x in values.Take(count).Where(v => v.UsagePage == GenericPage && v.Usage == X && v.LogicalMax > v.LogicalMin))
                    foreach (HIDP_VALUE_CAPS y in values.Take(count).Where(v => v.UsagePage == GenericPage && v.Usage == Y && v.LinkCollection == x.LinkCollection))
                    {
                        double? across = PerUnit(x), down = PerUnit(y);
                        double common = CommonWidthMillimetres / ((double)x.LogicalMax - x.LogicalMin);
                        fingers.Add((x.LinkCollection, new Axis(x.LogicalMin, across ?? down ?? common), new Axis(y.LogicalMin, down ?? across ?? common)));
                    }
                return fingers;
            }

            private static double? PerUnit(HIDP_VALUE_CAPS v) =>
                TouchFrames.MillimetresPerUnit(v.LogicalMin, v.LogicalMax, v.PhysicalMin, v.PhysicalMax, v.Units, v.UnitsExp);

            public TouchpadSwipe? Report(byte[] report)
            {
                uint length = (uint)report.Length;
                HidP_GetUsageValue(0, DigitizerPage, 0, ContactCount, out uint count, _layout, report, length);
                var touching = _frames.Report((int)count, _fingers.Select(f =>
                {
                    HidP_GetUsageValue(0, GenericPage, f.Link, X, out uint x, _layout, report, length);
                    HidP_GetUsageValue(0, GenericPage, f.Link, Y, out uint y, _layout, report, length);
                    var on = new ushort[8];
                    uint many = (uint)on.Length;
                    bool tip = HidP_GetUsages(0, DigitizerPage, f.Link, on, ref many, _layout, report, length) == HIDP_STATUS_SUCCESS && on.Take((int)many).Contains(Tip);
                    return (tip, f.X.At(x), f.Y.At(y));
                }));
                return touching == null ? null : _tracker.Frame(touching);
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RAWINPUTDEVICE
        {
            public ushort UsagePage, Usage;
            public uint Flags;
            public IntPtr Target;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RAWINPUTHEADER
        {
            public uint Type, Size;
            public IntPtr Device, WParam;
        }

        [StructLayout(LayoutKind.Explicit, Size = 64)]
        private struct HIDP_CAPS
        {
            [FieldOffset(48)] public ushort NumberInputValueCaps;
        }

        [StructLayout(LayoutKind.Explicit, Size = 72)]
        private struct HIDP_VALUE_CAPS
        {
            [FieldOffset(0)] public ushort UsagePage;
            [FieldOffset(6)] public ushort LinkCollection;
            [FieldOffset(32)] public uint UnitsExp;
            [FieldOffset(36)] public uint Units;
            [FieldOffset(40)] public int LogicalMin;
            [FieldOffset(44)] public int LogicalMax;
            [FieldOffset(48)] public int PhysicalMin;
            [FieldOffset(52)] public int PhysicalMax;
            [FieldOffset(56)] public ushort Usage;   // the first one, when the pad describes several at once
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterRawInputDevices(RAWINPUTDEVICE[] devices, uint count, uint size);

        [DllImport("user32.dll")]
        private static extern uint GetRawInputData(IntPtr input, uint command, [Out] byte[] data, ref uint size, uint header);

        [DllImport("user32.dll", EntryPoint = "GetRawInputDeviceInfoW")]
        private static extern uint GetRawInputDeviceInfo(IntPtr device, uint command, IntPtr data, ref uint size);

        [DllImport("hid.dll")]
        private static extern int HidP_GetCaps(IntPtr layout, out HIDP_CAPS caps);

        [DllImport("hid.dll")]
        private static extern int HidP_GetValueCaps(int reportType, [Out] HIDP_VALUE_CAPS[] values, ref ushort count, IntPtr layout);

        [DllImport("hid.dll")]
        private static extern int HidP_GetUsageValue(int reportType, ushort page, ushort link, ushort usage, out uint value, IntPtr layout, byte[] report, uint length);

        [DllImport("hid.dll")]
        private static extern int HidP_GetUsages(int reportType, ushort page, ushort link, [Out] ushort[] usages, ref uint count, IntPtr layout, byte[] report, uint length);
    }
}
#endif
