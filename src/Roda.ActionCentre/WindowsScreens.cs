// Roda addition (25 Dec 2026, 4276A; screens off and on 4316A). Licensed under the Apache License 2.0, like the rest of this tree.
// The screens as Windows has them, read and set. Places, resolutions and refresh rates go to Windows in one call, so they
// change together or not at all. Scale has no official call: how it is read and set, and that a change goes in as one list
// of all the screens, follow DisplayProfileManager (MIT, see THIRD-PARTY-NOTICES.md).

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;
using static Roda.ActionCentre.DisplayConfig;

namespace Roda.ActionCentre
{
    public sealed class WindowsScreens : IScreenControl
    {
        /// <summary>One picture on the desktop and the outputs it goes to: more than one when two screens show the same.</summary>
        internal sealed record Picture(string Id, string Name, string Device, List<int> Paths);

        /// <summary>A screen that is connected and not in use, with one of the ways to it.</summary>
        internal sealed record Idle(string Id, string Name, PATH Path);

        /// <summary>All that Windows has: Possible is every way a picture can go to a connected screen.</summary>
        internal sealed record Seen(PATH[] Paths, MODE[] Modes, List<Picture> Pictures, List<Idle> Off, PATH[] Possible);

        public List<LiveScreen> Read()
        {
            if (Look() is not { } active) return null;
            var screens = new List<LiveScreen>();
            foreach (Picture picture in active.Pictures)
            {
                PATH path = active.Paths[picture.Paths[0]];
                if (path.source.modeIndex >= active.Modes.Length) return null;
                MODE at = active.Modes[path.source.modeIndex];
                int hz = CurrentHz(picture.Device);
                (List<int> scales, int scale) = Scale(path);
                List<ScreenMode> modes = Modes(picture.Device);
                var now = new ScreenMode(at.width, at.height, hz);
                if (!modes.Contains(now)) modes.Add(now);
                screens.Add(new LiveScreen(new ScreenState(picture.Id, picture.Name, at.x, at.y, at.width, at.height, hz, scale, Hdr(path.target)) { Turn = (int)path.target.rotation }, modes, scales, picture.Paths.Count > 1));
            }
            foreach (Idle idle in active.Off)
            {
                ScreenMode own = OwnMode(idle.Path.target);
                screens.Add(new LiveScreen(new ScreenState(idle.Id, idle.Name, 0, 0, own.Width, own.Height, own.Hz, 0, null) { Off = true }, new List<ScreenMode> { own }, new List<int>()));
            }
            return screens;
        }

        public int Place(IReadOnlyList<ScreenState> screens)
        {
            if (Look() is not { } seen || Build(seen, screens, CurrentHz) is not { } asked) return ERROR_GEN_FAILURE;
            uint allow = 0;
            int error = Set(asked.Paths, asked.Modes, SDC_VALIDATE);
            if (error != 0 && asked.SwitchedOn)   // better on with a timing Windows finds itself than dark
            {
                allow = SDC_ALLOW_CHANGES;
                error = Set(asked.Paths, asked.Modes, SDC_VALIDATE | allow);
            }
            return error != 0 ? error : Set(asked.Paths, asked.Modes, SDC_APPLY | allow);
        }

