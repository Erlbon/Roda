using Roda.Common.Localization;
using System;
using ManagedShell.Common.Helpers;

namespace Roda.Common
{
    public class SystemPower
    {
        private static void ShowActionConfirmation(string message, string title, RodaMessageImage image, string okButtonText, string cancelButtonText, Action systemAction)
        {
            RodaMessage.ShowOkCancel(message, title, image, okButtonText, cancelButtonText,
                result =>
                {
                    if (result == true)
                        systemAction();
                });
        }

        public static void ShowShutdownConfirmation()
        {
            ShowActionConfirmation(DisplayString.sShutDown_Info
                , DisplayString.sShutDown_Title
                , RodaMessageImage.ShutDown
                , DisplayString.sShutDown_ShutDown
                , DisplayString.sInterface_Cancel
                , PowerHelper.Shutdown);
        }

        public static void ShowRebootConfirmation()
        {
            ShowActionConfirmation(DisplayString.sRestart_Info
                , DisplayString.sRestart_Title
                , RodaMessageImage.Restart
                , DisplayString.sRestart_Restart
                , DisplayString.sInterface_Cancel
                , PowerHelper.Reboot);
        }

        public static void ShowLogOffConfirmation()
        {
            ShowActionConfirmation(DisplayString.sLogoff_Info
                , DisplayString.sLogoff_Title
                , RodaMessageImage.LogOff
                , DisplayString.sLogoff_Logoff
                , DisplayString.sInterface_Cancel
                , ShellHelper.Logoff);
        }
    }
}
