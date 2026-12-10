using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Roda.Clock
{
    /// <summary>Roda addition (10 Dec 2026): measures the clock against a time server and sets it, for the time-sync
    /// check and its "Set the time now" button. Windows' own status ("Source: Local CMOS Clock") only says the time
    /// service has not synced since it last started; the service is started on demand and stops again, so that status
    /// is common on a clock that is right. Only a measured offset says the clock is wrong.</summary>
    public static class TimeCheck
    {
        public const string DefaultServer = "time.windows.com";

        // "10:11:59, +02.0828977s" (a sample) or "10:11:59, error: 0x800705B4" (none)
        private static readonly Regex Sample = new Regex(@",\s*([+-]?\d+(?:[.,]\d+)?)s\s*$", RegexOptions.CultureInvariant);

        /// <summary>The middle of the samples in "w32tm /stripchart /dataonly" text, or null when none came back.</summary>
        public static TimeSpan? ParseStripchart(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            var seconds = text.Replace("\r", "").Split('\n')
                .Select(line => Sample.Match(line.Trim()))
                .Where(m => m.Success)
                .Select(m => double.TryParse(m.Groups[1].Value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double d) ? d : (double?)null)
                .Where(d => d != null)
                .Select(d => d.Value)
                .OrderBy(d => d)
                .ToList();
            if (seconds.Count == 0) return null;
            return TimeSpan.FromSeconds(seconds[seconds.Count / 2]);
        }

        /// <summary>The first server in Windows' NtpServer setting ("time.windows.com,0x9 pool.ntp.org,0x9"), without
        /// its flags; the default when the setting is empty.</summary>
        public static string FirstServer(string ntpServerSetting)
        {
            string first = (ntpServerSetting ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
            if (first == null) return DefaultServer;
            int comma = first.IndexOf(',');
            first = (comma >= 0 ? first.Substring(0, comma) : first).Trim();
            return first.Length == 0 ? DefaultServer : first;
        }

        /// <summary>Asks the time server Windows uses (three samples, no window, no administrator rights) how far off the
        /// clock is. Offset is null when the server did not answer (offline, port 123 blocked).</summary>
        public static (TimeSpan? Offset, string Server) Measure()
        {
            string server = DefaultServer;
            try
            {
                using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\W32Time\Parameters");
                server = FirstServer(key?.GetValue("NtpServer") as string);
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Time check: NtpServer not read: " + ex.Message);
            }
            try
            {
                var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "w32tm.exe"),
                                                 $"/stripchart /computer:{server} /samples:3 /dataonly")
                {
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    CreateNoWindow = true
                };
                using Process p = Process.Start(start);
                if (p == null) return (null, server);
                Task<string> read = p.StandardOutput.ReadToEndAsync();
                if (!p.WaitForExit(30000))
                {
                    try { p.Kill(); } catch { }
                    return (null, server);
                }
                return (ParseStripchart(read.Result), server);
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Time check: stripchart failed: " + ex.Message);
                return (null, server);
            }
        }

        /// <summary>1914A "Set the time now": starts the Windows Time service if it is stopped and runs "w32tm /resync",
        /// with administrator rights (Windows asks). The result as a sentence and whether it worked; null when the
        /// administrator question was answered No.</summary>
        public static Task<(bool Ok, string Message)?> SetTimeNowAsync() => Task.Run<(bool, string)?>(() =>
        {
            // the service is started on demand and is often stopped; /resync then fails with 0x80070426
            var info = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"),
                                            "/c net start w32time >nul 2>&1 & w32tm /resync")
            {
                UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden
            };
            try
            {
                using Process p = Process.Start(info);
                if (p == null) return null;
                if (!p.WaitForExit(60000))
                    return (false, "Windows' time service did not answer within a minute.");
                if (p.ExitCode == 0)
                    return (true, "Windows set the clock from its time server.");
                return (false, $"Windows could not set the clock (w32tm /resync ended with code 0x{p.ExitCode:X8}). The Windows Time service may be stopped or the time server out of reach.");
            }
            catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223)
            {
                return null;   // the administrator question was answered No
            }
            catch (Exception ex)
            {
                return (false, "Could not run w32tm: " + ex.Message);
            }
        });
    }
}
