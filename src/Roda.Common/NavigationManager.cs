using System;
using ManagedShell.Common.Helpers;

namespace Roda.Common
{
    /// <summary>The folder the desktop shows: the Desktop directory setting, or the user's Desktop folder when that is unset or gone.</summary>
    public class NavigationManager
    {
        public NavigationItem CurrentItem { get; } = new NavigationItem { Path = DesktopPath() };

        private static string DesktopPath()
        {
            string defaultDesktopPath = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            string desktopPath = Settings.Instance.DesktopDirectory;

            // first run won't have desktop directory set
            if (string.IsNullOrWhiteSpace(desktopPath))
            {
                Settings.Instance.DesktopDirectory = defaultDesktopPath;
                desktopPath = defaultDesktopPath;
            }

            return ShellHelper.Exists(desktopPath) ? desktopPath : defaultDesktopPath;
        }
    }
}
