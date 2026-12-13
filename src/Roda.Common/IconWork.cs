// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// 12 Dec 2026, card 2833 (finding B2 in docs/shell-robustness.md): icons for programs, files and search results come
// through other programs' icon handlers. They used to run one after another on ManagedShell's single icon thread with
// no time limit, so one hung handler stopped every icon for the rest of the session. Here each icon has a time limit;
// a worker that overran is left behind and a fresh one takes the queue, and a kind of file that missed twice gets the
// plain icon for the session. Moving the handlers out of Roda altogether is card 2854.
using System;
using System.Collections.Concurrent;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using ManagedShell.Common.Logging;

namespace Roda.Common
{
    public sealed class IconWork
    {
        /// <summary>The one Roda uses for icons.</summary>
        public static IconWork Shared { get; } = new IconWork(TimeSpan.FromSeconds(5));

        /// <summary>Misses (overran or threw) of one kind before that kind gets the plain icon for the session.</summary>
        public const int MissesBeforePlain = 2;

        private readonly TimeSpan _limit;
        private readonly object _gate = new object();
        private readonly ConcurrentDictionary<string, int> _misses = new ConcurrentDictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private Worker _worker;
        private int _abandoned;

        public IconWork(TimeSpan limit)
        {
            _limit = limit;
        }

        /// <summary>Workers left behind because an icon handler did not come back in time.</summary>
        public int Abandoned => Volatile.Read(ref _abandoned);

        /// <summary>True when this kind has missed often enough to get the plain icon for the session.</summary>
        public bool GivenUp(string kind) => kind != null && _misses.TryGetValue(kind, out int misses) && misses >= MissesBeforePlain;

        /// <summary>
        /// Runs <paramref name="load"/> on the icon worker (a single-threaded-apartment background thread). The task
        /// gives null when the kind has been given up, when the load threw, or when it ran past the time limit; the
        /// last two count as a miss for <paramref name="kind"/>. A null answer from the load itself is not a miss.
        /// </summary>
        public Task<T> Run<T>(string kind, Func<T> load) where T : class
        {
            if (load == null) throw new ArgumentNullException(nameof(load));
            if (GivenUp(kind)) return Task.FromResult<T>(null);

            var job = new Job(kind, () => load());
            lock (_gate)
            {
                _worker ??= new Worker(this);
                _worker.Add(job);
            }
            return job.Done.Task.ContinueWith(t => t.Result as T, CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        }

        /// <summary>
        /// What counts as one kind for <see cref="MissesBeforePlain"/>: the extension, and for programs, shortcuts and
        /// anything on a network share also the drive or share, so one dead share does not cost every shortcut its
        /// icon. A folder is "folder" plus its drive.
        /// </summary>
        public static string KindOf(string path, bool isFolder = false)
        {
            if (string.IsNullOrWhiteSpace(path)) return "";
            string root;
            try { root = Path.GetPathRoot(path) ?? ""; }
            catch (ArgumentException) { root = ""; }
            if (isFolder) return "folder@" + root.ToLowerInvariant();

            string ext;
            try { ext = Path.GetExtension(path).ToLowerInvariant(); }
            catch (ArgumentException) { ext = ""; }
            bool perPlace = path.StartsWith(@"\\", StringComparison.Ordinal)
                || ext == ".exe" || ext == ".lnk" || ext == ".url" || ext == ".dll" || ext == ".ico" || ext == "";
            return perPlace ? ext + "@" + root.ToLowerInvariant() : ext;
        }

        private void Miss(string kind)
        {
            if (string.IsNullOrEmpty(kind)) return;
            int misses = _misses.AddOrUpdate(kind, 1, (_, n) => n + 1);
            if (misses == MissesBeforePlain)
                ShellLogger.Warning($"IconWork: {kind} missed {misses} times; plain icons for it from now on");
        }

        private void Finished(Worker worker, Job job, object result, Exception error)
        {
            lock (_gate)
            {
                if (job.Settled) return;   // the time limit came first
                job.Settled = true;
                job.Timer?.Dispose();
            }
            if (error != null)
            {
                ShellLogger.Debug($"IconWork: an icon of kind {job.Kind} failed: {error.Message}");
                Miss(job.Kind);
                job.Done.TrySetResult(null);
            }
            else
            {
                job.Done.TrySetResult(result);
            }
        }

        private void Overran(Worker worker, Job job)
        {
            lock (_gate)
            {
                if (job.Settled) return;
                job.Settled = true;
                job.Timer?.Dispose();
                worker.Abandoned = true;
                Interlocked.Increment(ref _abandoned);
                var fresh = new Worker(this);
                while (worker.Queue.TryTake(out Job waiting)) fresh.Add(waiting);
                worker.Queue.CompleteAdding();
                if (ReferenceEquals(_worker, worker) || _worker == null) _worker = fresh;
                else while (fresh.Queue.TryTake(out Job moved)) _worker.Add(moved);
            }
            ShellLogger.Warning($"IconWork: an icon of kind {job.Kind} did not come in {_limit.TotalSeconds:0} s; a fresh icon worker took over");
            Miss(job.Kind);
            job.Done.TrySetResult(null);
        }

        private void Started(Worker worker, Job job)
        {
            lock (_gate)
            {
                if (job.Settled) return;
                job.Timer = new Timer(_ => Overran(worker, job), null, _limit, Timeout.InfiniteTimeSpan);
            }
        }

        private sealed class Job
        {
            public Job(string kind, Func<object> load)
            {
                Kind = kind;
                Load = load;
            }

            public string Kind { get; }
            public Func<object> Load { get; }
            public TaskCompletionSource<object> Done { get; } = new TaskCompletionSource<object>(TaskCreationOptions.RunContinuationsAsynchronously);
            public Timer Timer { get; set; }
            public bool Settled { get; set; }
        }

        private sealed class Worker
        {
            private readonly IconWork _owner;

            public Worker(IconWork owner)
            {
                _owner = owner;
                var thread = new Thread(Loop) { IsBackground = true, Name = nameof(IconWork) };
                thread.SetApartmentState(ApartmentState.STA);
                thread.Start();
            }

            public BlockingCollection<Job> Queue { get; } = new BlockingCollection<Job>();
            public volatile bool Abandoned;

            public void Add(Job job) => Queue.Add(job);

            private void Loop()
            {
                foreach (Job job in Queue.GetConsumingEnumerable())
                {
                    _owner.Started(this, job);
                    object result = null;
                    Exception error = null;
                    try { result = job.Load(); }
                    catch (Exception ex) { error = ex; }
                    _owner.Finished(this, job, result, error);
                    if (Abandoned) return;
                }
            }
        }
    }
}
