// Roda addition (new file, 6 Dec 2026). Licensed under the Apache License 2.0. Desktop build only.
// The control channel's commands (1804A); run on Roda's window thread by ControlServer (ControlChannel.cs).

#if !RODAPE
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Roda.Common;
using Roda.ActionCentre;

namespace Roda
{
    internal static class ControlCommands
    {
        internal static readonly string[] Names = { "status", "quit", "restart", "windows", "panel", "appbar", "machines", "settingsmenu", "desktops", "timers", "alert", "picture", "log", "setting" };

        internal static object Run(string cmd, IDictionary<string, string> args, ControlServer server)
        {
            switch (cmd)
            {
                case "status": return Status(server);
                case "windows": return Windows();
                case "panel": return Panel(Arg(args, "action", "state"));
                case "appbar": return AppBarCmd(Arg(args, "action", "state"));
                case "machines": return MachinesCmd(Arg(args, "action", "state"));   // 7 Dec 2026, 1930A
                case "settingsmenu": return SettingsMenuCmd(Arg(args, "action", "state"), Arg(args, "text", ""));   // 7 Dec 2026, 2040A
                case "desktops": return DesktopsCmd(args);   // 7 Dec 2026, 2195A
                case "timers": return TimersCmd(args);   // 7 Dec 2026, 2170A
                case "alert": return AlertCmd(args);
                case "picture": return Picture(Arg(args, "target", Arg(args, "action", "panel")));
                case "log": return Log(int.TryParse(Arg(args, "lines", "40"), out int n) ? n : 40, Arg(args, "errors", "false") == "true");
                case "setting": return SettingCmd(args);
                default: throw new ControlException($"Unknown command \"{cmd}\". Commands: {string.Join(", ", Names)}.");
            }
        }

        private static string Arg(IDictionary<string, string> args, string name, string fallback) =>
            args.TryGetValue(name, out string v) && !string.IsNullOrWhiteSpace(v) ? v.Trim() : fallback;

        private static ActionCentreHost Host => ActionCentreHost.Instance
            ?? throw new ControlException("The action centre is off (Roda Settings, Menu bar, \"Action Center\").");

        private static object Status(ControlServer server)
        {
            ActionCentreHost h = ActionCentreHost.Instance;
            var app = System.Windows.Application.Current;
            return new
            {
                pid = Environment.ProcessId,
                version = Assembly.GetEntryAssembly()?.GetName().Version?.ToString(),
                build = Environment.Is64BitProcess ? "x64" : "x86",
                ready = app != null && app.Windows.OfType<System.Windows.Window>().Any(w => w.IsVisible),
                uptimeSeconds = (int)server.Uptime.TotalSeconds,
                theme = Settings.Instance.Theme,
                exe = Environment.ProcessPath,
                actionCentre = h == null ? null : new
                {
                    panelShown = h.PanelShown,
                    pinned = h.Pinned,
                    panel = Rect(h.PanelBounds),
                    alerts = h.Center.Active.Count,
                    held = h.Center.HeldCount,
                    doNotDisturb = new { manual = h.Center.Dnd.Manual, fullscreen = h.Center.Dnd.Fullscreen, screenSharing = h.Center.Dnd.ScreenSharing },
                    fullscreenWindows = h.FullscreenWindows.Select(r => Rect(r)).ToList(),
                },
                appBar = AppBarState(AppBarHost.Instance),
                screens = Screens(),
            };
        }

        private static object Screens() => System.Windows.Forms.Screen.AllScreens.Select((s, i) => new
        {
            index = i,
            name = s.DeviceName,
            primary = s.Primary,
            bounds = Rect(s.Bounds),
            workArea = Rect(s.WorkingArea),
        }).ToList();

        private static object Rect(System.Drawing.Rectangle? r) =>
            r is System.Drawing.Rectangle v ? new { x = v.X, y = v.Y, width = v.Width, height = v.Height } : null;

        private static object Windows()
        {
            uint own = (uint)Environment.ProcessId;
            var list = new List<object>();
            EnumWindows((h, l) =>
            {
                GetWindowThreadProcessId(h, out uint pid);
                if (pid != own || !IsWindowVisible(h)) return true;
                GetWindowRect(h, out RECT r);
                var title = new StringBuilder(256); GetWindowText(h, title, 256);
                var cls = new StringBuilder(256); GetClassName(h, cls, 256);
                list.Add(new
                {
                    hwnd = h.ToInt64(),
                    title = title.ToString(),
                    @class = cls.ToString(),
                    rect = Rect(System.Drawing.Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom)),
                });
                return true;
            }, IntPtr.Zero);
            return new { windows = list, screens = Screens() };
        }

