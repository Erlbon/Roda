// Roda addition (new file, 2 Jan 2027). Licensed under the Apache License 2.0.
// 1 Jan 2027: a drive that did not answer for three and a half minutes froze Roda, because a three-second timer on
// the window thread listed a folder on it (the games desktop's check of Steam's files). Files that can lie on
// another drive and are read again and again are read through this, and what a click writes there is written
// through it: on another thread, one at a time.
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace Roda.Common
{
    /// <summary>One per thing that is read or written. Made and used on the window thread.</summary>
    public sealed class DriveRead
    {
        private readonly Dispatcher _windowThread = Dispatcher.CurrentDispatcher;
        private readonly Queue<Action> _waiting = new Queue<Action>();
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
            Run(read, got, failed);
        }

        /// <summary>As <see cref="Start"/>, for work that must all be done (what a click asked to have written): none
        /// is dropped. While an earlier one has not come back the later ones wait their turn, in the order asked.
        /// What <paramref name="done"/> itself asks for goes before those that wait, so a read, the change made to
        /// what was read and its write stay together.</summary>
        public void InTurn<T>(Func<T> work, Action<T> done, Action<Exception> failed)
        {
            if (_out)
            {
                _waiting.Enqueue(() => InTurn(work, done, failed));
                return;
            }
            Run(work, done, failed);
        }

        private void Run<T>(Func<T> work, Action<T> got, Action<Exception> failed)
        {
            _out = true;
            Task.Run(() =>
            {
                T value = default;
                Exception problem = null;
                try { value = work(); }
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
                    if (_out) return;   // got may have started a newer one itself
                    if (_waiting.Count > 0)
                    {
                        _next = next;
                        _waiting.Dequeue()();
                    }
                    else next?.Invoke();
                }));
            });
        }
    }
}
