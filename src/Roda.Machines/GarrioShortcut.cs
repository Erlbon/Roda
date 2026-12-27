// Roda addition (27 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
// Garrio in the Programs menu and the launcher: a real shortcut in the user's own Start menu, folder "Roda" (which Roda's
// uninstaller clears), as a web app and an Android app have. Garrio's own program is an engine with no window, so the
// shortcut starts "Roda.exe /garrio", which asks the running Roda for the window.
using System;
using System.IO;

namespace Roda.Machines
{
    public static class GarrioShortcut
    {
        public const string StartArgument = "/garrio";

        /// <summary>There while Garrio is on this PC, and pointing at this Roda.</summary>
        /// <param name="folder">The Start menu folder; null = the user's own (tests give a folder of their own).</param>
        public static void Follow(bool installed, string program, string folder = null)
        {
            folder ??= Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Roda");
            string path = Path.Combine(folder, "Garrio.lnk");
            bool there = File.Exists(path);
            if (!installed)
            {
                if (there) File.Delete(path);
                return;
            }
            // left alone when it is right: each write makes the Programs menu read the whole Start menu again
            if (there && string.Equals(ShellLink.ReadTarget(path), program, StringComparison.OrdinalIgnoreCase)) return;
            Directory.CreateDirectory(folder);
            ShellLink.Save(path, program, StartArgument, Path.GetDirectoryName(program), null, "Garrio", null);
        }
    }
}
