// Roda addition (18 Dec 2026, 3830A, 3831). Licensed under the Apache License 2.0.
// Windows' power plans through powrprof.dll: list them, read the active one, switch, and hear when it changes (no
// polling). The calls are the documented ones, as PowerPlanHub (MIT, neonekki) and PowerSwitcher (MIT, petrroll) use them.
// Keep awake is a power request, so Windows lists it under "powercfg /requests" and it ends when Roda does.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

namespace Roda.Common
{
    public sealed class PowerPlan
    {
        public Guid Id { get; set; }
        /// <summary>The name Windows gives the plan.</summary>
        public string Name { get; set; }
    }

    /// <summary>What the dial shows (3830A): the four plans Windows ships, as steps from slow to fast. Any other plan (a
    /// maker's own, or one made by hand) is listed beneath the dial.</summary>
    public static class PowerPlanLogic
    {
        private static readonly (Guid Id, string Name)[] Steps =
        {
            (new Guid("a1841308-3541-4fab-bc81-f71556f20b4a"), "Save power"),
            (new Guid("381b4222-f694-41f0-9685-ff5bb260df2e"), "Balanced"),
            (new Guid("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c"), "Fast"),
            (new Guid("e9a42b02-d5df-448d-aa00-03f14749eb61"), "Top speed"),
        };

        public static string StepName(Guid id) => Steps.Where(s => s.Id == id).Select(s => s.Name).FirstOrDefault();

        /// <summary>The plans this PC has among the four, slowest first.</summary>
        public static List<PowerPlan> StepsOf(IEnumerable<PowerPlan> all) =>
            Steps.Select(s => all.FirstOrDefault(p => p.Id == s.Id)).Where(p => p != null).ToList();

        public static List<PowerPlan> OthersOf(IEnumerable<PowerPlan> all) => all.Where(p => StepName(p.Id) == null).ToList();

        /// <summary>The active plan's place in the steps, from 1; 0 when the active plan is not one of them.</summary>
        public static int Level(IEnumerable<PowerPlan> all, Guid active) => StepsOf(all).FindIndex(p => p.Id == active) + 1;

        /// <summary>The item is worth showing only when there is a choice (as the battery item is not shown without a battery).</summary>
        public static bool WorthShowing(IEnumerable<PowerPlan> all) => all.Count() > 1 && StepsOf(all).Count > 0;
    }

    public static class PowerPlans
    {
        private const uint AccessScheme = 16, ErrorSuccess = 0, ErrorMoreData = 234;

        [DllImport("powrprof.dll")] private static extern uint PowerEnumerate(IntPtr root, IntPtr scheme, IntPtr sub, uint flags, uint index, byte[] buffer, ref uint size);
        [DllImport("powrprof.dll")] private static extern uint PowerReadFriendlyName(IntPtr root, ref Guid scheme, IntPtr sub, IntPtr setting, byte[] buffer, ref uint size);
        [DllImport("powrprof.dll")] private static extern uint PowerGetActiveScheme(IntPtr root, out IntPtr scheme);
        [DllImport("powrprof.dll")] private static extern uint PowerSetActiveScheme(IntPtr root, ref Guid scheme);
        [DllImport("kernel32.dll")] private static extern IntPtr LocalFree(IntPtr mem);

        public static List<PowerPlan> Read()
        {
            var plans = new List<PowerPlan>();
            for (uint i = 0; ; i++)
            {
                var id = new byte[16];
                uint size = 16;
                if (PowerEnumerate(IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, AccessScheme, i, id, ref size) != ErrorSuccess) break;
                var guid = new Guid(id);
                plans.Add(new PowerPlan { Id = guid, Name = FriendlyName(guid) });
            }
            return plans;
        }

        private static string FriendlyName(Guid scheme)
        {
            uint size = 0;
            if (PowerReadFriendlyName(IntPtr.Zero, ref scheme, IntPtr.Zero, IntPtr.Zero, null, ref size) != ErrorSuccess && size == 0) return scheme.ToString();
            var buffer = new byte[size];
            if (PowerReadFriendlyName(IntPtr.Zero, ref scheme, IntPtr.Zero, IntPtr.Zero, buffer, ref size) != ErrorSuccess) return scheme.ToString();
            return System.Text.Encoding.Unicode.GetString(buffer).TrimEnd('\0');
        }

