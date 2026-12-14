// Roda addition (10 Dec 2026, Spoke-Capio slice 5). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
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

        /// <summary>Updates one program. Chocolatey's packages go through RodaPrograms.exe with a UAC prompt.</summary>
        public Task<OperationResult> UpdateAsync(PackageUpdate update, CancellationToken cancellationToken = default) =>
            Operate(OperationKind.Update, update.Key.Source, update.Key.Id, accept: false,
                () => Engine.UpdateAsync(update.Key.Source, update.Key.Id, null, cancellationToken), cancellationToken);

        /// <summary>Installs a program of the recommended list (its licence terms accepted: the window says so).</summary>
        public async Task<OperationResult> InstallAsync(ProgramEntry entry, CancellationToken cancellationToken = default)
        {
            var options = new ActionOptions { AcceptPackageAgreements = true };
            if (entry.Id == null)
                return await Operate(OperationKind.Install, ChocolateyManager.SourceName, entry.Choco, accept: true,
                    () => Engine.InstallAsync(entry, options, cancellationToken), cancellationToken).ConfigureAwait(false);

            OperationResult r = await Locked(() => Engine.InstallAsync(entry, options, cancellationToken), cancellationToken).ConfigureAwait(false);
            // No winget route could start it, and Chocolatey needs administrator rights: try that with the UAC prompt.
            if (r.Outcome == OperationOutcome.Failed && entry.Choco != null && !IsElevated && NeedsAdmin(r))
                r = await Locked(() => Elevated(OperationKind.Install, ChocolateyManager.SourceName, entry.Choco, true, cancellationToken), cancellationToken)
                    .ConfigureAwait(false);
            Changed?.Invoke(this, EventArgs.Empty);
            return r;
        }

        public Task<IReadOnlyList<InstalledPackage>> ConfirmAsync(PackageKey key, CancellationToken cancellationToken = default) =>
            Locked(() => Engine.ConfirmMatchAsync(key.Source, key.Id, cancellationToken), cancellationToken);

        public Task<ScanResult<InstalledPackage>> ListInstalledAsync(CancellationToken cancellationToken = default) =>
            Locked(() => Engine.ListInstalledAsync(cancellationToken), cancellationToken);

        public void Hold(Hold hold) => Engine.State.SetHold(hold);

        public bool Unhold(PackageKey key) => Engine.State.RemoveHold(key.Source, key.Id);

        private async Task<OperationResult> Operate(
            OperationKind kind, string source, string id, bool accept, Func<Task<OperationResult>> inProcess, CancellationToken cancellationToken)
        {
            bool viaHelper = source.Equals(ChocolateyManager.SourceName, StringComparison.OrdinalIgnoreCase) && !IsElevated;
            OperationResult r = await Locked(() => viaHelper ? Elevated(kind, source, id, accept, cancellationToken) : inProcess(), cancellationToken)
                .ConfigureAwait(false);
            Changed?.Invoke(this, EventArgs.Empty);
            return r;
        }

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

        /// <summary>2833 (E6): how long Roda waits for RodaPrograms.exe: a little past the helper's own limit (4.25 hours).</summary>
        internal static readonly TimeSpan HelperWaitLimit = TimeSpan.FromHours(4.5);

        internal static string HelperPath => Path.Combine(AppContext.BaseDirectory, "RodaPrograms.exe");

        internal static string HelperArguments(OperationKind kind, string source, string id, string resultFile, bool accept) =>
            string.Join(" ", new[] { kind.ToString().ToLowerInvariant(), Quote(source), Quote(id), Quote(resultFile) }
                .Concat(accept ? new[] { "--accept-agreements" } : Array.Empty<string>()));

        private static string Quote(string s)
        {
            string clean = (s ?? "").Replace("\"", "");
            // Escape trailing backslashes so they do not escape the closing quote in Win32 argv parsing.
            int trailing = 0;
            while (trailing < clean.Length && clean[clean.Length - 1 - trailing] == '\\') trailing++;
            if (trailing > 0) clean += new string('\\', trailing);
            return "\"" + clean + "\"";
        }

        private static async Task<OperationResult> Elevated(OperationKind kind, string source, string id, bool accept, CancellationToken cancellationToken)
        {
            OperationResult Fail(OperationOutcome outcome, string message) =>
                new OperationResult { Kind = kind, Source = source, Id = id, Outcome = outcome, Message = message };

            if (!File.Exists(HelperPath))
                return Fail(OperationOutcome.Failed, L("RodaPrograms.exe is missing beside Roda.exe."));
            string resultFile = Path.Combine(Path.GetTempPath(), "roda-programs-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                var start = new ProcessStartInfo(HelperPath, HelperArguments(kind, source, id, resultFile, accept))
                {
                    UseShellExecute = true,
                    Verb = "runas",
                    WindowStyle = ProcessWindowStyle.Hidden,
                };
                using Process p = Process.Start(start);
                // 2833 (E6): RodaPrograms.exe limits itself; this is the backstop, so the lock for program work is
                // never held for ever. Roda cannot end an elevated program, so it is left to end on its own.
                using (var overrun = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
                {
                    overrun.CancelAfter(HelperWaitLimit);
                    try
                    {
                        await p.WaitForExitAsync(overrun.Token).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                    {
                        throw new TimeoutException($"RodaPrograms.exe did not finish within {HelperWaitLimit.TotalHours:0.#} hours.");
                    }
                }
                if (!File.Exists(resultFile))
                    return Fail(OperationOutcome.Failed, F("RodaPrograms.exe ended without a result (exit code {0}).", p.ExitCode));
                return JsonSerializer.Deserialize<OperationResult>(File.ReadAllText(resultFile))
                    ?? Fail(OperationOutcome.Failed, L("RodaPrograms.exe wrote an empty result."));
            }
            catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)   // ERROR_CANCELLED: no at the UAC prompt
            {
                return Fail(OperationOutcome.Refused, L("Not done: Chocolatey needs administrator rights, and the prompt was answered no."));
            }
            catch (Exception ex) when (ex is Win32Exception or IOException or JsonException or TimeoutException)
            {
                return Fail(OperationOutcome.Failed, ex.Message);
            }
            finally
            {
                try { File.Delete(resultFile); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
        }

        private static void OnUi(Action action)
        {
            if (System.Windows.Application.Current?.Dispatcher is { } d) d.BeginInvoke(action);
            else action();
        }
    }
}
