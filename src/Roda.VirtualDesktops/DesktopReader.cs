// Roda addition (new file, 13 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Threading;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace Roda.VirtualDesktops
{
    /// <summary>
    /// Reads the desktops on a thread of its own and hands the result to the UI thread. A call to Explorer lets window
    /// messages in while it waits; on the UI thread a second read and a focus change arrived that way and Roda froze
    /// (13 Dec 2026). It reads when asked, and when Windows writes its record of the desktops: Win+Ctrl+arrow between
    /// desktops where no window comes to the front gives no other sign (26 Dec 2026).
    /// </summary>
    internal sealed class DesktopReader
    {
        private const string Record = @"Software\Microsoft\Windows\CurrentVersion\Explorer\VirtualDesktops";
        private const int REG_NOTIFY_CHANGE_NAME = 0x1;
        private const int REG_NOTIFY_CHANGE_LAST_SET = 0x4;

        [DllImport("advapi32.dll")]
        private static extern int RegNotifyChangeKeyValue(SafeRegistryHandle hKey, bool bWatchSubtree, int dwNotifyFilter, SafeWaitHandle hEvent, bool fAsynchronous);

        private readonly AutoResetEvent _written = new AutoResetEvent(false);
        private readonly AutoResetEvent _wanted = new AutoResetEvent(false);
        private RegistryKey _record;
        private bool _watching;
        private readonly Dispatcher _ui;
        private readonly Func<List<DesktopInfo>> _read;
        private readonly Action<List<DesktopInfo>> _done;
        private readonly Action<Exception> _failed;
        private int _version;

        /// <param name="read">Runs on the reading thread; null when there is nothing to report.</param>
        public DesktopReader(Dispatcher ui, Func<List<DesktopInfo>> read, Action<List<DesktopInfo>> done, Action<Exception> failed)
        {
            _ui = ui;
            _read = read;
            _done = done;
            _failed = failed;
            new Thread(Loop) { IsBackground = true }.Start();
        }

        /// <summary>Asks for a read; asks made while one is running become one more.</summary>
        public void Request() => _wanted.Set();

        /// <summary>The UI thread has newer state of its own: a read already running is not handed over.</summary>
        public void Discard() => Interlocked.Increment(ref _version);

        private void Loop()
        {
            var signals = new WaitHandle[] { _written, _wanted };
            Watch();
            while (true)
            {
                if (WaitHandle.WaitAny(signals) == 0) _watching = false;   // Windows tells once: ask again before reading
                Watch();
                int version = Volatile.Read(ref _version);
                try
                {
                    List<DesktopInfo> list = _read();
                    if (list != null) Hand(version, () => _done(list));
                }
                catch (Exception ex) { Hand(version, () => _failed(ex)); }
            }
        }

        /// <summary>Asks to be told of the next change; tried again at each read, since Windows makes the record with the
        /// first extra desktop.</summary>
        private void Watch()
        {
            if (_watching) return;
            _record ??= Registry.CurrentUser.OpenSubKey(Record);
            if (_record == null) return;
            _watching = RegNotifyChangeKeyValue(_record.Handle, true, REG_NOTIFY_CHANGE_NAME | REG_NOTIFY_CHANGE_LAST_SET, _written.SafeWaitHandle, true) == 0;
            if (_watching) return;
            _record.Dispose();
            _record = null;
        }

        private void Hand(int version, Action action) =>
            _ui.BeginInvoke(new Action(() => { if (version == Volatile.Read(ref _version)) action(); }));
    }
}
