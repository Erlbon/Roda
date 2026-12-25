// Roda addition (24 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using Roda.Common.Localization;

namespace Roda.Common
{
    /// <summary>
    /// The four power commands (Sleep, Sign out, Restart, Shut down) wait five seconds on a veil before they run
    /// (the owner, 18 Dec 2026). It took the place of their "are you sure?" box: there is nothing to answer, and a slip
    /// is taken back with Abort or Esc.
    /// </summary>
    public static class PowerCountdown
    {
        public const int Seconds = 5;

        private static readonly List<VeilWindow> Veils = new List<VeilWindow>();
        private static readonly Stopwatch Clock = new Stopwatch();
        // ten times a second for the bar; it runs only while a count is on the screens
        private static readonly DispatcherTimer Timer =
            new DispatcherTimer(DispatcherPriority.Normal, Application.Current.Dispatcher) { Interval = TimeSpan.FromMilliseconds(100) };
        private static Action _action;

        static PowerCountdown() => Timer.Tick += (s, e) => Update();

        /// <summary>Counts down under <paramref name="line"/> ("Shutting down in") on every screen, then runs
        /// <paramref name="action"/>. While a count is running, another press changes nothing.</summary>
        public static void Start(string line, Action action)
        {
            if (_action != null) return;
            _action = action;
            System.Windows.Forms.Screen withPointer = System.Windows.Forms.Screen.FromPoint(System.Windows.Forms.Cursor.Position);
            // the veil that takes the keyboard comes last: a Roda menu that closes behind the veils hands the keyboard to
            // the newest of them (seen in the test VM, 25 Dec 2026)
            foreach (System.Windows.Forms.Screen screen in System.Windows.Forms.Screen.AllScreens.OrderBy(screen => screen.Equals(withPointer)))
            {
                var veil = new VeilWindow(screen.Bounds, line, VeilWindow.FootButton(AutoTranslate.Text("Abort"), Stop), takesKeys: screen.Equals(withPointer));
                // Alt+F4 on the veil aborts too; the veil is off the list first, so Stop does not close it a second time
                veil.Closed += (s, e) => { Veils.Remove(veil); Stop(); };
                Veils.Add(veil);
            }
            Clock.Restart();
            Timer.Start();
            Update();
        }

        private static void Update()
        {
            double left = Seconds - Clock.Elapsed.TotalSeconds;
            if (left > 0)
            {
                foreach (VeilWindow veil in Veils) veil.Say(left, Seconds);
                return;
            }
            Action action = _action;
            Stop();
            action();
        }

        private static void Stop()
        {
            if (_action == null) return;   // a veil that Stop closes calls back here
            _action = null;
            Timer.Stop();
            VeilWindow[] open = Veils.ToArray();
            Veils.Clear();
            foreach (VeilWindow veil in open) veil.Close();
        }
    }
}
