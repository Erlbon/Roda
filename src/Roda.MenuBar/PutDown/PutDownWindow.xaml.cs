// Roda addition (new file, 25 Dec 2026, card 4253A). Licensed under the Apache License 2.0, like the rest of this tree.
// The window for putting a job down and picking it up, opened from the desktop button's menu. Putting down shows first what
// comes back and what does not; nothing is asked to close before Put down is pressed here. There is one such window at a
// time, so no job is put down or picked up twice at once.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using ManagedShell.Common.Logging;
using Roda.Common;
using Roda.Common.Localization;
using Roda.VirtualDesktops;

namespace Roda.MenuBar.PutDown
{
    public partial class PutDownWindow : Window
    {
        /// <summary>A line of the list, in words.</summary>
        public sealed record Row(string Name, string ProgramName, string About, string State, string Note, bool Good)
        {
            public string Spoken => string.Join(", ", new[] { Name, ProgramName, State, Note }.Where(t => !string.IsNullOrEmpty(t)));
        }

        private static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(500);

        private static PutDownWindow _open;

        private readonly IJobWindows _windows;
        private readonly JobStore _store;
        private bool _closed;
        // windows are being closed or opened. Until that has ended this window stays, and so no other job is begun
        private bool _running;
        // the person pressed the button that ends the waiting, or closed the window
        private bool _enough;
        private bool _closeAfter;
        private Action _main, _other, _leave;

        /// <param name="withProgress">The windows that show their progress on the taskbar. Called on Roda's own thread.</param>
        public static void PutDown(string name, DesktopInfo desktop, Func<List<IntPtr>> withProgress) => ShowOne(w => w.StartPutDown(name, desktop.Id), withProgress);

        public static void PickUp(Job job) => ShowOne(w => w.StartPickUp(job), () => new List<IntPtr>());

        private static void ShowOne(Action<PutDownWindow> start, Func<List<IntPtr>> withProgress)
        {
            if (_open is { _running: false }) _open.Close();
            if (_open == null)
            {
                _open = new PutDownWindow(new PcWindows(() => OnRodasThread(DesktopService.Instance.WindowsOnAnyDesktop), () => OnRodasThread(withProgress)), JobStore.Rodas);
                _open.Closed += (s, e) => _open = null;
                start(_open);
                _open.Show();
            }
            _open.Activate();
        }

        // Windows' desktops and the taskbar's list answer there only
        private static List<IntPtr> OnRodasThread(Func<List<IntPtr>> read) => System.Windows.Application.Current.Dispatcher.Invoke(read);

        internal PutDownWindow(IJobWindows windows, JobStore store)
        {
            _windows = windows;
            _store = store;
            InitializeComponent();
            this.KeepInWorkArea();
            Closing += (s, e) =>
            {
                if (!_running) return;
                e.Cancel = true;
                _enough = true;
                _closeAfter = true;
            };
            Closed += (s, e) => _closed = true;
        }

        private void Ended()
        {
            _running = false;
            if (_closeAfter) Close();
        }

        private void Buttons(string leave, Action onLeave, string main = null, Action onMain = null, string other = null, Action onOther = null)
        {
            Leave.Content = leave;
            _leave = onLeave;
            Main.Content = main;
            Main.Visibility = main == null ? Visibility.Collapsed : Visibility.Visible;
            _main = onMain;
            Other.Content = other;
            Other.Visibility = other == null ? Visibility.Collapsed : Visibility.Visible;
            _other = onOther;
        }

        internal void Show(IEnumerable<JobLine> lines)
        {
            List<Row> rows = lines.Select(l => new Row(l.Name, l.ProgramName, l.About, DisplayString.Translate(l.State), l.Note == null ? null : DisplayString.Translate(l.Note), l.Good)).ToList();
            // made anew only when something changed, so the list stays where it was scrolled to
            if (Items.ItemsSource is not List<Row> old || !old.SequenceEqual(rows)) Items.ItemsSource = rows;
        }

        /// <summary>Off the UI thread, on one with COM started.</summary>
        private static async Task<T> Away<T>(Func<T> work)
        {
            StaAnswer<T>[] answer = await StaWork.All(new[] { work }, Timeout.InfiniteTimeSpan);
            return answer[0].Answered ? answer[0].Value : throw new InvalidOperationException("the windows could not be read");
        }

        // ---- putting down ----

        private async void StartPutDown(string name, Guid desktop)
        {
            Title = $"Put down {name}";
            About.Text = "Every window here is asked to close, but for those that stay open. Save first: what is not saved does not come back, and some programs close without asking. Only the file or folder named here comes back, not other tabs of the same window. Let downloads, burning and printing end first: Roda sees them only when they show on the taskbar how far they are, and never when the window bar is off.";
            Buttons("Cancel", Close);
            Line.Begin("Looking at the windows...");
            await ShowPlan(name, desktop, "");
        }

