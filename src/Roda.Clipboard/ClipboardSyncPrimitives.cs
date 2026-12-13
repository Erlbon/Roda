// Roda addition (13 Dec 2026, ROADMAP 1643A). Licensed under the Apache License 2.0.
// NativeClipboardAccess and ClipboardChangeTokenSource are adapted from Jeric-X/SyncClipboard
// (Copyright (c) 2022 JericX, MIT License; see THIRD-PARTY-NOTICES.md).
using System;
using System.Threading;

namespace Roda.Clipboard
{
    /// <summary>
    /// Process-wide lock around native OS clipboard operations so Roda's own reads and writes never race each other.
    /// </summary>
    public static class NativeClipboardAccess
    {
        public static SemaphoreSlim Semaphore { get; } = new SemaphoreSlim(1, 1);
    }

    /// <summary>
    /// Cancellation token that fires when a newer clipboard update supersedes an in-flight clipboard read.
    /// </summary>
    public sealed class ClipboardChangeToken : IDisposable
    {
        private readonly CancellationTokenSource _cts;

        internal ClipboardChangeToken(CancellationTokenSource cts)
        {
            _cts = cts;
        }

        public CancellationToken Token => _cts.Token;
        public bool IsCancellationRequested => _cts.IsCancellationRequested;

        public void Dispose() => _cts.Dispose();
    }

    /// <summary>
    /// Tracks the latest clipboard update so an older slow read can abort cleanly when a new copy arrives.
    /// </summary>
    public sealed class ClipboardChangeTokenSource : IDisposable
    {
        private readonly object _gate = new object();
        private CancellationTokenSource _current = new CancellationTokenSource();
        private bool _disposed;

        public ClipboardChangeToken StartNext(CancellationToken externalToken = default)
        {
            lock (_gate)
            {
                if (_disposed)
                {
                    var cancelled = new CancellationTokenSource();
                    cancelled.Cancel();
                    return new ClipboardChangeToken(cancelled);
                }

                try { _current.Cancel(); } catch (ObjectDisposedException) { }
                _current.Dispose();
                _current = new CancellationTokenSource();

                var linked = externalToken.CanBeCanceled
                    ? CancellationTokenSource.CreateLinkedTokenSource(_current.Token, externalToken)
                    : CancellationTokenSource.CreateLinkedTokenSource(_current.Token);
                return new ClipboardChangeToken(linked);
            }
        }

        public void CancelCurrent()
        {
            lock (_gate)
            {
                if (_disposed) return;
                try { _current.Cancel(); } catch (ObjectDisposedException) { }
            }
        }

        public void Dispose()
        {
            lock (_gate)
            {
                if (_disposed) return;
                _disposed = true;
                try { _current.Cancel(); } catch (ObjectDisposedException) { }
                _current.Dispose();
            }
        }
    }
}
