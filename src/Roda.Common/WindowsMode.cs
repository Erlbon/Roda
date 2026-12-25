using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using ManagedShell.Common.Logging;
using Microsoft.Win32;

namespace Roda.Common
{
    /// <summary>
    /// Roda addition (6 Dec 2026, 1876A 1877B 1887C): Windows' light/dark mode. Reads and writes the two values under
    /// HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize: SystemUsesLightTheme ("Windows mode": the
    /// taskbar and Start, the one Roda follows, 1876A) and AppsUseLightTheme ("App mode"). The light/dark switch sets
    /// both (1887C) and tells every window, as Windows' own Settings does (WM_SETTINGCHANGE "ImmersiveColorSet").
    /// Also switches Roda's own Windows parts (menus, title bars) between dark and light while it runs (1877B).
    /// </summary>
    /// <summary>
    /// Roda addition (11 Dec 2026, 1629B; the owner: "Add dark mode on/off too"): the light/dark switch (1887C) for the
    /// search fields' "dark mode on" command, filled in by Roda's theme service; null where there is none (RodaPE).
    /// Set(light) turns Windows and Roda light or dark together; IsLight says which it is now.
    /// </summary>
    public static class LightDarkSwitch
    {
        public static Action<bool> Set;
        public static Func<bool> IsLight;
        public static bool Available => Set != null;
    }

    public static class WindowsMode
    {
        private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        private const string SystemValue = "SystemUsesLightTheme";
        private const string AppsValue = "AppsUseLightTheme";

        /// <summary>The message Windows sends when the light/dark mode changes (lParam of WM_SETTINGCHANGE).</summary>
        public const string ChangeMessage = "ImmersiveColorSet";

        /// <summary>
        /// True when Windows mode is light, false when dark, null when Windows has no such setting (Windows PE,
        /// Windows 10 before 1903): then Roda has nothing to follow.
        /// </summary>
        public static bool? SystemIsLight() => ReadFlag(SystemValue);

        /// <summary>App mode (AppsUseLightTheme), null when missing.</summary>
        public static bool? AppsAreLight() => ReadFlag(AppsValue);

        private static bool? ReadFlag(string name)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(PersonalizeKey))
                {
                    object value = key?.GetValue(name);
                    if (value is int i) return i != 0;
                    return null;
                }
            }
            catch (Exception e)
            {
                ShellLogger.Warning($"WindowsMode: could not read {name}: {e.Message}");
                return null;
            }
        }

        /// <summary>
        /// 1887C: sets Windows mode and App mode together and tells every window (in the background: a hung window
        /// must not hold Roda up). Returns false when the values could not be written.
        /// </summary>
        public static bool Set(bool light)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(PersonalizeKey))
                {
                    key.SetValue(SystemValue, light ? 1 : 0, RegistryValueKind.DWord);
                    key.SetValue(AppsValue, light ? 1 : 0, RegistryValueKind.DWord);
                }
            }
            catch (Exception e)
            {
                ShellLogger.Error($"WindowsMode: could not set light = {light}: {e.Message}");
                return false;
            }

            ShellLogger.Info($"WindowsMode: Windows mode and App mode set to {(light ? "light" : "dark")}");
            Task.Run(() =>
            {
                try
                {
                    SendMessageTimeout(HWND_BROADCAST, WM_SETTINGCHANGE, IntPtr.Zero, ChangeMessage,
                        SMTO_ABORTIFHUNG, 2000, out _);
                }
                catch (Exception e)
                {
                    ShellLogger.Warning($"WindowsMode: telling the windows failed: {e.Message}");
                }
            });
            return true;
        }

        // --- Roda's own Windows parts (1877B) ------------------------------------------------------------------------

        /// <summary>
        /// True when Windows lets a running program switch its menus between dark and light both ways: the "preferred
        /// app mode" of Windows 10 1903 (build 18362) and later. Before that only dark could be set, once.
        /// </summary>
        public static bool CanSwitchLive => Environment.OSVersion.Version.Build >= 18362;

        /// <summary>
        /// Sets the dark or light look of Roda's menus and Windows' other parts in this process and makes Windows draw
        /// the next menu in it. Returns false where Windows cannot switch back to light while Roda runs.
        /// </summary>
        public static bool SetAppParts(bool dark)
        {
            int build = Environment.OSVersion.Version.Build;
            if (build < 17763) return !dark;   // no dark mode for programs before Windows 10 1809: light is all there is
            try
            {
                if (build < 18362)
                {
                    // 1809: ordinal 135 is AllowDarkModeForApp(BOOL); dark can be set, light only after a restart
                    if (!dark) return false;
                    AllowDarkModeForApp(true);
                }
                else
                {
                    SetPreferredAppMode(dark ? PreferredAppModeForceDark : PreferredAppModeForceLight);
                }
                FlushMenuThemes();
                return true;
            }
            catch (Exception e)
            {
                ShellLogger.Warning($"WindowsMode: could not set the app parts to {(dark ? "dark" : "light")}: {e.Message}");
                return false;
            }
        }

        /// <summary>Makes Windows draw the next menu in this process in the mode just set.</summary>
        public static void FlushMenus()
        {
            if (Environment.OSVersion.Version.Build < 17763) return;
            try { FlushMenuThemes(); }
            catch (Exception e) { ShellLogger.Debug($"WindowsMode: menus not refreshed: {e.Message}"); }
        }

        /// <summary>The title bar of one window in dark or light (DWMWA_USE_IMMERSIVE_DARK_MODE).</summary>
        public static void SetTitleBar(IntPtr hwnd, bool dark)
        {
            if (hwnd == IntPtr.Zero || Environment.OSVersion.Version.Build < 17763) return;
            try
            {
                int on = dark ? 1 : 0;
                int attribute = Environment.OSVersion.Version.Build >= 18985 ? 20 : 19;
                DwmSetWindowAttribute(hwnd, attribute, ref on, sizeof(int));
            }
            catch (Exception e)
            {
                ShellLogger.Debug($"WindowsMode: title bar not set: {e.Message}");
            }
        }

        private const int PreferredAppModeForceDark = 2;
        private const int PreferredAppModeForceLight = 3;
        private static readonly IntPtr HWND_BROADCAST = new IntPtr(0xffff);
        private const uint WM_SETTINGCHANGE = 0x001A;
        private const uint SMTO_ABORTIFHUNG = 0x0002;

        [DllImport("uxtheme.dll", EntryPoint = "#135", SetLastError = true)]
        private static extern int SetPreferredAppMode(int mode);

        [DllImport("uxtheme.dll", EntryPoint = "#135", SetLastError = true)]
        private static extern bool AllowDarkModeForApp(bool allow);

        [DllImport("uxtheme.dll", EntryPoint = "#136", SetLastError = true)]
        private static extern void FlushMenuThemes();

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint msg, IntPtr wParam, string lParam,
            uint flags, uint timeout, out IntPtr result);
    }
}
