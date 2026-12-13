// Roda addition (13 Dec 2026, Spoke-Quadrum Slice 3: card 2567A SSH jump host tunneling).
// Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace Roda.Machines
{
    /// <summary>
    /// Opens a local TCP port-forwarding tunnel via Windows' own <c>ssh.exe</c> for an RDP, VNC, or Quadrum
    /// computer sitting behind an SSH jump host (card 2567A). Tears down the tunnel when disposed.
    /// </summary>
    public sealed class SshTunnel : IDisposable
    {
        private readonly Process _process;
        private bool _disposed;

        public int LocalPort { get; }

        private SshTunnel(Process process, int localPort)
        {
            _process = process;
            LocalPort = localPort;
        }

        /// <summary>Formats "[user@]host[:port]" for <c>ssh -J</c>.</summary>
        public static string FormatJumpSpec(RemoteGateway jump)
        {
            if (jump == null || string.IsNullOrWhiteSpace(jump.Host)) return "";
            string host = jump.Host.Trim();
            string target = string.IsNullOrWhiteSpace(jump.User) ? host : jump.User.Trim() + "@" + host;
            if (jump.Port > 0 && jump.Port != 22 && !host.Contains(':'))
                target += ":" + jump.Port;
            return target;
        }

        /// <summary>Builds arguments for <c>ssh.exe</c> local port forwarding.</summary>
        public static string BuildTunnelArgs(int localPort, string remoteHost, int remotePort, RemoteGateway jump)
        {
            string host = (jump.Host ?? "").Trim();
            int jumpPort = jump.Port;
            int colon = host.LastIndexOf(':');
            if (colon > 0 && host.IndexOf(':') == colon && int.TryParse(host.Substring(colon + 1), out int parsed))
            {
                host = host.Substring(0, colon);
                if (jumpPort <= 0) jumpPort = parsed;
            }
            string dest = string.IsNullOrWhiteSpace(jump.User) ? host : jump.User.Trim() + "@" + host;
            string portPart = jumpPort > 0 && jumpPort != 22 ? $" -p {jumpPort}" : "";
            return $"-N -o ExitOnForwardFailure=yes -L 127.0.0.1:{localPort}:{remoteHost}:{remotePort}{portPart} {dest}";
        }

        /// <summary>Starts Windows' <c>ssh.exe</c> to forward <c>127.0.0.1:&lt;localPort&gt;</c> to
        /// <paramref name="remoteHost"/>:<paramref name="remotePort"/> through <paramref name="jump"/>.</summary>
        public static SshTunnel Open(string remoteHost, int remotePort, RemoteGateway jump, out string error, TimeSpan? timeout = null)
        {
            error = null;
            if (jump == null || string.IsNullOrWhiteSpace(jump.Host))
            {
                error = MachinesText.L("The SSH jump host has no address.");
                return null;
            }

            int localPort = PickFreeLoopbackPort();
            string args = BuildTunnelArgs(localPort, remoteHost, remotePort, jump);

            Process proc;
            try
            {
                // Run ssh.exe visibly so key passphrases / 2FA prompts work naturally without storing credentials (1810C)
                proc = Process.Start(new ProcessStartInfo("ssh.exe", args)
                {
                    UseShellExecute = true,
                    WindowStyle = ProcessWindowStyle.Minimized,
                });
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return null;
            }

            if (proc == null)
            {
                error = MachinesText.L("Could not start ssh.exe for the jump host.");
                return null;
            }

            var deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(18));
            while (DateTime.UtcNow < deadline)
            {
                if (proc.HasExited)
                {
                    error = MachinesText.L("The SSH tunnel closed before the connection was ready.");
                    proc.Dispose();
                    return null;
                }
                if (CanConnectLoopback(localPort))
                    return new SshTunnel(proc, localPort);
                Thread.Sleep(200);
            }

            try { if (!proc.HasExited) proc.Kill(); } catch { }
            proc.Dispose();
            error = MachinesText.L("Timed out waiting for the SSH jump host tunnel.");
            return null;
        }

        private static int PickFreeLoopbackPort()
        {
            using var l = new TcpListener(IPAddress.Loopback, 0);
            l.Start();
            return ((IPEndPoint)l.LocalEndpoint).Port;
        }

        private static bool CanConnectLoopback(int port)
        {
            try
            {
                using var tcp = new TcpClient();
                var ar = tcp.BeginConnect(IPAddress.Loopback, port, null, null);
                if (!ar.AsyncWaitHandle.WaitOne(150)) return false;
                tcp.EndConnect(ar);
                return true;
            }
            catch
            {
                return false;
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            try { if (!_process.HasExited) _process.Kill(); } catch { }
            try { _process.Dispose(); } catch { }
        }
    }
}
