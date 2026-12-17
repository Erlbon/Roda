// Roda addition (10 Dec 2026, Spoke-Capio slice 5). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Capio.Engine;
using Capio.Engine.Holds;
using Capio.Engine.Managers;
using Capio.Engine.Managers.Chocolatey;
using Capio.Engine.Operations;
using Capio.Engine.Packages;
using ManagedShell.Common.Logging;
using static Roda.Programs.ProgramsText;

namespace Roda.Programs
{
    /// <summary>
    /// Roda's programs through Spoke-Capio. One engine and one thing at a time: a check and an install never run
    /// together. The update check runs 2 minutes after <see cref="Start"/> and then every 6 hours, and offers what it
    /// finds in the action centre (decided 10 Dec 2026: offered, never installed by itself).
    /// </summary>
    public sealed class ProgramsService
    {
        public static ProgramsService Instance { get; } = new ProgramsService();

        /// <summary>Set by Roda: posts an alert (key, title, message, button text, button action); false while the
        /// action centre is not there yet.</summary>
        public static Func<string, string, string, string, Action, bool> PostAlert { get; set; }

        /// <summary>Set by Roda: takes the alert with this key away.</summary>
        public static Action<string> DismissAlert { get; set; }

        public static readonly TimeSpan FirstCheck = TimeSpan.FromMinutes(2);
        public static readonly TimeSpan CheckEvery = TimeSpan.FromHours(6);

        private readonly SemaphoreSlim _one = new SemaphoreSlim(1, 1);
        private readonly Lazy<ProgramsEngine> _engine = new Lazy<ProgramsEngine>(() => new ProgramsEngine());
        private Timer _timer;
        private string _postedSignature;

        /// <summary>The last check's result, held updates included (null before the first check). The updates window
        /// opens on this instead of checking again: the alert it was opened from came from this check.</summary>
        public ScanResult<PackageUpdate> LastUpdates { get; private set; }
        public DateTime? LastChecked { get; private set; }

        /// <summary>After every check and every operation (on a worker thread).</summary>
        public event EventHandler Changed;

        public ProgramsEngine Engine => _engine.Value;

        public void Start()
        {
            if (_timer != null) return;
            _timer = new Timer(_ => _ = CheckQuietlyAsync(), null, FirstCheck, CheckEvery);
        }

        public void Stop()
        {
            _timer?.Dispose();
            _timer = null;
        }

        private async Task CheckQuietlyAsync()
        {
            try { await CheckAsync(includeHeld: true).ConfigureAwait(false); }
            catch (Exception ex) { Debug.WriteLine("Programs: the update check failed: " + ex.Message); }
        }

        /// <summary>Looks for updates and brings the action centre's alert up to date.</summary>
        public async Task<ScanResult<PackageUpdate>> CheckAsync(bool includeHeld, CancellationToken cancellationToken = default)
        {
            ScanResult<PackageUpdate> result = await Locked(() => Engine.FindUpdatesAsync(includeHeld, cancellationToken), cancellationToken)
                .ConfigureAwait(false);
            IReadOnlyList<PackageUpdate> offered = result.Items.Where(u => u.HeldBy == null).ToList();
            LastUpdates = result;
            LastChecked = DateTime.Now;
            UpdateAlert(offered);
            Changed?.Invoke(this, EventArgs.Empty);
            return result;
        }

        private void UpdateAlert(IReadOnlyList<PackageUpdate> offered)
        {
            string signature = UpdatesAlert.Signature(offered);
            var text = UpdatesAlert.Text(offered);
            if (text == null)
            {
                _postedSignature = null;
                OnUi(() => DismissAlert?.Invoke(UpdatesAlert.Key));
                return;
            }
            if (signature == _postedSignature) return;   // nothing new: a dismissed alert stays away
            OnUi(() =>
            {
                if (PostAlert?.Invoke(UpdatesAlert.Key, text.Value.Title, text.Value.Message, L("Show updates"), ProgramUpdatesWindow.ShowFor) == true)
                    _postedSignature = signature;
            });
        }

        // ── Operations ──