        /// <summary>The list for Windows: only the screens that are to be on, since one that is not in it goes off. Null when it cannot be
        /// made: a screen in use that <paramref name="screens"/> does not know, one that is wanted and not connected, or none to be on.</summary>
        internal static (PATH[] Paths, MODE[] Modes, bool SwitchedOn)? Build(Seen seen, IReadOnlyList<ScreenState> screens, Func<string, int> currentHz)
        {
            var paths = new List<PATH>();
            var modes = new MODE[seen.Modes.Length + screens.Count];
            int used = 0;
            var moved = new Dictionary<uint, uint>();   // a mode's place in Windows' list, and in ours
            uint Take(uint index)
            {
                if (index >= seen.Modes.Length) return NO_MODE;
                if (!moved.TryGetValue(index, out uint at))
                {
                    moved[index] = at = (uint)used++;
                    Array.Copy(seen.Modes, index, modes, at, 1);   // whole: see MODE
                }
                return at;
            }

            foreach (Picture picture in seen.Pictures)
            {
                ScreenState wanted = screens.FirstOrDefault(s => s.Id == picture.Id);
                if (wanted == null) return null;
                if (wanted.Off) continue;
                uint index = Take(seen.Paths[picture.Paths[0]].source.modeIndex);
                if (index == NO_MODE) return null;
                ref MODE mode = ref modes[index];
                bool resized = mode.width != wanted.Width || mode.height != wanted.Height;
                bool newTiming = resized || currentHz(picture.Device) != wanted.Hz;
                foreach (int i in picture.Paths)
                {
                    PATH path = seen.Paths[i];
                    path.source.modeIndex = index;
                    path.target.modeIndex = newTiming ? NO_MODE : Take(path.target.modeIndex);
                    if (newTiming) AskFor(ref path.target, wanted.Hz);
                    if (resized) path.target.scaling = SCALING_PREFERRED;
                    paths.Add(path);
                }
                (mode.width, mode.height, mode.x, mode.y) = (wanted.Width, wanted.Height, wanted.X, wanted.Y);
            }

            bool switchedOn = false;
            foreach (ScreenState wanted in screens.Where(s => !s.Off && !seen.Pictures.Exists(p => p.Id == s.Id)))
            {
                if (seen.Off.Find(o => o.Id == wanted.Id) is not { } idle) return null;
                int way = Array.FindIndex(seen.Possible, p => SameTarget(p, idle.Path) && !paths.Exists(taken => taken.source.id == p.source.id && taken.source.adapter.Equals(p.source.adapter)));
                if (way < 0) return null;   // the graphics card has no picture left for it
                PATH path = seen.Possible[way];
                path.flags |= PATH_ACTIVE;
                path.source.modeIndex = (uint)used;
                path.target.modeIndex = NO_MODE;
                AskFor(ref path.target, wanted.Hz);
                path.target.scaling = SCALING_PREFERRED;
                path.target.rotation = wanted.Turn == 0 ? UPRIGHT : (uint)wanted.Turn;
                modes[used++] = new MODE { infoType = SOURCE_MODE, id = path.source.id, adapter = path.source.adapter, width = wanted.Width, height = wanted.Height, pixelFormat = BITS_32, x = wanted.X, y = wanted.Y };
                paths.Add(path);
                switchedOn = true;
            }
            if (paths.Count == 0) return null;
            Array.Resize(ref modes, used);
            return (paths.ToArray(), modes, switchedOn);
        }

        /// <summary>Windows finds the screen's own timing nearest to the rate, and refuses when there is none.</summary>
        private static void AskFor(ref TARGET target, int hz)
        {
            target.refresh = new RATIONAL { numerator = (uint)hz, denominator = 1 };
            target.scanLineOrdering = PROGRESSIVE;
        }

        public int LightAll() => SetDisplayConfig(0, null, 0, null, SDC_APPLY | SDC_TOPOLOGY_EXTEND);

        public int PlaceSaved() => SetDisplayConfig(0, null, 0, null, SDC_APPLY | SDC_USE_DATABASE_CURRENT);

        public int Save() => Active() is { } active ? Set(active.Paths, active.Modes, SDC_APPLY | SDC_SAVE_TO_DATABASE) : ERROR_GEN_FAILURE;

