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
    /// <see cref="EgoApprovalWindow"/> (3858A, 3862A), wires <see cref="GarrioSecrets.DefaultStore"/>, and runs the
    /// automatic one-time Credential Manager migration (3855A).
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

        public static void Start(Action<Action> dispatchToUi)
        {
            if (Interlocked.Exchange(ref _started, 1) != 0)
                return;

            ActionCentreHost.ResolveEgoDaemonPath = ResolveDaemonPath;

            _store = new EgoSecretStore();
            _store.ApprovalPromptHandler = req => ShowApprovalOnUiAsync(dispatchToUi, req);
            GarrioSecrets.DefaultStore = _store;

            RefreshCallerManifest();

            SpokeManager.Instance.Changed += id =>
            {
                RefreshCallerManifest();
                if (string.Equals(id, "ego", StringComparison.OrdinalIgnoreCase))
                    _ = Task.Run(() => ConnectAndMigrateAsync());
            };

            _ = Task.Run(() => ConnectAndMigrateAsync());
        }

        private static async Task ConnectAndMigrateAsync()
        {
            try
            {
                if (!_store.TryConnect(timeoutMs: 250))
                {
                    string exe = ResolveDaemonPath();
                    if (!string.IsNullOrEmpty(exe) && File.Exists(exe))
                    {
                        try
                        {
                            Process.Start(new ProcessStartInfo(exe)
                            {
                                UseShellExecute = false,
                                CreateNoWindow = true
                            });
                            await Task.Delay(500).ConfigureAwait(false);
                            _store.TryConnect(timeoutMs: 1000);
                        }
                        catch (Exception ex)
                        {
                            ShellLogger.Warning("EgoRuntime: ego-daemon.exe failed to start: " + ex.Message);
                        }
                    }
                }

                if (_store.IsEgoConnected)
                {
                    EgoMigrationSummary summary = await _store.MigrateGarrioAsync().ConfigureAwait(false);
                    if (summary != null && summary.MigratedCount > 0)
                    {
                        ShellLogger.Info($"EgoRuntime: migrated {summary.MigratedCount} Garrio secret(s) from Windows Credential Manager into Spoke-Ego.");
                    }
                }
            }
            catch (Exception ex)
            {
                ShellLogger.Warning("EgoRuntime: connect/migrate failed: " + ex.Message);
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
                        EgoApprovalChoice choice = EgoApprovalWindow.ShowPrompt(owner, req.CallerId, req.Label, req.Reason);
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