        private (List<PlannedWindow> Plan, bool NotAll) ReadPlan(Guid desktop)
        {
            List<JobWindow> all = _windows.Open();
            (HashSet<long> here, bool notAll) = Dispatcher.Invoke(() =>
                (all.Select(w => w.Mark.Handle).Where(h => DesktopService.Instance.BelongsTo((IntPtr)h, desktop)).ToHashSet(),
                    all.Any(w => w.Class != WindowRules.Ghost && DesktopService.Instance.HasNoDesktop((IntPtr)w.Mark.Handle))));
            return (_windows.Plan(WindowRules.Chosen(all, w => here.Contains(w.Mark.Handle))), notAll);
        }

        private async Task ShowPlan(string name, Guid desktop, string said)
        {
            (List<PlannedWindow> Plan, bool NotAll) read;
            try { read = await Away(() => ReadPlan(desktop)); }
            catch (InvalidOperationException)
            {
                Line.End("The windows could not be read.");
                return;
            }
            if (_closed) return;
            ShowPlan(read.Plan, read.NotAll, said, () => PressPutDown(name, desktop, read));
        }

        internal void ShowPlan(List<PlannedWindow> plan, bool notAll, string said, Action putDown)
        {
            NotAll.Visibility = notAll ? Visibility.Visible : Visibility.Collapsed;
            Show(PutDownRun.Lines(plan));
            bool any = PutDownRun.ToKeep(plan).Count > 0;
            Line.End(any ? said : plan.Any(p => p.Window.FilesMoving) ? WindowRules.FilesMove : "There is nothing here that Roda can bring back.");
            if (any) Buttons("Cancel", Close, "Put down", putDown);
        }

        private async void PressPutDown(string name, Guid desktop, (List<PlannedWindow> Plan, bool NotAll) shown)
        {
            Buttons("Cancel", Close);
            Line.Begin("Looking at the windows...");
            (List<PlannedWindow> Plan, bool NotAll) read;
            try { read = await Away(() => ReadPlan(desktop)); }
            catch (InvalidOperationException) { read = default; }
            if (_closed) return;
            if (read.Plan == null || read.NotAll != shown.NotAll || !PutDownRun.Same(shown.Plan, read.Plan))
            {
                // only what the person has seen is asked to close
                if (read.Plan != null) ShowPlan(read.Plan, read.NotAll, "The windows have changed. Look at the list again.", () => PressPutDown(name, desktop, read));
                else Line.End("The windows could not be read.");
                return;
            }

            _running = true;
            var run = new PutDownRun(_windows, _store, name, DateTime.Now, read.Plan);
            Buttons("Leave the rest open", () => _enough = true);
            Line.Step("Writing down what is open...");
            string fault = await Task.Run(() =>
            {
                try { run.Begin(); return null; }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return ex.GetType().Name; }
            });
            if (fault != null)
            {
                Ended();
                ShellLogger.Warning("Put down: the record could not be written: " + fault);
                Line.End("Roda could not write down what is open, so nothing was closed.");
                Buttons("Close", Close);
                return;
            }
            Line.Step("Waiting for the windows to close. A program may ask you something first.");
            await Follow(run.Step, run.LeaveRest, () => run.Now);
            Ended();
            if (_closed) return;
            Line.End(run.Outcome);
            Buttons("Close", Close);
        }

        /// <summary>Steps until nothing is waited for, or the person has had enough.</summary>
        private async Task Follow(Func<bool> step, Action stop, Func<List<JobLine>> now)
        {
            Show(now());
            while (!_enough)
            {
                await Task.Delay(Pause);
                bool done = await Away(step);
                Show(now());
                if (done) return;
            }
            await Away(() => { stop(); return true; });
            Show(now());
        }

        // ---- picking up ----

        internal async void StartPickUp(Job job)
        {
            Title = $"Pick up {job.Name}";
            About.Visibility = Visibility.Collapsed;
            await PickUpNow(job);
        }

        private async Task PickUpNow(Job job)
        {
            _enough = false;
            _running = true;
            var run = new PickUpRun(_windows, _store, job);
            Show(run.Now);
            Buttons("Stop waiting", () => _enough = true);
            Line.Begin("Opening the windows...");
            try
            {
                await Away(() => { run.Begin(); return true; });
                await Follow(run.Step, run.Stop, () => run.Now);
            }
            catch (InvalidOperationException)
            {
                Line.End("The windows could not be read.");
                Buttons("Close", Close);
                return;
            }
            finally { Ended(); }
            if (_closed) return;
            if (run.Left == 0)
            {
                Line.End("The job is picked up.");
                Buttons("Close", Close);
                return;
            }
            Line.End("The job keeps what did not come back, so you can pick it up later.");
            Buttons("Close", Close, "Try again", async () => await PickUpNow(job), "Remove the job", () =>
            {
                run.Remove();
                Close();
            });
        }

        private void Main_Click(object sender, RoutedEventArgs e) => _main();
        private void Other_Click(object sender, RoutedEventArgs e) => _other();
        private void Leave_Click(object sender, RoutedEventArgs e) => _leave();
    }
}