        private static object Panel(string action)
        {
            ActionCentreHost h = Host;
            switch (action.ToLowerInvariant())
            {
                case "open": h.OpenPanel(); break;
                case "close": h.ClosePanel(); break;
                case "pin": h.SetPinned(true); break;
                case "unpin": h.SetPinned(false); break;
                case "state": break;
                default: throw new ControlException("panel: open, close, pin, unpin or state.");
            }
            return new { panelShown = h.PanelShown, pinned = h.Pinned, note = action == "open" || action == "close" ? "the panel slides for about 0.2 seconds" : null };
        }

        // The action centre's timers (7 Dec 2026, 2170A-2184A): open [tab=timer|stopwatch|alarms] [egg=true], close,
        // start length=8 [name=Soft egg], stopwatch (starts or pauses it), lap, or state.
        private static object TimersCmd(IDictionary<string, string> args)
        {
            ActionCentreHost h = Host;
            var t = Roda.Clock.ClockHub.Timers;
            string action = Arg(args, "action", "state").ToLowerInvariant();
            switch (action)
            {
                case "open": h.ShowTimersTab(Arg(args, "tab", "timer"), Arg(args, "egg", "false") == "true"); break;
                case "close": h.ClosePanel(); break;
                case "start":
                    if (!Roda.Clock.ClockRequests.TryLength(Arg(args, "length", ""), out TimeSpan length))
                        throw new ControlException("timers start: length=25 (min), 1:30, 90s or 2h.");
                    t.StartCountdown(length, Arg(args, "name", ""));
                    break;
                case "stopwatch": if (t.StopwatchRunning) t.PauseStopwatch(); else t.StartStopwatch(); break;
                case "lap": t.Lap(); break;
                case "state": break;
                default: throw new ControlException("timers: open, close, start, stopwatch, lap or state.");
            }
            var block = h.TimersBlockState;
            return new
            {
                panelShown = h.PanelShown,
                blockOpen = block.Open,
                tab = block.Tab,
                timers = t.Countdowns.Select(c => new { title = c.Title, running = c.Running }).ToList(),
                stopwatch = new { running = t.StopwatchRunning, laps = t.Laps.Count },
            };
        }

        // The app bar (6 Dec 2026, 1798A): open, close, pin, unpin or state; the state lists its lines.
        private static object AppBarCmd(string action)
        {
            AppBarHost h = AppBarHost.Instance
                ?? throw new ControlException("The app bar is off (Roda Settings, Taskbar, \"App bar\").");
            switch (action.ToLowerInvariant())
            {
                case "open": h.OpenPanel(); break;
                case "close": h.ClosePanel(); break;
                case "pin": h.SetPinned(true); break;
                case "unpin": h.SetPinned(false); break;
                case "state": break;
                default: throw new ControlException("appbar: open, close, pin, unpin or state.");
            }
            return AppBarState(h, withLines: true);
        }

        // The Machines menu (7 Dec 2026, 1930A): open, close or state. Opening only shows the menu; nothing is
        // started or stopped. "picture window:<menuWindow>" then takes its picture.
        private static object MachinesCmd(string action)
        {
            var control = Roda.Machines.MachinesHost.Control
                ?? throw new ControlException("The Machines menu is off (Roda Settings, Menu Bar, \"Machines\").");
            try
            {
                return control(action);
            }
            catch (ArgumentException ex)
            {
                throw new ControlException(ex.Message);
            }
        }

