// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// What the menu-bar network item (NetworkMenu) reads and does: wired links through .NET's NetworkInterface, Wi-Fi
// through Windows' own Native Wifi API (wlanapi.dll, the library netsh uses; in RodaPE it comes with Ianitor's Wi-Fi
// stack). Nothing here polls: the Wi-Fi service and .NET report changes, and Changed is raised for them.

using ManagedShell.Common.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace CairoDesktop.MenuBarExtensions
{
    public enum WifiAvailability { Ok, NoLibrary, NoService, NoAdapter, Error }

    /// <summary>One wired link that is up, with an IPv4 address and a gateway.</summary>
    public sealed class WiredLink
    {
        public string Label { get; set; }
        public string Description { get; set; }
        public string Address { get; set; }
        public string Gateway { get; set; }
        public string Line => Label + ": " + Address + "  (" + Description + ")";
    }

    /// <summary>One Wi-Fi network in the list.</summary>
    public sealed class WifiNetwork
    {
        public string Ssid { get; set; }
        public byte[] SsidBytes { get; set; }
        public int Signal { get; set; }
        public WifiKind Kind { get; set; }
        public bool Connected { get; set; }
        public bool HasProfile { get; set; }
        public string ProfileName { get; set; }

        public bool CanJoin => NetworkLogic.CanJoin(Kind);
        public string Name => (Connected ? "✓ " : "") + (string.IsNullOrEmpty(Ssid) ? "(hidden network)" : Ssid);
        public string Details => NetworkLogic.KindText(Kind) + "  " + Signal + "%";
        public string Note => CanJoin ? (HasProfile && !Connected ? "saved" : "") : NetworkLogic.CannotJoinReason(Kind);
        public bool HasNote => !string.IsNullOrEmpty(Note);
        public double RowOpacity => CanJoin ? 1.0 : 0.6;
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
        public int Signal { get; set; }
        public string Address { get; set; }
        public string Gateway { get; set; }
    }

    public sealed class NetworkService : IDisposable
    {
        private IntPtr _handle = IntPtr.Zero;
        private WlanNative.WlanNotificationCallback _callback; // kept in a field so the GC does not take it
        private readonly object _lock = new object();
        private static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };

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

        #region Wired

        /// <summary>Wired links that are up with an IPv4 address and a gateway (a USB-tethered phone counts).</summary>
        public static List<WiredLink> GetWiredLinks()
        {
            List<WiredLink> links = new List<WiredLink>();
            NetworkInterface[] all;
            try { all = NetworkInterface.GetAllNetworkInterfaces(); }
            catch (Exception ex) { ShellLogger.Warning($"Network: could not list adapters: {ex.Message}"); return links; }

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
                    GetIPv4(ni, out string address, out string gateway);
                    if (address == null || gateway == null) continue; // no route out (e.g. a virtual switch, a VPN)
                    links.Add(new WiredLink
                    {
                        Label = NetworkLogic.WiredLabel(ni.Description),
                        Description = ni.Description,
                        Address = address,
                        Gateway = gateway
                    });
                }
                catch (Exception ex) { ShellLogger.Debug($"Network: skipped adapter {ni.Name}: {ex.Message}"); }
            }
            return links;
        }

        private static void GetIPv4(NetworkInterface ni, out string address, out string gateway)
        {
            address = null;
            gateway = null;
            IPInterfaceProperties p = ni.GetIPProperties();
            foreach (UnicastIPAddressInformation u in p.UnicastAddresses)
            {
                if (u.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                string a = u.Address.ToString();
                if (a.StartsWith("169.254.", StringComparison.Ordinal)) continue; // no DHCP answer
                address = a;
                break;
            }
            foreach (GatewayIPAddressInformation g in p.GatewayAddresses)
            {
                if (g.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                if (g.Address.Equals(IPAddress.Any)) continue;
                gateway = g.Address.ToString();
                break;
            }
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

        private void OnWlanNotification(IntPtr data, IntPtr context)
        {
            // Any ACM/MSM event (connected, disconnected, scan done, signal changed, adapter added or removed):
            // the item reads the state again. Never let an exception out of a native callback.
            try { RaiseChanged(); }
            catch { }
        }

        /// <summary>The Wi-Fi state of the first adapter: connected or not, network, signal, address.</summary>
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
                    if (err != 0) { s.Availability = WifiAvailability.Error; s.Message = "Could not list Wi-Fi adapters (error " + err + ")."; return s; }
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
                }
                catch (Exception ex)
                {
                    s.Availability = WifiAvailability.Error;
                    s.Message = "Could not read the Wi-Fi state: " + ex.Message;
                }
                finally
                {
                    if (list != IntPtr.Zero) WlanNative.WlanFreeMemory(list);
                }
            }
            if (s.Connected) FillAddress(s);
            return s;
        }

        private void ReadConnection(WifiState s)
        {
            Guid g = s.InterfaceGuid;
            uint err = WlanNative.WlanQueryInterface(_handle, ref g, WlanNative.wlan_intf_opcode_current_connection, IntPtr.Zero,
                out uint _, out IntPtr data, out uint _);
            if (err != 0 || data == IntPtr.Zero) return;
            try
            {
                // WLAN_CONNECTION_ATTRIBUTES: state (4), mode (4), profile WCHAR[256] (512), then
                // WLAN_ASSOCIATION_ATTRIBUTES at 520: DOT11_SSID (36), bss type (4), BSSID (6 + 2), phy type (4),
                // phy index (4), signal quality (4) -> signal at 520 + 56
                if (Marshal.ReadInt32(data, 0) != 1) return;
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

        private static void FillAddress(WifiState s)
        {
            try
            {
                string id = s.InterfaceGuid.ToString("B");
                NetworkInterface ni = NetworkInterface.GetAllNetworkInterfaces()
                    .FirstOrDefault(n => string.Equals(n.Id, id, StringComparison.OrdinalIgnoreCase));
                if (ni == null) return;
                GetIPv4(ni, out string a, out string g);
                s.Address = a;
                s.Gateway = g;
            }
            catch (Exception ex) { ShellLogger.Debug($"Network: no Wi-Fi address: {ex.Message}"); }
        }

        /// <summary>The networks in range, one row per name (the best signal kept), best signal first.</summary>
        public List<WifiNetwork> GetNetworks(Guid iface)
        {
            List<WifiNetwork> result = new List<WifiNetwork>();
            if (!EnsureOpen()) return result;
            lock (_lock)
            {
                if (_handle == IntPtr.Zero) return result;
                IntPtr list = IntPtr.Zero;
                try
                {
                    uint err = WlanNative.WlanGetAvailableNetworkList(_handle, ref iface, 0, IntPtr.Zero, out list);
                    if (err != 0) { ShellLogger.Warning($"Network: no network list (error {err})"); return result; }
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

                        WifiNetwork w = new WifiNetwork
                        {
                            Ssid = NetworkLogic.SsidText(ssid),
                            SsidBytes = ssid,
                            Signal = signal,
                            Kind = NetworkLogic.Classify(auth, cipher, security),
                            Connected = (flags & 1) != 0,
                            HasProfile = (flags & 2) != 0,
                            ProfileName = profile
                        };
                        string key = Convert.ToBase64String(ssid) + "|" + w.Kind;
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
        /// without a key a saved profile is used. Waits up to 20 seconds for the link.
        /// </summary>
        public async Task<Result> ConnectAsync(Guid iface, WifiNetwork net, string key)
        {
            if (!net.CanJoin) return new Result { Ok = false, Message = NetworkLogic.CannotJoinReason(net.Kind) };
            if (net.Kind == WifiKind.Personal && key == null && !net.HasProfile)
                return new Result { Ok = false, AskKey = true, Message = "Type the key for " + net.Ssid + "." };
            if (net.Kind == WifiKind.Personal && key != null && !NetworkLogic.IsValidPersonalKey(key))
                return new Result { Ok = false, AskKey = true, Message = "A WPA2 key is 8 to 63 characters long." };
            if (!EnsureOpen()) return new Result { Ok = false, Message = _openMessage };

            return await Task.Run(() =>
            {
                string profile = net.HasProfile && key == null && net.Kind == WifiKind.Personal ? net.ProfileName : net.Ssid;
                lock (_lock)
                {
                    if (_handle == IntPtr.Zero) return new Result { Ok = false, Message = "Wi-Fi was closed." };
                    if (!(net.HasProfile && key == null && net.Kind == WifiKind.Personal))
                    {
                        string xml = NetworkLogic.BuildProfileXml(net.Ssid, net.SsidBytes, net.Kind, key);
                        uint perr = WlanNative.WlanSetProfile(_handle, ref iface, 0, xml, null, true, IntPtr.Zero, out uint reason);
                        if (perr != 0)
                            return new Result { Ok = false, Message = "Windows did not take the Wi-Fi profile (error " + perr + ", reason " + reason + ")." };
                    }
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
                    if (cerr != 0) return new Result { Ok = false, Message = "The connect request failed (error " + cerr + ")." };
                }
                ShellLogger.Info("Network: connecting to a Wi-Fi network");

                DateTime until = DateTime.UtcNow.AddSeconds(20);
                while (DateTime.UtcNow < until)
                {
                    Thread.Sleep(500);
                    WifiState s = GetWifiState();
                    if (s.Connected && s.Ssid == net.Ssid) return new Result { Ok = true, Message = "Connected to " + net.Ssid + "." };
                    if (!s.Busy && !s.Connected && DateTime.UtcNow > until.AddSeconds(-15)) break; // gave up early
                }
                bool personal = net.Kind == WifiKind.Personal;
                return new Result
                {
                    Ok = false,
                    AskKey = personal,
                    Message = "Could not connect to " + net.Ssid + (personal ? ". Is the key right? Type it again." : ". The network did not answer.")
                };
            });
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

        #endregion

        /// <summary>1181C: fetches Microsoft's connection-test file; true when the real answer comes back.</summary>
        public static async Task<bool?> CheckInternetAsync()
        {
            try
            {
                string body = await Http.GetStringAsync(NetworkLogic.ConnectTestUrl).ConfigureAwait(false);
                return NetworkLogic.IsConnectTestAnswer(body);
            }
            catch (Exception ex)
            {
                ShellLogger.Debug($"Network: internet check failed: {ex.Message}");
                return false;
            }
        }

        public void Dispose()
        {
            NetworkChange.NetworkAddressChanged -= OnAddressChanged;
            NetworkChange.NetworkAvailabilityChanged -= OnAvailabilityChanged;
            lock (_lock)
            {
                if (_handle != IntPtr.Zero)
                {
                    try { WlanNative.WlanCloseHandle(_handle, IntPtr.Zero); } catch { }
                    _handle = IntPtr.Zero;
                }
            }
        }
    }

    internal static class WlanNative
    {
        public const uint ERROR_SERVICE_NOT_ACTIVE = 1062;
        public const uint WLAN_NOTIFICATION_SOURCE_ACM = 0x08;
        public const uint WLAN_NOTIFICATION_SOURCE_MSM = 0x10;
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
        public static extern uint WlanGetAvailableNetworkList(IntPtr clientHandle, ref Guid interfaceGuid, uint flags, IntPtr reserved,
            out IntPtr availableNetworkList);

        [DllImport("wlanapi.dll")]
        public static extern uint WlanScan(IntPtr clientHandle, ref Guid interfaceGuid, IntPtr dot11Ssid, IntPtr ieData, IntPtr reserved);

        [DllImport("wlanapi.dll", CharSet = CharSet.Unicode)]
        public static extern uint WlanSetProfile(IntPtr clientHandle, ref Guid interfaceGuid, uint flags,
            [MarshalAs(UnmanagedType.LPWStr)] string profileXml, [MarshalAs(UnmanagedType.LPWStr)] string allUserProfileSecurity,
            bool overwrite, IntPtr reserved, out uint reasonCode);

        [DllImport("wlanapi.dll")]
        public static extern uint WlanConnect(IntPtr clientHandle, ref Guid interfaceGuid, ref WLAN_CONNECTION_PARAMETERS parameters, IntPtr reserved);

        [DllImport("wlanapi.dll")]
        public static extern uint WlanDisconnect(IntPtr clientHandle, ref Guid interfaceGuid, IntPtr reserved);

        [DllImport("wlanapi.dll")]
        public static extern uint WlanRegisterNotification(IntPtr clientHandle, uint notifSource, bool ignoreDuplicate,
            WlanNotificationCallback callback, IntPtr context, IntPtr reserved, out uint prevNotifSource);
    }
}
