// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// 14 Dec 2026, cards 2811A, 3057A: "Show what happened", the same in the rescue panel and in safe mode's menu.
using System;
using System.Diagnostics;
using System.IO;

namespace Roda.Common
{
    public static class WhatHappened
    {
        /// <summary>Opens the crash note and the watchdog's log in Notepad (no Explorer is needed, and none may be running).
        /// False when neither file exists.</summary>
        public static bool Open(string logsFolder)
        {
            bool any = false;
            foreach (string name in new[] { "rodape-crash.txt", "roda-watchdog.txt" })
            {
                string path = Path.Combine(logsFolder, name);
                if (!File.Exists(path)) continue;
                any = true;
                try { using var p = Process.Start(new ProcessStartInfo("notepad.exe", "\"" + path + "\"") { UseShellExecute = true }); }
                catch (Exception) { }   // no Notepad: the other button or file may still open
            }
            return any;
        }
    }
}