        // Virtual desktops (7 Dec 2026, 2195A-2202A): state (the list, window counts, what works on this Windows); the
        // menu bar's desktop list "menu open|close"; switch number=N; new; rename number=N name=...; close number=N;
        // move hwnd=H number=N; every hwnd=H on=true|false (the window); program hwnd=H on=true|false.
        private static object DesktopsCmd(IDictionary<string, string> args)
        {
            var service = Roda.VirtualDesktops.DesktopService.Instance
                ?? throw new ControlException("Virtual desktops are not started (no menu bar, app bar or RodaBar yet).");
            string action = Arg(args, "action", "state").ToLowerInvariant();
            Roda.VirtualDesktops.DesktopInfo Numbered()
            {
                if (!int.TryParse(Arg(args, "number", ""), out int n)) throw new ControlException("number=N is needed.");
                return service.Desktops.FirstOrDefault(d => d.Number == n) ?? throw new ControlException($"No desktop {n}.");
            }
            IntPtr Hwnd() => long.TryParse(Arg(args, "hwnd", ""), out long h) ? new IntPtr(h) : throw new ControlException("hwnd=H is needed.");
            bool On() => Arg(args, "on", "true") != "false";
            switch (action)
            {
                case "state":
                    var counts = service.WindowCounts();
                    return new
                    {
                        service = service.State(),
                        reachText = service.ReachText,
                        taskbarShowsAll = service.TaskbarShowsAllDesktops,
                        windows = service.Desktops.Select(d => new { d.Number, count = counts.TryGetValue(d.Id, out int c) ? c : 0 }).ToList(),
                    };
                case "menu":
                    var control = Roda.MenuBar.DesktopsHost.Control
                        ?? throw new ControlException("The desktop item is off (Roda Settings, Menu Bar, \"Desktop\").");
                    try { return control(Arg(args, "do", "state")); }
                    catch (ArgumentException ex) { throw new ControlException(ex.Message); }
                case "switch": return new { done = service.Switch(Numbered()), state = service.State() };
                case "new": return new { made = service.Create(switchTo: false)?.Number, state = service.State() };
                case "rename": return new { done = service.Rename(Numbered(), Arg(args, "name", "")), state = service.State() };
                case "close": return new { done = service.Close(Numbered()), state = service.State() };
                case "move": return new { done = service.MoveWindow(Hwnd(), Numbered()), desktop = service.DesktopInfoOf(Hwnd())?.Number };
                case "every": return new { done = service.SetWindowOnEveryDesktop(Hwnd(), On()), on = service.IsWindowOnEveryDesktop(Hwnd()) };
                case "program": return new { done = service.SetProgramOnEveryDesktop(Hwnd(), On()), on = service.IsProgramOnEveryDesktop(Hwnd()) };
                default: throw new ControlException("desktops: state, menu do=open|close|state, switch, new, rename, close, move, every, program.");
            }
        }

        // The Settings menu (7 Dec 2026, 2040A): open, close, state, "type text=..." for the search line, "submenu
        // text=System" to open a category. Nothing is launched.
        private static object SettingsMenuCmd(string action, string text)
        {
            var control = Roda.MenuBar.SettingsMenuHost.Control
                ?? throw new ControlException("The Settings menu is off (Roda Settings, Menu Bar, \"Settings\").");
            try
            {
                return control(action, text);
            }
            catch (ArgumentException ex)
            {
                throw new ControlException(ex.Message);
            }
        }

        private static object AppBarState(AppBarHost h, bool withLines = false)
        {
            if (h == null) return null;
            return new
            {
                panelShown = h.PanelShown,
                pinned = h.Pinned,
                panel = Rect(h.PanelBounds),
                strips = h.Strips.Select(r => Rect(r)).ToList(),
                lines = withLines
                    ? h.Lines.Select(l => (object)new { name = l.Name, pinned = l.IsPinned, windows = l.Windows.Count }).ToList()
                    : null,
                lineCount = h.Lines.Count,
            };
        }

        private const string TestKey = "test:";

        private static object AlertCmd(IDictionary<string, string> args)
        {
            ActionCentreHost h = Host;
            string action = Arg(args, "action", "post").ToLowerInvariant();
            if (action == "clear")
            {
                var tests = h.Center.Active.Where(a => a.Key != null && a.Key.StartsWith(TestKey)).ToList();
                foreach (Alert a in tests) h.Center.Dismiss(a.Id);
                return new { cleared = tests.Count };
            }
            if (action != "post") throw new ControlException("alert: post (title=..., message=..., colour=red|yellow|green|blue|neutral, urgency=normal|urgent) or clear.");
            if (!Enum.TryParse(Arg(args, "colour", Arg(args, "color", "yellow")), true, out AlertColour colour))
                throw new ControlException("colour: red, yellow, green, blue or neutral.");
            if (!Enum.TryParse(Arg(args, "urgency", "normal"), true, out AlertUrgency urgency))
                throw new ControlException("urgency: normal or urgent.");
            Alert posted = h.Center.Post(new Alert
            {
                Key = TestKey + Guid.NewGuid().ToString("N"),
                Source = "Test",
                Title = Arg(args, "title", "Test alert"),
                Message = Arg(args, "message", null),
                Colour = colour,
                Urgency = urgency,
            });
            return new { id = posted.Id, held = posted.Held, note = "test alerts are removed with: alert clear" };
        }

