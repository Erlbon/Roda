// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// Card 490 (2 Dec 2026): make Roda your logon shell, or go back to Explorer, without uninstalling. Desktop build only.
// Both only change the current user's Winlogon "Shell" value (HKCU); Windows' own setting for every user (HKLM,
// explorer.exe) is never touched, so "go back" simply removes the user's value. The change counts from the next
// sign-in, so both offer to sign out at once.
//
// Used by: Roda's settings (General tab) and the command line; the installer's Start-menu item calls /explorershell:
//   Roda.exe /makeshell=true      Roda.exe /explorershell=true

#if !RODAPE
using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using Microsoft.Win32;

namespace Roda
{
    internal static class ShellSwitch
    {
        private const string WinlogonKey = @"Software\Microsoft\Windows NT\CurrentVersion\Winlogon";

        [DllImport("user32.dll")] private static extern bool ExitWindowsEx(uint flags, uint reason);
        private const uint EWX_LOGOFF = 0;
        private const uint SHTDN_REASON_FLAG_PLANNED = 0x80000000;

        private static string ExePath => Environment.ProcessPath;

        /// <summary>True when the current user's logon shell is this Roda.exe (or any Roda.exe).</summary>
        internal static bool IsRodaTheShell()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(WinlogonKey, false);
                string value = key?.GetValue("Shell") as string;
                if (string.IsNullOrWhiteSpace(value)) return false;
                string file = Path.GetFileName(value.Trim().Trim('"'));
                return string.Equals(file, "Roda.exe", StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        /// <summary>2777A: a Shell value naming a Roda.exe that is no longer this one (the Roda folder moved) names this
        /// one. True when it changed.</summary>
        internal static bool FollowRoda()
        {
            using var key = Registry.CurrentUser.OpenSubKey(WinlogonKey, true);
            string value = (key?.GetValue("Shell") as string)?.Trim().Trim('"');
            if (string.IsNullOrEmpty(value) || !string.Equals(Path.GetFileName(value), "Roda.exe", StringComparison.OrdinalIgnoreCase)
                || string.Equals(value, ExePath, StringComparison.OrdinalIgnoreCase)) return false;
            key.SetValue("Shell", "\"" + ExePath + "\"", RegistryValueKind.String);
            return true;
        }

        /// <summary>Roda becomes this user's logon shell (from the next sign-in). The "run at startup" value goes, since
        /// a shell starts by itself.</summary>
        internal static bool MakeRodaTheShell()
        {
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(WinlogonKey))
                    key.SetValue("Shell", "\"" + ExePath + "\"", RegistryValueKind.String);
                SignInStart.Set(false);   // the sign-in task and the Run values
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Roda could not be made your shell:\r\n" + ex.Message, "Roda", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }
        }

        /// <summary>Explorer is this user's logon shell again (from the next sign-in): the user's own Shell value is
        /// removed, so Windows' setting for every user (explorer.exe) applies.</summary>
        internal static bool MakeExplorerTheShell()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(WinlogonKey, true);
                key?.DeleteValue("Shell", false);
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Explorer could not be made your shell again:\r\n" + ex.Message, "Roda", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }
        }

        /// <summary>Asks whether to sign out now (the change counts from the next sign-in), and signs out on Yes.</summary>
        internal static void OfferSignOut(string done)
        {
            if (MessageBox.Show(done + "\r\n\r\nThis counts from your next sign-in. Sign out now?", "Roda",
                    MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
            {
                ExitWindowsEx(EWX_LOGOFF, SHTDN_REASON_FLAG_PLANNED);
            }
        }

        /// <summary>The command line (the installer's Start-menu items). True when one of the two switches was given
        /// (Main then ends without starting Roda).</summary>
        internal static bool TryRunFromCommandLine(string[] args)
        {
            if (Has(args, "makeshell"))
            {
                if (MakeRodaTheShell()) OfferSignOut("Roda is now your shell (in place of Explorer).");
                return true;
            }
            if (Has(args, "explorershell"))
            {
                if (MakeExplorerTheShell()) OfferSignOut("Explorer is your shell again.");
                return true;
            }
            return false;
        }

        private static bool Has(string[] args, string name) =>
            args.Any(a => a.TrimStart('/', '-').StartsWith(name + "=true", StringComparison.OrdinalIgnoreCase));
    }
}
#endif
