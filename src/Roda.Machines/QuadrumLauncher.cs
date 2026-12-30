// Roda addition (13 Dec 2026, Spoke-Quadrum Slice 1: 2560A, 2579A, 2633A, 2910A-2915A).
// Licensed under the Apache License 2.0, like the rest of this tree.
//
// Starts each remote or QEMU VNC session in its own Quadrum.exe process (2560A), passing connection details
// through a temporary JSON session file (never passwords, 1810C). Tracks open processes so clicking an already
// open VNC computer raises its window, and watches unexpected exits so Roda posts a status-panel alert with
// Reconnect (1936B, 2560A, 2565A).
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;
using Roda.Places;

namespace Roda.Machines
{
    /// <summary>Matches Quadrum.Core's GatewayOptions JSON schema (no passwords).</summary>
    public sealed class QuadrumGatewayDescriptor
    {
        public string Kind { get; set; } = "rdg";
        public string Host { get; set; } = "";
        public string User { get; set; }
    }

    /// <summary>Matches Quadrum.Core's SessionLaunchOptions JSON schema (no passwords).</summary>
    public sealed class QuadrumSessionFile
    {
        public string Protocol { get; set; } = "vnc";
        public string MachineId { get; set; } = "";
        public string Title { get; set; } = "";
        public string Host { get; set; } = "127.0.0.1";
        public int Port { get; set; } = 5900;
        public string Username { get; set; }
        public string Theme { get; set; } = "metal-light";
        public bool SingleApp { get; set; }
        public string MachineBadge { get; set; }
        public uint RemoteWindowId { get; set; }
        public RemoteDeviceOptions Devices { get; set; }
        public RemoteScreenOptions Screens { get; set; }
        public QuadrumGatewayDescriptor Gateway { get; set; }
        public int ParentPid { get; set; }
    }

    public static class QuadrumLauncher
    {
        public const string ExeName = "Quadrum.exe";
        public const int NormalCloseExitCode = 0;
        public const int ConnectionLostExitCode = 2;

        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true,
        };

        // Active Quadrum.exe process ids keyed by machine id (for bringing an open window to front and marking state)
        private static readonly ConcurrentDictionary<string, int> OpenSessions = new ConcurrentDictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Optional hook supplied by Roda.MenuBar to resolve Spoke-Quadrum through SpokeManager first.</summary>
        public static Func<string> ResolveExe { get; set; }

        /// <summary>Finds Quadrum.exe: SpokeManager hook, HKCU\Software\Spokes\Quadrum (2673A),
        /// &lt;Roda folder&gt;\Spokes\Quadrum (2771B), or the legacy %LOCALAPPDATA%\Programs\Spoke-Quadrum folder.</summary>
        public static string FindExe(string explicitExe = null)
        {
            if (!string.IsNullOrWhiteSpace(explicitExe) && File.Exists(explicitExe)) return explicitExe;
            try
            {
                string hooked = ResolveExe?.Invoke();
                if (!string.IsNullOrWhiteSpace(hooked) && File.Exists(hooked)) return hooked;
            }
            catch { }

            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(@"Software\Spokes\Quadrum");
                string folder = key?.GetValue("Folder") as string;
                if (!string.IsNullOrWhiteSpace(folder))
                {
                    string exe = Path.Combine(folder, ExeName);
                    if (File.Exists(exe)) return exe;
                }
            }
            catch { }

            string modern = Path.Combine(RodaFolder.Spokes, "Quadrum", ExeName);
            if (File.Exists(modern)) return modern;

            string legacy = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Programs", "Spoke-Quadrum", ExeName);
            if (File.Exists(legacy)) return legacy;