        public static Guid? Active()
        {
            if (PowerGetActiveScheme(IntPtr.Zero, out IntPtr ptr) != ErrorSuccess || ptr == IntPtr.Zero) return null;
            try { return Marshal.PtrToStructure<Guid>(ptr); }
            finally { LocalFree(ptr); }
        }

        /// <summary>False when Windows refused; the reason is in Roda's log.</summary>
        public static bool SetActive(Guid plan)
        {
            uint err = PowerSetActiveScheme(IntPtr.Zero, ref plan);
            if (err != ErrorSuccess) ManagedShell.Common.Logging.ShellLogger.Warning("Power plans: Windows refused plan " + plan + " (error " + err + ")");
            return err == ErrorSuccess;
        }

        // ---- hearing that the plan changed (here, in Windows' settings or by another program) ----

        [StructLayout(LayoutKind.Sequential)]
        private struct NotifySubscribe { public IntPtr Callback; public IntPtr Context; }

        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        private delegate uint NotifyCallback(IntPtr context, uint type, IntPtr setting);

        [DllImport("powrprof.dll")] private static extern uint PowerSettingRegisterNotification(ref Guid setting, uint flags, ref NotifySubscribe recipient, out IntPtr handle);

        private const uint NotifyAsCallback = 2;
        private static readonly Guid ActiveSchemeSetting = new Guid("31f9f286-5084-42fe-b720-2b0264993763");
        private static readonly NotifyCallback Callback = (c, t, s) => { _changed?.Invoke(); return 0; };
        private static Action _changed;
        private static bool _registered;

        /// <summary>Raised on an arbitrary thread when the active plan changes. The first subscriber starts the listening, which lasts as long as Roda.</summary>
        public static event Action Changed
        {
            add
            {
                _changed += value;
                if (_registered) return;
                _registered = true;
                var sub = new NotifySubscribe { Callback = Marshal.GetFunctionPointerForDelegate(Callback), Context = IntPtr.Zero };
                Guid setting = ActiveSchemeSetting;
                if (PowerSettingRegisterNotification(ref setting, NotifyAsCallback, ref sub, out _) != ErrorSuccess)
                    ManagedShell.Common.Logging.ShellLogger.Warning("Power plans: Windows would not say when the plan changes; the item updates when its flyout opens.");
            }
            remove { _changed -= value; }
        }
    }

    /// <summary>Keep awake (3831): while it is on, Windows neither sleeps the PC nor turns the screen off, whatever the plan's timers say.
    /// A power request, not a setting, so the plan is untouched and the timers are back the moment it is off or Roda ends.</summary>
    public static class KeepAwake
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct ReasonContext { public uint Version; public uint Flags; [MarshalAs(UnmanagedType.LPWStr)] public string SimpleReason; }

        [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr PowerCreateRequest(ref ReasonContext context);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool PowerSetRequest(IntPtr request, int type);
        [DllImport("kernel32.dll")] private static extern bool PowerClearRequest(IntPtr request, int type);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);

        private const int DisplayRequired = 0, SystemRequired = 1;
        private const uint SimpleString = 1;
        private static IntPtr _request;

        public static bool On => _request != IntPtr.Zero;

        public static event Action Changed;

        /// <summary>True when the state is now what was asked for.</summary>
        public static bool Set(bool on)
        {
            if (on == On) return true;
            if (on) { if (!Start()) return false; }
            else Stop();
            Changed?.Invoke();
            return true;
        }

        private static bool Start()
        {
            var context = new ReasonContext { Version = 0, Flags = SimpleString, SimpleReason = "Roda: Keep awake" };
            IntPtr request = PowerCreateRequest(ref context);
            if (request == IntPtr.Zero || request == new IntPtr(-1) || !PowerSetRequest(request, DisplayRequired) || !PowerSetRequest(request, SystemRequired))
            {
                ManagedShell.Common.Logging.ShellLogger.Warning("Keep awake: Windows refused the power request (error " + Marshal.GetLastWin32Error() + ")");
                if (request != IntPtr.Zero && request != new IntPtr(-1)) CloseHandle(request);
                return false;
            }
            _request = request;
            return true;
        }

        private static void Stop()
        {
            PowerClearRequest(_request, DisplayRequired);
            PowerClearRequest(_request, SystemRequired);
            CloseHandle(_request);
            _request = IntPtr.Zero;
        }
    }
}
