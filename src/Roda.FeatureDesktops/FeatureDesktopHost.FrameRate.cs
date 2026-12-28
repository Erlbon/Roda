// Roda addition (new file, 28 Dec 2026, card 4250B). Licensed under the Apache License 2.0.
// Frames per second in games: off until the person turns it on in the Games menu. The number stands in the menu over the
// running game; the game's line in the library has the average and the lowest of the latest play.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Controls;
using ManagedShell.Common.Logging;
using Roda.Common;
using Roda.Common.Localization;
using Roda.FeatureDesktops.Games;
using Roda.Machines;

namespace Roda.FeatureDesktops
{
    public sealed partial class FeatureDesktopHost
    {
        /// <summary>Intel's PresentMon, a part of its own, fetched from its GitHub release; Roda never ships it.</summary>
        internal const string PresentMonPart = "presentmon";
        internal const string PresentMonFile = "PresentMon-2.6.1-x64.exe";
        private static string PresentMonExe => PartExe(PresentMonPart, PresentMonFile);

        private sealed record FrameJob(string Game, string PresentMon, int Slot, DateTime Started, FrameCount Count, CancellationTokenSource Stop);

        /// <summary>The games counted now, by process.</summary>
        private readonly Dictionary<int, FrameJob> _frameJobs = new Dictionary<int, FrameJob>();
        private FrameRuns _frameRuns;

        private static string FramesFile => Path.Combine(GamesFolder, "frames.json");

        private FrameRuns FrameRuns
        {
            get
            {
                if (_frameRuns != null) return _frameRuns;
                try { _frameRuns = Games.FrameRuns.Load(FramesFile); }
                catch (Exception ex) when (ex is IOException || ex is JsonException)
                {
                    ShellLogger.Warning("Games: the file with frames per second could not be read, so it starts empty: " + ex.Message);
                    _frameRuns = Games.FrameRuns.Load(null);
                }
                return _frameRuns;
            }
        }

        /// <summary>Steam's number names a Steam game; its folder names one of another store.</summary>
        private static string FramesKey(SteamGame g) => g.Store == null ? "steam:" + g.AppId : g.InstallPath;

        /// <summary>The trace's name in Windows. The lowest free number, so a trace left by a Roda that was ended is taken over
        /// by the next game.</summary>
        private static string FramesSession(FrameJob job) => "Roda-frames-" + job.Slot;

        private void FillFramesMenu(FeatureDesktop d, ItemsControl menu)
        {
            var count = new MenuItem { Header = "Count frames per second", IsCheckable = true, IsChecked = d.CountFrames };
            count.OnTick(() =>
            {
                if (count.IsChecked)
                {
                    TurnOnFrames(d);
                    return;
                }
                d.CountFrames = false;
                Save();
                StopFrames();
                RedrawGames();
            });
            menu.Items.Add(count);
            if (!d.CountFrames) return;
            if (!WindowsGroup.Has(WindowsGroup.PerformanceLogUsers))
                menu.Items.Add(new MenuItem { Header = "Frames per second: sign out and in again to count them", IsEnabled = false });
            if (PresentMonExe != null) return;
            var get = new MenuItem { Header = string.Format(CultureInfo.InvariantCulture, "Get {0}...", "PresentMon") };
            get.Click += (s, e) => GetPart?.Invoke(PresentMonPart);
            menu.Items.Add(get);
        }

        /// <summary>Windows lets only administrators and the group Performance Log Users read its event traces, so the account
        /// joins that group first; then the part is fetched when it is missing.</summary>
        private async void TurnOnFrames(FeatureDesktop d)
        {
            const string group = WindowsGroup.PerformanceLogUsers;
            string title = AutoTranslate.Text("Frames per second");
            if (!WindowsGroup.Has(group) && !await Task.Run(() => WindowsGroup.AddedButNotSignedInAgain(group)))
            {
                if (!await RodaMessage.AskAsync(null, AutoTranslate.Text("Windows lets only members of its group Performance Log Users read when a game shows a picture. Roda can add your account to it: Windows asks for an administrator's yes, and it counts from the next time you sign in. Every program you run can then read such traces too, not only Roda."),
                    title, RodaMessageImage.Information, AutoTranslate.Text("Add my account"))) return;
                if (!await Task.Run(() => WindowsGroup.AddThisAccount(group)))
                {
                    RodaMessage.Show(AutoTranslate.Text("Your account was not added to the group, so Roda does not count frames."), title, RodaMessageImage.Warning);
                    return;
                }
            }
            d.CountFrames = true;
            Save();
            RedrawGames();
            if (PresentMonExe == null) GetPart?.Invoke(PresentMonPart);
        }

