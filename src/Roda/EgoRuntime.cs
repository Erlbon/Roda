// Roda addition (20 Dec 2026, cards 3850A-3865A). Licensed under the Apache License 2.0, like the rest of this tree.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using ManagedShell.Common.Logging;
using Roda.ActionCentre;
using Roda.Common.Ego;
using Roda.Common.Garrio;
using Roda.MenuBar.Spokes;

namespace Roda
{
    /// <summary>
    /// Manages Roda's live connection to Spoke-Ego: refreshes <c>callers.json</c> (3852A) from Roda and installed
    /// Spokes, starts <c>ego-daemon.exe</c> when installed, routes live <c>approval.prompt</c> requests to
    /// <see cref="EgoApprovalWindow"/> (3858A, 3862A), and wires <see cref="GarrioSecrets.DefaultStore"/>,
    /// which moves Credential Manager secrets into Ego when it connects (3855A).
    /// </summary>
    internal static class EgoRuntime
    {
        private static readonly (string PartId, string CallerId, string ExeName)[] KnownSpokes =
        {
            ("garrio", "spoke-garrio", "garrio-host.exe"),
            ("quaero", "spoke-quaero", "Quaero.exe"),
            ("quadrum", "spoke-quadrum", "Quadrum.exe"),
            ("generalmajor", "spoke-generalmajor", "Generalmajor.exe")
        };

        private static EgoSecretStore _store;
        private static int _started;

        public static EgoSecretStore Store => _store;

        public static string ResolveDaemonPath()
        {
            try
            {
                SpokeManager spokes = SpokeManager.Instance;
                var part = spokes.Find("ego");
                if (part != null)
                {
                    var place = spokes.PlaceOf(part);
                    if (place.There && !string.IsNullOrEmpty(place.Folder))
                    {
                        string p = Path.Combine(place.Folder, "ego-daemon.exe");
                        if (File.Exists(p)) return p;
                    }
                }
            }
            catch (Exception ex)
            {
                ShellLogger.Warning("EgoRuntime: SpokeManager path lookup failed: " + ex.Message);
            }

            string fallback = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Roda", "Parts", "Spoke-Ego", "ego-daemon.exe");
            return File.Exists(fallback) ? fallback : null;
        }

        public static void RefreshCallerManifest()
        {
            try
            {
                var callers = new List<(string CallerId, string ExePath)>();
                string selfExe = Environment.ProcessPath;
                if (!string.IsNullOrEmpty(selfExe) && File.Exists(selfExe))
                    callers.Add(("roda-shell", selfExe));

                SpokeManager spokes = SpokeManager.Instance;
                foreach (var (partId, callerId, exeName) in KnownSpokes)
                {
                    var part = spokes.Find(partId);
                    if (part == null) continue;
                    var place = spokes.PlaceOf(part);
                    if (!place.There || string.IsNullOrEmpty(place.Folder)) continue;
                    string exe = Path.Combine(place.Folder, exeName);
                    if (File.Exists(exe))
                        callers.Add((callerId, exe));
                }

                EgoCallerManifest.WriteManifest(EgoCallerManifest.DefaultManifestPath, callers);
            }
            catch (Exception ex)
            {
                ShellLogger.Warning("EgoRuntime: failed to refresh callers.json: " + ex.Message);
            }
        }

        /// <summary>Wires the key store without starting Spoke-Ego, so safe mode, which starts nothing else, still knows
        /// that Ego holds the chat key (Credential Manager keeps a note of it).</summary>
        public static void UseStore()
        {
            _store ??= new EgoSecretStore();
            GarrioSecrets.DefaultStore = _store;
        }

        public static void Start(Action<Action> dispatchToUi)
        {
            if (Interlocked.Exchange(ref _started, 1) != 0)
                return;

            ActionCentreHost.ResolveEgoDaemonPath = ResolveDaemonPath;

            UseStore();
            _store.ApprovalPromptHandler = req => ShowApprovalOnUiAsync(dispatchToUi, req);

            RefreshCallerManifest();
            Roda.MenuBarExtensions.OnlineCalendars.Start(_store);

            SpokeManager.Instance.Changed += id =>
            {
                RefreshCallerManifest();
                if (string.Equals(id, "ego", StringComparison.OrdinalIgnoreCase))
                    _ = Task.Run(StartDaemon);
            };

            _ = Task.Run(() =>
            {
                StartDaemon();
                return _store.StayConnectedAsync(TimeSpan.FromSeconds(2));
            });
        }

        /// <summary>Before Ego's files are replaced or removed: a running Ego would keep the old version until the person
        /// signs out. It is started again when the part has changed.</summary>
        public static void StopDaemon()
        {
            string exe = ResolveDaemonPath();
            if (exe != null)
                Task.Run(() => InfoScreenAgent.StopAsync(Path.GetDirectoryName(exe), "ego-daemon")).Wait();
        }

        private static void StartDaemon()
        {
            try
            {
                if (_store.TryConnect(timeoutMs: 250)) return;
                string exe = ResolveDaemonPath();
                if (exe != null)
                    Process.Start(new ProcessStartInfo(exe) { UseShellExecute = false, CreateNoWindow = true });
            }
            catch (Exception ex)
            {
                ShellLogger.Warning("EgoRuntime: ego-daemon.exe failed to start: " + ex.Message);
            }
        }

        private static Task<string> ShowApprovalOnUiAsync(Action<Action> dispatchToUi, EgoApprovalPromptRequest req)
        {
            var tcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            try
            {
                dispatchToUi(() =>
                {
                    try
                    {
                        Window owner = System.Windows.Application.Current?.MainWindow;
                        EgoApprovalChoice choice = EgoApprovalWindow.ShowPrompt(owner, req.CallerId, req.SecretId, req.Label, req.Reason);
                        tcs.TrySetResult(choice.ToString());
                    }
                    catch
                    {
                        tcs.TrySetResult(EgoApprovalChoice.Deny.ToString());
                    }
                });
            }
            catch
            {
                tcs.TrySetResult(EgoApprovalChoice.Deny.ToString());
            }

            return tcs.Task;
        }
    }
}
#endif
