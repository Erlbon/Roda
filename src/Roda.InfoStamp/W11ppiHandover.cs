using System;
using System.Globalization;
using System.IO;
using System.Text.Json;

namespace Roda.InfoStamp
{
    /// <summary>What Roda knows about W11PPI's panel on this PC (2025D).</summary>
    public enum PanelState
    {
        /// <summary>No W11PPI panel here (no task).</summary>
        None,
        /// <summary>The panel's task runs, and its Show-Info.ps1 reads Roda's file: it steps aside by itself (2025C).</summary>
        StepsAside,
        /// <summary>The panel's task runs with an older Show-Info.ps1 that does not know Roda: Roda offers to switch it off (2025A).</summary>
        RunsOld,
        /// <summary>The task is switched off (by Roda or by hand).</summary>
        Off
    }

    /// <summary>
    /// 2025D: how W11PPI's info panel steps aside where Roda draws its stamp, and how it comes back.
    /// C, the normal way: while the stamp is on, Roda keeps a small file in the user's own folder
    /// (%LOCALAPPDATA%\Roda\info-stamp.json) naming its running process; W11PPI's Show-Info.ps1 sees it and draws nothing,
    /// for that user only, and puts the clean picture back once. When Roda exits, the stamp is switched off or Roda is
    /// removed, the file is gone or names a process that is not running, and the panel comes back by itself.
    /// A, for a W11PPI copy deployed before it knew the file: Roda switches the task off for the whole PC (administrator,
    /// once) and notes that in %ProgramData%\Roda; "Give the panel back to W11PPI" and Roda's uninstaller switch it on again.
    /// </summary>
    public static class W11ppiHandover
    {
        public const string TaskName = "W11PPI-InfoOverlay";

        /// <summary>The word in Show-Info.ps1 that says it reads Roda's file.</summary>
        public const string ScriptMarker = "info-stamp.json";

        public static string MarkerPath(string localAppData) => Path.Combine(localAppData, "Roda", "info-stamp.json");

        public static string W11ppiFolder(string programData) => Path.Combine(programData, "W11PPI");

        public static string W11ppiCacheFolder(string localAppData) => Path.Combine(localAppData, "W11PPI");

        /// <summary>Where the elevated switch notes that Roda switched the task off (the uninstaller reads it).</summary>
        public static string OffNotePath(string programData) => Path.Combine(programData, "Roda", "w11ppi-panel-off.txt");

        /// <summary>The file's text: which process, since when. W11PPI checks that the process runs and is Roda.</summary>
        public static string MarkerJson(int processId, string processName, DateTime now)
            => JsonSerializer.Serialize(new
            {
                pid = processId,
                process = processName,
                since = now.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture),
                note = "Roda draws its info stamp for this user; W11PPI's panel steps aside while this process runs (Roda card 2025C)."
            });

