// Roda addition (11 Dec 2026, 1629B; Erlend: "Add Wi-Fi and Bluetooth on/off too"). Licensed under the Apache License
// 2.0, like the rest of this tree. Wi-Fi and Bluetooth on and off for the search fields, through Windows' own radio
// switches (Windows.Devices.Radios), the ones Windows' quick settings use. No administrator rights are needed. A
// hardware switch or airplane mode can still hold a radio off; then Windows says no and the caller opens Windows' page.

using System;
using System.Threading.Tasks;
using ManagedShell.Common.Logging;
using Roda.Common;
#if !RODAPE
using Windows.Devices.Radios;
#endif

namespace Roda.ActionCentre
{
    // Windows 10 and later only, as Roda is (net10.0-windows says Windows 7, hence the attribute).
    [System.Runtime.Versioning.SupportedOSPlatform("windows10.0.10240.0")]
    public static class Radios
    {
        /// <summary>Turns every radio of that kind on or off; false when there is none or Windows would not.</summary>
        public static async Task<bool> SetAsync(PcRadio which, bool on)
        {
#if RODAPE
            await Task.CompletedTask;
            return false;
#else
            try
            {
                if (await Radio.RequestAccessAsync() != RadioAccessStatus.Allowed)
                {
                    ShellLogger.Warning($"Radios: Windows does not let Roda switch {which}");
                    return false;
                }
                RadioKind kind = which == PcRadio.WiFi ? RadioKind.WiFi : RadioKind.Bluetooth;
                bool any = false, all = true;
                foreach (Radio radio in await Radio.GetRadiosAsync())
                {
                    if (radio.Kind != kind) continue;
                    any = true;
                    RadioAccessStatus result = await radio.SetStateAsync(on ? RadioState.On : RadioState.Off);
                    if (result != RadioAccessStatus.Allowed)
                    {
                        all = false;
                        ShellLogger.Warning($"Radios: {radio.Name} said {result}");
                    }
                }
                if (!any) ShellLogger.Warning($"Radios: this PC has no {which}");
                return any && all;
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"Radios: could not switch {which}: {ex.Message}");
                return false;
            }
#endif
        }
    }
}