        public int SetScale(string id, int percent)
        {
            if (Find(id) is not { } path) return ScreenChange.AccessDenied;   // it was there a moment ago: worth another try, as when Windows refuses all
            var asked = new SCALE_GET { header = Header(GET_SCALE, Marshal.SizeOf<SCALE_GET>(), path.source.adapter, path.source.id) };
            int error = DisplayConfigGetDeviceInfo(ref asked);
            if (error != 0) return error;
            if (!Scales(asked.min, asked.now, asked.max).Offered.Contains(percent)) return ERROR_NOT_SUPPORTED;
            var set = new VALUE { header = Header(SET_SCALE, Marshal.SizeOf<VALUE>(), path.source.adapter, path.source.id), value = Array.IndexOf(ScaleSteps, percent) + asked.min };
            error = DisplayConfigSetDeviceInfo(ref set);
            return error != 0 ? error : Scale(path).Now == percent ? 0 : ERROR_GEN_FAILURE;
        }

        public int SetHdr(string id, bool on)
        {
            if (Find(id) is not { } path) return ScreenChange.AccessDenied;
            var info = new WindowsScreenColours.ADVANCED_COLOR_2 { header = Header(15, Marshal.SizeOf<WindowsScreenColours.ADVANCED_COLOR_2>(), path.target.adapter, path.target.id) };
            int question = WindowsScreenColours.DisplayConfigGetDeviceInfo(ref info) == 0 ? SET_HDR : SET_ADVANCED_COLOUR;
            var set = new VALUE { header = Header(question, Marshal.SizeOf<VALUE>(), path.target.adapter, path.target.id), value = on ? 1 : 0 };
            return DisplayConfigSetDeviceInfo(ref set);
        }

        // ---- which screen is which ----

        /// <summary>Only a screen that is on.</summary>
        private static PATH? Find(string id)
        {
            if (Look() is not { } seen) return null;
            Picture picture = seen.Pictures.Find(p => p.Id == id);
            return picture == null ? null : seen.Paths[picture.Paths[0]];
        }

        /// <summary>Null when Windows does not say.</summary>
        private static Seen Look()
        {
            if (Active() is not { } active || Possible() is not { } possible) return null;
            string[] devices = active.Paths.Select(Device).ToArray();
            var monitors = active.Paths.Select((p, i) => Monitor(p, devices[i] ?? "")).ToList();
            var off = possible.Where(p => !active.Paths.Any(a => SameTarget(a, p))).GroupBy(p => (p.target.adapter, p.target.id)).Select(g => g.First())
                .Select(p => (Path: p, Monitor: Monitor(p, ""))).Where(o => o.Monitor.Path != "").ToList();   // no path: a connector the driver calls connected, with no monitor
            // on and off together, so that a screen is the same one whether its twin is on or off
            List<string> ids = Identities(monitors.Concat(off.Select(o => o.Monitor)).Select(m => (m.Path, Edid(m.Path))).ToList());
            List<Picture> pictures = Enumerable.Range(0, devices.Length).Where(i => devices[i] != null).GroupBy(i => devices[i])
                .Select(g => new Picture(string.Join(" + ", g.Select(i => ids[i])), string.Join(" + ", g.Select(i => monitors[i].Name)), g.Key, g.ToList())).ToList();
            return new Seen(active.Paths, active.Modes, pictures, off.Select((o, i) => new Idle(ids[devices.Length + i], o.Monitor.Name, o.Path)).ToList(), possible);
        }

        private static bool SameTarget(PATH a, PATH b) => a.target.id == b.target.id && a.target.adapter.Equals(b.target.adapter);

        /// <summary>Each monitor's own identity: maker, model and serial number from what the monitor tells about itself, so it is the
        /// same screen on another cable. One that gives no serial number is known by where it is connected as well, always, so that it
        /// does not become another screen when its twin is pulled out. So are two that give the same number.</summary>
        internal static List<string> Identities(IReadOnlyList<(string Path, byte[] Edid)> monitors)
        {
            List<string> own = monitors.Select(m => OwnIdentity(m.Edid)).ToList();
            return monitors.Select((m, i) => own[i] == null || own.Count(o => o == own[i]) > 1 ? m.Path : own[i]).ToList();
        }