        /// <summary>Writes the file (the folder is made if needed). False if it could not be written.</summary>
        public static bool WriteMarker(string path, int processId, string processName, DateTime now)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, MarkerJson(processId, processName, now));
                return true;
            }
            catch (Exception) { return false; }
        }

        public static void RemoveMarker(string path)
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch (Exception) { }
        }

        /// <summary>True when this Show-Info.ps1 text reads Roda's file (W11PPI after the 2025C change).</summary>
        public static bool ScriptKnowsRoda(string scriptText)
            => !string.IsNullOrEmpty(scriptText) && scriptText.IndexOf(ScriptMarker, StringComparison.OrdinalIgnoreCase) >= 0;

        /// <summary>The state from what was found: does the task exist, is it on, does the script know Roda.</summary>
        public static PanelState StateOf(bool taskExists, bool taskEnabled, bool scriptKnowsRoda)
        {
            if (!taskExists) return PanelState.None;
            if (!taskEnabled) return PanelState.Off;
            return scriptKnowsRoda ? PanelState.StepsAside : PanelState.RunsOld;
        }

        /// <summary>
        /// True when the wallpaper Windows shows is W11PPI's copy with its panel burned in (info-*.png in W11PPI's folder
        /// in the user's AppData): then the clean picture is put back once when the stamp takes over.
        /// </summary>
        public static bool IsPanelPicture(string wallpaperPath, string w11ppiCacheFolder)
        {
            if (string.IsNullOrEmpty(wallpaperPath) || string.IsNullOrEmpty(w11ppiCacheFolder)) return false;
            string dir = Path.GetDirectoryName(wallpaperPath) ?? "";
            string name = Path.GetFileName(wallpaperPath);
            return string.Equals(dir.TrimEnd('\\'), w11ppiCacheFolder.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)
                && name.StartsWith("info-", StringComparison.OrdinalIgnoreCase)
                && name.EndsWith(".png", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// 2325C (7 Dec 2026): W11PPI drew its panel although the stamp is on, so it does not see Roda's file (for example
        /// because Roda was started from inside another app, whose writes to AppData go to that app's own folder). The sign
        /// is a panel picture (info-*.png in W11PPI's folder) written after the stamp came on; a minute of slack covers a
        /// drawing that was under way when it did. The wallpaper's registry value is not used: Windows does not always
        /// write it.
        /// </summary>
        public static bool PanelDrawnSince(DateTime? newestPanelPicture, DateTime stampOnSince)
            => newestPanelPicture.HasValue && newestPanelPicture.Value > stampOnSince.AddMinutes(1);

        /// <summary>
        /// 2325C: the stamp may come back once W11PPI has stopped drawing: no new panel picture for 15 minutes (it draws every
        /// 10) and the wallpaper is no longer one of them.
        /// </summary>
        public static bool PanelGone(DateTime? newestPanelPicture, DateTime now, string wallpaperPath, string w11ppiCacheFolder)
            => !IsPanelPicture(wallpaperPath, w11ppiCacheFolder)
               && (!newestPanelPicture.HasValue || now - newestPanelPicture.Value > TimeSpan.FromMinutes(15));

        /// <summary>When W11PPI last wrote a panel picture in this folder, or null when there is none.</summary>
        public static DateTime? NewestPanelPicture(string w11ppiCacheFolder)
        {
            try
            {
                if (!Directory.Exists(w11ppiCacheFolder)) return null;
                DateTime? newest = null;
                foreach (string file in Directory.EnumerateFiles(w11ppiCacheFolder, "info-*.png"))
                {
                    DateTime t = File.GetLastWriteTime(file);
                    if (!newest.HasValue || t > newest.Value) newest = t;
                }
                return newest;
            }
            catch (Exception) { return null; }
        }

        /// <summary>Exit codes of "Roda.exe /w11ppi-panel" (8 Dec 2026, so a failure can say why).</summary>
        public const int SwitchBadArgument = 2, SwitchTaskRefused = 3, SwitchTimedOut = 4, SwitchError = 5;

        /// <summary>The plain-words reason for a "/w11ppi-panel" exit code other than 0.</summary>
        public static string SwitchProblem(int exitCode)
        {
            switch (exitCode)
            {
                case SwitchTaskRefused:
                    return $"Windows' Task Scheduler would not change W11PPI's task \"{TaskName}\": it may not exist on this PC under that name.";
                case SwitchTimedOut:
                    return "Windows' Task Scheduler did not answer within 20 seconds.";
                case SwitchBadArgument:
                    return "Roda asked for the switch the wrong way (a Roda bug).";
                default:
                    return $"The switch failed (code {exitCode}).";
            }
        }

        /// <summary>schtasks.exe's arguments to switch the panel's task on or off.</summary>
        public static string TaskSwitchArguments(bool on) => $"/Change /TN \"{TaskName}\" /{(on ? "ENABLE" : "DISABLE")}";

        /// <summary>2022C: on by default where W11PPI's panel was running (Roda takes it over), off elsewhere and in RodaPE.</summary>
        public static bool DefaultOn(bool pe, PanelState state) => !pe && (state == PanelState.StepsAside || state == PanelState.RunsOld);
    }
}
