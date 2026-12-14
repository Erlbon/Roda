// Roda addition (new file, 13 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows.Threading;

namespace Roda.VirtualDesktops
{
    /// <summary>
    /// Reads the desktops on a thread of its own and hands the result to the UI thread. A call to Explorer lets window
    /// messages in while it waits; on the UI thread a second read and a focus change arrived that way and Roda froze
    /// (13 Dec 2026).
    /// </summary>
    internal sealed class DesktopReader
    {
        private readonly AutoResetEvent _wanted = new AutoResetEvent(false);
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
            while (true)
            {
                _wanted.WaitOne();
                int version = Volatile.Read(ref _version);
                try
                {
                    List<DesktopInfo> list = _read();
                    if (list != null) Hand(version, () => _done(list));
                }
                catch (Exception ex) { Hand(version, () => _failed(ex)); }
            }
        }

        private void Hand(int version, Action action) =>
            _ui.BeginInvoke(new Action(() => { if (version == Volatile.Read(ref _version)) action(); }));
    }
}
