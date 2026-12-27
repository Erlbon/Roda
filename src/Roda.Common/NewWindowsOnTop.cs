// Roda addition (new file, 27 Dec 2026). Licensed under the Apache License 2.0.
using System;
using System.Runtime.InteropServices;
using Roda.Interop;

namespace Roda.Common
{
    /// <summary>For a window that lies under all programs (the desktop, the Games library). Windows puts a program's new window
    /// behind the one in front when the program may not come forward by itself. With one of Roda's in front, after a click on the
    /// wallpaper or when the last program went away, the new one could land under the desktop, which hid it. So while Roda is in
    /// front, this window takes its place at the bottom again each time a window opens or their order changes.</summary>
    public sealed class NewWindowsOnTop : IDisposable
    {
        private readonly Action _toBottom;
        private readonly ObjectEvents _front;
        private ObjectEvents _shown, _reordered;

        public NewWindowsOnTop(Action toBottom)
        {
            _toBottom = toBottom;
            _front = new ObjectEvents(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND, 0, skipOwnProcess: false, (e, window) => Follow());
            Follow();
        }

        private void Follow()
        {
            bool roda = WindowInterop.GetProcessId(GetForegroundWindow()) == (uint)Environment.ProcessId;
            if (roda == (_shown != null)) return;
            if (!roda) { StopWatching(); return; }
            _shown = new ObjectEvents(EVENT_OBJECT_SHOW, EVENT_OBJECT_SHOW, 0, skipOwnProcess: true, (e, window) => { if (GetAncestor(window, GA_ROOT) == window) _toBottom(); });
            _reordered = new ObjectEvents(ObjectEvents.Reordered, ObjectEvents.Reordered, 0, skipOwnProcess: false, (e, desktop) => _toBottom());
            _toBottom();
        }

        private void StopWatching()
        {
            _shown?.Dispose();
            _reordered?.Dispose();
            _shown = _reordered = null;
        }

        public void Dispose()
        {
            _front.Dispose();
            StopWatching();
        }

        private const uint EVENT_SYSTEM_FOREGROUND = 3, EVENT_OBJECT_SHOW = 0x8002, GA_ROOT = 2;
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr window, uint which);
    }
}
