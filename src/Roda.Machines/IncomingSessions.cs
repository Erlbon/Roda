// Roda addition (13 Dec 2026, Spoke-Quadrum Slice 5: card 2573A incoming connections & 30-day history).
// Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Xml.Linq;

namespace Roda.Machines
{
    /// <summary>An active incoming Remote Desktop session on this PC (card 2573A).</summary>
    public sealed class IncomingSession
    {
        public int SessionId { get; set; }
        public string UserName { get; set; } = "";
        public string Domain { get; set; } = "";
        public string ClientName { get; set; } = "";
        public string ClientAddress { get; set; } = "";
        public string TailscalePeerName { get; set; } = "";
        public DateTime? ConnectedSince { get; set; }
        public string State { get; set; } = "Active";

        public string DisplayUser => string.IsNullOrWhiteSpace(Domain) || string.Equals(Domain, Environment.MachineName, StringComparison.OrdinalIgnoreCase)
            ? UserName
            : $"{Domain}\\{UserName}";

        public string FromDisplay
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(TailscalePeerName))
                {
                    return !string.IsNullOrWhiteSpace(ClientAddress)
                        ? $"{TailscalePeerName} ({ClientAddress})"
                        : TailscalePeerName;
                }
                if (!string.IsNullOrWhiteSpace(ClientName) && !string.IsNullOrWhiteSpace(ClientAddress)
                    && !string.Equals(ClientName, ClientAddress, StringComparison.OrdinalIgnoreCase))
                {
                    return $"{ClientName} ({ClientAddress})";
                }
                if (!string.IsNullOrWhiteSpace(ClientAddress)) return ClientAddress;
                if (!string.IsNullOrWhiteSpace(ClientName)) return ClientName;
                return MachinesText.L("another computer");
            }
        }
    }

    public enum IncomingHistoryOutcome
    {
        Connected,
        Reconnected,
        Failed,
    }

    /// <summary>One read-only 30-day history entry for connections into this PC (card 2573A).</summary>
    public sealed class IncomingHistoryEntry
    {
        public DateTime Time { get; set; }
        public string UserName { get; set; } = "";
        public string SourceAddress { get; set; } = "";
        public string TailscalePeerName { get; set; } = "";
        public IncomingHistoryOutcome Outcome { get; set; }

        public string FromDisplay
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(TailscalePeerName))
                    return string.IsNullOrWhiteSpace(SourceAddress) ? TailscalePeerName : $"{TailscalePeerName} ({SourceAddress})";
                return string.IsNullOrWhiteSpace(SourceAddress) ? "—" : SourceAddress;
            }
        }
    }

    public sealed class IncomingHistoryResult
    {
        public List<IncomingHistoryEntry> Entries { get; set; } = new List<IncomingHistoryEntry>();
        public bool SecurityLogReadable { get; set; }
    }

    /// <summary>
    /// Reads active incoming Remote Desktop sessions via Win32 WTS APIs (microsecond local call, no subprocesses),
    /// disconnects or logs off a session on user request, and reads 30-day read-only connection history from Windows'
    /// Event Log via <c>wevtutil.exe</c> (card 2573A).
    /// </summary>
    public static class IncomingSessions
    {
        private const int WtsActive = 0;
        private const int WtsConnected = 1;
        private const int WtsUserName = 5;
        private const int WtsDomainName = 7;
        private const int WtsClientName = 10;
        private const int WtsClientAddress = 14;
        private const int WtsClientProtocolType = 16;
        private const int WtsSessionInfo = 24;
        private const ushort ProtocolRdp = 2;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WTS_SESSION_INFO
        {
            public int SessionId;
            public IntPtr pWinStationName;
            public int State;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WTS_CLIENT_ADDRESS
        {
            public uint AddressFamily;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 20)]
            public byte[] Address;
        }

        [DllImport("wtsapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool WTSEnumerateSessionsW(IntPtr hServer, int reserved, int version, out IntPtr ppSessionInfo, out int pCount);

        [DllImport("wtsapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool WTSQuerySessionInformationW(IntPtr hServer, int sessionId, int wtsInfoClass, out IntPtr ppBuffer, out int pBytesReturned);

        [DllImport("wtsapi32.dll", ExactSpelling = true)]
        private static extern void WTSFreeMemory(IntPtr pMemory);

        [DllImport("wtsapi32.dll", SetLastError = true)]
        private static extern bool WTSDisconnectSession(IntPtr hServer, int sessionId, [MarshalAs(UnmanagedType.Bool)] bool bWait);

        [DllImport("wtsapi32.dll", SetLastError = true)]
        private static extern bool WTSLogoffSession(IntPtr hServer, int sessionId, [MarshalAs(UnmanagedType.Bool)] bool bWait);

        /// <summary>Returns active incoming RDP sessions on this PC. Never throws.</summary>
        public static List<IncomingSession> ReadActive(IReadOnlyList<TailscalePeer> peers = null)
        {
            var list = new List<IncomingSession>();
            IntPtr pSessions = IntPtr.Zero;
            try
            {
                if (!WTSEnumerateSessionsW(IntPtr.Zero, 0, 1, out pSessions, out int count) || pSessions == IntPtr.Zero || count <= 0)
                    return list;

                int structSize = Marshal.SizeOf<WTS_SESSION_INFO>();
                for (int i = 0; i < count; i++)
                {
                    var info = Marshal.PtrToStructure<WTS_SESSION_INFO>(IntPtr.Add(pSessions, i * structSize));
                    if (info.SessionId <= 0) continue;
                    if (info.State != WtsActive && info.State != WtsConnected) continue;

                    if (QueryProtocolType(info.SessionId) != ProtocolRdp) continue;

                    string user = QueryString(info.SessionId, WtsUserName);
                    if (string.IsNullOrWhiteSpace(user)) continue;

                    string domain = QueryString(info.SessionId, WtsDomainName);
                    string clientName = QueryString(info.SessionId, WtsClientName);
                    string clientAddr = QueryClientAddress(info.SessionId);
                    DateTime? since = QueryConnectTime(info.SessionId);
                    string peerName = ResolveTailscalePeer(clientAddr, clientName, peers);

                    list.Add(new IncomingSession
                    {
                        SessionId = info.SessionId,
                        UserName = user,
                        Domain = domain,
                        ClientName = clientName,
                        ClientAddress = clientAddr,
                        TailscalePeerName = peerName,
                        ConnectedSince = since,
                        State = info.State == WtsActive ? "Active" : "Connected",
                    });
                }
            }
            catch
            {
            }
            finally
            {
                if (pSessions != IntPtr.Zero) WTSFreeMemory(pSessions);
            }
            return list;
        }

        /// <summary>Disconnects an incoming RDP session (keeps the user's apps running).</summary>
        public static bool Disconnect(int sessionId)
        {
            if (sessionId <= 0) return false;
            try { return WTSDisconnectSession(IntPtr.Zero, sessionId, false); }
            catch { return false; }
        }

        /// <summary>Signs out an incoming RDP session (ends their apps; UI must ask confirmation first).</summary>
        public static bool Logoff(int sessionId)
        {
            if (sessionId <= 0) return false;
            try { return WTSLogoffSession(IntPtr.Zero, sessionId, false); }
            catch { return false; }
        }

        /// <summary>Parses a Win32 <c>WTS_CLIENT_ADDRESS</c> payload into an IPv4/IPv6 string.</summary>
        public static string ParseWtsClientAddress(uint addressFamily, byte[] raw)
        {
            if (raw == null) return "";
            // AF_INET = 2: IPv4 bytes sit at raw[2..5]
            if (addressFamily == 2 && raw.Length >= 6)
            {
                if (raw[2] == 0 && raw[3] == 0 && raw[4] == 0 && raw[5] == 0) return "";
                return new IPAddress(new[] { raw[2], raw[3], raw[4], raw[5] }).ToString();
            }
            // AF_INET6 = 23: IPv6 bytes sit at raw[2..17]
            if (addressFamily == 23 && raw.Length >= 18)
            {
                var bytes = new byte[16];
                Buffer.BlockCopy(raw, 2, bytes, 0, 16);
                if (bytes.All(b => b == 0)) return "";
                return new IPAddress(bytes).ToString();
            }
            return "";
        }

        /// <summary>Matches an incoming IP or client name against known Tailscale peers.</summary>
        public static string ResolveTailscalePeer(string address, string clientName, IReadOnlyList<TailscalePeer> peers)
        {
            if (peers == null || peers.Count == 0) return "";
            if (!string.IsNullOrWhiteSpace(address))
            {
                var byAddr = peers.FirstOrDefault(p => p.Matches(address));
                if (byAddr != null) return byAddr.HostName;
            }
            if (!string.IsNullOrWhiteSpace(clientName))
            {
                var byName = peers.FirstOrDefault(p => p.Matches(clientName));
                if (byName != null) return byName.HostName;
            }
            return "";
        }

        /// <summary>Reads the last <paramref name="days"/> days of incoming RDP connections and failed attempts from
        /// Windows' Event Log (read-only).</summary>
        public static IncomingHistoryResult ReadHistory(int days = 30, IReadOnlyList<TailscalePeer> peers = null)
        {
            long windowMs = (long)Math.Max(1, days) * 24L * 60L * 60L * 1000L;
            string wevt = Path.Combine(Environment.SystemDirectory, "wevtutil.exe");
            var entries = new List<IncomingHistoryEntry>();
            bool securityReadable = false;

            if (!File.Exists(wevt))
                return new IncomingHistoryResult { Entries = entries, SecurityLogReadable = false };

            // 1. RemoteConnectionManager Operational (Event 1149: auth succeeded with client IP)
            string rcmXml = CaptureWevtutil(wevt,
                $"qe Microsoft-Windows-TerminalServices-RemoteConnectionManager/Operational /q:\"*[System[(EventID=1149) and TimeCreated[timediff(@SystemTime) <= {windowMs}]]]\" /rd:true /c:200 /f:xml");
            entries.AddRange(ParseEventLogXml(rcmXml, "rcm", peers));

            // 2. LocalSessionManager Operational (Event 21: logon succeeded, Event 25: reconnect succeeded)
            string lsmXml = CaptureWevtutil(wevt,
                $"qe Microsoft-Windows-TerminalServices-LocalSessionManager/Operational /q:\"*[System[(EventID=21 or EventID=25) and TimeCreated[timediff(@SystemTime) <= {windowMs}]]]\" /rd:true /c:200 /f:xml");
            entries.AddRange(ParseEventLogXml(lsmXml, "lsm", peers));

            // 3. Security log (Event 4625, LogonType=10: failed RDP logon). Requires admin rights; skip silently if denied.
            string secXml = CaptureWevtutil(wevt,
                $"qe Security /q:\"*[System[(EventID=4625) and TimeCreated[timediff(@SystemTime) <= {windowMs}]]] and *[EventData[Data[@Name='LogonType']='10']]\" /rd:true /c:100 /f:xml",
                out bool secOk);
            securityReadable = secOk;
            if (secOk) entries.AddRange(ParseEventLogXml(secXml, "security", peers));

            var merged = DeduplicateAndSortHistory(entries);
            return new IncomingHistoryResult { Entries = merged, SecurityLogReadable = securityReadable };
        }

        /// <summary>Parses <c>wevtutil qe ... /f:xml</c> output for <c>rcm</c> (1149), <c>lsm</c> (21/25), or <c>security</c> (4625).</summary>
        public static List<IncomingHistoryEntry> ParseEventLogXml(string xml, string kind, IReadOnlyList<TailscalePeer> peers = null)
        {
            var result = new List<IncomingHistoryEntry>();
            if (string.IsNullOrWhiteSpace(xml)) return result;

            try
            {
                // wevtutil emits concatenated <Event>...</Event> elements without a root node
                var doc = XDocument.Parse("<Events>" + xml + "</Events>");
                foreach (var ev in doc.Root.Elements().Where(e => e.Name.LocalName == "Event"))
                {
                    var sys = ev.Elements().FirstOrDefault(e => e.Name.LocalName == "System");
                    if (sys == null) continue;

                    int eventId = 0;
                    var idEl = sys.Elements().FirstOrDefault(e => e.Name.LocalName == "EventID");
                    if (idEl != null) int.TryParse(idEl.Value, out eventId);

                    DateTime time = DateTime.MinValue;
                    var tcEl = sys.Elements().FirstOrDefault(e => e.Name.LocalName == "TimeCreated");
                    string sysTime = tcEl?.Attribute("SystemTime")?.Value;
                    if (!string.IsNullOrWhiteSpace(sysTime)
                        && DateTimeOffset.TryParse(sysTime, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var dto))
                    {
                        time = dto.LocalDateTime;
                    }
                    if (time == DateTime.MinValue) continue;

                    string user = "";
                    string address = "";
                    IncomingHistoryOutcome outcome = IncomingHistoryOutcome.Connected;

                    if (string.Equals(kind, "rcm", StringComparison.OrdinalIgnoreCase) && eventId == 1149)
                    {
                        var ud = ev.Descendants().FirstOrDefault(e => e.Name.LocalName == "EventXML");
                        string p1 = ud?.Elements().FirstOrDefault(e => e.Name.LocalName == "Param1")?.Value?.Trim() ?? "";
                        string p2 = ud?.Elements().FirstOrDefault(e => e.Name.LocalName == "Param2")?.Value?.Trim() ?? "";
                        string p3 = ud?.Elements().FirstOrDefault(e => e.Name.LocalName == "Param3")?.Value?.Trim() ?? "";
                        user = string.IsNullOrWhiteSpace(p2) ? p1 : $"{p2}\\{p1}";
                        address = NormalizeSourceAddress(p3);
                        outcome = IncomingHistoryOutcome.Connected;
                    }
                    else if (string.Equals(kind, "lsm", StringComparison.OrdinalIgnoreCase) && (eventId == 21 || eventId == 25))
                    {
                        var ud = ev.Descendants().FirstOrDefault(e => e.Name.LocalName == "EventXML");
                        user = ud?.Elements().FirstOrDefault(e => e.Name.LocalName == "User")?.Value?.Trim() ?? "";
                        address = NormalizeSourceAddress(ud?.Elements().FirstOrDefault(e => e.Name.LocalName == "Address")?.Value?.Trim() ?? "");
                        if (string.Equals(address, "LOCAL", StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(address))
                            continue; // skip local console logons
                        outcome = eventId == 25 ? IncomingHistoryOutcome.Reconnected : IncomingHistoryOutcome.Connected;
                    }
                    else if (string.Equals(kind, "security", StringComparison.OrdinalIgnoreCase) && eventId == 4625)
                    {
                        var data = ev.Descendants().Where(e => e.Name.LocalName == "Data").ToList();
                        string DataVal(string name) => data.FirstOrDefault(d => string.Equals(d.Attribute("Name")?.Value, name, StringComparison.OrdinalIgnoreCase))?.Value?.Trim() ?? "";
                        string logonType = DataVal("LogonType");
                        if (!string.IsNullOrEmpty(logonType) && logonType != "10") continue;
                        string u = DataVal("TargetUserName");
                        string dom = DataVal("TargetDomainName");
                        user = string.IsNullOrWhiteSpace(dom) || dom == "-" ? u : $"{dom}\\{u}";
                        address = NormalizeSourceAddress(DataVal("IpAddress"));
                        outcome = IncomingHistoryOutcome.Failed;
                    }
                    else
                    {
                        continue;
                    }

                    if (string.IsNullOrWhiteSpace(user) && string.IsNullOrWhiteSpace(address)) continue;

                    result.Add(new IncomingHistoryEntry
                    {
                        Time = time,
                        UserName = user,
                        SourceAddress = address,
                        TailscalePeerName = ResolveTailscalePeer(address, null, peers),
                        Outcome = outcome,
                    });
                }
            }
            catch
            {
            }

            return result;
        }

        /// <summary>Deduplicates paired RCM 1149 + LSM 21 events for the same user/address within 5 seconds and sorts newest first.</summary>
        public static List<IncomingHistoryEntry> DeduplicateAndSortHistory(IEnumerable<IncomingHistoryEntry> entries)
        {
            var sorted = (entries ?? Array.Empty<IncomingHistoryEntry>())
                .OrderByDescending(e => e.Time)
                .ToList();
            var deduped = new List<IncomingHistoryEntry>();
            foreach (var e in sorted)
            {
                bool dup = deduped.Any(prev =>
                    prev.Outcome == e.Outcome
                    && string.Equals(BareUser(prev.UserName), BareUser(e.UserName), StringComparison.OrdinalIgnoreCase)
                    && string.Equals(prev.SourceAddress, e.SourceAddress, StringComparison.OrdinalIgnoreCase)
                    && Math.Abs((prev.Time - e.Time).TotalSeconds) <= 5.0);
                if (!dup) deduped.Add(e);
            }
            return deduped;
        }

        private static string BareUser(string user)
        {
            if (string.IsNullOrWhiteSpace(user)) return "";
            int slash = user.LastIndexOf('\\');
            return slash >= 0 ? user.Substring(slash + 1) : user;
        }

        private static string NormalizeSourceAddress(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw) || raw == "-") return "";
            string s = raw.Trim();
            if (s.StartsWith("::ffff:", StringComparison.OrdinalIgnoreCase)) s = s.Substring(7);
            return s;
        }

        private static string CaptureWevtutil(string exe, string args) => CaptureWevtutil(exe, args, out _);

        private static string CaptureWevtutil(string exe, string args, out bool succeeded)
        {
            succeeded = false;
            try
            {
                using var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe, args)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8,
                });
                if (p == null) return "";
                Task<string> output = p.StandardOutput.ReadToEndAsync();   // the timeout starts now, not after the pipe closes (card 3455)
                if (!p.WaitForExit(8000))
                {
                    try { p.Kill(true); } catch { }
                    return "";
                }
                succeeded = p.ExitCode == 0;
                return succeeded ? output.GetAwaiter().GetResult() : "";
            }
            catch
            {
                return "";
            }
        }

        private static ushort QueryProtocolType(int sessionId)
        {
            IntPtr buf = IntPtr.Zero;
            try
            {
                if (WTSQuerySessionInformationW(IntPtr.Zero, sessionId, WtsClientProtocolType, out buf, out int bytes) && buf != IntPtr.Zero && bytes >= 2)
                    return (ushort)Marshal.ReadInt16(buf);
            }
            finally { if (buf != IntPtr.Zero) WTSFreeMemory(buf); }
            return 0;
        }

        private static string QueryString(int sessionId, int infoClass)
        {
            IntPtr buf = IntPtr.Zero;
            try
            {
                if (WTSQuerySessionInformationW(IntPtr.Zero, sessionId, infoClass, out buf, out int bytes) && buf != IntPtr.Zero && bytes > 0)
                    return (Marshal.PtrToStringUni(buf) ?? "").Trim();
            }
            finally { if (buf != IntPtr.Zero) WTSFreeMemory(buf); }
            return "";
        }

        private static string QueryClientAddress(int sessionId)
        {
            IntPtr buf = IntPtr.Zero;
            try
            {
                if (WTSQuerySessionInformationW(IntPtr.Zero, sessionId, WtsClientAddress, out buf, out int bytes) && buf != IntPtr.Zero && bytes >= 24)
                {
                    var addr = Marshal.PtrToStructure<WTS_CLIENT_ADDRESS>(buf);
                    return ParseWtsClientAddress(addr.AddressFamily, addr.Address);
                }
            }
            finally { if (buf != IntPtr.Zero) WTSFreeMemory(buf); }
            return "";
        }

        private static DateTime? QueryConnectTime(int sessionId)
        {
            IntPtr buf = IntPtr.Zero;
            try
            {
                if (WTSQuerySessionInformationW(IntPtr.Zero, sessionId, WtsSessionInfo, out buf, out int bytes) && buf != IntPtr.Zero && bytes >= 184)
                {
                    // In WTSINFOW, ConnectTime (FILETIME) sits at byte offset 176
                    long ft = Marshal.ReadInt64(buf, 176);
                    if (ft > 0)
                    {
                        var dt = DateTime.FromFileTime(ft);
                        var now = DateTime.Now;
                        if (dt <= now.AddDays(1) && dt >= now.AddYears(-1))
                            return dt;
                    }
                }
            }
            catch
            {
            }
            finally { if (buf != IntPtr.Zero) WTSFreeMemory(buf); }
            return null;
        }
    }
}