            return null;
        }

        /// <summary>Parses a VNC address such as "10.0.0.5", "10.0.0.5:5901", "10.0.0.5:1" (display 1 -> 5901),
        /// "10.0.0.5::5902", or "[::1]:5901". Pure helper for tests.</summary>
        public static (string host, int port) ParseHostPort(string address, int explicitPort = 0, int defaultPort = 5900)
        {
            string raw = (address ?? "").Trim();
            int port = explicitPort > 0 && explicitPort <= 65535 ? explicitPort : defaultPort;
            if (string.IsNullOrEmpty(raw)) return ("", port);

            if (raw.StartsWith("[", StringComparison.Ordinal))
            {
                int close = raw.IndexOf(']');
                if (close > 1)
                {
                    string host = raw.Substring(1, close - 1);
                    if (close + 2 < raw.Length && raw[close + 1] == ':' && int.TryParse(raw.Substring(close + 2), out int p))
                        port = NormalizeVncPort(p, defaultPort);
                    return (host, port);
                }
            }

            int doubleColon = raw.IndexOf("::", StringComparison.Ordinal);
            if (doubleColon > 0 && raw.IndexOf(':') == doubleColon)   // host::port; with more colons before it, it is an IPv6 address
            {
                string host = raw.Substring(0, doubleColon);
                if (int.TryParse(raw.Substring(doubleColon + 2), out int p) && p >= 1 && p <= 65535)
                    port = p;
                return (host, port);
            }

            int colon = raw.LastIndexOf(':');
            if (colon > 0 && raw.IndexOf(':') == colon && int.TryParse(raw.Substring(colon + 1), out int parsed))
            {
                return (raw.Substring(0, colon), NormalizeVncPort(parsed, defaultPort));
            }

            return (raw, port);
        }

        private static int NormalizeVncPort(int value, int defaultPort)
        {
            if (defaultPort == 5900 && value >= 0 && value < 100) return 5900 + value;
            return value >= 1 && value <= 65535 ? value : defaultPort;
        }

        /// <summary>Maps Roda's theme name to Quadrum's theme token ("metal-light" or "dark").</summary>
        public static string ThemeToken(string rodaTheme) =>
            !string.IsNullOrEmpty(rodaTheme) && rodaTheme.IndexOf("Light", StringComparison.OrdinalIgnoreCase) >= 0
                ? "metal-light"
                : "dark";

        /// <summary>Serializes a session descriptor JSON (never holds passwords).</summary>
        public static string BuildSessionJson(QuadrumSessionFile descriptor) =>
            JsonSerializer.Serialize(descriptor, JsonOptions);

        /// <summary>Builds the status-panel alert when Quadrum.exe exits unexpectedly or times out reconnecting
        /// (2560A, 2565A, 1936B). Returns null on normal close (exit code 0).</summary>
        public static MachineAlert ExitAlert(Machine machine, int exitCode, Action reconnect)
        {
            if (machine == null || exitCode == NormalCloseExitCode) return null;
            string message = exitCode == ConnectionLostExitCode
                ? MachinesText.L("The connection to {0} dropped and could not reconnect.", machine.DisplayName)
                : MachinesText.L("The session window for {0} closed unexpectedly.", machine.DisplayName);
            return new MachineAlert
            {
                Key = "quadrum:" + machine.Id,
                Title = MachinesText.L("{0} disconnected", machine.DisplayName),
                Message = message,
                IsFailure = true,
                ActionText = reconnect != null ? MachinesText.L("Reconnect") : null,
                Action = reconnect,
            };
        }

        /// <summary>Brings an open Quadrum.exe window for <paramref name="machineId"/> to the front when still running.</summary>
        public static bool ShowSession(string machineId)
        {
            if (string.IsNullOrEmpty(machineId) || !OpenSessions.TryGetValue(machineId, out int pid)) return false;
            try
            {
                using var p = Process.GetProcessById(pid);
                if (p.HasExited) { OpenSessions.TryRemove(machineId, out _); return false; }
                IntPtr hwnd = p.MainWindowHandle;
                if (hwnd == IntPtr.Zero) return false;
                if (NativeMethods.IsIconic(hwnd)) NativeMethods.ShowWindow(hwnd, NativeMethods.SW_RESTORE);
                return NativeMethods.SetForegroundWindow(hwnd);
            }
            catch
            {
                OpenSessions.TryRemove(machineId, out _);
                return false;
            }
        }

        /// <summary>Marks remote computers (RDP, VNC, Quadrum) that have a live Quadrum.exe process.</summary>
        public static void MarkOpenConnections(IList<Machine> remote)
        {
            if (remote == null) return;
            foreach (var m in remote)
            {
                if (m.Kind != MachineKind.Vnc && m.Kind != MachineKind.Rdp && m.Kind != MachineKind.Quadrum) continue;
                if (!OpenSessions.TryGetValue(m.Id, out int pid)) continue;
                try
                {
                    using var p = Process.GetProcessById(pid);
                    if (p.HasExited) { OpenSessions.TryRemove(m.Id, out _); continue; }
                    m.ConnectionProcessId = pid;
                    m.State = MachineState.Running;
                }
                catch
                {
                    OpenSessions.TryRemove(m.Id, out _);
                }
            }
        }

        /// <summary>Launches one Quadrum.exe process for a VNC session (2560A, 2579A, 2633A).</summary>
        public static bool StartVncSession(
            string quadrumExe,
            string machineId,
            string title,
            string host,
            int port,
            string rodaTheme,
            Action<int> onExited,
            RemoteDeviceOptions devices = null) =>
            StartSession(quadrumExe, new QuadrumSessionFile
            {
                Protocol = "vnc",
                Devices = devices,
                MachineId = machineId ?? "",
                Title = title ?? host ?? "VNC",
                Host = host ?? "127.0.0.1",
                Port = port,
                Theme = ThemeToken(rodaTheme),
                ParentPid = Environment.ProcessId,
            }, onExited);

        /// <summary>Launches one Quadrum.exe process for a native RDP session (2560A, 2561A, 2562A, 2563A, 2566A, 2567A).</summary>
        public static bool StartRdpSession(
            string quadrumExe,
            string machineId,
            string title,
            string host,
            int port,
            string username,
            RemoteDeviceOptions devices,
            string rodaTheme,
            Action<int> onExited,
            RemoteScreenOptions screens = null,
            RemoteGateway rdGateway = null)
        {
            QuadrumGatewayDescriptor gw = null;
            if (rdGateway != null && rdGateway.IsRdGateway && !string.IsNullOrWhiteSpace(rdGateway.Host))
            {
                string gwHost = rdGateway.Host.Trim();
                if (rdGateway.Port > 0 && rdGateway.Port != 443 && !gwHost.Contains(':')) gwHost += ":" + rdGateway.Port;
                gw = new QuadrumGatewayDescriptor { Kind = "rdg", Host = gwHost, User = rdGateway.User };
            }
            return StartSession(quadrumExe, new QuadrumSessionFile
            {
                Protocol = "rdp",
                MachineId = machineId ?? "",
                Title = title ?? host ?? "Remote Desktop",
                Host = host ?? "",
                Port = port > 0 && port <= 65535 ? port : 3389,
                Username = string.IsNullOrWhiteSpace(username) ? null : username.Trim(),
                Devices = devices ?? new RemoteDeviceOptions(),
                Screens = screens ?? new RemoteScreenOptions(),
                Gateway = gw,
                Theme = ThemeToken(rodaTheme),
                ParentPid = Environment.ProcessId,
            }, onExited);
        }

        /// <summary>Whether the computer shares itself with Quadrum just now, and whether it takes Remote Desktop.</summary>
        public static (bool quadrum, bool rdp) WhatAnswers(string host, int quadrumPort, int rdpPort = 3389)
        {
            var quadrum = Answers(host, quadrumPort);
            var rdp = Answers(host, rdpPort);
            return (quadrum.GetAwaiter().GetResult(), rdp.GetAwaiter().GetResult());
        }

        /// <summary>The tunnel's own end always takes the connection; ssh closes it again when the computer behind it refuses.
        /// Quadrum waits for the caller to speak first, so silence means that it is there.</summary>
        public static bool AnswersThroughTunnel(int localPort)
        {
            using var tcp = new TcpClient { ReceiveTimeout = 3000 };
            try
            {
                tcp.Connect("127.0.0.1", localPort);
                return tcp.GetStream().ReadByte() >= 0;
            }
            catch (IOException ex)
            {
                return (ex.InnerException as SocketException)?.SocketErrorCode == SocketError.TimedOut;
            }
        }

        private static async Task<bool> Answers(string host, int port)
        {
            using var tcp = new TcpClient();
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            try
            {
                await tcp.ConnectAsync(host, port, limit.Token).ConfigureAwait(false);
                return true;
            }
            catch (Exception ex) when (ex is SocketException || ex is OperationCanceledException)
            {
                return false;
            }
        }

        /// <summary>Launches one Quadrum.exe process for a LAN/Tailscale Quadrum host session (2563A, 2910A, 2912A, 2914A).</summary>
        public static bool StartQuadrumSession(
            string quadrumExe,
            string machineId,
            string title,
            string host,
            int port,
            RemoteDeviceOptions devices,
            string rodaTheme,
            Action<int> onExited,
            RemoteScreenOptions screens = null) =>
            StartSession(quadrumExe, new QuadrumSessionFile
            {
                Protocol = "quadrum",
                MachineId = machineId ?? "",
                Title = title ?? host ?? "Quadrum",
                Host = host ?? "",
                Port = port > 0 && port <= 65535 ? port : 39481,
                Devices = devices ?? new RemoteDeviceOptions(),
                Screens = screens ?? new RemoteScreenOptions(),
                Theme = ThemeToken(rodaTheme),
                ParentPid = Environment.ProcessId,
            }, onExited);

        public static void StartSharing(string quadrumExe, string rodaTheme) => Process.Start(new ProcessStartInfo(quadrumExe)
        {
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(quadrumExe),
            ArgumentList = { "--host-mode", "--theme", ThemeToken(rodaTheme) },
        })?.Dispose();

        public static bool StartSession(string quadrumExe, QuadrumSessionFile descriptor, Action<int> onExited)
        {
            if (string.IsNullOrWhiteSpace(quadrumExe) || !File.Exists(quadrumExe) || descriptor == null) return false;

            string tempFile = Path.Combine(Path.GetTempPath(), $"roda-quadrum-{Guid.NewGuid():N}.json");
            File.WriteAllText(tempFile, BuildSessionJson(descriptor));

            var psi = new ProcessStartInfo(quadrumExe)
            {
                UseShellExecute = false,
                WorkingDirectory = Path.GetDirectoryName(quadrumExe) ?? "",
            };
            psi.ArgumentList.Add("--session-file");
            psi.ArgumentList.Add(tempFile);
            psi.ArgumentList.Add("--delete-session-file");

            var proc = Process.Start(psi);
            if (proc == null)
            {
                try { File.Delete(tempFile); } catch { }
                return false;
            }

            string machineId = descriptor.MachineId;
            if (!string.IsNullOrEmpty(machineId))
                OpenSessions[machineId] = proc.Id;

            proc.EnableRaisingEvents = true;
            proc.Exited += (s, e) =>
            {
                int code = NormalCloseExitCode;
                try { code = proc.ExitCode; } catch { }
                finally
                {
                    if (!string.IsNullOrEmpty(machineId))
                        OpenSessions.TryRemove(machineId, out _);
                    proc.Dispose();
                }
                onExited?.Invoke(code);
            };
            return true;
        }
    }
}