        /// <summary>
        /// Runs a batch of installs or updates in order, with one UAC prompt at most for the whole batch: everything that
        /// needs administrator rights goes to one run of RodaPrograms.exe. When the user is an administrator (Windows
        /// asks only for a yes) and the batch holds two programs or more, all of it but the Store's goes there, so the
        /// programs' own installers do not ask one by one either. Installs accept the licence terms: the window says so.
        /// </summary>
        public Task<IReadOnlyList<OperationResult>> RunAsync(ProgramBatch batch) => Task.Run(() => RunHereAsync(batch));

        private async Task<IReadOnlyList<OperationResult>> RunHereAsync(ProgramBatch batch)
        {
            IReadOnlyList<ProgramOperation> ops = batch.Operations;
            var results = new OperationResult[ops.Count];
            void Finish(int i, OperationResult r) { results[i] = r; batch.OnFinished(i, r); }

            await _one.WaitAsync().ConfigureAwait(false);
            try
            {
                bool elevated = IsElevated;
                bool canElevate = CanElevateAsSelf;
                bool standard = IsStandardUser(elevated, canElevate);
                bool whole = !elevated && canElevate && ops.Count(o => !o.IsStore) >= 2;
                var forHelper = new List<int>();
                for (int i = 0; i < ops.Count; i++)
                {
                    ProgramOperation op = ops[i];
                    if (standard && op.IsChocolatey) { Finish(i, NeedsAdminAccount(op)); continue; }
                    if (!elevated && (op.IsChocolatey || (whole && !op.IsStore))) { forHelper.Add(i); continue; }
                    if (!await batch.WaitToGoAsync().ConfigureAwait(false)) { Finish(i, Stopped(op)); continue; }
                    batch.OnStarted(i);
                    OperationResult r;
                    try { r = await InProcess(op).ConfigureAwait(false); }
                    catch (Exception ex) { r = Result(op, OperationOutcome.Failed, ex.Message); }
                    // No winget route could start it, and Chocolatey needs administrator rights: its Chocolatey package goes to the helper.
                    if (!elevated && r.Outcome == OperationOutcome.Failed && op.Fallback != null && NeedsAdmin(r))
                    {
                        if (standard) Finish(i, NeedsAdminAccount(op)); else forHelper.Add(i);
                        continue;
                    }
                    Finish(i, r);
                }
                if (forHelper.Count > 0)
                {
                    var helperOps = forHelper.Select(i => whole || ops[i].IsChocolatey ? ops[i] : ops[i].ChocolateyOnly).ToList();
                    await Elevated(batch, helperOps, forHelper, Finish).ConfigureAwait(false);
                }
            }
            finally
            {
                _one.Release();
            }
            Changed?.Invoke(this, EventArgs.Empty);
            return results;
        }

        private Task<OperationResult> InProcess(ProgramOperation op) => op.Kind switch
        {
            OperationKind.Install => Engine.InstallAsync(new ProgramEntry
            {
                Id = op.IsChocolatey ? null : op.Id,
                Source = op.IsChocolatey ? "winget" : op.Source,
                Choco = op.IsChocolatey ? op.Id : op.Fallback,
                Name = op.Name,
            }, new ActionOptions { AcceptPackageAgreements = true }),
            OperationKind.Update => Engine.UpdateAsync(op.Source, op.Id),
            _ => Engine.UninstallAsync(op.Source, op.Id),
        };

        private static OperationResult Result(ProgramOperation op, OperationOutcome outcome, string message) =>
            new OperationResult { Kind = op.Kind, Source = op.Source, Id = op.Id, Name = op.Name, Outcome = outcome, Message = message };

        /// <summary>A standard user cannot say yes at Windows' prompt: it asks for another account, and RodaPrograms.exe
        /// then ends without a result. Roda says so before it asks.</summary>
        internal static bool IsStandardUser(bool elevated, bool canElevateAsSelf) => !elevated && !canElevateAsSelf;

        internal static OperationResult NeedsAdminAccount(ProgramOperation op) => Result(op, OperationOutcome.Refused,
            L("Not done: Chocolatey programs need an administrator account, and this Windows account is a standard one."));

