// Roda addition (18 Dec 2026, 3830A, 3831). Licensed under the Apache License 2.0.
// Windows' power plans through powrprof.dll: list them, read the active one, switch, and hear when it changes (no
// polling). The calls are the documented ones, as PowerPlanHub (MIT, neonekki) and PowerSwitcher (MIT, petrroll) use them.
// Keep awake is a power request, so Windows lists it under "powercfg /requests" and it ends when Roda does.
// 899 (23 Dec 2026): on a PC with a single plan the dial steps through Windows' power mode instead. Microsoft does not
// document the two calls that read and set it (the "overlay scheme" ones).

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;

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

        private static readonly (Guid Id, string Name, string WindowsName)[] ModeSteps =
        {
            (new Guid("961cc777-2547-4f9d-8174-7d86181b8a7a"), "Save power", "Best power efficiency"),
            (Guid.Empty, "Balanced", "Balanced"),
            (new Guid("ded574b5-45a0-4f42-8737-46345c09c238"), "Top speed", "Best performance"),
        };

        /// <summary>Windows' three power modes, slowest first, under the names its Settings app gives them.</summary>
        public static readonly List<PowerPlan> Modes = ModeSteps.Select(m => new PowerPlan { Id = m.Id, Name = m.WindowsName }).ToList();

        public static string StepName(Guid id) => Steps.Concat(ModeSteps.Select(m => (m.Id, m.Name))).Where(s => s.Id == id).Select(s => s.Name).FirstOrDefault();

        /// <summary>The plans this PC has among the four, slowest first.</summary>
        public static List<PowerPlan> StepsOf(IEnumerable<PowerPlan> all) =>
            Steps.Select(s => all.FirstOrDefault(p => p.Id == s.Id)).Where(p => p != null).ToList();

        public static List<PowerPlan> OthersOf(IEnumerable<PowerPlan> all) => all.Where(p => StepName(p.Id) == null).ToList();
    }

    /// <summary>What the power item steps through on this PC: its plans, or the power mode when it has a single plan (899).</summary>
    public sealed class PowerChoice
    {
        public PowerChoice(List<PowerPlan> plans, Guid? activePlan, Guid? mode)
        {
            IsMode = plans.Count == 1 && mode.HasValue;
            Active = IsMode ? mode : activePlan;
            Steps = IsMode ? PowerPlanLogic.Modes : plans.Count > 1 ? PowerPlanLogic.StepsOf(plans) : new List<PowerPlan>();
            Others = IsMode ? new List<PowerPlan>() : PowerPlanLogic.OthersOf(plans);
            Level = Steps.FindIndex(p => p.Id == Active) + 1;
            ActiveName = (IsMode ? Steps : plans).FirstOrDefault(p => p.Id == Active)?.Name;
        }

        public bool IsMode { get; }
        public Guid? Active { get; }
        /// <summary>Slowest first; empty when there is nothing to step through.</summary>
        public List<PowerPlan> Steps { get; }
        public List<PowerPlan> Others { get; }
        /// <summary>The active one's place in the steps, from 1; 0 when it is not one of them.</summary>
        public int Level { get; }
        public string ActiveName { get; }
    }

    /// <summary>One segment of the power plan dial (3833): its arc and whether the active plan has reached it.</summary>
    public sealed class DialSegment
    {
        public DialSegment(Geometry arc, bool lit) { Arc = arc; Lit = lit; }
        public Geometry Arc { get; }
        public bool Lit { get; }
    }

    /// <summary>What the power plan icon draws (3833 K1 in the thin set, K3 in the coloured): a half dial of one segment
    /// per step, lit up to the active plan, and a knob at its centre with its pointer on that plan. The sets only choose
    /// how segments and knob look (Icon.PowerPlan); the geometry is here, on the 24 grid with the knob at (12,18).</summary>
    public sealed class PowerDial
    {
        private const double Radius = 9.5, Gap = 3;

        public PowerDial(int steps, int level)
        {
            steps = Math.Max(steps, 1);
            double span = 180.0 / steps;
            var segments = new List<DialSegment>();
            for (int i = 0; i < steps; i++)
                segments.Add(new DialSegment(Arc(180 - span * i - Gap, 180 - span * (i + 1) + Gap), i < level));
            Segments = segments;
            HasPointer = level > 0;
            PointerAngle = -(180 - span * (level - 0.5));
        }

        public IReadOnlyList<DialSegment> Segments { get; }
        public bool HasPointer { get; }
        public Visibility PointerVisibility => HasPointer ? Visibility.Visible : Visibility.Collapsed;

        /// <summary>The pointer is drawn pointing right; this turns it (WPF's clockwise degrees) to the plan.</summary>
        public double PointerAngle { get; }

        private static Geometry Arc(double fromDegrees, double toDegrees)
        {
            Point At(double d) => new Point(12 + Radius * Math.Cos(d * Math.PI / 180), 18 - Radius * Math.Sin(d * Math.PI / 180));
            var arc = new StreamGeometry();
            using (StreamGeometryContext ctx = arc.Open())
            {
                ctx.BeginFigure(At(fromDegrees), false, false);
                ctx.ArcTo(At(toDegrees), new Size(Radius, Radius), 0, false, SweepDirection.Clockwise, true, false);
            }
            arc.Freeze();
            return arc;
        }
    }

    public static class PowerPlans
    {
        private const uint AccessScheme = 16, ErrorSuccess = 0, ErrorMoreData = 234;
        private static readonly Guid Balanced = new Guid("381b4222-f694-41f0-9685-ff5bb260df2e");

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

        // ---- the power mode: Windows keeps one for plugged in and one for on battery, and both calls work on the one in use now ----

        [DllImport("powrprof.dll")] private static extern uint PowerGetEffectiveOverlayScheme(out Guid mode);
        [DllImport("powrprof.dll")] private static extern uint PowerSetActiveOverlayScheme(Guid mode);

        /// <summary>Null when the mode has no say: only Balanced, and plans made from it, have one, and not every Windows has the call.</summary>
        private static Guid? Mode(Guid plan)
        {
            if (PowerSettings.Personality(plan) != Balanced) return null;
            try { return PowerGetEffectiveOverlayScheme(out Guid mode) == ErrorSuccess ? mode : (Guid?)null; }
            catch (EntryPointNotFoundException) { return null; }
        }

        /// <summary>False when Windows refused; the reason is in Roda's log.</summary>
        public static bool SetMode(Guid mode)
        {
            uint err = PowerSetActiveOverlayScheme(mode);
            if (err != ErrorSuccess) ManagedShell.Common.Logging.ShellLogger.Warning("Power plans: Windows refused power mode " + mode + " (error " + err + ")");
            return err == ErrorSuccess;
        }

        /// <summary>Null when Windows gave no plans.</summary>
        public static PowerChoice ReadChoice()
        {
            List<PowerPlan> plans = Read();
            Guid? active = Active();
            return plans.Count == 0 ? null : new PowerChoice(plans, active, active.HasValue ? Mode(active.Value) : null);
        }

        // ---- hearing that the plan or the mode changed (here, in Windows' settings or by another program) ----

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

        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        private delegate void ModeCallback(int mode, IntPtr context);

        [DllImport("powrprof.dll")] private static extern int PowerRegisterForEffectivePowerModeNotifications(uint version, ModeCallback callback, IntPtr context, out IntPtr handle);

        private static readonly ModeCallback OnMode = (m, c) => _changed?.Invoke();

        /// <summary>Raised on an arbitrary thread when the active plan or the power mode changes. The first subscriber starts the listening, which lasts as long as Roda.</summary>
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
                try
                {
                    if (PowerRegisterForEffectivePowerModeNotifications(1, OnMode, IntPtr.Zero, out _) != 0)
                        ManagedShell.Common.Logging.ShellLogger.Warning("Power plans: Windows would not say when the power mode changes; the item updates when its flyout opens.");
                }
                catch (EntryPointNotFoundException) { }   // before Windows 10 1809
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