        /// <summary>Null when there is no serial number in it.</summary>
        private static string OwnIdentity(byte[] edid)
        {
            if (edid == null || edid.Length < 128) return null;
            string serial = "";
            string id = Convert.ToHexString(edid, 8, 8);   // maker, model and serial number
            for (int at = 54; at <= 108; at += 18)   // four blocks of text and timings; the serial number as text has the mark FF
                if (edid[at] == 0 && edid[at + 1] == 0 && edid[at + 3] == 0xFF) serial += Encoding.ASCII.GetString(edid, at + 5, 13).Trim();
            return serial == "" && BitConverter.ToUInt32(edid, 12) is 0 or 0x01010101 ? null : $"{id} {serial}";   // 01010101: what makers put for none
        }

        private static byte[] Edid(string monitorPath)
        {
            string[] part = monitorPath.Split('#');   // \\?\DISPLAY#GSM5B08#5&2d2b6b37&0&UID4353#{...}
            if (part.Length < 3) return null;
            using RegistryKey key = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Enum\DISPLAY\{part[1]}\{part[2]}\Device Parameters");
            return key?.GetValue("EDID") as byte[];
        }

        // ---- resolution and refresh rate ----

        private static List<ScreenMode> Modes(string device)
        {
            var modes = new HashSet<ScreenMode>();
            var mode = NewDevMode();
            for (int i = 0; EnumDisplaySettingsEx(device, i, ref mode, 0); i++)
                if (mode.bitsPerPixel == 32 && (mode.displayFlags & DM_INTERLACED) == 0) modes.Add(new ScreenMode(mode.width, mode.height, mode.hz));
            return modes.ToList();
        }

        /// <summary>The resolution and rate a screen asks for itself: all that can be read of one that is off.</summary>
        private static ScreenMode OwnMode(TARGET target)
        {
            var asked = new PREFERRED { header = Header(GET_PREFERRED, Marshal.SizeOf<PREFERRED>(), target.adapter, target.id) };
            return DisplayConfigGetDeviceInfo(ref asked) == 0 && asked.width > 0 && asked.refresh.denominator > 0
                ? new ScreenMode(asked.width, asked.height, (int)Math.Round((double)asked.refresh.numerator / asked.refresh.denominator)) : new ScreenMode(1920, 1080, 60);
        }

        private static int CurrentHz(string device)
        {
            var mode = NewDevMode();
            return EnumDisplaySettingsEx(device, ENUM_CURRENT_SETTINGS, ref mode, 0) ? mode.hz : 0;
        }

        private static DEVMODE NewDevMode() => new DEVMODE { size = (ushort)Marshal.SizeOf<DEVMODE>() };

        private static int Set(PATH[] paths, MODE[] modes, uint flags) => SetDisplayConfig((uint)paths.Length, paths, (uint)modes.Length, modes, SDC_USE_SUPPLIED_DISPLAY_CONFIG | flags);

        // ---- scale ----

        private static readonly int[] ScaleSteps = { 100, 125, 150, 175, 200, 225, 250, 300, 350, 400, 450, 500 };

        private static (List<int> Offered, int Now) Scale(PATH path)
        {
            var asked = new SCALE_GET { header = Header(GET_SCALE, Marshal.SizeOf<SCALE_GET>(), path.source.adapter, path.source.id) };
            return DisplayConfigGetDeviceInfo(ref asked) == 0 ? Scales(asked.min, asked.now, asked.max) : Scales(1, 0, 0);
        }

        /// <summary>Windows counts scales as steps up and down from the one it recommends for the screen; the lowest is 100 %. An
        /// answer that does not fit the steps we know gives none, and 0 for the scale.</summary>
        internal static (List<int> Offered, int Now) Scales(int min, int now, int max)
        {
            int recommended = -min;
            if (min > 0 || max < 0 || recommended + max >= ScaleSteps.Length) return (new List<int>(), 0);
            return (ScaleSteps.Take(recommended + max + 1).ToList(), ScaleSteps[recommended + Math.Clamp(now, min, max)]);
        }

        // ---- HDR ----