        private static OperationResult Stopped(ProgramOperation op) => Result(op, OperationOutcome.Refused, L("Not done: stopped."));

        public Task<IReadOnlyList<InstalledPackage>> ConfirmAsync(PackageKey key, CancellationToken cancellationToken = default) =>
            Locked(() => Engine.ConfirmMatchAsync(key.Source, key.Id, cancellationToken), cancellationToken);

        public Task<ScanResult<InstalledPackage>> ListInstalledAsync(CancellationToken cancellationToken = default) =>
            Locked(() => Engine.ListInstalledAsync(cancellationToken), cancellationToken);

        public void Hold(Hold hold) => Engine.State.SetHold(hold);

        public bool Unhold(PackageKey key) => Engine.State.RemoveHold(key.Source, key.Id);

        private static bool NeedsAdmin(OperationResult r) =>
            r.Log.Concat(new[] { r.Message }).Any(l => l != null && l.Contains("administrator rights", StringComparison.OrdinalIgnoreCase));

        private async Task<T> Locked<T>(Func<Task<T>> work, CancellationToken cancellationToken)
        {
            await _one.WaitAsync(cancellationToken).ConfigureAwait(false);
            try { return await Task.Run(work, cancellationToken).ConfigureAwait(false); }
            finally { _one.Release(); }
        }

        // ── RodaPrograms.exe ──

        public static bool IsElevated
        {
            get
            {
                using WindowsIdentity identity = WindowsIdentity.GetCurrent();
                return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
            }
        }

        /// <summary>True for an administrator whose programs run without the rights until Windows' prompt gets a yes.
        /// False for a standard user: the prompt then asks for another account, which must not install the user's own
        /// (per-user) programs, so only Chocolatey's go to the helper.</summary>
        private static bool CanElevateAsSelf
        {
            get
            {
                using WindowsIdentity identity = WindowsIdentity.GetCurrent();
                return GetTokenInformation(identity.Token, TokenElevationType, out int type, sizeof(int), out _) && type == TokenElevationTypeLimited;
            }
        }

        private const int TokenElevationType = 18, TokenElevationTypeLimited = 3;

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool GetTokenInformation(IntPtr token, int infoClass, out int info, int length, out int returnLength);

        /// <summary>2833 (E6): how long Roda waits for the next result from RodaPrograms.exe (not counting a pause): a
        /// little past the helper's own limit for one program (4.25 hours).</summary>
        internal static readonly TimeSpan HelperWaitLimit = TimeSpan.FromHours(4.5);

        internal static string HelperPath => Path.Combine(AppContext.BaseDirectory, "RodaPrograms.exe");

        internal static string HelperArguments(IReadOnlyList<ProgramOperation> ops, string resultFile, bool accept) =>
            string.Join(" ", new[] { Quote(resultFile) }
                .Concat(accept ? new[] { "--accept-agreements" } : Array.Empty<string>())
                .Concat(ops.SelectMany(o => new[] { o.Kind.ToString().ToLowerInvariant(), Quote(o.Source), Quote(o.Id), Quote(o.Fallback ?? "-") })));

        private static string Quote(string s)
        {
            string clean = (s ?? "").Replace("\"", "");
            // Escape trailing backslashes so they do not escape the closing quote in Win32 argv parsing.
            int trailing = 0;
            while (trailing < clean.Length && clean[clean.Length - 1 - trailing] == '\\') trailing++;
            if (trailing > 0) clean += new string('\\', trailing);
            return "\"" + clean + "\"";
        }

