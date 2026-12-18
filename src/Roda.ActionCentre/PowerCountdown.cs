// Roda addition (18 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
// Sleep, Sign out, Restart and Shut down start with a veil over every screen and a Roda card: "Shutting down in 5", the line
// that runs down, and an Abort button. Nothing runs until the five seconds end; Abort ends it with nothing done. This replaces
// the confirmation box for the last three. Call on the UI thread.

using System;
using System.Collections.Generic;
using System.Windows.Threading;
using ManagedShell.Common.Helpers;
using Roda.Common;
using Roda.Common.Localization;

namespace Roda.ActionCentre
{
    public static class PowerCountdown
    {
        public const int Seconds = 5;

        private static readonly List<VeilWindow> Windows = new List<VeilWindow>();
        private static readonly DispatcherTimer Timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        private static DateTime _end;
        private static Action _action;

        static PowerCountdown() => Timer.Tick += (s, e) => Update();

        public static void SignOut() => Start(AutoTranslate.Text("Signing out in"), ShellHelper.Logoff);

        public static void Restart() => Start(AutoTranslate.Text("Restarting in"), PowerHelper.Reboot);

        public static void ShutDown() => Start(AutoTranslate.Text("Shutting down in"), PowerHelper.Shutdown);

        /// <summary>Sleeps after the countdown; when Windows cannot sleep, says why at once, as before.</summary>
        public static void Sleep()
        {
            if (SystemPower.PlanSleep(PowerHelper.CanSleep(), PowerHelper.CanHibernate()) == SystemPower.SleepPlan.Sleep)
                Start(AutoTranslate.Text("Going to sleep in"), PowerHelper.Sleep);
            else
                SystemPower.SleepOrExplain();
        }

        private static void Start(string line, Action action)
        {
            if (Windows.Count > 0) return;   // one at a time: a second click on the same menu item changes nothing
            _action = action;
            _end = DateTime.UtcNow.AddSeconds(Seconds);
            foreach (System.Windows.Forms.Screen screen in System.Windows.Forms.Screen.AllScreens)
                Windows.Add(new VeilWindow(screen.Bounds, line, VeilWindow.AbortButton(AutoTranslate.Text("Abort"), Stop)));
            Timer.Start();
            Update();
        }

        private static void Update()
        {
            double left = (_end - DateTime.UtcNow).TotalSeconds;
            if (left <= 0)
            {
                Action action = _action;
                Stop();
                action();
                return;
            }
            foreach (VeilWindow w in Windows) w.Say((int)Math.Ceiling(left), left / Seconds);
        }

        private static void Stop()
        {
            Timer.Stop();
            foreach (VeilWindow w in Windows) w.Close();
            Windows.Clear();
            _action = null;
        }
    }
}
