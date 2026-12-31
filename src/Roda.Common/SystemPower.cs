using Roda.Common.Localization;
using System;
using System.Linq;
using ManagedShell.Common.Helpers;

namespace Roda.Common
{
    public class SystemPower
    {
#if RODAPE
        private static string SignOutInfo => DisplayString.sLogoff_Info;
        private static string RestartInfo => DisplayString.sRestart_Info;
        private static string ShutDownInfo => DisplayString.sShutDown_Info;
#else
        private static string SignOutInfo => AutoTranslate.Text("Your programs close and you are signed out. Most of them let you go back if something isn't saved.");
        private static string RestartInfo => AutoTranslate.Text("Your programs close and the PC restarts. Most of them let you go back if something isn't saved.");
        private static string ShutDownInfo => AutoTranslate.Text("Your programs close and the PC turns off. Most of them let you go back if something isn't saved.");
#endif

        private static void ShowActionConfirmation(string message, string title, RodaMessageImage image, string okButtonText, string cancelButtonText, Action systemAction)
        {
            if (System.Windows.Application.Current.Windows.OfType<RodaQuestion>().FirstOrDefault(w => w.Title == title) is { } open)
            {
                open.Activate();
                return;
            }
            RodaMessage.ShowOkCancel(message, title, image, okButtonText, cancelButtonText,
                result =>
                {
                    if (result == true)
                        systemAction();
                });
        }

        public static void ShowShutdownConfirmation()
        {
            ShowActionConfirmation(ShutDownInfo
                , DisplayString.sShutDown_Title
                , RodaMessageImage.ShutDown
                , DisplayString.sShutDown_ShutDown
                , DisplayString.sInterface_Cancel
                , PowerHelper.Shutdown);
        }

        public static void ShowRebootConfirmation()
        {
            ShowActionConfirmation(RestartInfo
                , DisplayString.sRestart_Title
                , RodaMessageImage.Restart
                , DisplayString.sRestart_Restart
                , DisplayString.sInterface_Cancel
                , PowerHelper.Reboot);
        }

        /// <summary>Roda addition (12 Dec 2026, MSJW): what a click on Sleep does. Windows can offer no sleep state at
        /// all (the BIOS has S3 off, or the hypervisor hides it); the click used to do nothing then.</summary>
        public enum SleepPlan
        {
            /// <summary>Windows can sleep: sleep.</summary>
            Sleep,
            /// <summary>No sleep, but hibernation is on: say so and offer to hibernate.</summary>
            OfferHibernate,
            /// <summary>Neither: say so and offer to turn hibernation on (administrator rights, once).</summary>
            OfferTurnOnHibernation
        }

        public static SleepPlan PlanSleep(bool canSleep, bool canHibernate) =>
            canSleep ? SleepPlan.Sleep : canHibernate ? SleepPlan.OfferHibernate : SleepPlan.OfferTurnOnHibernation;

        public const string NoSleepTitle = "This PC cannot sleep";
        public const string NoSleepHibernateInfo =
            "Windows offers no sleep on this PC (often sleep is off in the BIOS). Hibernate instead: the PC turns off and comes back with everything as you left it.";
        public const string NoSleepTurnOnInfo =
            "Windows offers no sleep on this PC (often sleep is off in the BIOS), and hibernation is off. Turn hibernation on and hibernate: the PC turns off and comes back with everything as you left it. Windows asks for administrator rights once.";
        public const string HibernateButton = "Hibernate";
        public const string TurnOnHibernateButton = "Turn on and hibernate";

