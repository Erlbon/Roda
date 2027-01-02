// Roda addition (new file, 2 Jan 2027). Licensed under the Apache License 2.0.
// 1 Jan 2027: a drive that did not answer for three and a half minutes froze Roda, because a three-second timer on
// the window thread listed a folder on it (the games desktop's check of Steam's files). Files that can lie on
// another drive and are read again and again are read through this: on another thread, one read at a time.
using System;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace Roda.Common
{
    /// <summary>One per thing that is read. Made and used on the window thread.</summary>
    public sealed class DriveRead
    {
        private readonly Dispatcher _windowThread = Dispatcher.CurrentDispatcher;
        private bool _out;
        private Action _next;

        /// <summary>Reads on another thread and hands the result to <paramref name="got"/> on the window thread; what
        /// either of them throws goes to <paramref name="failed"/> there. While an earlier read has not come back
        /// nothing is started: a drive that does not answer holds one thread, not one for every tick. The last read
        /// asked for meanwhile is made when the earlier one has come back, so a change made while it was out is not
        /// missed.</summary>
        public void Start<T>(Func<T> read, Action<T> got, Action<Exception> failed)
        {
            if (_out)
            {
                _next = () => Start(read, got, failed);
                return;
            }
            _out = true;
            Task.Run(() =>
            {
                T value = default;
                Exception problem = null;
                try { value = read(); }
                catch (Exception ex) { problem = ex; }
                _windowThread.BeginInvoke(new Action(() =>
                {
                    _out = false;
                    Action next = _next;
                    _next = null;
                    if (problem == null)
                    {
                        try { got(value); }
                        catch (Exception ex) { problem = ex; }
                    }
                    if (problem != null) failed(problem);
                    if (!_out) next?.Invoke();   // got may have started a newer read itself
                }));
            });
        }
    }
}
