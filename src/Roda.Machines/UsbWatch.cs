// Roda addition (11 Dec 2026, 2744A). Licensed under the Apache License 2.0.
// Tells when a USB device is plugged in or taken out, from Windows' own notice (WM_DEVICECHANGE for the USB device
// interface class), so Roda looks for a phone on a cable only when something was plugged in: nothing runs on a timer.
using System;
using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace Roda.Machines
{
    public sealed class UsbWatch : IDisposable
    {
        // GUID_DEVINTERFACE_USB_DEVICE
        private static readonly Guid UsbDevice = new Guid("A5DCBF10-6530-11D2-901F-00C04FB951ED");

        private const int WM_DEVICECHANGE = 0x0219;
        private const int DBT_DEVICEARRIVAL = 0x8000;
        private const int DBT_DEVICEREMOVECOMPLETE = 0x8004;
        private const int DBT_DEVTYP_DEVICEINTERFACE = 5;
        private const int DEVICE_NOTIFY_WINDOW_HANDLE = 0;

        private HwndSource _window;
        private IntPtr _notify;

        /// <summary>A USB device came (true) or went (false). Raised on the thread that started the watch.</summary>
        public event Action<bool> Changed;

        /// <summary>Starts watching on the calling thread, which must run a dispatcher (Roda's UI thread).</summary>
        public static UsbWatch Start()
        {
            var watch = new UsbWatch();
            // a message-only window (HWND_MESSAGE): never shown, gets the notices it registers for
            watch._window = new HwndSource(new HwndSourceParameters(nameof(UsbWatch)) { ParentWindow = new IntPtr(-3), Width = 0, Height = 0, WindowStyle = 0 });
            watch._window.AddHook(watch.Hook);
            var filter = new DEV_BROADCAST_DEVICEINTERFACE
            {
                dbcc_size = Marshal.SizeOf<DEV_BROADCAST_DEVICEINTERFACE>(),
                dbcc_devicetype = DBT_DEVTYP_DEVICEINTERFACE,
                dbcc_classguid = UsbDevice,
            };
            watch._notify = RegisterDeviceNotification(watch._window.Handle, ref filter, DEVICE_NOTIFY_WINDOW_HANDLE);
            if (watch._notify == IntPtr.Zero)
            {
                int error = Marshal.GetLastWin32Error();
                watch.Dispose();
                throw new InvalidOperationException("Windows did not take the USB watch (error " + error + ")");
            }
            return watch;
        }

        private IntPtr Hook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg != WM_DEVICECHANGE || lParam == IntPtr.Zero) return IntPtr.Zero;
            int what = wParam.ToInt32();
            if (what != DBT_DEVICEARRIVAL && what != DBT_DEVICEREMOVECOMPLETE) return IntPtr.Zero;
            if (Marshal.ReadInt32(lParam, 4) != DBT_DEVTYP_DEVICEINTERFACE) return IntPtr.Zero;
            Changed?.Invoke(what == DBT_DEVICEARRIVAL);
            return IntPtr.Zero;
        }

        public void Dispose()
        {
            if (_notify != IntPtr.Zero) { UnregisterDeviceNotification(_notify); _notify = IntPtr.Zero; }
            if (_window != null) { _window.RemoveHook(Hook); _window.Dispose(); _window = null; }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DEV_BROADCAST_DEVICEINTERFACE
        {
            public int dbcc_size;
            public int dbcc_devicetype;
            public int dbcc_reserved;
            public Guid dbcc_classguid;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 1)]
            public string dbcc_name;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr RegisterDeviceNotification(IntPtr recipient, ref DEV_BROADCAST_DEVICEINTERFACE filter, int flags);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnregisterDeviceNotification(IntPtr handle);
    }
}
