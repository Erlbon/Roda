// Roda addition (new file, 25 Dec 2026, card 4262A). Licensed under the Apache License 2.0.
// The jobs of the Code room that wait for Allow (2754B) also stand under "Waiting for you" in the status panel, whether or
// not a Code room is open. The answer goes the same way as from the Jobs button: into the job's file.

#if !RODAPE
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows.Threading;
using ManagedShell.Common.Logging;
using Roda.ActionCentre;
using Roda.Ai;

namespace Roda
{
    internal static class WaitingJobs
    {
        private const string KeyStart = "job-waiting:";
        private static DispatcherTimer _timer;
        private static Roda.Common.DriveRead _read;
        private static HashSet<string> _shown = new HashSet<string>();

        /// <summary>On the window thread. The queue folder is read every 10 seconds, and at once when Roda changed it;
        /// the read itself is on another thread, so a drive that does not answer cannot stop Roda (2 Jan 2027).</summary>
        internal static void Start()
        {
            _read = new Roda.Common.DriveRead();
            _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(10) };
            _timer.Tick += (s, e) => Show();
            _timer.Start();
            JobQueue.Changed += Show;
        }

        private static void Show()
        {
            AlertCenter center = ActionCentreHost.Instance?.Center;
            if (center == null) return;
            _read.Start(() => JobQueue.Waiting(JobQueue.DefaultRoot()), waiting =>
            {
                var now = new HashSet<string>(waiting.Select(j => KeyStart + j.Id));
                foreach (string gone in _shown.Where(k => !now.Contains(k)).ToList()) center.DismissKey(gone);
                foreach (JobEntry job in waiting.Where(j => !_shown.Contains(KeyStart + j.Id))) center.Post(AlertFor(job));
                _shown = now;
            }, ex => ShellLogger.Warning("Waiting for you: job queue: " + ex.Message));
        }

        private static Alert AlertFor(JobEntry job) => new Alert
        {
            Key = KeyStart + job.Id,
            Source = "Jobs",
            Title = job.Name,
            Message = job.Prompt == null ? "wants to start" : $"wants to run: {job.Prompt}",
            Colour = AlertColour.Yellow,
            WaitingSince = job.Created ?? DateTime.Now,
            Act = () => Answer(job.Id, true),
            SecondAct = () => Answer(job.Id, false),
        };

        private static void Answer(string id, bool allow)
        {
            try
            {
                bool ok = allow ? JobQueue.Allow(JobQueue.DefaultRoot(), id, DateTime.Now) : JobQueue.Cancel(JobQueue.DefaultRoot(), id, DateTime.Now);
                if (!ok) ShellLogger.Warning("Waiting for you: job " + id + " is not in the queue any more");
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is JsonException)
            {
                ShellLogger.Warning("Waiting for you: job " + id + ": " + ex.Message);
                _shown.Remove(KeyStart + id);   // the answer did not reach the file, so the question comes back
            }
        }
    }
}
#endif
