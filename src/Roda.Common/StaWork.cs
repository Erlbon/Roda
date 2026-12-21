// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// 12 Dec 2026, card 2833 (finding B5 in docs/shell-robustness.md): shell folders are asked for their names on threads of
// their own, so an unreachable mapped folder can no longer hold the UI thread. Whatever has not answered by the time
// limit is left to finish on its own.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Roda.Common
{
    /// <summary>One answer from <see cref="StaWork.All{T}"/>: <see cref="Answered"/> is false when the piece of work
    /// threw or had not finished within the time limit.</summary>
    public readonly struct StaAnswer<T>
    {
        public StaAnswer(bool answered, T value)
        {
            Answered = answered;
            Value = value;
        }

        public bool Answered { get; }
        public T Value { get; }
    }

    public static class StaWork
    {
        /// <summary>
        /// Runs each piece of work on its own single-threaded-apartment background thread (shell objects want one)
        /// and waits for them together, at most <paramref name="limit"/>. The answers come back in the same order. A
        /// piece that throws or is still running at the limit gives an unanswered slot; a running one is not stopped
        /// (it cannot be), but its thread is a background thread and does not keep Roda alive.
        /// </summary>
        public static async Task<StaAnswer<T>[]> All<T>(IReadOnlyList<Func<T>> work, TimeSpan limit)
        {
            if (work == null) throw new ArgumentNullException(nameof(work));
            var slots = new TaskCompletionSource<T>[work.Count];
            for (int i = 0; i < work.Count; i++)
            {
                var slot = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
                slots[i] = slot;
                Func<T> piece = work[i];
                var thread = new Thread(() =>
                {
                    try { slot.TrySetResult(piece()); }
                    catch (Exception ex) { slot.TrySetException(ex); }
                })
                {
                    IsBackground = true,
                    Name = nameof(StaWork),
                };
                thread.SetApartmentState(ApartmentState.STA);
                thread.Start();
            }

            // reading t.Exception marks a thrown piece as observed; otherwise the finalizer rethrows it as UnobservedTaskException (crash file)
            Task finished = Task.WhenAll(slots.Select(s => s.Task.ContinueWith(t => { _ = t.Exception; }, TaskScheduler.Default)));
            await Task.WhenAny(finished, Task.Delay(limit)).ConfigureAwait(false);

            return slots.Select(s => s.Task.Status == TaskStatus.RanToCompletion
                ? new StaAnswer<T>(true, s.Task.Result)
                : new StaAnswer<T>(false, default)).ToArray();
        }
    }
}