        private static object Picture(string target)
        {
            System.Drawing.Rectangle r;
            string t = target.ToLowerInvariant();
            if (t == "panel")
            {
                r = Host.PanelBounds ?? throw new ControlException("The panel is not open (panel open first).");
            }
            else if (t == "appbar")
            {
                AppBarHost ab = AppBarHost.Instance ?? throw new ControlException("The app bar is off.");
                r = ab.PanelBounds ?? throw new ControlException("The app bar is not open (appbar open first).");
            }
            else if (t == "screen" || t.StartsWith("screen:"))
            {
                var screens = System.Windows.Forms.Screen.AllScreens;
                int i = t == "screen" ? Array.FindIndex(screens, s => s.Primary) : int.Parse(t.Substring(7));
                if (i < 0 || i >= screens.Length) throw new ControlException($"screen: 0 to {screens.Length - 1}.");
                r = screens[i].Bounds;
            }
            else if (t.StartsWith("window:"))
            {
                var h = new IntPtr(long.Parse(t.Substring(7)));
                GetWindowThreadProcessId(h, out uint pid);
                if (pid != (uint)Environment.ProcessId) throw new ControlException("window: only Roda's own windows (see windows).");
                GetWindowRect(h, out RECT wr);
                r = System.Drawing.Rectangle.FromLTRB(wr.Left, wr.Top, wr.Right, wr.Bottom);
            }
            else if (t.StartsWith("rect:"))
            {
                int[] v = t.Substring(5).Split(',').Select(int.Parse).ToArray();
                if (v.Length != 4) throw new ControlException("rect:x,y,width,height");
                r = new System.Drawing.Rectangle(v[0], v[1], v[2], v[3]);
            }
            else throw new ControlException("picture: panel, appbar, screen, screen:N, window:<hwnd> or rect:x,y,width,height.");
            if (r.Width <= 0 || r.Height <= 0) throw new ControlException("Nothing to take a picture of (empty rectangle).");

            string dir = Path.Combine(Path.GetTempPath(), "Roda", "pictures");
            Directory.CreateDirectory(dir);
            string file = Path.Combine(dir, $"{DateTime.Now:yyyyMMdd-HHmmss-fff}-{Regex.Replace(t, "[^a-z0-9]+", "-")}.png");
            using (var bmp = new System.Drawing.Bitmap(r.Width, r.Height))
            {
                using (var g = System.Drawing.Graphics.FromImage(bmp)) g.CopyFromScreen(r.Location, System.Drawing.Point.Empty, r.Size);
                bmp.Save(file, System.Drawing.Imaging.ImageFormat.Png);
            }
            return new { file, rect = Rect(r), note = "what is on screen in that rectangle, other programs' windows included" };
        }

        private static object Log(int lines, bool errorsOnly)
        {
            var dir = new DirectoryInfo(RodaPaths.LogsFolder);
            FileInfo newest = dir.Exists
                ? dir.GetFiles("*.log").Where(f => !f.Name.Contains("Backup", StringComparison.OrdinalIgnoreCase)).OrderByDescending(f => f.LastWriteTime).FirstOrDefault()
                : null;
            if (newest == null) return new { file = (string)null, lines = new string[0] };
            var all = new List<string>();
            using (var fs = new FileStream(newest.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var sr = new StreamReader(fs))
            {
                string l;
                while ((l = sr.ReadLine()) != null) all.Add(l);
            }
            IEnumerable<string> pick = errorsOnly ? all.Where(l => Regex.IsMatch(l, "Error|Warning|Exception|Fatal", RegexOptions.IgnoreCase)) : all;
            return new { file = newest.FullName, lines = pick.TakeLast(Math.Clamp(lines, 1, 2000)).ToList() };
        }

        private static object SettingCmd(IDictionary<string, string> args)
        {
            Settings s = Settings.Instance;
            var props = typeof(Settings).GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(p => p.GetGetMethod() != null && p.GetSetMethod() != null && p.GetIndexParameters().Length == 0).ToList();   // public get and set (1869A: the old names' getters are private)
            string action = Arg(args, "action", "get").ToLowerInvariant();
            string name = Arg(args, "name", null);
            if (action == "list" || (action == "get" && name == null))
                return props.Select(p => new { name = p.Name, type = p.PropertyType.Name, value = Show(p.GetValue(s)) }).ToList();

            PropertyInfo prop = props.FirstOrDefault(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                ?? throw new ControlException($"No setting \"{name}\" (setting list).");
            if (action == "get") return new { name = prop.Name, value = Show(prop.GetValue(s)) };
            if (action != "set") throw new ControlException("setting: list, get name=..., set name=... value=...");

            string value = Arg(args, "value", null) ?? throw new ControlException("setting set needs value=...");
            object converted;
            try { converted = TypeDescriptor.GetConverter(prop.PropertyType).ConvertFromInvariantString(value); }
            catch (Exception ex) { throw new ControlException($"\"{value}\" is not a {prop.PropertyType.Name}: {ex.Message}"); }
            prop.SetValue(s, converted);
            return new { name = prop.Name, value = Show(prop.GetValue(s)) };
        }

        private static string Show(object v) => v switch
        {
            null => null,
            System.Collections.IEnumerable e when v is not string => string.Join(", ", e.Cast<object>()),
            _ => Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture),
        };

        #region Win32
        private delegate bool EnumProc(IntPtr h, IntPtr l);
        [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }
        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc f, IntPtr l);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        #endregion
    }
}
#endif
