// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// What the menu-bar network item (NetworkMenu) reads and does: wired links through .NET's NetworkInterface, Wi-Fi
// through Windows' own Native Wifi API (wlanapi.dll, the library netsh uses; in RodaPE it comes with Ianitor's Wi-Fi
// stack). Nothing here polls: the Wi-Fi service and .NET report changes, and Changed is raised for them.
// Additions of 4 Dec 2026 (1190A-1202A): renew an address, flush DNS, public DNS, the step-by-step internet check,
// radio on/off, bands, Windows' failure reasons, Forget, hidden networks, networks remembered on the stick.
// Additions of 13 Dec 2026 (3032A-3037B): every access point for the Wi-Fi scanner, and Windows' location block;
// (3038B) Windows' region, for the channels the scanner may suggest.

using Roda.Common;
using Roda.Common.Localization;
using ManagedShell.Common.Logging;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Roda.MenuBarExtensions
{
    public enum WifiAvailability { Ok, NoLibrary, NoService, NoAdapter, Error }

    /// <summary>Address details of one adapter (1193A).</summary>
    public class LinkInfo
    {
        public string Id { get; set; }              // "{GUID}"
        public string ConnectionName { get; set; }  // "Ethernet", "Wi-Fi"
        public string Description { get; set; }
        public string Address { get; set; }
        public string Gateway { get; set; }
        public List<string> Dns { get; set; } = new List<string>();
        public string Mac { get; set; }
        public long Speed { get; set; }

        public bool SelfAssigned => NetworkLogic.IsSelfAssigned(Address);
        public bool NoAddress => Address == null || SelfAssigned;
        public bool Working => Gateway != null && !NoAddress;
        public bool PublicDnsSet => NetworkLogic.IsPublicDnsSet(Dns);

        /// <summary>The address as a row shows it, or that there is none.</summary>
        public string AddressText => (Address ?? AutoTranslate.Text("no address")) + (SelfAssigned ? AutoTranslate.Text(" (the router did not answer)") : "");

        public string DetailsLine()
        {
            List<string> p = new List<string>();
            if (Dns.Count > 0) p.Add("DNS " + string.Join(", ", Dns));
            if (!string.IsNullOrEmpty(Mac)) p.Add("MAC " + Mac);
            string s = NetworkLogic.SpeedText(Speed);
            if (s.Length > 0) p.Add(s);
            return string.Join("  ·  ", p);
        }
    }

    /// <summary>One wired link that is up: working (address and gateway), or failed (no address, 169.254).</summary>
    public sealed class WiredLink : LinkInfo
    {
        public string Label { get; set; }
        public string Line => Label + ": " + AddressText + "  (" + Description + ")";
    }

    /// <summary>One Wi-Fi network in the list. The list shows its words bound, where AutoTranslate does not reach.</summary>
    public sealed class WifiNetwork
    {
        public string Ssid { get; set; }
        public byte[] SsidBytes { get; set; }
        public int Signal { get; set; }
        public WifiKind Kind { get; set; }
        public WifiBand Bands { get; set; }
        public bool Connected { get; set; }
        public bool HasProfile { get; set; }
        public bool OnStick { get; set; }
        public string ProfileName { get; set; }

        public bool CanJoin => NetworkLogic.CanJoin(Kind);
        public bool CanForget => HasProfile || OnStick;
        public string Name => (Connected ? "✓ " : "") + Ssid;
        public string Status => Connected ? AutoTranslate.Text("Selected") : "";   // the tick, for a screen reader
        public string Details
        {
            get
            {
                string band = NetworkLogic.BandText(Bands);
                return AutoTranslate.Text(NetworkLogic.KindText(Kind)) + (band.Length > 0 ? "  ·  " + band : "") + "  ·  " + Signal + "%";
            }
        }
        public string Note => AutoTranslate.Text(CanJoin ? (OnStick ? "saved on this stick" : HasProfile && !Connected ? "saved" : "") : NetworkLogic.CannotJoinReason(Kind));
        public bool HasNote => !string.IsNullOrEmpty(Note);
        public double RowOpacity => CanJoin ? 1.0 : 0.6;
        public override string ToString() => string.Join(", ", new[] { Ssid, Note, Details }.Where(s => !string.IsNullOrEmpty(s)));   // what a screen reader calls its row
    }

    /// <summary>The Wi-Fi side at one moment.</summary>
    public sealed class WifiState
    {
        public WifiAvailability Availability { get; set; }
        public string Message { get; set; }
        public Guid InterfaceGuid { get; set; }
        public string InterfaceName { get; set; }
        public bool Connected { get; set; }
        public bool Busy { get; set; }
        public string Ssid { get; set; }
        public string ProfileName { get; set; }
        public int Signal { get; set; }
        public bool RadioOffHardware { get; set; }
        public bool RadioOffSoftware { get; set; }
        public bool RadioOff => RadioOffHardware || RadioOffSoftware;
        public LinkInfo Link { get; set; }
        /// <summary>Windows refused the connection's details (access denied: location is off, Windows 11 24H2 and later);
        /// the adapter still says it is connected.</summary>
        public bool LocationBlocked { get; set; }
        /// <summary>The network's name to show; Windows withholds it while location is off.</summary>
        public string Name => LocationBlocked && string.IsNullOrEmpty(Ssid) ? AutoTranslate.Text("name hidden by Windows") : Ssid;
    }

    /// <summary>The internet check, step by step (1181C, 1192A).</summary>
    public sealed class InternetCheck
    {
        public NetworkLogic.WebResult Web { get; set; }
        public bool? RouterAnswers { get; set; }
        public bool? NamesResolve { get; set; }
        public bool Ok => Web == NetworkLogic.WebResult.Ok;
        public string Line => NetworkLogic.DiagnosisLine(RouterAnswers, NamesResolve, Web);
    }

    public sealed class NetworkService : IDisposable
    {
        private IntPtr _handle = IntPtr.Zero;
        private bool _disposed;   // read and written under _lock
        private WlanNative.WlanNotificationCallback _callback; // kept in a field so the GC does not take it
        private readonly object _lock = new object();
        private static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
        private volatile bool _restored;
        private uint _lastFailReason;
        private volatile bool _failSeen;

        /// <summary>Raised (on a worker thread) when a link, an address, the Wi-Fi state or the scan list changes.</summary>
        public event EventHandler Changed;

        public NetworkService()
        {
            NetworkChange.NetworkAddressChanged += OnAddressChanged;
            NetworkChange.NetworkAvailabilityChanged += OnAvailabilityChanged;
        }

        private void OnAddressChanged(object sender, EventArgs e) => RaiseChanged();
        private void OnAvailabilityChanged(object sender, NetworkAvailabilityEventArgs e) => RaiseChanged();

        private void RaiseChanged()
        {
            try { Changed?.Invoke(this, EventArgs.Empty); }
            catch (Exception ex) { ShellLogger.Warning($"Network: change handler failed: {ex.Message}"); }
        }

        #region Wired and addresses

        /// <summary>Wired links that are up: working ones, and real adapters whose address failed (1190A). A USB-tethered phone counts.</summary>
        public static List<WiredLink> GetWiredLinks()
        {
            List<WiredLink> links = new List<WiredLink>();
            NetworkInterface[] all;
            try { all = NetworkInterface.GetAllNetworkInterfaces(); }
            catch (Exception ex) { ShellLogger.Warning($"Network: could not list adapters: {ex.Message}"); return links; }
            Dictionary<Guid, NetworkLogic.AdapterFlags> flags = ReadAdapterFlags();

            foreach (NetworkInterface ni in all)
            {
                try
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    switch (ni.NetworkInterfaceType)
                    {
                        case NetworkInterfaceType.Loopback:
                        case NetworkInterfaceType.Tunnel:
                        case NetworkInterfaceType.Wireless80211:
                        case NetworkInterfaceType.Ppp:
                            continue;
                    }
                    NetworkLogic.AdapterFlags f = null;
                    if (Guid.TryParse(ni.Id, out Guid id)) flags.TryGetValue(id, out f);
                    if (f != null && f.Filter) continue;   // a hidden filter layer: not even its addresses are read
                    WiredLink w = new WiredLink { Label = AutoTranslate.Text(NetworkLogic.WiredLabel(ni.Description)) };
                    Fill(ni, w);
                    if (!NetworkLogic.ShowAsWired(ni.Description, w.Address, w.Gateway, f)) continue;
                    links.Add(w);
                }
                catch (Exception ex) { ShellLogger.Debug($"Network: skipped adapter {ni.Name}: {ex.Message}"); }
            }
            // working links first
            return links.OrderByDescending(l => l.Working).ToList();
        }

        /// <summary>
        /// Windows' own flags for every interface, by its GUID (GetIfTable2, 8 Dec 2026): real device, hidden filter
        /// layer, port present. Empty when they cannot be read; ShowAsWired then falls back to the adapter's name.
        /// </summary>
        private static Dictionary<Guid, NetworkLogic.AdapterFlags> ReadAdapterFlags()
        {
            Dictionary<Guid, NetworkLogic.AdapterFlags> map = new Dictionary<Guid, NetworkLogic.AdapterFlags>();
            IntPtr table = IntPtr.Zero;
            try
            {
                if (IpNative.GetIfTable2(out table) != 0 || table == IntPtr.Zero) return map;
                int count = Marshal.ReadInt32(table, 0);
                for (int i = 0; i < count; i++)
                {
                    IntPtr row = table + IpNative.IfTableRowsOffset + i * IpNative.IfRowSize;
                    Guid g = Marshal.PtrToStructure<Guid>(row + IpNative.IfRowGuidOffset);
                    byte b = Marshal.ReadByte(row + IpNative.IfRowFlagsOffset);
                    NetworkLogic.AdapterFlags f = new NetworkLogic.AdapterFlags
                    {
                        Hardware = (b & 0x01) != 0,
                        Filter = (b & 0x02) != 0,
                        ConnectorPresent = (b & 0x04) != 0,
                    };
                    if (map.TryGetValue(g, out NetworkLogic.AdapterFlags seen))
                    {
                        // never seen in practice; if one GUID had two rows, the real adapter wins
                        seen.Hardware |= f.Hardware;
                        seen.ConnectorPresent |= f.ConnectorPresent;
                        seen.Filter &= f.Filter;
                    }
                    else map[g] = f;
                }
            }
            catch (Exception ex) { ShellLogger.Debug($"Network: could not read the adapters' flags: {ex.Message}"); }
            finally
            {
                if (table != IntPtr.Zero) IpNative.FreeMibTable(table);
            }
            return map;
        }

        private static void Fill(NetworkInterface ni, LinkInfo info)
        {
            info.Id = ni.Id;
            info.ConnectionName = ni.Name;
            info.Description = ni.Description;
            IPInterfaceProperties p = ni.GetIPProperties();
            string selfAssigned = null;
            foreach (UnicastIPAddressInformation u in p.UnicastAddresses)
            {
                if (u.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                string a = u.Address.ToString();
                if (NetworkLogic.IsSelfAssigned(a)) { selfAssigned = selfAssigned ?? a; continue; }
                info.Address = a;
                break;
            }
            if (info.Address == null) info.Address = selfAssigned;
            foreach (GatewayIPAddressInformation g in p.GatewayAddresses)
            {
                if (g.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                if (g.Address.Equals(IPAddress.Any)) continue;
                info.Gateway = g.Address.ToString();
                break;
            }
            info.Dns = p.DnsAddresses.Where(d => d.AddressFamily == AddressFamily.InterNetwork).Select(d => d.ToString()).ToList();
            try { info.Mac = NetworkLogic.MacText(ni.GetPhysicalAddress()?.GetAddressBytes()); } catch (Exception ex) { ShellLogger.Debug($"Network: no MAC address for {ni.Name}: {ex.Message}"); }
            try { info.Speed = ni.Speed; } catch (Exception ex) { ShellLogger.Debug($"Network: no speed for {ni.Name}: {ex.Message}"); }
        }

        private static bool IsAdmin()
        {
#if RODAPE
            return true; // the PE runs everything as SYSTEM
#else
            try { return new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator); }
            catch { return false; }
#endif
        }

        private static bool IsSafeConnectionName(string name) =>
            !string.IsNullOrWhiteSpace(name) && !name.Any(c => char.IsControl(c));

        // PowerShell ends a single-quoted string at ' and at the typographic quotes U+2018, U+2019, U+201A and U+201B too
        internal static string PsLiteral(string s)
        {
            var sb = new System.Text.StringBuilder("'");
            foreach (char c in s ?? "")
            {
                sb.Append(c);
                if (c == '\'' || (c >= '‘' && c <= '‛')) sb.Append(c);
            }
            return sb.Append('\'').ToString();
        }

        /// <summary>Runs a PowerShell script elevated (one UAC prompt) via -EncodedCommand, avoiding cmd.exe shell parsing.</summary>
        private static bool RunElevatedPowerShell(string script, out string message)
        {
            try
            {
                string encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(AdministratorScript.OnlyWindowsCommands + script));
                string ps = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");
                using (Process p = Process.Start(new ProcessStartInfo(ps,
                    "-NoProfile -NonInteractive -WindowStyle Hidden -EncodedCommand " + encoded)
                {
                    UseShellExecute = true,
                    Verb = "runas",
                    WindowStyle = ProcessWindowStyle.Hidden
                }))
                {
                    p?.WaitForExit(60000);
                    message = p != null && p.HasExited && p.ExitCode == 0 ? null : "the command did not finish cleanly";
                    return message == null;
                }
            }
            catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223)
            {
                message = "Windows' permission prompt was turned down.";
                return false;
            }
            catch (Exception ex)
            {
                message = ex.Message;
                return false;
            }
        }

        /// <summary>1190A: ipconfig /release and /renew for one adapter, through Windows' own calls (no ipconfig window).</summary>
        public static string RenewAddress(LinkInfo link)
        {
            if (link == null || link.Id == null) return "No adapter to renew.";
            if (!IsAdmin())
            {
                if (!IsSafeConnectionName(link.ConnectionName)) return "Could not renew the address: invalid adapter name.";
                string nameLit = PsLiteral(link.ConnectionName);
                string script = $"$n = {nameLit}; & \"$([Environment]::SystemDirectory)\\ipconfig.exe\" /release $n; & \"$([Environment]::SystemDirectory)\\ipconfig.exe\" /renew $n; exit $LASTEXITCODE";
                return RunElevatedPowerShell(script, out string m)
                    ? "Address renewed for " + link.ConnectionName + "."
                    : "Could not renew the address: " + m;
            }
            try
            {
                int size = 0;
                uint err = IpNative.GetInterfaceInfo(IntPtr.Zero, ref size);
                if (err != IpNative.ERROR_INSUFFICIENT_BUFFER || size <= 0) return "Could not list adapters (error " + err + ").";
                IntPtr buf = Marshal.AllocHGlobal(size);
                try
                {
                    err = IpNative.GetInterfaceInfo(buf, ref size);
                    if (err != 0) return "Could not list adapters (error " + err + ").";
                    int count = Marshal.ReadInt32(buf);
                    for (int i = 0; i < count; i++)
                    {
                        IpNative.IP_ADAPTER_INDEX_MAP map = Marshal.PtrToStructure<IpNative.IP_ADAPTER_INDEX_MAP>(buf + 4 + i * IpNative.MapSize);
                        if (map.Name == null || map.Name.IndexOf(link.Id, StringComparison.OrdinalIgnoreCase) < 0) continue;
                        uint rel = IpNative.IpReleaseAddress(ref map);
                        uint ren = IpNative.IpRenewAddress(ref map);
                        ShellLogger.Info($"Network: renew {link.ConnectionName}: release {rel}, renew {ren}");
                        if (ren == 0) return "Address renewed for " + link.ConnectionName + ".";
                        return "The router did not give " + link.ConnectionName + " an address (error " + ren + ": " + new System.ComponentModel.Win32Exception((int)ren).Message + ").";
                    }
                    return link.ConnectionName + " does not take addresses from a router (no DHCP on it).";
                }
                finally { Marshal.FreeHGlobal(buf); }
            }
            catch (Exception ex) { return "Could not renew the address: " + ex.Message; }
        }

        /// <summary>1191A: ipconfig /flushdns.</summary>
        public static string FlushDns()
        {
            try
            {
                return IpNative.DnsFlushResolverCache() ? "DNS cache emptied." : "The DNS cache was not emptied (the DNS client may not be running).";
            }
            catch (Exception ex) { return "The DNS cache was not emptied: " + ex.Message; }
        }

        /// <summary>1201A: public DNS on one adapter, or back to the router's (DHCP) DNS. Through netsh, elevated on the desktop.</summary>
        public static string SetPublicDns(LinkInfo link, bool on)
        {
            if (link == null) return "No adapter.";
            if (!IsSafeConnectionName(link.ConnectionName)) return "Could not change the DNS servers: invalid adapter name.";
            string name = link.ConnectionName;
            string[][] argLists = on
                ? new[]
                {
                    new[] { "interface", "ipv4", "set", "dnsservers", "name=" + name, "source=static", "address=" + NetworkLogic.PublicDns[0], "register=none", "validate=no" },
                    new[] { "interface", "ipv4", "add", "dnsservers", "name=" + name, "address=" + NetworkLogic.PublicDns[1], "index=2", "validate=no" }
                }
                : new[]
                {
                    new[] { "interface", "ipv4", "set", "dnsservers", "name=" + name, "source=dhcp" }
                };
            string done = on ? "Public DNS (" + string.Join(", ", NetworkLogic.PublicDns) + ") set on " + link.ConnectionName + "."
                             : link.ConnectionName + " uses the router's DNS again.";
            if (!IsAdmin())
            {
                string nameArg = PsLiteral("name=" + name);
                string script = on
                    ? $"$a = {nameArg}; & \"$([Environment]::SystemDirectory)\\netsh.exe\" interface ipv4 set dnsservers $a source=static address={NetworkLogic.PublicDns[0]} register=none validate=no; if ($LASTEXITCODE -ne 0) {{ exit $LASTEXITCODE }}; & \"$([Environment]::SystemDirectory)\\netsh.exe\" interface ipv4 add dnsservers $a address={NetworkLogic.PublicDns[1]} index=2 validate=no; exit $LASTEXITCODE"
                    : $"$a = {nameArg}; & \"$([Environment]::SystemDirectory)\\netsh.exe\" interface ipv4 set dnsservers $a source=dhcp; exit $LASTEXITCODE";
                return RunElevatedPowerShell(script, out string m) ? done : "Could not change the DNS servers: " + m;
            }
            string netsh = Path.Combine(Environment.SystemDirectory, "netsh.exe");
            foreach (string[] args in argLists)
            {
                var res = Roda.Common.Helpers.ProcessRunner.Run(netsh, args, timeoutMs: 15000);
                if (res.TimedOut) return "Could not change the DNS servers: netsh timed out.";
                if (res.ExitCode != 0) return "Could not change the DNS servers: " + res.StandardOutput.Trim();
            }
            return done;
        }

        /// <summary>1181C / 1192A: the internet check, and when it fails, which step stops.</summary>
        public static async Task<InternetCheck> CheckInternetAsync(string gateway)
        {
            InternetCheck r = new InternetCheck { Web = NetworkLogic.WebResult.NoAnswer };
            try
            {
                string body = await Http.GetStringAsync(NetworkLogic.ConnectTestUrl).ConfigureAwait(false);
                // a sign-in page catches the request (often by a redirect, which HttpClient follows) and answers itself
                r.Web = NetworkLogic.IsConnectTestAnswer(body) ? NetworkLogic.WebResult.Ok : NetworkLogic.WebResult.SignInPage;
            }
            catch (Exception ex) { ShellLogger.Debug($"Network: internet check failed: {ex.Message}"); }
            if (r.Ok) return r;

            Task<bool?> router = Task.Run<bool?>(async () =>
            {
                if (gateway == null) return null;
                try
                {
                    using (Ping ping = new Ping())
                        return (await ping.SendPingAsync(gateway, 1500).ConfigureAwait(false)).Status == IPStatus.Success;
                }
                catch { return false; }
            });
            Task<bool?> names = Task.Run<bool?>(async () =>
            {
                try
                {
                    Task<IPAddress[]> lookup = Dns.GetHostAddressesAsync(NetworkLogic.ConnectTestHost);
                    if (await Task.WhenAny(lookup, Task.Delay(4000)).ConfigureAwait(false) != lookup) return false;
                    return lookup.Result.Length > 0;
                }
                catch { return false; }
            });
            r.RouterAnswers = await router.ConfigureAwait(false);
            r.NamesResolve = await names.ConfigureAwait(false);
            return r;
        }

        #endregion

        #region Wi-Fi

        private WifiAvailability _openResult = WifiAvailability.Error;
        private string _openMessage;

        /// <summary>Opens the Wi-Fi service once; after a failure, the next call ("Look again") tries again.</summary>
        private bool EnsureOpen()
        {
            lock (_lock)
            {
                if (_disposed) { _openMessage = "Wi-Fi was closed."; return false; }   // a call that began before Dispose must not open a new handle (card 3441)
                if (_handle != IntPtr.Zero) return true;
                try
                {
                    uint err = WlanNative.WlanOpenHandle(2, IntPtr.Zero, out uint _, out IntPtr h);
                    if (err != 0)
                    {
                        _openResult = err == WlanNative.ERROR_SERVICE_NOT_ACTIVE ? WifiAvailability.NoService : WifiAvailability.Error;
                        _openMessage = _openResult == WifiAvailability.NoService ? ServiceDownText : "Could not reach the Wi-Fi service (error " + err + ").";
                        return false;
                    }
                    _handle = h;
                    _callback = OnWlanNotification;
                    uint reg = WlanNative.WlanRegisterNotification(_handle, WlanNative.WLAN_NOTIFICATION_SOURCE_ACM | WlanNative.WLAN_NOTIFICATION_SOURCE_MSM,
                        true, _callback, IntPtr.Zero, IntPtr.Zero, out uint _);
                    if (reg != 0) ShellLogger.Warning($"Network: Wi-Fi notifications not registered (error {reg})");
                    _openResult = WifiAvailability.Ok;
                    ShellLogger.Info("Network: Wi-Fi service opened");
                    return true;
                }
                catch (DllNotFoundException)
                {
                    _openResult = WifiAvailability.NoLibrary;
                    _openMessage = "This system has no Wi-Fi support (wlanapi.dll is missing).";
                    return false;
                }
                catch (Exception ex)
                {
                    _openResult = WifiAvailability.Error;
                    _openMessage = "Could not reach the Wi-Fi service: " + ex.Message;
                    return false;
                }
            }
        }

