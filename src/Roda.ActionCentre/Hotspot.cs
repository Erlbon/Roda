// Roda addition (27 Dec 2026, 4380A; GAP-6.6). Licensed under the Apache License 2.0.
// Windows' own mobile hotspot (Windows.Networking.NetworkOperators), the one its Settings page works, read and switched
// for the network menu. No administrator rights are needed.

using System;
using System.Linq;
using System.Threading.Tasks;
using ManagedShell.Common.Logging;
using Roda.Common;
#if !RODAPE
using Windows.Networking.Connectivity;
using Windows.Networking.NetworkOperators;
#endif

namespace Roda.ActionCentre
{
    /// <summary>The hotspot as Windows reports it. Problem: why it cannot be turned on now, or null.</summary>
    public sealed record HotspotState(bool On, string Name, string Password, uint Connected, uint Most, string Problem);

    [System.Runtime.Versioning.SupportedOSPlatform("windows10.0.14393.0")]
    public static class Hotspot
    {
        private const string NoInternet = "There is no internet connection to share.";

#if RODAPE
        public static HotspotState Read() => null;

        public static Task<string> SetAsync(bool on) => Task.FromResult(NoInternet);
#else
        /// <summary>Null when this PC cannot be a hotspot: no Wi-Fi that can do it, or no such part in this Windows (LiberNT).</summary>
        public static HotspotState Read()
        {
            try
            {
                ConnectionProfile internet = NetworkInformation.GetInternetConnectionProfile();
                // without internet any profile will do: a hotspot that is still on can then be seen and turned off
                ConnectionProfile profile = internet ?? NetworkInformation.GetConnectionProfiles().FirstOrDefault();
                if (profile == null) return new HotspotState(false, null, null, 0, 0, NoInternet);

                string problem = internet == null ? NoInternet : null;
                switch (NetworkOperatorTetheringManager.GetTetheringCapabilityFromConnectionProfile(profile))
                {
                    case TetheringCapability.Enabled:
                        break;
                    case TetheringCapability.DisabledByHardwareLimitation:
                    case TetheringCapability.DisabledBySku:
                    case TetheringCapability.DisabledBySystemCapability:
                        return null;
                    case TetheringCapability.DisabledByGroupPolicy:
                        return new HotspotState(false, null, null, 0, 0, "This PC's administrator has turned the hotspot off.");
                    default:
                        return new HotspotState(false, null, null, 0, 0, "Windows does not let this connection be shared.");
                }

                NetworkOperatorTetheringManager manager = NetworkOperatorTetheringManager.CreateFromConnectionProfile(profile);
                NetworkOperatorTetheringAccessPointConfiguration point = manager.GetCurrentAccessPointConfiguration();
                return new HotspotState(manager.TetheringOperationalState == TetheringOperationalState.On,
                    point.Ssid, point.Passphrase, manager.ClientCount, manager.MaxClientCount, problem);
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"Hotspot: could not read it: {ex.Message}");
                return null;
            }
        }

        /// <summary>Turns the hotspot on or off; null when Windows did it, else why not.</summary>
        public static async Task<string> SetAsync(bool on)
        {
            try
            {
                ConnectionProfile internet = NetworkInformation.GetInternetConnectionProfile();
                ConnectionProfile profile = internet ?? (on ? null : NetworkInformation.GetConnectionProfiles().FirstOrDefault());
                if (profile == null) return NoInternet;

                NetworkOperatorTetheringManager manager = NetworkOperatorTetheringManager.CreateFromConnectionProfile(profile);
                NetworkOperatorTetheringOperationResult result = on ? await manager.StartTetheringAsync() : await manager.StopTetheringAsync();
                // a PC on a cable can have its Wi-Fi off: the hotspot needs it, so turn it on and ask again
                if (on && result.Status == TetheringOperationStatus.WiFiDeviceOff && await Radios.SetAsync(PcRadio.WiFi, true))
                    result = await manager.StartTetheringAsync();
                if (result.Status == TetheringOperationStatus.Success) return null;

                ShellLogger.Warning($"Hotspot: Windows said {result.Status} {result.AdditionalErrorMessage}");
                switch (result.Status)
                {
                    case TetheringOperationStatus.WiFiDeviceOff: return "Wi-Fi is off, and Windows would not turn it on.";
                    case TetheringOperationStatus.NetworkLimitedConnectivity: return NoInternet;
                    case TetheringOperationStatus.OperationInProgress: return "Windows is still switching the hotspot. Try again in a moment.";
                    default: return $"Windows would not switch the hotspot: {result.Status}";
                }
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"Hotspot: could not switch it: {ex.Message}");
                return $"Windows would not switch the hotspot: {ex.Message}";
            }
        }
#endif
    }
}