        /// <summary>Null when the screen has none, or Windows does not let it be used. The newer question first (Windows 11).</summary>
        private static bool? Hdr(TARGET target)
        {
            var info2 = new WindowsScreenColours.ADVANCED_COLOR_2 { header = Header(15, Marshal.SizeOf<WindowsScreenColours.ADVANCED_COLOR_2>(), target.adapter, target.id) };
            if (WindowsScreenColours.DisplayConfigGetDeviceInfo(ref info2) == 0)
                return (info2.value & HDR_SUPPORTED) != 0 && (info2.value & LIMITED) == 0 ? (info2.value & HDR_ON) != 0 : null;
            var info = new WindowsScreenColours.ADVANCED_COLOR { header = Header(9, Marshal.SizeOf<WindowsScreenColours.ADVANCED_COLOR>(), target.adapter, target.id) };
            if (WindowsScreenColours.DisplayConfigGetDeviceInfo(ref info) != 0) return null;
            return (info.value & ADVANCED_SUPPORTED) != 0 && (info.value & LIMITED) == 0 ? (info.value & ADVANCED_ON) != 0 : null;
        }

        private const uint ADVANCED_SUPPORTED = 1, ADVANCED_ON = 2, LIMITED = 8, HDR_SUPPORTED = 16, HDR_ON = 32;
        private const int GET_PREFERRED = 3, GET_SCALE = -3, SET_SCALE = -4, SET_ADVANCED_COLOUR = 10, SET_HDR = 16;

        private const uint SDC_USE_DATABASE_CURRENT = 0x0F, SDC_USE_SUPPLIED_DISPLAY_CONFIG = 0x20, SDC_VALIDATE = 0x40, SDC_APPLY = 0x80, SDC_SAVE_TO_DATABASE = 0x200, SDC_ALLOW_CHANGES = 0x400, SDC_TOPOLOGY_EXTEND = 4;
        private const uint NO_MODE = 0xFFFFFFFF, PROGRESSIVE = 1, SCALING_PREFERRED = 128, PATH_ACTIVE = 1, UPRIGHT = 1, SOURCE_MODE = 1, BITS_32 = 4;
        private const uint DM_INTERLACED = 2;
        private const int ENUM_CURRENT_SETTINGS = -1, ERROR_GEN_FAILURE = 31, ERROR_NOT_SUPPORTED = 50;

        [StructLayout(LayoutKind.Sequential)] private struct SCALE_GET { public HEADER header; public int min, now, max; }
        // the screen's own timing: only the refresh rate has a name here
        [StructLayout(LayoutKind.Explicit, Size = 80)] private struct PREFERRED { [FieldOffset(0)] public HEADER header; [FieldOffset(20)] public int width; [FieldOffset(24)] public int height; [FieldOffset(48)] public RATIONAL refresh; }
        [StructLayout(LayoutKind.Sequential)] private struct VALUE { public HEADER header; public int value; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DEVMODE
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string deviceName;
            public ushort specVersion, driverVersion, size, driverExtra;
            public uint fields;
            public int x, y;
            public uint orientation, fixedOutput;
            public short color, duplex, yResolution, ttOption, collate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string formName;
            public ushort logPixels;
            public uint bitsPerPixel;
            public int width, height;
            public uint displayFlags;
            public int hz;
            public uint icmMethod, icmIntent, mediaType, ditherType, reserved1, reserved2, panningWidth, panningHeight;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "EnumDisplaySettingsExW")] private static extern bool EnumDisplaySettingsEx(string device, int number, ref DEVMODE mode, uint flags);
        [DllImport("user32.dll")] private static extern int SetDisplayConfig(uint paths, [In] PATH[] path, uint modes, [In] MODE[] mode, uint flags);
        [DllImport("user32.dll")] private static extern int DisplayConfigGetDeviceInfo(ref SCALE_GET info);
        [DllImport("user32.dll")] private static extern int DisplayConfigGetDeviceInfo(ref PREFERRED info);
        [DllImport("user32.dll")] private static extern int DisplayConfigSetDeviceInfo(ref VALUE info);
    }
}