#if RODAPE
        private const string ServiceDownText = "The Wi-Fi service is not running (the Wi-Fi stack did not start).";
#else
        private const string ServiceDownText = "The Wi-Fi service is not running.";
#endif
        public const string NoAdapterText = "No Wi-Fi adapter found on this PC.";

        // Since Windows 11 24H2 the Wi-Fi list calls answer "access denied" unless location is on for desktop apps
        // (Microsoft, "Changes to API behavior for Wi-Fi access and location"). Whether Windows PE asks this is not known.
#if RODAPE
        public const string LocationBlockedText = "Windows refused the Wi-Fi list (access denied). On newer Windows this means location access is off, and this system has no settings page to turn it on.";
#else
        public const string LocationBlockedText = "Windows hides nearby Wi-Fi networks from Roda while location is off. Turn on Location services and \"Let desktop apps access your location\" in Windows' location settings, then Rescan.";
#endif

        /// <summary>Opens Windows' location settings (desktop build; Windows PE has no Settings app). Null when it opened.</summary>
        public static string OpenLocationSettings()
        {
            try
            {
                Process.Start(new ProcessStartInfo("ms-settings:privacy-location") { UseShellExecute = true });
                return null;
            }
            catch (Exception ex)
            {
                return string.Format("Could not open Windows' location settings: {0}", ex.Message);
            }
        }

        /// <summary>3038B: the country set in Windows' region settings, as its two-letter code (the GeoID, not the format
        /// language); null when Windows has none or it has no code.</summary>
        public static string WindowsRegion()
        {
            int geo = GeoNative.GetUserGeoID(GeoNative.GEOCLASS_NATION);
            if (geo == GeoNative.GEOID_NOT_AVAILABLE) return null;
            StringBuilder code = new StringBuilder(8);
            return GeoNative.GetGeoInfoW(geo, GeoNative.GEO_ISO2, code, code.Capacity, 0) > 0 ? code.ToString() : null;
        }

        private void OnWlanNotification(IntPtr data, IntPtr context)
        {
            // Any ACM/MSM event (connected, disconnected, scan done, signal changed, adapter added or removed):
            // the item reads the state again. A failed join keeps its reason (1199A). Never let an exception out.
            try
            {
                if (data != IntPtr.Zero && Marshal.ReadInt32(data, 0) == (int)WlanNative.WLAN_NOTIFICATION_SOURCE_ACM)
                {
                    int code = Marshal.ReadInt32(data, 4);
                    if (code == 10 || code == 11) // connection_complete, connection_attempt_fail
                    {
                        IntPtr p = Marshal.ReadIntPtr(data, IntPtr.Size == 8 ? 32 : 28);
                        if (p != IntPtr.Zero)
                        {
                            uint reason = (uint)Marshal.ReadInt32(p, 560);
                            if (code == 11 || reason != 0)
                            {
                                _lastFailReason = reason;
                                _failSeen = true;
                            }
                        }
                    }
                }
                RaiseChanged();
            }
            catch (Exception ex) { ShellLogger.Warning($"Network: Wi-Fi notification failed: {ex.Message}"); }
        }

        /// <summary>Windows' own sentence for a WLAN reason code (1199A); null when there is none.</summary>
        public static string ReasonText(uint reason)
        {
            if (reason == 0) return null;
            try
            {
                StringBuilder sb = new StringBuilder(512);
                if (WlanNative.WlanReasonCodeToString(reason, (uint)sb.Capacity, sb, IntPtr.Zero) == 0)
                {
                    string s = sb.ToString().Trim();
                    return s.Length > 0 ? s : null;
                }
            }
            catch (Exception ex) { ShellLogger.Debug($"Network: no text for WLAN reason {reason}: {ex.Message}"); }
            return "Reason code " + reason + ".";
        }

        /// <summary>The Wi-Fi state of the first adapter: connected or not, network, signal, radio, address.</summary>
        public WifiState GetWifiState()
        {
            WifiState s = new WifiState();
            if (!EnsureOpen())
            {
                s.Availability = _openResult;
                s.Message = _openMessage;
                return s;
            }
            lock (_lock)
            {
                if (_handle == IntPtr.Zero) { s.Availability = WifiAvailability.Error; s.Message = "Wi-Fi was closed."; return s; }
                IntPtr list = IntPtr.Zero;
                try
                {
                    uint err = WlanNative.WlanEnumInterfaces(_handle, IntPtr.Zero, out list);
                    if (err != 0) { s.Availability = WifiAvailability.Error; s.Message = $"Could not list Wi-Fi adapters (error {err})."; return s; }
                    int count = Marshal.ReadInt32(list, 0);
                    if (count == 0) { s.Availability = WifiAvailability.NoAdapter; s.Message = NoAdapterText; return s; }

                    // WLAN_INTERFACE_INFO: GUID (16) + WCHAR[256] (512) + state (4) = 532 bytes, from offset 8
                    IntPtr item = list + 8;
                    s.Availability = WifiAvailability.Ok;
                    s.InterfaceGuid = Marshal.PtrToStructure<Guid>(item);
                    s.InterfaceName = Marshal.PtrToStringUni(item + 16, 256).TrimEnd('\0');
                    int state = Marshal.ReadInt32(item + 16 + 512);
                    s.Busy = state == 3 || state == 5 || state == 6 || state == 7; // disconnecting, associating, discovering, authenticating
                    if (state == 1) ReadConnection(s);
                    ReadRadio(s);
                }
                catch (Exception ex)
                {
                    s.Availability = WifiAvailability.Error;
                    s.Message = $"Could not read the Wi-Fi state: {ex.Message}";
                }
                finally
                {
                    if (list != IntPtr.Zero) WlanNative.WlanFreeMemory(list);
                }
            }
            if (s.Availability == WifiAvailability.Ok)
            {
                FillWifiLink(s);
                if (!_restored) RestoreRemembered(s.InterfaceGuid);
            }
            return s;
        }

        private void ReadConnection(WifiState s)
        {
            Guid g = s.InterfaceGuid;
            uint err = WlanNative.WlanQueryInterface(_handle, ref g, WlanNative.wlan_intf_opcode_current_connection, IntPtr.Zero,
                out uint _, out IntPtr data, out uint _);
            if (err == WlanNative.ERROR_ACCESS_DENIED)
            {
                s.LocationBlocked = true;
                s.Connected = true;   // the adapter's own state said connected; only the details are withheld
                return;
            }
            if (err != 0 || data == IntPtr.Zero) return;
            try
            {
                // WLAN_CONNECTION_ATTRIBUTES: state (4), mode (4), profile WCHAR[256] (512), then
                // WLAN_ASSOCIATION_ATTRIBUTES at 520: DOT11_SSID (36), bss type (4), BSSID (6 + 2), phy type (4),
                // phy index (4), signal quality (4) -> signal at 520 + 56
                if (Marshal.ReadInt32(data, 0) != 1) return;
                s.ProfileName = Marshal.PtrToStringUni(data + 8, 256).TrimEnd('\0');
                int len = Marshal.ReadInt32(data, 520);
                byte[] ssid = new byte[Math.Max(0, Math.Min(32, len))];
                Marshal.Copy(data + 524, ssid, 0, ssid.Length);
                s.Ssid = NetworkLogic.SsidText(ssid);
                s.Signal = Marshal.ReadInt32(data, 576);
                s.Connected = true;
            }
            finally
            {
                WlanNative.WlanFreeMemory(data);
            }
        }

        /// <summary>1197A: whether the radio is off, by a switch (hardware) or in software.</summary>
        private void ReadRadio(WifiState s)
        {
            Guid g = s.InterfaceGuid;
            uint err = WlanNative.WlanQueryInterface(_handle, ref g, WlanNative.wlan_intf_opcode_radio_state, IntPtr.Zero,
                out uint _, out IntPtr data, out uint _);
            if (err != 0 || data == IntPtr.Zero) return;
            try
            {
                // WLAN_RADIO_STATE: count (4), then WLAN_PHY_RADIO_STATE[64] of 12 bytes: phy index, software, hardware
                // (DOT11_RADIO_STATE: 1 on, 2 off). The radio is off when no phy is on.
                int n = Math.Min(64, Marshal.ReadInt32(data, 0));
                bool anyOn = false, hwOff = false, swOff = false;
                for (int i = 0; i < n; i++)
                {
                    int sw = Marshal.ReadInt32(data, 4 + i * 12 + 4);
                    int hw = Marshal.ReadInt32(data, 4 + i * 12 + 8);
                    if (sw == 1 && hw == 1) anyOn = true;
                    if (hw == 2) hwOff = true;
                    if (sw == 2) swOff = true;
                }
                if (n > 0 && !anyOn)
                {
                    s.RadioOffHardware = hwOff;
                    s.RadioOffSoftware = !hwOff && swOff;
                }
            }
            finally { WlanNative.WlanFreeMemory(data); }
        }

        /// <summary>1197A: turns the radio on in software. A hardware switch can only be moved by hand.</summary>
        public string TurnRadioOn(Guid iface)
        {
            if (!EnsureOpen()) return _openMessage;
            lock (_lock)
            {
                if (_handle == IntPtr.Zero) return "Wi-Fi was closed.";
                IntPtr buf = Marshal.AllocHGlobal(12);
                try
                {
                    uint last = 0;
                    for (int phy = 0; phy < 4; phy++)
                    {
                        Marshal.WriteInt32(buf, 0, phy);
                        Marshal.WriteInt32(buf, 4, 1); // software: on
                        Marshal.WriteInt32(buf, 8, 1);
                        uint err = WlanNative.WlanSetInterface(_handle, ref iface, WlanNative.wlan_intf_opcode_radio_state, 12, buf, IntPtr.Zero);
                        if (phy == 0) last = err;
                        if (err != 0) break;
                    }
                    if (last == 0) return "Wi-Fi turned on.";
                    if (last == 5) return "Turning Wi-Fi on needs administrator rights.";
                    return "Could not turn Wi-Fi on (error " + last + ").";
                }
                finally { Marshal.FreeHGlobal(buf); }
            }
        }

        private static void FillWifiLink(WifiState s)
        {
            try
            {
                string id = s.InterfaceGuid.ToString("B");
                NetworkInterface ni = NetworkInterface.GetAllNetworkInterfaces()
                    .FirstOrDefault(n => string.Equals(n.Id, id, StringComparison.OrdinalIgnoreCase));
                if (ni == null) return;
                LinkInfo info = new LinkInfo();
                Fill(ni, info);
                s.Link = info;
            }
            catch (Exception ex) { ShellLogger.Debug($"Network: no Wi-Fi address: {ex.Message}"); }
        }

        /// <summary>The networks in range, one row per name (the best signal kept), best signal first, with their bands.
        /// <paramref name="locationBlocked"/>: Windows refused the list because location is off.</summary>
        public List<WifiNetwork> GetNetworks(Guid iface, out bool locationBlocked)
        {
            locationBlocked = false;
            List<WifiNetwork> result = new List<WifiNetwork>();
            if (!EnsureOpen()) return result;
            HashSet<string> onStick = StickFiles();
            lock (_lock)
            {
                if (_handle == IntPtr.Zero) return result;
                IntPtr list = IntPtr.Zero;
                try
                {
                    Dictionary<string, WifiBand> bands = ReadBands(iface);
                    uint err = WlanNative.WlanGetAvailableNetworkList(_handle, ref iface, 0, IntPtr.Zero, out list);
                    if (err != 0)
                    {
                        locationBlocked = err == WlanNative.ERROR_ACCESS_DENIED;
                        ShellLogger.Warning($"Network: no network list (error {err})");
                        return result;
                    }
                    int count = Marshal.ReadInt32(list, 0);
                    Dictionary<string, WifiNetwork> byName = new Dictionary<string, WifiNetwork>();
                    for (int i = 0; i < count; i++)
                    {
                        // WLAN_AVAILABLE_NETWORK, 628 bytes each from offset 8 (offsets in wlanapi.h order)
                        IntPtr n = list + 8 + i * 628;
                        string profile = Marshal.PtrToStringUni(n, 256).TrimEnd('\0');
                        int len = Marshal.ReadInt32(n, 512);
                        byte[] ssid = new byte[Math.Max(0, Math.Min(32, len))];
                        Marshal.Copy(n + 516, ssid, 0, ssid.Length);
                        int bssType = Marshal.ReadInt32(n, 548);
                        if (bssType != 1) continue; // infrastructure networks only
                        int signal = Marshal.ReadInt32(n, 604);
                        bool security = Marshal.ReadInt32(n, 608) != 0;
                        int auth = Marshal.ReadInt32(n, 612);
                        int cipher = Marshal.ReadInt32(n, 616);
                        int flags = Marshal.ReadInt32(n, 620);
                        string b64 = Convert.ToBase64String(ssid);

                        WifiNetwork w = new WifiNetwork
                        {
                            Ssid = NetworkLogic.SsidText(ssid),
                            SsidBytes = ssid,
                            Signal = signal,
                            Kind = NetworkLogic.Classify(auth, cipher, security),
                            Bands = bands.TryGetValue(b64, out WifiBand b) ? b : WifiBand.None,
                            Connected = (flags & 1) != 0,
                            HasProfile = (flags & 2) != 0,
                            OnStick = onStick.Contains(NetworkLogic.StickFileName(ssid)),
                            ProfileName = profile
                        };
                        string key = b64 + "|" + w.Kind;
                        if (byName.TryGetValue(key, out WifiNetwork old))
                        {
                            // the same network is listed once with its saved profile and once without
                            if (w.Connected || (w.HasProfile && !old.Connected) || (!old.HasProfile && w.Signal > old.Signal))
                            {
                                w.Signal = Math.Max(w.Signal, old.Signal);
                                byName[key] = w;
                            }
                        }
                        else byName[key] = w;
                    }
                    result = byName.Values.Where(w => !string.IsNullOrEmpty(w.Ssid))
                        .OrderByDescending(w => w.Connected).ThenByDescending(w => w.Signal).ToList();
                }
                catch (Exception ex) { ShellLogger.Warning($"Network: could not read the network list: {ex.Message}"); }
                finally
                {
                    if (list != IntPtr.Zero) WlanNative.WlanFreeMemory(list);
                }
            }
            return result;
        }

        /// <summary>1200B: the bands each network name is heard on, from the access-point list.</summary>
        private Dictionary<string, WifiBand> ReadBands(Guid iface)
        {
            Dictionary<string, WifiBand> bands = new Dictionary<string, WifiBand>();
            try
            {
                foreach (AccessPoint p in ReadBssList(iface, out uint _))
                {
                    string k = Convert.ToBase64String(p.SsidBytes);
                    bands.TryGetValue(k, out WifiBand old);
                    bands[k] = old | p.Band;
                }
            }
            catch (Exception ex) { ShellLogger.Debug($"Network: no band list: {ex.Message}"); }
            return bands;
        }

        /// <summary>Every access point the adapter hears (infrastructure only), from Windows' last scan. Call under _lock
        /// with the handle open; <paramref name="err"/> is WlanGetNetworkBssList's answer.</summary>
        private List<AccessPoint> ReadBssList(Guid iface, out uint err)
        {
            List<AccessPoint> points = new List<AccessPoint>();
            IntPtr list = IntPtr.Zero;
            try
            {
                err = WlanNative.WlanGetNetworkBssList(_handle, ref iface, IntPtr.Zero, 1, false, IntPtr.Zero, out list);
                if (err != 0 || list == IntPtr.Zero) return points;
                // WLAN_BSS_LIST (wlanapi.h): total size (4), count (4), then WLAN_BSS_ENTRY of 360 bytes: DOT11_SSID (36)
                // at 0, BSSID (6) at 40, PHY type at 52, RSSI in dBm at 56, capability at 88, centre frequency in kHz at 92,
                // then the information elements' offset (from the entry's start) and size at 352 and 356; the elements
                // themselves lie after the entries
                int total = Marshal.ReadInt32(list, 0);
                int count = Marshal.ReadInt32(list, 4);
                for (int i = 0; i < count; i++)
                {
                    int at = 8 + i * 360;
                    IntPtr e = list + at;
                    int len = Marshal.ReadInt32(e, 0);
                    byte[] ssid = new byte[Math.Max(0, Math.Min(32, len))];
                    Marshal.Copy(e + 4, ssid, 0, ssid.Length);
                    byte[] bssid = new byte[6];
                    Marshal.Copy(e + 40, bssid, 0, 6);
                    int capability = (ushort)Marshal.ReadInt16(e, 88);
                    int ieOffset = Marshal.ReadInt32(e, 352), ieSize = Marshal.ReadInt32(e, 356);
                    byte[] ies = new byte[0];
                    if (ieOffset > 0 && ieSize > 0 && (long)at + ieOffset + ieSize <= total)
                    {
                        ies = new byte[ieSize];
                        Marshal.Copy(e + ieOffset, ies, 0, ieSize);
                    }
                    points.Add(new AccessPoint
                    {
                        SsidBytes = ssid,
                        Bssid = bssid,
                        PhyType = Marshal.ReadInt32(e, 52),
                        Rssi = Marshal.ReadInt32(e, 56),
                        FrequencyKHz = (uint)Marshal.ReadInt32(e, 92),
                        Security = NetworkLogic.SecurityOf(ies, capability)
                    });
                }
            }
            finally
            {
                if (list != IntPtr.Zero) WlanNative.WlanFreeMemory(list);
            }
            return points;
        }

        /// <summary>3033B: every access point in range, for the scanner. <paramref name="locationBlocked"/>: Windows
        /// refused the list because location is off.</summary>
        public List<AccessPoint> GetAccessPoints(Guid iface, out bool locationBlocked)
        {
            locationBlocked = false;
            if (!EnsureOpen()) return new List<AccessPoint>();
            lock (_lock)
            {
                if (_handle == IntPtr.Zero) return new List<AccessPoint>();
                try
                {
                    List<AccessPoint> points = ReadBssList(iface, out uint err);
                    if (err != 0) ShellLogger.Debug($"Network: no access-point list (error {err})");   // the scanner asks every few seconds
                    locationBlocked = err == WlanNative.ERROR_ACCESS_DENIED;
                    return points;
                }
                catch (Exception ex)
                {
                    ShellLogger.Warning($"Network: could not read the access-point list: {ex.Message}");
                    return new List<AccessPoint>();
                }
            }
        }

        /// <summary>Asks the adapter for a fresh scan; the list changes a few seconds later (Changed is raised).</summary>
        public void Scan(Guid iface)
        {
            if (!EnsureOpen()) return;
            lock (_lock)
            {
                if (_handle == IntPtr.Zero) return;
                try
                {
                    uint err = WlanNative.WlanScan(_handle, ref iface, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
                    if (err != 0) ShellLogger.Debug($"Network: scan not started (error {err})");
                }
                catch (Exception ex) { ShellLogger.Warning($"Network: scan failed: {ex.Message}"); }
            }
        }

        public sealed class Result
        {
            public bool Ok;
            public string Message;
            public bool AskKey;
        }

        /// <summary>
        /// Joins a network. With a key (or for an open network) a fresh profile is saved first, replacing any old one;
        /// without a key a saved profile is used. <paramref name="remember"/> (1196A, RodaPE) also writes the profile to
        /// the stick and makes it join by itself; <paramref name="hidden"/> (1195A) is for a name that is not broadcast.
        /// Waits up to 20 seconds for the link; a failure carries Windows' own reason (1199A).
        /// </summary>
        public async Task<Result> ConnectAsync(Guid iface, WifiNetwork net, string key, bool remember = false, bool hidden = false)
        {
            if (!net.CanJoin) return new Result { Ok = false, Message = NetworkLogic.CannotJoinReason(net.Kind) };
            bool needsKey = NetworkLogic.NeedsKey(net.Kind);
            if (needsKey && key == null && !net.HasProfile)
                return new Result { Ok = false, AskKey = true, Message = $"Type the key for {net.Ssid}." };
            if (needsKey && key != null && !NetworkLogic.IsValidPersonalKey(key))
                return new Result { Ok = false, AskKey = true, Message = "A Wi-Fi key is 8 to 63 characters long." };
            if (!EnsureOpen()) return new Result { Ok = false, Message = _openMessage };

            return await Task.Run(() =>
            {
                bool useSaved = net.HasProfile && key == null && needsKey;
                string profile = useSaved ? net.ProfileName : net.Ssid;
                lock (_lock)
                {
                    if (_handle == IntPtr.Zero) return new Result { Ok = false, Message = "Wi-Fi was closed." };
                    if (!useSaved)
                    {
                        string xml = NetworkLogic.BuildProfileXml(net.Ssid, net.SsidBytes, net.Kind, key, auto: remember, hidden: hidden);
                        uint perr = WlanNative.WlanSetProfile(_handle, ref iface, 0, xml, null, true, IntPtr.Zero, out uint reason);
                        if (perr != 0)
                        {
                            string why = ReasonText(reason);
                            string msg = net.Kind == WifiKind.Wpa3Personal
                                ? "This system could not take a WPA3 profile" + (why != null ? ": " + why : ".")
                                : "Windows did not take the Wi-Fi profile (error " + perr + ")" + (why != null ? ": " + why : ".");
                            return new Result { Ok = false, Message = msg };
                        }
                        if (remember) SaveToStick(net.SsidBytes, xml);
                    }
                    _failSeen = false;
                    _lastFailReason = 0;
                    WlanNative.WLAN_CONNECTION_PARAMETERS p = new WlanNative.WLAN_CONNECTION_PARAMETERS
                    {
                        wlanConnectionMode = 0, // wlan_connection_mode_profile
                        strProfile = profile,
                        pDot11Ssid = IntPtr.Zero,
                        pDesiredBssidList = IntPtr.Zero,
                        dot11BssType = 1,
                        dwFlags = 0
                    };
                    uint cerr = WlanNative.WlanConnect(_handle, ref iface, ref p, IntPtr.Zero);
                    if (cerr != 0) return new Result { Ok = false, Message = $"The connect request failed (error {cerr})." };
                }
                ShellLogger.Info("Network: connecting to a Wi-Fi network");
                return WaitForJoin(net.Ssid, needsKey);
            });
        }

        private Result WaitForJoin(string ssid, bool needsKey)
        {
            DateTime start = DateTime.UtcNow, until = start.AddSeconds(20);
            while (DateTime.UtcNow < until)
            {
                Thread.Sleep(500);
                WifiState s = GetWifiState();
                if (s.Connected && s.Ssid == ssid) return new Result { Ok = true, Message = $"Connected to {ssid}." };
                if (_failSeen) break;
                if (!s.Busy && !s.Connected && DateTime.UtcNow > start.AddSeconds(5)) break; // gave up early
            }
            uint reason = _lastFailReason;
            string why = ReasonText(reason);
            bool keyProblem = needsKey && NetworkLogic.IsKeyProblem(reason);
            string line = $"Could not connect to {ssid}.";
            if (keyProblem) line += "\nIs the key right? Type it again.";
            if (why != null) line += $"\nWindows says: {why}";
            return new Result
            {
                Ok = false,
                AskKey = keyProblem,
                Message = line
            };
        }

        /// <summary>1191A: drops the Wi-Fi link and joins the same network again with its profile.</summary>
        public Result Rejoin(Guid iface, string profileName, string ssid)
        {
            if (string.IsNullOrEmpty(profileName)) return new Result { Ok = false, Message = "No Wi-Fi network to rejoin." };
            if (!EnsureOpen()) return new Result { Ok = false, Message = _openMessage };
            lock (_lock)
            {
                if (_handle == IntPtr.Zero) return new Result { Ok = false, Message = "Wi-Fi was closed." };
                WlanNative.WlanDisconnect(_handle, ref iface, IntPtr.Zero);
            }
            Thread.Sleep(1000);
            lock (_lock)
            {
                if (_handle == IntPtr.Zero) return new Result { Ok = false, Message = "Wi-Fi was closed." };
                _failSeen = false;
                _lastFailReason = 0;
                WlanNative.WLAN_CONNECTION_PARAMETERS p = new WlanNative.WLAN_CONNECTION_PARAMETERS
                {
                    wlanConnectionMode = 0,
                    strProfile = profileName,
                    dot11BssType = 1
                };
                uint cerr = WlanNative.WlanConnect(_handle, ref iface, ref p, IntPtr.Zero);
                if (cerr != 0) return new Result { Ok = false, Message = $"Could not rejoin (error {cerr})." };
            }
            Result r = WaitForJoin(ssid, false);
            if (r.Ok) r.Message = $"Rejoined {ssid}.";
            return r;
        }

        public string Disconnect(Guid iface)
        {
            if (!EnsureOpen()) return _openMessage;
            lock (_lock)
            {
                if (_handle == IntPtr.Zero) return "Wi-Fi was closed.";
                uint err = WlanNative.WlanDisconnect(_handle, ref iface, IntPtr.Zero);
                return err == 0 ? "Disconnected." : "Could not disconnect (error " + err + ").";
            }
        }

        /// <summary>1194B: forgets a saved network (Windows' profile, and the stick copy, 1196A).</summary>
        public string Forget(Guid iface, WifiNetwork net)
        {
            string msg = null;
            if (net.HasProfile && EnsureOpen())
            {
                lock (_lock)
                {
                    if (_handle != IntPtr.Zero)
                    {
                        uint err = WlanNative.WlanDeleteProfile(_handle, ref iface, net.ProfileName, IntPtr.Zero);
                        if (err != 0 && err != 1168) msg = "Could not forget " + net.Ssid + " (error " + err + ").";
                    }
                }
            }
            string onStick = StickPath(net.SsidBytes);
            if (onStick != null && File.Exists(onStick))
            {
                try { File.Delete(onStick); }
                catch (Exception ex) { msg = "Forgotten here, but the stick copy stays: " + ex.Message; }
            }
            return msg ?? (net.Ssid + " is forgotten.");
        }

        #endregion

        #region Networks remembered on the stick (1196A, RodaPE)

        /// <summary>&lt;stick&gt;\ianitorpe\roda\wifi, or null (desktop build, or no stick).</summary>
        private static string StickFolder()
        {
#if RODAPE
            string settings = RodaStick.SettingsCopyPath();
            return settings == null ? null : Path.Combine(Path.GetDirectoryName(settings), "wifi");
#else
            return null; // the desktop's Windows keeps its own Wi-Fi profiles
#endif
        }

        private static string StickPath(byte[] ssidBytes)
        {
            string folder = StickFolder();
            return folder == null ? null : Path.Combine(folder, NetworkLogic.StickFileName(ssidBytes));
        }

        /// <summary>True when a stick is found to remember networks on (the tick is shown only then).</summary>
        public static bool CanRememberOnStick() => StickFolder() != null;

        private static HashSet<string> StickFiles()
        {
            HashSet<string> set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                string folder = StickFolder();
                if (folder != null && Directory.Exists(folder))
                    foreach (string f in Directory.GetFiles(folder, "wifi-*.xml")) set.Add(Path.GetFileName(f));
            }
            catch (Exception ex) { ShellLogger.Debug($"Network: could not list the stick's Wi-Fi files: {ex.Message}"); }
            return set;
        }

        private static void SaveToStick(byte[] ssidBytes, string xml)
        {
            try
            {
                string path = StickPath(ssidBytes);
                if (path == null) return;
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, xml, new UTF8Encoding(false));
                ShellLogger.Info("Network: a Wi-Fi network is remembered on the stick");
            }
            catch (Exception ex) { ShellLogger.Warning($"Network: could not remember the network on the stick: {ex.Message}"); }
        }

        /// <summary>At start: gives Windows the networks remembered on the stick; they join by themselves when in range.</summary>
        private void RestoreRemembered(Guid iface)
        {
            _restored = true;
            string folder = StickFolder();
            if (folder == null || !Directory.Exists(folder)) return;
            int n = 0;
            foreach (string f in Directory.GetFiles(folder, "wifi-*.xml"))
            {
                try
                {
                    string xml = File.ReadAllText(f);
                    lock (_lock)
                    {
                        if (_handle == IntPtr.Zero) return;
                        if (WlanNative.WlanSetProfile(_handle, ref iface, 0, xml, null, true, IntPtr.Zero, out uint _) == 0) n++;
                    }
                }
                catch (Exception ex) { ShellLogger.Warning($"Network: a remembered network could not be read: {ex.Message}"); }
            }
            ShellLogger.Info($"Network: {n} remembered Wi-Fi network(s) given to Windows");
        }

        #endregion

        public void Dispose()
        {
            NetworkChange.NetworkAddressChanged -= OnAddressChanged;
            NetworkChange.NetworkAvailabilityChanged -= OnAvailabilityChanged;
            IntPtr handle;
            lock (_lock)
            {
                handle = _handle;
                _handle = IntPtr.Zero;
                _disposed = true;
            }
            // Close outside _lock: WlanCloseHandle blocks until active WLAN notifications return,
            // and subscribers to Changed may re-enter NetworkService and acquire _lock.
            if (handle != IntPtr.Zero)
            {
                try { WlanNative.WlanCloseHandle(handle, IntPtr.Zero); } catch { }
            }
        }
    }

    internal static class IpNative
    {
        public const uint ERROR_INSUFFICIENT_BUFFER = 122;
        public const int MapSize = 4 + 128 * 2;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct IP_ADAPTER_INDEX_MAP
        {
            public int Index;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Name;
        }

        [DllImport("iphlpapi.dll")]
        public static extern uint GetInterfaceInfo(IntPtr ifTable, ref int outBufLen);

        [DllImport("iphlpapi.dll")]
        public static extern uint IpReleaseAddress(ref IP_ADAPTER_INDEX_MAP adapterInfo);

        [DllImport("iphlpapi.dll")]
        public static extern uint IpRenewAddress(ref IP_ADAPTER_INDEX_MAP adapterInfo);

        [DllImport("dnsapi.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool DnsFlushResolverCache();

        // MIB_IF_TABLE2 / MIB_IF_ROW2 (netioapi.h), 64-bit: NumEntries (4) + padding, then rows of 1352 bytes. In a row:
        // InterfaceLuid (8), InterfaceIndex (4), InterfaceGuid at 12, Alias and Description (2 x 257 WCHAR) from 28,
        // physical address fields and Mtu, Type, TunnelType, MediaType, PhysicalMediumType, AccessType, DirectionType,
        // then the InterfaceAndOperStatusFlags byte at 1152 (bit 0 HardwareInterface, 1 FilterInterface,
        // 2 ConnectorPresent). Checked against Get-NetAdapter on 8 Dec 2026.
        public const int IfTableRowsOffset = 8;
        public const int IfRowSize = 1352;
        public const int IfRowGuidOffset = 12;
        public const int IfRowFlagsOffset = 1152;

        [DllImport("iphlpapi.dll")]
        public static extern uint GetIfTable2(out IntPtr table);

        [DllImport("iphlpapi.dll")]
        public static extern void FreeMibTable(IntPtr memory);
    }

    internal static class GeoNative
    {
        public const int GEOCLASS_NATION = 16;
        public const int GEO_ISO2 = 4;
        public const int GEOID_NOT_AVAILABLE = -1;

        [DllImport("kernel32.dll")]
        public static extern int GetUserGeoID(int geoClass);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetGeoInfoW(int location, int geoType, StringBuilder data, int dataChars, ushort language);
    }

    internal static class WlanNative
    {
        public const uint ERROR_ACCESS_DENIED = 5;
        public const uint ERROR_SERVICE_NOT_ACTIVE = 1062;
        public const uint WLAN_NOTIFICATION_SOURCE_ACM = 0x08;
        public const uint WLAN_NOTIFICATION_SOURCE_MSM = 0x10;
        public const int wlan_intf_opcode_radio_state = 4;
        public const int wlan_intf_opcode_current_connection = 7;

        public delegate void WlanNotificationCallback(IntPtr data, IntPtr context);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct WLAN_CONNECTION_PARAMETERS
        {
            public int wlanConnectionMode;
            [MarshalAs(UnmanagedType.LPWStr)] public string strProfile;
            public IntPtr pDot11Ssid;
            public IntPtr pDesiredBssidList;
            public int dot11BssType;
            public uint dwFlags;
        }

        [DllImport("wlanapi.dll")]
        public static extern uint WlanOpenHandle(uint clientVersion, IntPtr reserved, out uint negotiatedVersion, out IntPtr clientHandle);

        [DllImport("wlanapi.dll")]
        public static extern uint WlanCloseHandle(IntPtr clientHandle, IntPtr reserved);

        [DllImport("wlanapi.dll")]
        public static extern void WlanFreeMemory(IntPtr memory);

        [DllImport("wlanapi.dll")]
        public static extern uint WlanEnumInterfaces(IntPtr clientHandle, IntPtr reserved, out IntPtr interfaceList);

        [DllImport("wlanapi.dll")]
        public static extern uint WlanQueryInterface(IntPtr clientHandle, ref Guid interfaceGuid, int opCode, IntPtr reserved,
            out uint dataSize, out IntPtr data, out uint opcodeValueType);

        [DllImport("wlanapi.dll")]
        public static extern uint WlanSetInterface(IntPtr clientHandle, ref Guid interfaceGuid, int opCode, uint dataSize, IntPtr data, IntPtr reserved);

        [DllImport("wlanapi.dll")]
        public static extern uint WlanGetAvailableNetworkList(IntPtr clientHandle, ref Guid interfaceGuid, uint flags, IntPtr reserved,
            out IntPtr availableNetworkList);

        [DllImport("wlanapi.dll")]
        public static extern uint WlanGetNetworkBssList(IntPtr clientHandle, ref Guid interfaceGuid, IntPtr dot11Ssid, int dot11BssType,
            [MarshalAs(UnmanagedType.Bool)] bool securityEnabled, IntPtr reserved, out IntPtr wlanBssList);

        [DllImport("wlanapi.dll")]
        public static extern uint WlanScan(IntPtr clientHandle, ref Guid interfaceGuid, IntPtr dot11Ssid, IntPtr ieData, IntPtr reserved);

        [DllImport("wlanapi.dll", CharSet = CharSet.Unicode)]
        public static extern uint WlanSetProfile(IntPtr clientHandle, ref Guid interfaceGuid, uint flags,
            [MarshalAs(UnmanagedType.LPWStr)] string profileXml, [MarshalAs(UnmanagedType.LPWStr)] string allUserProfileSecurity,
            bool overwrite, IntPtr reserved, out uint reasonCode);

        [DllImport("wlanapi.dll", CharSet = CharSet.Unicode)]
        public static extern uint WlanDeleteProfile(IntPtr clientHandle, ref Guid interfaceGuid,
            [MarshalAs(UnmanagedType.LPWStr)] string profileName, IntPtr reserved);

        [DllImport("wlanapi.dll")]
        public static extern uint WlanConnect(IntPtr clientHandle, ref Guid interfaceGuid, ref WLAN_CONNECTION_PARAMETERS parameters, IntPtr reserved);

        [DllImport("wlanapi.dll")]
        public static extern uint WlanDisconnect(IntPtr clientHandle, ref Guid interfaceGuid, IntPtr reserved);

        [DllImport("wlanapi.dll", CharSet = CharSet.Unicode)]
        public static extern uint WlanReasonCodeToString(uint reasonCode, uint bufferSize, StringBuilder stringBuffer, IntPtr reserved);

        [DllImport("wlanapi.dll")]
        public static extern uint WlanRegisterNotification(IntPtr clientHandle, uint notifSource, bool ignoreDuplicate,
            WlanNotificationCallback callback, IntPtr context, IntPtr reserved, out uint prevNotifSource);
    }
}