        /// <summary>Sleep, or, when Windows cannot sleep, say why and offer the fix as a button.</summary>
        public static void SleepOrExplain()
        {
            switch (PlanSleep(PowerHelper.CanSleep(), PowerHelper.CanHibernate()))
            {
                case SleepPlan.Sleep:
                    PowerHelper.Sleep();
                    break;
                case SleepPlan.OfferHibernate:
                    RodaMessage.ShowOkCancel(AutoTranslate.Text(NoSleepHibernateInfo), NoSleepTitle, RodaMessageImage.Information,
                        HibernateButton, DisplayString.sInterface_Cancel,
                        result => { if (result == true) PowerHelper.Hibernate(); });
                    break;
                case SleepPlan.OfferTurnOnHibernation:
                    RodaMessage.ShowOkCancel(AutoTranslate.Text(NoSleepTurnOnInfo), NoSleepTitle, RodaMessageImage.Information,
                        TurnOnHibernateButton, DisplayString.sInterface_Cancel,
                        result => { if (result == true) System.Threading.Tasks.Task.Run(TurnOnHibernationAndHibernate); });
                    break;
            }
        }

        private static void TurnOnHibernationAndHibernate()
        {
            try
            {
                var info = new System.Diagnostics.ProcessStartInfo(System.IO.Path.Combine(Environment.SystemDirectory, "powercfg.exe"), "/hibernate on")
                {
                    UseShellExecute = true, Verb = "runas", WindowStyle = System.Diagnostics.ProcessWindowStyle.Hidden
                };
                using (var p = System.Diagnostics.Process.Start(info)) p?.WaitForExit(30000);
            }
            catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223)
            {
                return;   // Windows' box was answered no
            }
            catch (Exception ex)
            {
                ManagedShell.Common.Logging.ShellLogger.Warning($"SystemPower: could not turn hibernation on: {ex.Message}");
                return;
            }
            if (PowerHelper.CanHibernate()) PowerHelper.Hibernate();
            else ManagedShell.Common.Logging.ShellLogger.Warning("SystemPower: hibernation is still off after powercfg /hibernate on.");
        }

        [System.Runtime.InteropServices.DllImport("wtsapi32.dll", SetLastError = true)]
        private static extern bool WTSDisconnectSession(IntPtr server, int sessionId, bool wait);

        /// <summary>885: Switch user, as Windows' own menu does it: this session stays signed in and the sign-in screen
        /// comes up for someone else. No question first, nothing is closed.</summary>
        public static void SwitchUser()
        {
            const int CurrentSession = -1;   // WTS_CURRENT_SESSION
            if (!WTSDisconnectSession(IntPtr.Zero, CurrentSession, false))
                ManagedShell.Common.Logging.ShellLogger.Warning($"SystemPower: could not switch user (error {System.Runtime.InteropServices.Marshal.GetLastWin32Error()}).");
        }

        public static void ShowLogOffConfirmation()
        {
            ShowActionConfirmation(SignOutInfo
                , DisplayString.sLogoff_Title
                , RodaMessageImage.LogOff
                , DisplayString.sLogoff_Logoff
                , DisplayString.sInterface_Cancel
                , ShellHelper.Logoff);
        }

        /// <summary>What a press on Shut down, Restart, Sign out or Sleep does (the four power commands). The desktop
        /// build waits five seconds on a veil with Abort (<see cref="PowerCountdown"/>, the owner, 18 Dec 2026); RodaPE
        /// asks or sleeps as it did. Search, the remote session's Sign out and Alt+F4 on the desktop go on asking in
        /// the box.</summary>
        private static void CountDown(string line, Action systemAction, Action inRodaPE)
        {
#if RODAPE
            inRodaPE();
#else
            PowerCountdown.Start(AutoTranslate.Text(line), systemAction);
#endif
        }

        public static void CountDownToShutDown() => CountDown("Shutting down in", PowerHelper.Shutdown, ShowShutdownConfirmation);

        public static void CountDownToRestart() => CountDown("Restarting in", PowerHelper.Reboot, ShowRebootConfirmation);

        public static void CountDownToSignOut() => CountDown("Signing out in", ShellHelper.Logoff, ShowLogOffConfirmation);

        /// <summary>Where Windows cannot sleep there is nothing to count down to: the reason and the fix come at once.</summary>
        public static void CountDownToSleep()
        {
            if (PlanSleep(PowerHelper.CanSleep(), PowerHelper.CanHibernate()) == SleepPlan.Sleep)
                CountDown("Going to sleep in", PowerHelper.Sleep, PowerHelper.Sleep);
            else
                SleepOrExplain();
        }
    }
}
