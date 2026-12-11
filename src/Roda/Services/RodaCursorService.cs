#if !RODAPE
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using ManagedShell.Common.Logging;
using Microsoft.Win32;
using Roda.Common;

namespace Roda.Services
{
    /// <summary>
    /// Roda addition (11 Dec 2026): Roda's mouse cursors in every program. Windows' own setting says which files to show
    /// (HKCU\Control Panel\Cursors); what it said before is kept in the settings (CursorsBefore) before anything is
    /// written, and put back when Roda's cursors are turned off or Roda is uninstalled. The rules: CursorSets.
    /// </summary>
    internal static class RodaCursorService
    {
        private const string CursorsKey = @"Control Panel\Cursors";

        public static string Folder => Path.Combine(AppContext.BaseDirectory, "Cursors");

        /// <summary>Makes Windows' cursors as the settings say. Never throws.</summary>
        public static void Apply(Roda.Common.Settings settings, bool dark, bool picked)
        {
            try
            {
                CursorSet set = CursorSets.Find(settings.CursorSet);
                if (set == null && !string.IsNullOrEmpty(settings.CursorSet))
                {
                    ShellLogger.Warning($"Cursors: Roda has no set \"{settings.CursorSet}\"; nothing changed");
                    return;
                }
                if (set == null && string.IsNullOrEmpty(settings.CursorsBefore) && !picked) return;

                List<CursorValue> wanted = set == null ? null : CursorSets.ValuesFor(set, dark, Folder);
                string missing = wanted?.FirstOrDefault(v => v.Kind == "String" && v.Name != CursorSets.SchemeName && !File.Exists(v.Value))?.Value;
                if (missing != null)
                {
                    ShellLogger.Warning($"Cursors: {missing} is not there; nothing changed");
                    return;
                }

                List<CursorValue> now = Read();
                switch (CursorSets.Plan(now, wanted, !string.IsNullOrEmpty(settings.CursorsBefore), picked))
                {
                    case CursorStep.KeepAndUse:
                        settings.CursorsBefore = CursorSets.BeforeText(now);   // saved at once, before anything is written
                        ShellLogger.Info($"Cursors: kept Windows' cursors before Roda's: {settings.CursorsBefore}");
                        Write(wanted);
                        ShellLogger.Info($"Cursors: {set.Key}, {(dark ? "dark" : "light")}");
                        break;
                    case CursorStep.Use:
                        Write(wanted);
                        ShellLogger.Info($"Cursors: {set.Key}, {(dark ? "dark" : "light")}");
                        break;
                    case CursorStep.PutBack:
                        PutBack(settings);
                        break;
                    case CursorStep.LetGo:
                        ShellLogger.Info("Cursors: others were picked in Windows; they stay, Roda's are off");
                        settings.CursorsBefore = null;
                        settings.CursorSet = null;
                        break;
                }
            }
            catch (Exception e)
            {
                ShellLogger.Error($"Cursors: {e.Message}");
            }
        }

        /// <summary>One's own cursors, for Roda's settings: the scheme's name and the arrow's file.</summary>
        public static (string Scheme, string Arrow) Own(Roda.Common.Settings settings)
        {
            string scheme = null, arrow = null;
            try
            {
                List<CursorValue> own = CursorSets.ParseBefore(settings.CursorsBefore) ?? Read();
                scheme = own.FirstOrDefault(v => v.Name == CursorSets.SchemeName)?.Value;
                arrow = Environment.ExpandEnvironmentVariables(own.FirstOrDefault(v => v.Name == "Arrow")?.Value ?? "");
            }
            catch (Exception e)
            {
                ShellLogger.Warning($"Cursors: one's own could not be read: {e.Message}");
            }
            if (string.IsNullOrEmpty(arrow) || !File.Exists(arrow))
                arrow = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Cursors", "aero_arrow.cur");
            return (string.IsNullOrEmpty(scheme) ? "Windows" : scheme, arrow);
        }

        private static void PutBack(Roda.Common.Settings settings)
        {
            List<CursorValue> before = CursorSets.ParseBefore(settings.CursorsBefore);
            if (before == null)
            {
                // a damaged settings.json: Windows' own cursors rather than Roda's for ever
                ShellLogger.Warning($"Cursors: the kept cursors cannot be read, Windows' own come instead: {settings.CursorsBefore}");
                before = CursorSets.Names.Select(n => new CursorValue
                {
                    Name = n, Kind = n == CursorSets.SchemeSource ? "DWord" : "String", Value = n == CursorSets.SchemeSource ? "0" : ""
                }).ToList();
            }
            Write(before);
            settings.CursorsBefore = null;   // only after they are back
            ShellLogger.Info("Cursors: Roda's are off, the ones before are back");
        }

        private static List<CursorValue> Read()
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(CursorsKey))
            {
                return CursorSets.Names.Select(name =>
                {
                    object value = key?.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                    return new CursorValue { Name = name, Kind = value == null ? "" : key.GetValueKind(name).ToString(), Value = value?.ToString() };
                }).ToList();
            }
        }

        private static void Write(IEnumerable<CursorValue> values)
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(CursorsKey))
            {
                foreach (CursorValue v in values)
                {
                    switch (v.Kind)
                    {
                        case "": key.DeleteValue(v.Name, false); break;
                        case "DWord": key.SetValue(v.Name, int.Parse(v.Value), RegistryValueKind.DWord); break;
                        case "ExpandString": key.SetValue(v.Name, v.Value, RegistryValueKind.ExpandString); break;
                        default: key.SetValue(v.Name, v.Value, RegistryValueKind.String); break;
                    }
                }
            }
            if (!SystemParametersInfo(SPI_SETCURSORS, 0, IntPtr.Zero, 0))
                ShellLogger.Warning($"Cursors: Windows did not load them now (error {Marshal.GetLastWin32Error()}); they come at the next sign-in");
        }

        /// <summary>"/cursors-back", run by the uninstaller: one's own cursors come back, if Roda's are in use.</summary>
        public static bool TryRunFromCommandLine(string[] args)
        {
            if (!args.Any(a => string.Equals(a, "/cursors-back", StringComparison.OrdinalIgnoreCase))) return false;
            var settings = Roda.Common.Settings.Instance;
            settings.CursorSet = null;
            Apply(settings, dark: true, picked: true);
            return true;
        }

        private const uint SPI_SETCURSORS = 0x57;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SystemParametersInfo(uint action, uint param, IntPtr value, uint flags);
    }
}
#endif
