// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// 25 Dec 2026, card 1860C: a notification of Roda's own in Windows' notification centre, for when Explorer is the desktop and
// no Roda runs that could show it in the status panel. Not in RodaPE.
#if !RODAPE
using System;
using Microsoft.Win32;
using Windows.UI.Notifications;

namespace Roda.ActionCentre
{
    [System.Runtime.Versioning.SupportedOSPlatform("windows10.0.14393.0")]
    public static class WindowsToast
    {
        /// <summary>The uninstaller deletes this app's key by the same name.</summary>
        private const string AppId = "Erlbon.Roda";

        /// <summary>False when Windows does not say that it shows it: notifications are off, or not there.</summary>
        public static bool Show(string title, string text)
        {
            try
            {
                // Windows takes a notification only from an app it has a name for
                using (RegistryKey app = Registry.CurrentUser.CreateSubKey(@"Software\Classes\AppUserModelId\" + AppId)) app.SetValue("DisplayName", "Roda");
                ToastNotifier notifier = ToastNotificationManager.CreateToastNotifier(AppId);
                var content = ToastNotificationManager.GetTemplateContent(ToastTemplateType.ToastText02);
                var lines = content.GetElementsByTagName("text");
                lines[0].InnerText = title;
                lines[1].InnerText = text;
                notifier.Show(new ToastNotification(content));
                return notifier.Setting == NotificationSetting.Enabled;   // asked after: before an app's first notification Windows has no setting for it, and throws
            }
            catch (Exception ex)   // any type: Windows' error codes arrive as different .NET exceptions
            {
                ManagedShell.Common.Logging.ShellLogger.Warning("Windows took no notification: " + ex.GetType().Name);
                return false;
            }
        }
    }
}
#endif
