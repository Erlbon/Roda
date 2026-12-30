// Roda addition (27 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
// A window of Roda's own in the Programs menu and the launcher (Garrio; the change board, 30 Dec 2026): a real shortcut
// in the user's own Start menu, folder "Roda" (which Roda's uninstaller clears), as a web app and an Android app have.
// It starts "Roda.exe /<argument>", which asks the running Roda for the window.
using System;
using System.IO;

namespace Roda.Machines
{
    public static class RodaShortcut
    {
        public const string Garrio = "/garrio";
        public const string ChangeBoard = "/changeboard";

        /// <summary>There while wanted, and pointing at this Roda.</summary>
        /// <param name="folder">The Start menu folder; null = the user's own (tests give a folder of their own).</param>
        public static void Follow(string name, string argument, bool wanted, string program, string folder = null)
        {
            folder ??= Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Roda");
            string path = Path.Combine(folder, name + ".lnk");
            bool there = File.Exists(path);
            if (!wanted)
            {
                if (there) File.Delete(path);
                return;
            }
            // left alone when it is right: each write makes the Programs menu read the whole Start menu again
            if (there && string.Equals(ShellLink.ReadTarget(path), program, StringComparison.OrdinalIgnoreCase)) return;
            Directory.CreateDirectory(folder);
            ShellLink.Save(path, program, argument, Path.GetDirectoryName(program), null, name, null);
        }
    }
}
