// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// 14 Dec 2026, card 2814A (work card 2839): how many sign-ins in a row ended in Explorer, kept in a small file, because
// the watchdog's memory ends with the session. Two in a row: the third starts Roda in safe mode.
using System;
using System.IO;

namespace Roda.Common
{
    public static class SignInHistory
    {
        public const int ExplorerSignInsBeforeSafeMode = 2;

        public static string DefaultFile => Path.Combine(RodaPaths.DataFolder, "signins-in-explorer.txt");

        /// <summary>How many sign-ins in a row ended in Explorer; 0 when the file is missing or unreadable.</summary>
        public static int EndedInExplorer(string file)
        {
            try { return int.TryParse(File.ReadAllText(file).Trim(), out int n) && n > 0 ? n : 0; }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return 0; }
        }

        /// <summary>This sign-in ended in Explorer.</summary>
        public static void RecordExplorer(string file) => Write(file, EndedInExplorer(file) + 1);

        /// <summary>This sign-in ended well (Roda was on until the user signed out or ended it on purpose).</summary>
        public static void RecordWell(string file)
        {
            if (EndedInExplorer(file) != 0) Write(file, 0);
        }

        private static void Write(string file, int count)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllText(file, count.ToString());
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
        }
    }
}
