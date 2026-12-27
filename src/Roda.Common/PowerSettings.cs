// Roda addition (18 Dec 2026, 3832B+C). Licensed under the Apache License 2.0.
// Every setting of a Windows power plan, read and written through powrprof.dll, for the plan editor. The calls, and how the
// settings are found (the registry's PowerSettings tree gives which exist, powrprof gives names, ranges and values), are
// those of PowerPlanHub's PowerApi.cs (MIT, neonekki; its notice is in THIRD-PARTY-NOTICES.md).

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace Roda.Common
{
    public sealed class PowerSetting
    {
        public Guid Group { get; set; }
        public string GroupName { get; set; }
        public Guid Id { get; set; }
        public string Name { get; set; }
        public bool Hidden { get; set; }
        /// <summary>The choices of a setting that has a list of them; empty for a number.</summary>
        public List<KeyValuePair<uint, string>> Options { get; } = new List<KeyValuePair<uint, string>>();
        public uint Min { get; set; }
        public uint Max { get; set; } = uint.MaxValue;
        public uint Increment { get; set; } = 1;
        public string Units { get; set; }
        /// <summary>The value plugged in and on battery; null when Windows has none for that source.</summary>
        public uint? Ac { get; set; }
        public uint? Dc { get; set; }
        public uint? DefaultAc { get; set; }
        public uint? DefaultDc { get; set; }
    }

    public enum PowerSettingFilter { Visible, All, Hidden, Modified }

    /// <summary>The rules of the plan editor: what the Simple view's idle timers step through, what the table shows under each
    /// filter and a search, and how a typed number is brought into the setting's range.</summary>
    public static class PowerSettingLogic
    {
        /// <summary>Turn off the screen, sleep and hibernate after: the settings the Simple view shows, and the table lists first (3832B+C).</summary>
        public static readonly (Guid Group, Guid Id)[] IdleTimers =
        {
            (new Guid("7516b95f-f776-4464-8c53-06167f40cc99"), new Guid("3c0bc021-c8a8-4e07-a973-6b14cbcb2b7e")),
            (new Guid("238c9fa8-0aad-41ed-83f4-97be242c8f20"), new Guid("29f6c1db-86da-48c5-9fdb-f2b67b1f44da")),
            (new Guid("238c9fa8-0aad-41ed-83f4-97be242c8f20"), new Guid("9d7815a6-7ee4-497e-8888-515a05f02364")),
        };

        private static readonly uint[] TimerSeconds = { 60, 300, 600, 900, 1800, 3600 };

        /// <summary>The steps of an idle timer, in seconds: 1, 5, 10, 15, 30 minutes, an hour, then never (0). A value the plan has
        /// that is none of these gets a step of its own, so what Windows has is always shown.</summary>
        public static List<uint> TimerSteps(uint current)
        {
            var steps = new List<uint>(TimerSeconds);
            if (current != 0 && !steps.Contains(current)) steps.Add(current);
            steps.Sort();
            steps.Add(0);
            return steps;
        }

        /// <summary>The label of a timer step as an English format and its number, for the caller to translate: "{0} min" and 5.</summary>
        public static (string Format, uint Number) TimerLabel(uint seconds)
        {
            if (seconds == 0) return ("Never", 0);
            if (seconds % 3600 == 0) return ("{0} h", seconds / 3600);
            if (seconds % 60 == 0) return ("{0} min", seconds / 60);
            return ("{0} s", seconds);
        }

        /// <summary>Differs from Windows' own value; the on-battery value counts only on a PC with a battery.</summary>
        public static bool IsModified(PowerSetting s, bool battery) =>
            (s.Ac.HasValue && s.DefaultAc.HasValue && s.Ac != s.DefaultAc) || (battery && s.Dc.HasValue && s.DefaultDc.HasValue && s.Dc != s.DefaultDc);

        public static bool Show(PowerSetting s, PowerSettingFilter filter, string search, bool battery)
        {
            bool byFilter = filter == PowerSettingFilter.All
                || (filter == PowerSettingFilter.Visible && !s.Hidden)
                || (filter == PowerSettingFilter.Hidden && s.Hidden)
                || (filter == PowerSettingFilter.Modified && IsModified(s, battery));
            return byFilter && (string.IsNullOrWhiteSpace(search)
                || s.Name.IndexOf(search.Trim(), StringComparison.CurrentCultureIgnoreCase) >= 0
                || s.GroupName.IndexOf(search.Trim(), StringComparison.CurrentCultureIgnoreCase) >= 0);
        }

        /// <summary>The settings grouped for the table: the idle timers first under <paramref name="idleName"/>, then Windows' own
        /// groups by name; a group with nothing left to show is left out.</summary>
        public static List<(string Name, List<PowerSetting> Settings)> Grouped(IEnumerable<PowerSetting> shown, string idleName)
        {
            var list = shown.ToList();
            var groups = new List<(string, List<PowerSetting>)>();
            var idle = IdleTimers.Select(t => list.FirstOrDefault(s => s.Group == t.Group && s.Id == t.Id)).Where(s => s != null).ToList();
            if (idle.Count > 0) groups.Add((idleName, idle));
            groups.AddRange(list.Where(s => !idle.Contains(s)).GroupBy(s => s.Group).Select(g => (g.First().GroupName, g.ToList())).OrderBy(g => g.Item1, StringComparer.CurrentCultureIgnoreCase));
            return groups;
        }

        /// <summary>A typed number, kept inside the setting's range and on one of its steps.</summary>
        public static uint Snap(PowerSetting s, uint value)
        {
            if (value < s.Min) return s.Min;
            if (value > s.Max) return s.Max;
            uint step = Math.Max(1, s.Increment);
            return s.Min + (value - s.Min) / step * step;
        }
    }

    public static class PowerSettings
    {
        private const string Root = @"SYSTEM\CurrentControlSet\Control\Power\PowerSettings";
        private const uint Success = 0;
        private const uint MoreData = 234;

        [DllImport("powrprof.dll")]
        private static extern uint PowerReadFriendlyName(IntPtr root, IntPtr scheme, IntPtr group, IntPtr setting, byte[] buffer, ref uint size);

        [DllImport("powrprof.dll")]
        private static extern uint PowerReadACValueIndex(IntPtr root, ref Guid scheme, ref Guid group, ref Guid setting, out uint value);

        [DllImport("powrprof.dll")]
        private static extern uint PowerReadDCValueIndex(IntPtr root, ref Guid scheme, ref Guid group, ref Guid setting, out uint value);

        [DllImport("powrprof.dll")]
        private static extern uint PowerReadACValue(IntPtr root, ref Guid scheme, ref Guid group, ref Guid setting, out uint type, byte[] buffer, ref uint size);

        [DllImport("powrprof.dll")]
        private static extern uint PowerReadACDefaultIndex(IntPtr root, ref Guid scheme, ref Guid group, ref Guid setting, out uint value);

        [DllImport("powrprof.dll")]
        private static extern uint PowerReadDCDefaultIndex(IntPtr root, ref Guid scheme, ref Guid group, ref Guid setting, out uint value);

        [DllImport("powrprof.dll")]
        private static extern uint PowerWriteACValueIndex(IntPtr root, ref Guid scheme, ref Guid group, ref Guid setting, uint value);

        [DllImport("powrprof.dll")]
        private static extern uint PowerWriteDCValueIndex(IntPtr root, ref Guid scheme, ref Guid group, ref Guid setting, uint value);

        [DllImport("powrprof.dll")]
        private static extern uint PowerReadValueMin(IntPtr root, ref Guid group, ref Guid setting, out uint value);

        [DllImport("powrprof.dll")]
        private static extern uint PowerReadValueMax(IntPtr root, ref Guid group, ref Guid setting, out uint value);

        [DllImport("powrprof.dll")]
        private static extern uint PowerReadValueIncrement(IntPtr root, ref Guid group, ref Guid setting, out uint value);

        [DllImport("powrprof.dll")]
        private static extern uint PowerReadValueUnitsSpecifier(IntPtr root, ref Guid group, ref Guid setting, byte[] buffer, ref uint size);

        [DllImport("powrprof.dll")]
        private static extern uint PowerReadPossibleFriendlyName(IntPtr root, ref Guid group, ref Guid setting, uint index, byte[] buffer, ref uint size);

        [DllImport("powrprof.dll")]
        private static extern uint PowerReadSettingAttributes(IntPtr group, IntPtr setting);

        /// <summary>Seconds without input before Windows turns the screens off, by the active plan and the power source in
        /// use; 0 is never. Null when Windows does not say. A fifth of a millisecond, so fine on the UI thread.</summary>
        public static uint? ScreenOffSeconds()
        {
            Guid? active = PowerPlans.Active();
            if (active == null) return null;
            Guid plan = active.Value, group = PowerSettingLogic.IdleTimers[0].Group, id = PowerSettingLogic.IdleTimers[0].Id;
            bool onBattery = System.Windows.Forms.SystemInformation.PowerStatus.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Offline;
            uint seconds;
            uint result = !onBattery
                ? PowerReadACValueIndex(IntPtr.Zero, ref plan, ref group, ref id, out seconds)
                : PowerReadDCValueIndex(IntPtr.Zero, ref plan, ref group, ref id, out seconds);
            return result == Success ? seconds : (uint?)null;
        }

        /// <summary>Every setting of a plan that Windows has a value for. Takes some tens of milliseconds, so call it off the UI thread.</summary>
        public static List<PowerSetting> Load(Guid plan)
        {
            var result = new List<PowerSetting>();
            Guid personality = Personality(plan);
            using (RegistryKey root = Registry.LocalMachine.OpenSubKey(Root))
            {
                foreach (string groupKey in root.GetSubKeyNames().Where(n => Guid.TryParse(n, out _)))
                {
                    Guid group = Guid.Parse(groupKey);
                    string groupName = Named(group, null, groupKey);
                    bool groupHidden = Hidden(group, null);
                    using (RegistryKey groupReg = root.OpenSubKey(groupKey))
                    {
                        foreach (string settingKey in groupReg.GetSubKeyNames().Where(n => Guid.TryParse(n, out _)))
                        {
                            Guid id = Guid.Parse(settingKey);
                            bool hasAc = PowerReadACValueIndex(IntPtr.Zero, ref plan, ref group, ref id, out uint ac) == Success;
                            bool hasDc = PowerReadDCValueIndex(IntPtr.Zero, ref plan, ref group, ref id, out uint dc) == Success;
                            if (!hasAc && !hasDc) continue;
                            bool defAc = PowerReadACDefaultIndex(IntPtr.Zero, ref personality, ref group, ref id, out uint acDefault) == Success;
                            bool defDc = PowerReadDCDefaultIndex(IntPtr.Zero, ref personality, ref group, ref id, out uint dcDefault) == Success;
                            var setting = new PowerSetting
                            {
                                Group = group, GroupName = groupName, Id = id, Name = Named(group, id, settingKey),
                                Hidden = groupHidden || Hidden(group, id),
                                Ac = hasAc ? ac : (uint?)null, Dc = hasDc ? dc : (uint?)null,
                                DefaultAc = defAc ? acDefault : (uint?)null, DefaultDc = defDc ? dcDefault : (uint?)null,
                            };
                            using (RegistryKey settingReg = groupReg.OpenSubKey(settingKey))
                            {
                                // a setting with a list of choices has a numbered key for each; asking for the choices of a number returns its own name
                                foreach (uint index in settingReg.GetSubKeyNames().Select(n => uint.TryParse(n, out uint i) ? (uint?)i : null).Where(i => i.HasValue).Select(i => i.Value).OrderBy(i => i))
                                {
                                    string label = ReadString((byte[] b, ref uint n) => PowerReadPossibleFriendlyName(IntPtr.Zero, ref group, ref id, index, b, ref n));
                                    if (label.Length > 0) setting.Options.Add(new KeyValuePair<uint, string>(index, label));
                                }
                            }
                            if (setting.Options.Count == 0)
                            {
                                // a range Windows cannot give stays open (0 to the largest number), so a typed number is not forced to 0
                                if (PowerReadValueMin(IntPtr.Zero, ref group, ref id, out uint min) == Success) setting.Min = min;
                                if (PowerReadValueMax(IntPtr.Zero, ref group, ref id, out uint max) == Success) setting.Max = max;
                                if (PowerReadValueIncrement(IntPtr.Zero, ref group, ref id, out uint inc) == Success && inc > 0) setting.Increment = inc;
                                setting.Units = ReadString((byte[] b, ref uint n) => PowerReadValueUnitsSpecifier(IntPtr.Zero, ref group, ref id, b, ref n));
                            }
                            result.Add(setting);
                        }
                    }
                }
            }
            return result;
        }

        /// <summary>The plan a plan is made from (Power saver, Balanced or High performance), whose defaults Windows keeps; Balanced's when Windows does not say.</summary>
        public static Guid Personality(Guid plan)
        {
            Guid none = new Guid("fea3413e-7e05-4911-9a71-700331f1c294"), setting = new Guid("245d8541-3943-4422-b025-13a784f679b7");
            var buffer = new byte[16];
            uint size = 16;
            return PowerReadACValue(IntPtr.Zero, ref plan, ref none, ref setting, out _, buffer, ref size) == Success && size == 16
                ? new Guid(buffer) : new Guid("381b4222-f694-41f0-9685-ff5bb260df2e");
        }

        /// <summary>Writes one value of a plan; a change to the active plan is applied by activating it again. False (and logged) when Windows refuses.</summary>
        public static bool Write(Guid plan, PowerSetting setting, bool pluggedIn, uint value)
        {
            Guid group = setting.Group, id = setting.Id;
            uint err = pluggedIn
                ? PowerWriteACValueIndex(IntPtr.Zero, ref plan, ref group, ref id, value)
                : PowerWriteDCValueIndex(IntPtr.Zero, ref plan, ref group, ref id, value);
            if (err != Success)
            {
                ManagedShell.Common.Logging.ShellLogger.Warning($"Power plans: Windows would not set \"{setting.Name}\" (error {err}).");
                return false;
            }
            if (PowerPlans.Active() == plan) PowerPlans.SetActive(plan);
            return true;
        }

        private delegate uint Reader(byte[] buffer, ref uint size);

        private static string ReadString(Reader read)
        {
            uint size = 0;
            uint err = read(null, ref size);
            if ((err != Success && err != MoreData) || size == 0) return "";
            var buffer = new byte[size];
            if (read(buffer, ref size) != Success) return "";
            string text = Encoding.Unicode.GetString(buffer, 0, (int)Math.Min(size, (uint)buffer.Length));
            int end = text.IndexOf('\0');
            return (end >= 0 ? text.Substring(0, end) : text).Replace("\r\n", " ").Replace('\n', ' ').Trim();
        }

        /// <summary>The name Windows gives a group (setting null) or a setting; its id (the fallback) when Windows has none.</summary>
        private static string Named(Guid group, Guid? setting, string fallback)
        {
            IntPtr g = Marshal.AllocHGlobal(16), s = setting.HasValue ? Marshal.AllocHGlobal(16) : IntPtr.Zero;
            try
            {
                Marshal.StructureToPtr(group, g, false);
                if (setting.HasValue) Marshal.StructureToPtr(setting.Value, s, false);
                string name = ReadString((byte[] b, ref uint n) => PowerReadFriendlyName(IntPtr.Zero, IntPtr.Zero, g, s, b, ref n));
                return name.Length == 0 || Guid.TryParse(name, out _) ? fallback : name;
            }
            finally
            {
                Marshal.FreeHGlobal(g);
                if (s != IntPtr.Zero) Marshal.FreeHGlobal(s);
            }
        }

        /// <summary>Bit 0 of a setting's attributes hides it from Windows' own power options.</summary>
        private static bool Hidden(Guid group, Guid? setting)
        {
            IntPtr g = Marshal.AllocHGlobal(16), s = setting.HasValue ? Marshal.AllocHGlobal(16) : IntPtr.Zero;
            try
            {
                Marshal.StructureToPtr(group, g, false);
                if (setting.HasValue) Marshal.StructureToPtr(setting.Value, s, false);
                return (PowerReadSettingAttributes(g, s) & 1) == 1;
            }
            finally
            {
                Marshal.FreeHGlobal(g);
                if (s != IntPtr.Zero) Marshal.FreeHGlobal(s);
            }
        }
    }
}
