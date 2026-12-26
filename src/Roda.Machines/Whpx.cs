// Roda addition (10 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
// Windows Hypervisor Platform: what QEMU's WHPX accelerator runs on. When it is off, QEMU machines still run on
// QEMU's own emulator, far slower; the menu says so and offers to switch it on (as 1935A does for Hyper-V).
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace Roda.Machines
{
    public static class Whpx
    {
        /// <summary>True when Windows Hypervisor Platform is on and the hypervisor runs.</summary>
        public static bool IsAvailable()
        {
            try
            {
                if (!File.Exists(Path.Combine(Environment.SystemDirectory, "WinHvPlatform.dll"))) return false;
                int present = 0;
                int hr = WHvGetCapability(0 /* WHvCapabilityCodeHypervisorPresent */, ref present, sizeof(int), out _);
                return hr == 0 && present != 0;
            }
            catch
            {
                return false;   // DllNotFound or EntryPointNotFound: the feature is off
            }
        }

        /// <summary>Switches Windows Hypervisor Platform on (Windows asks for administrator rights); a restart of the
        /// PC follows. Returns false when he said no or it failed.</summary>
        public static bool SwitchOn()
        {
            try
            {
                var psi = new ProcessStartInfo(Remote.PowerShellPath,
                    $"-NoProfile -NonInteractive -Command \"{Roda.Common.AdministratorScript.OnlyWindowsCommands}Enable-WindowsOptionalFeature -Online -FeatureName HypervisorPlatform -NoRestart | Out-Null\"")
                {
                    UseShellExecute = true,
                    Verb = "runas",
                    WindowStyle = ProcessWindowStyle.Hidden,
                };
                using var p = Process.Start(psi);
                p.WaitForExit(600000);
                return p.ExitCode == 0;
            }
            catch
            {
                return false;
            }
        }

        [DllImport("WinHvPlatform.dll")]
        private static extern int WHvGetCapability(int capabilityCode, ref int buffer, int bufferSize, out int writtenSize);
    }
}