        private bool FramesOn => _set.Desktops.Any(d => IsGames(d) && d.CountFrames);

        /// <summary>A Steam or store game came to the front. Steam starts it, so this is where Roda first sees its process.</summary>
        private void CountStoreGame(string programPath, uint pid)
        {
            if (FramesOn && (_steam?.GameOf(programPath) ?? StoreGameOf(programPath)) is { } g) CountFrames(FramesKey(g), (int)pid);
        }

        private async void CountFrames(string game, int pid)
        {
            string exe = PresentMonExe;
            if (!FramesOn || exe == null || _frameJobs.ContainsKey(pid) || !WindowsGroup.Has(WindowsGroup.PerformanceLogUsers)) return;
            int slot = Enumerable.Range(1, _frameJobs.Count + 1).First(n => _frameJobs.Values.All(j => j.Slot != n));
            var job = new FrameJob(game, exe, slot, DateTime.UtcNow, new FrameCount(), new CancellationTokenSource());
            _frameJobs[pid] = job;
            try
            {
                await FrameWatch.FollowAsync(exe, pid, FramesSession(job), job.Count, () =>
                {
                    Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out uint front);
                    return front == pid;
                }, job.Stop.Token);
            }
            catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException || ex is Win32Exception)
            {
                ShellLogger.Warning("Games: counting frames: " + ex.Message);   // the game ended at once, or is not Roda's to follow
            }
            if (job.Stop.IsCancellationRequested) return;   // StopFrames has kept it, and the game may be counted anew
            _frameJobs.Remove(pid);
            KeepFrames(job);
            RedrawGames();
        }

        private void KeepFrames(FrameJob job)
        {
            FrameRun run = job.Count.Result(job.Started);
            if (run == null) return;
            FrameRuns.Add(job.Game, run);
            try
            {
                Directory.CreateDirectory(GamesFolder);
                FrameRuns.Save(FramesFile);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { ShellLogger.Warning("Games: saving the frames per second: " + ex.Message); }
        }

        private void StopFrames()
        {
            List<FrameJob> jobs = _frameJobs.Values.ToList();
            _frameJobs.Clear();
            foreach (FrameJob job in jobs)
            {
                job.Stop.Cancel();
                try { FrameWatch.End(job.PresentMon, FramesSession(job)); }   // here too: when Roda is ending, the count itself gets no more turns
                catch (Win32Exception ex) { ShellLogger.Warning("Games: ending the frame count: " + ex.Message); }
                KeepFrames(job);
            }
        }

        private void RedrawGames()
        {
            foreach (GameLibraryWindow w in _libraries.Values) ShowGames(w);
            ScanConsoles();
        }

        /// <summary>The line in the menu over a running game; null when its frames are not counted.</summary>
        private string FramesNow(int pid) =>
            !_frameJobs.TryGetValue(pid, out FrameJob job) ? null
            : job.Count.Now() is { } n ? string.Format(CultureInfo.InvariantCulture, "{0} frames per second", n)
            : "No frames counted yet";

        /// <summary>The latest play, for a game's line in the library; null when there is none, or counting is off.</summary>
        private string FramesOf(string game) =>
            FramesOn && FrameRuns.Of(game) is { } run
                ? string.Format(CultureInfo.InvariantCulture, "{0} frames per second on average, lowest {1}", run.Average, run.Lowest) : null;
    }
}
#endif
