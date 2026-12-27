// Roda addition (new file, 27 Dec 2026). Licensed under the Apache License 2.0.
using System;
using System.Runtime.InteropServices;

namespace Roda.Common
{
    /// <summary>For a window that lies under all programs (the desktop, the Games library). Windows opens a program's window
    /// behind the one in front when that was clicked while the program started: clicked, the desktop hid it. So while this window
    /// is the one in front, it takes its place at the bottom again each time a window opens or their order changes: Windows can put
    /// the new one behind only after it has shown it.</summary>
    public sealed class NewWindowsOnTop
    {
        private readonly Action _toBottom;
        private ObjectEvents _shown, _reordered;

        public NewWindowsOnTop(Action toBottom) => _toBottom = toBottom;

        /// <summary>Every message of the window comes through here.</summary>
        public void OnMessage(int msg, IntPtr wParam)
        {
            if (msg != WM_ACTIVATE && msg != WM_DESTROY) return;
            _shown?.Dispose();
            _reordered?.Dispose();
            _shown = _reordered = null;
            if (msg != WM_ACTIVATE || (wParam.ToInt64() & 0xFFFF) == 0) return;
            _shown = new ObjectEvents(EVENT_OBJECT_SHOW, EVENT_OBJECT_SHOW, 0, skipOwnProcess: true, (e, window) => { if (GetAncestor(window, GA_ROOT) == window) _toBottom(); });
            _reordered = new ObjectEvents(ObjectEvents.Reordered, ObjectEvents.Reordered, 0, skipOwnProcess: false, (e, desktop) => _toBottom());
        }

        private const int WM_DESTROY = 0x0002, WM_ACTIVATE = 0x0006;
        private const uint EVENT_OBJECT_SHOW = 0x8002, GA_ROOT = 2;
        [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr window, uint which);
    }
}
