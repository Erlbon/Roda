// Roda addition (26 Dec 2026, 4319C). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.ComponentModel;
using System.IO;
using System.Threading.Tasks;
using ManagedShell.Common.Helpers;
using Roda.Common.Localization;

namespace Roda.Common
{
    /// <summary>Opens a drive. File Explorer shows Documents when it is given a drive it cannot read, so such a drive is asked first:
    /// a locked one gets Windows' own window to unlock it, a network drive that is away is connected, and for the rest a box says no.</summary>
    public static class DriveOpen
    {
        private const int AccessDenied = 5, InvalidPassword = 86, Cancelled = 1223, LogonFailure = 1326;

        public static async void Run(DriveLine drive, Action<string> open)
        {
            string no = await Open(drive, open, DriveList.Look, NetworkDrives.Connect, Unlock);
            if (no != null) RodaMessage.Show(no, string.Format(AutoTranslate.Text("Could not open {0}"), NameOf(drive)), RodaMessageImage.Warning);
        }

        /// <summary>What to tell the user when it was not opened; null when there is nothing to tell.</summary>
        internal static async Task<string> Open(DriveLine drive, Action<string> open, Func<string, DriveLine> look, Func<string, bool, int> connect, Func<string, bool> unlock)
        {
            if (drive.State == DriveAnswer.Ready)
            {
                open(drive.Root);
                return null;
            }

            (DriveLine now, int error) Try(bool ask)
            {
                DriveLine now = look(drive.Root);
                if (now.Error != DriveLine.NotConnected) return (now, now.Error);
                int error = connect(drive.Letter, ask);
                if (error != 0) return (now, error);
                now = look(drive.Root);
                return (now, now.Error);
            }

            string name = NameOf(drive);
            (DriveLine now, int error) = await TakeOut.Waiting(Task.Run(() => Try(false)), () => TakeOut.WaitBox(
                string.Format(AutoTranslate.Text("Opening \"{0}\""), name), AutoTranslate.Text("Waiting for the drive"),
                AutoTranslate.Text("A drive that is asleep, or whose server does not answer, can take a while. You can close this box; Roda goes on all the same.")));
            // Windows' question comes without the wait box, which lies above other windows
            if (now.Error == DriveLine.NotConnected && error is AccessDenied or InvalidPassword or LogonFailure) (now, error) = await Task.Run(() => Try(true));

            if (now.State == DriveAnswer.Ready)
            {
                open(now.Root);
                return null;
            }
            if (error == Cancelled) return null;
            if (error == DriveLine.Locked)
                return unlock(now.Root) ? null : string.Format(AutoTranslate.Text("\"{0}\" is locked with BitLocker, and Windows' own window to unlock it did not start."), name);
            return string.Format(now.Type == DriveType.Network
                ? AutoTranslate.Text("Windows could not connect \"{0}\". Windows says: {1}")
                : AutoTranslate.Text("Windows cannot read \"{0}\". It may not be formatted, or have a format Windows does not know. Nothing on it has been changed. Windows says: {1}"),
                name, new Win32Exception(error).Message);
        }

        private static string NameOf(DriveLine drive) => $"{drive.Name} {drive.Letter}";

        /// <summary>What Windows itself runs for "Unlock drive" in the drive's menu (HKEY_CLASSES_ROOT\Drive\shell\unlock-bde).</summary>
        private static bool Unlock(string root) => ShellHelper.StartProcess(Path.Combine(Environment.SystemDirectory, "bdeunlock.exe"), root);
    }
}