        /// <summary>Runs <paramref name="ops"/> in one RodaPrograms.exe (one UAC prompt) and reports each result as it is
        /// written; <paramref name="indexes"/> are their places in the batch. Pause and Stop reach the helper through
        /// a control file beside the result file, which it reads before each program.</summary>
        private static async Task Elevated(ProgramBatch batch, IReadOnlyList<ProgramOperation> ops, IReadOnlyList<int> indexes, Action<int, OperationResult> finish)
        {
            int got = 0;
            void Rest(Func<ProgramOperation, OperationResult> result)
            {
                for (; got < ops.Count; got++) finish(indexes[got], result(ops[got]));
            }

            if (!await batch.WaitToGoAsync().ConfigureAwait(false)) { Rest(Stopped); return; }
            // 3404: an administrator runs only the copy in %ProgramFiles%\Roda that only administrators can change
            var copy = await Roda.Common.ProtectedFolder.EnsureAsync("roda", Roda.Common.ProtectedFolder.RunningTag, batch.OnAskingForRights).ConfigureAwait(false);
            if (copy.Cancelled) { Rest(op => Result(op, OperationOutcome.Refused, L("Not done: this needs administrator rights, and the prompt was answered no."))); return; }
            if (copy.Problem != null)
            {
                ShellLogger.Warning($"Programs: no protected copy of Roda for the helper: {copy.Problem}");
                Rest(op => Result(op, OperationOutcome.Failed, F("Not done: Roda could not make the protected copy that administrator rights need: {0}.", copy.Problem)));
                return;
            }
            string helper = copy.Folder != null ? Path.Combine(copy.Folder, "RodaPrograms.exe") : HelperPath;
            if (copy.Folder == null)
                ShellLogger.Warning("Programs: this Roda has no release on GitHub to check a protected copy against; RodaPrograms.exe runs from Roda's own folder");
            if (copy.Folder != null ? !Roda.Common.ProtectedFolder.IsProtected(helper) : !File.Exists(helper))
            { Rest(op => Result(op, OperationOutcome.Failed, L("RodaPrograms.exe is missing beside Roda.exe."))); return; }
            string resultFile = Path.Combine(Path.GetTempPath(), "roda-programs-" + Guid.NewGuid().ToString("N") + ".json");
            string controlFile = ControlFileFor(resultFile);
            try
            {
                batch.WriteControl(controlFile);
                var start = new ProcessStartInfo(helper, HelperArguments(ops, resultFile, accept: ops.All(o => o.Kind == OperationKind.Install)))
                {
                    UseShellExecute = true,
                    Verb = "runas",
                    WindowStyle = ProcessWindowStyle.Hidden,
                };
                batch.OnAskingForRights();
                using Process p = Process.Start(start);
                int shown = -1;
                // 2833 (E6): RodaPrograms.exe limits itself; this is the backstop, so the lock for program work is
                // never held for ever. Roda cannot end an elevated program, so it is left to end on its own.
                DateTime lastNews = DateTime.UtcNow;
                Task exit = p.WaitForExitAsync();
                bool exited;
                do
                {
                    await Task.WhenAny(exit, Task.Delay(500)).ConfigureAwait(false);
                    exited = exit.IsCompleted;
                    batch.WriteControl(controlFile);
                    int before = got;
                    foreach (OperationResult r in ReadResults(resultFile).Skip(got))
                        finish(indexes[got++], r);
                    if (!exited && got < ops.Count && got != shown && !batch.Paused && !batch.Stopping)
                        batch.OnStarted(indexes[shown = got]);
                    if (got != before || batch.Paused) lastNews = DateTime.UtcNow;
                    else if (!exited && DateTime.UtcNow - lastNews > HelperWaitLimit)
                        throw new TimeoutException($"RodaPrograms.exe gave no result within {HelperWaitLimit.TotalHours:0.#} hours.");
                }
                while (!exited);
                if (batch.Stopping) Rest(Stopped);
                else Rest(op => Result(op, OperationOutcome.Failed, F("RodaPrograms.exe ended without a result (exit code {0}).", p.ExitCode)));
            }
            catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)   // ERROR_CANCELLED: no at the UAC prompt
            {
                Rest(op => Result(op, OperationOutcome.Refused, L("Not done: this needs administrator rights, and the prompt was answered no.")));
            }
            catch (Exception ex) when (ex is Win32Exception or IOException or JsonException or TimeoutException)
            {
                Rest(op => Result(op, OperationOutcome.Failed, ex.Message));
            }
            finally
            {
                foreach (string file in new[] { resultFile, controlFile })
                    try { File.Delete(file); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
        }

        /// <summary>The control file RodaPrograms.exe reads: the result file's name with .control.</summary>
        internal static string ControlFileFor(string resultFile) => Path.ChangeExtension(resultFile, ".control");

        /// <summary>The results RodaPrograms.exe has written so far: one line of JSON each, a line counted once it is whole.</summary>
        internal static IReadOnlyList<OperationResult> ReadResults(string resultFile)
        {
            if (!File.Exists(resultFile)) return Array.Empty<OperationResult>();
            string text;
            using (var fs = new FileStream(resultFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var reader = new StreamReader(fs))
                text = reader.ReadToEnd();
            int end = text.LastIndexOf('\n');
            if (end < 0) return Array.Empty<OperationResult>();
            return text.Substring(0, end).Split('\n')
                .Select(line => JsonSerializer.Deserialize<OperationResult>(line) ?? throw new JsonException("RodaPrograms.exe wrote an empty result."))
                .ToList();
        }

        private static void OnUi(Action action)
        {
            if (System.Windows.Application.Current?.Dispatcher is { } d) d.BeginInvoke(action);
            else action();
        }
    }

    /// <summary>One install, update or uninstall of a batch. <see cref="Fallback"/> is an install's Chocolatey package,
    /// tried when no winget route could start the installer.</summary>
    public sealed record ProgramOperation(OperationKind Kind, string Source, string Id, string Name, string Fallback = null)
    {
        public static ProgramOperation Install(ProgramEntry e) => e.Id == null
            ? new ProgramOperation(OperationKind.Install, ChocolateyManager.SourceName, e.Choco, e.Name ?? e.Choco)
            : new ProgramOperation(OperationKind.Install, e.Source, e.Id, e.Name ?? e.Id, e.Choco);

        public static ProgramOperation Update(PackageUpdate u, string name) =>
            new ProgramOperation(OperationKind.Update, u.Key.Source, u.Key.Id, name);

        internal bool IsChocolatey => Source.Equals(ChocolateyManager.SourceName, StringComparison.OrdinalIgnoreCase);

        /// <summary>The Store's apps install for the user without a prompt, and stay out of the elevated helper.</summary>
        internal bool IsStore => Source.Equals("msstore", StringComparison.OrdinalIgnoreCase);

        internal ProgramOperation ChocolateyOnly => this with { Source = ChocolateyManager.SourceName, Id = Fallback, Fallback = null };
    }

    /// <summary>
    /// A batch of operations as the progress window follows it. Pause and Stop act between programs: the one running
    /// is never cut off, since an installer stopped halfway can leave a broken program. The events come on worker threads.
    /// </summary>
    public sealed class ProgramBatch
    {
        private volatile bool _paused, _stopping;

        public ProgramBatch(IReadOnlyList<ProgramOperation> operations) => Operations = operations;

        public IReadOnlyList<ProgramOperation> Operations { get; }

        public event Action<int> Started;
        public event Action<int, OperationResult> Finished;
        public event Action AskingForRights;

        public bool Paused => _paused;
        public bool Stopping => _stopping;

        public void Pause() => _paused = true;
        public void Resume() => _paused = false;
        public void Stop() { _stopping = true; _paused = false; }

        internal void OnStarted(int index) => Started?.Invoke(index);
        internal void OnFinished(int index, OperationResult result) => Finished?.Invoke(index, result);
        internal void OnAskingForRights() => AskingForRights?.Invoke();

        /// <summary>Waits while paused; false once stopped.</summary>
        internal async Task<bool> WaitToGoAsync()
        {
            while (_paused && !_stopping) await Task.Delay(250).ConfigureAwait(false);
            return !_stopping;
        }

        /// <summary>What RodaPrograms.exe reads before each program: "stop", "pause" or nothing. A write that meets the
        /// helper's read is simply made again at the next look, half a second later.</summary>
        internal void WriteControl(string controlFile)
        {
            try { File.WriteAllText(controlFile, _stopping ? "stop" : _paused ? "pause" : ""); }
            catch (IOException) { }
        }
    }
}
