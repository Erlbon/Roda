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
        internal static readonly string[] Names = { "status", "quit", "restart", "windows", "panel", "appbar", "machines", "settingsmenu", "desktops", "timers", "clock", "alert", "picture", "log", "setting", "ai", "settings", "menu", "featuredesktops", "fault", "parts", "rail" };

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
                // 10 Dec 2026 (2631A-2638A): the status panel's clock block, which the menu bar clock retired into:
                // menu, card, copy, fold, unfold or state
                case "clock": return Host.ClockBlockCommand(Arg(args, "action", "state").ToLowerInvariant())
                                     ?? throw new ControlException("clock: menu, card, copy, fold, unfold, month, close or state (and the panel must be built).");
                case "alert": return AlertCmd(args);
                // 2830 (14 Dec 2026): Roda's optional parts and their states; "canSwitchOff" is false for a part that is only told
                case "parts": return Roda.ActionCentre.PartList.Main.All
                    .Select(p => new { name = p.Name, state = p.State.ToString().ToLowerInvariant(), canSwitchOff = p.CanSwitchOff }).ToList();
                case "picture": return Picture(Arg(args, "target", Arg(args, "action", "panel")));
                case "log": return Log(int.TryParse(Arg(args, "lines", "40"), out int n) ? n : 40, Arg(args, "errors", "false") == "true");
                case "setting": return SettingCmd(args);
                case "ai":
                    // Roda addition (7 Dec 2026, 1981C): "targets" lists the AI windows Send to AI would use; "list" opens
                    // the Shift list at the mouse for testing (picking from it sends nothing)
                    switch (Arg(args, "action", "state"))
                    {
                        case "targets": return SendToAi.TargetsForControl();
                        case "list": return SendToAi.ShowListForControl(Arg(args, "title", ""));
                        // Connect/Disconnect against a file you name (a copy), never the client's own settings file:
                        // "preview" opens the change window, "connect"/"disconnect" write it as the page's yes would
                        case "preview":
                        case "connect":
                        case "disconnect": return AiFileCmd(Arg(args, "action", ""), Arg(args, "client", ""), Arg(args, "file", ""), Arg(args, "mode", "connect"));
                        default: return AiCmd();
                    }
                case "settings": return SettingsCmd(Arg(args, "page", ""), double.TryParse(Arg(args, "scroll", "-1"), out double sc) ? sc : -1);
                case "menu": return MenuCmd(Arg(args, "name", ""), Arg(args, "action", "open") != "close");
                // 16 Dec 2026: item=WiFi|Volume|Battery|Bluetooth|Brightness|Keyboard|Mouse|Search|Clipboard|Camera, action=open|close
                case "rail":
                    if (!Enum.TryParse(Arg(args, "item", ""), true, out BarObject railItem)) throw new ControlException("item=<" + string.Join("|", Enum.GetNames(typeof(BarObject))) + ">.");
                    return new { item = railItem.ToString(), how = Host.OpenRailItem(railItem, Arg(args, "action", "open") != "close") };
                case "featuredesktops": return FeatureDesktopsCmd(args);   // 2295A: was "aidesktop"
                default: throw new ControlException($"Unknown command \"{cmd}\". Commands: {string.Join(", ", Names)}.");
            }
        }

        /// <summary>Roda addition (7 Dec 2026; the AI desktop's "aidesktop" command made one for every kind when the AI
        /// desktop was folded into the feature desktops, 2295A): the feature desktops for testing. action=state
        /// (default): each one plugged in, with its screen, kind, layout, strip side, windows in order (the large one
        /// first), the AI icons, and the processes in efficiency mode. action=make screen=\\.\DISPLAY2 kind=ai|media|...,
        /// action=stop screen=..., action=layout screen=... name=front|grid|largewithstrip, action=side screen=...
        /// name=auto|side|bottom, action=menu screen=... which=desktop|layout|close (opens the bar's menus),
        /// action=bring hwnd=N (a click on its picture in the strip).</summary>
        private static object FeatureDesktopsCmd(IDictionary<string, string> args)
        {
            var host = Roda.FeatureDesktops.FeatureDesktopHost.Instance ?? throw new ControlException("The feature desktops are not started");
            string screen = Arg(args, "screen", "");
            Roda.FeatureDesktops.FeatureDesktop Desktop() =>
                host.PresentDesktops().FirstOrDefault(p => string.Equals(p.DeviceName, screen, StringComparison.OrdinalIgnoreCase)).Desktop
                ?? throw new ControlException("No feature desktop on " + screen);
            switch (Arg(args, "action", "state"))
            {
                case "make":
                    if (host.Make(screen, Arg(args, "kind", "ai")) == null)
                        throw new ControlException(host.WhyNot(host.PageScreens().FirstOrDefault(p => p.DeviceName == screen)?.MonitorId) ?? "That screen is not there");
                    break;
                case "stop": host.Unmake(Desktop().MonitorId); break;
                case "layout":
                    host.SetLayout(Desktop(), Enum.TryParse(Arg(args, "name", ""), true, out Roda.FeatureDesktops.FeatureLayout l) ? l : throw new ControlException("name is front, grid or largewithstrip"));
                    break;
                case "side":
                    host.SetStripSide(Desktop(), Enum.TryParse(Arg(args, "name", ""), true, out Roda.FeatureDesktops.StripSide sd) ? sd : throw new ControlException("name is auto, side or bottom"));
                    break;
                case "menu":
                    var bar = host.BarFor(Desktop()) ?? throw new ControlException("No bar is open there");
                    bar.OpenMenuForTest(Arg(args, "which", "desktop"));
                    break;
                case "bring": host.BringForward(long.TryParse(Arg(args, "hwnd", "0"), out long hw) ? hw : 0); break;
                case "state": break;
                default: throw new ControlException("action is state, make, stop, layout, side, menu or bring");
            }
            return new
            {
                desktops = host.PresentDesktops().Select(p => new
                {
                    screen = p.DeviceName,
                    monitor = p.Desktop.MonitorId,
                    kind = p.Desktop.Kind,
                    layout = p.Desktop.Layout.ToString(),
                    side = p.Desktop.StripSideInUse.ToString(),
                    hideBars = p.Desktop.HideBars,
                    windows = host.OrderOfDesktop(p.Desktop).Select(h => new { hwnd = h, title = WindowTitle(new IntPtr(h)) }).ToList(),
                    bar = host.BarFor(p.Desktop) == null ? 0 : new System.Windows.Interop.WindowInteropHelper(host.BarFor(p.Desktop)).Handle.ToInt64(),
                }).ToList(),
                aiIcons = host.AiIconsForControl().Select(i => new { hwnd = i.Hwnd, client = i.Client, state = i.State?.ToString(), dim = i.Dim, label = i.Label }).ToList(),
                efficiencyMode = host.Slowed,
                setting = Settings.Instance.FeatureDesktops,
            };
        }

        private static string WindowTitle(IntPtr hwnd)
        {
            var sb = new System.Text.StringBuilder(256);
            GetWindowText(hwnd, sb, sb.Capacity);
            return sb.ToString();
        }

        /// <summary>1977A: the AI sessions Roda knows of and the client profiles it read (reading only).</summary>
        private static object AiCmd() => new
        {
            sessions = Roda.Ai.AiHub.Sessions.All.Select(s => new
            {
                id = s.Id, client = s.Client, name = s.Name, state = s.State.ToString().ToLowerInvariant(),
                since = s.Since.ToString("s"), cwd = s.Cwd, hwnd = s.Hwnd, pid = s.Pid,
            }).ToList(),
            profiles = Roda.Ai.AiHub.Profiles.Profiles.Select(p => p.Id).ToList(),
            problems = Roda.Ai.AiHub.Profiles.Problems,
        };

        /// <summary>Roda addition (7 Dec 2026): opens or closes a named menu item's submenu on the main screen's menu bar
        /// (CameraMenuItem, then SendToAiItem once the camera menu is open), and lists Roda's popups for "picture".</summary>
        private static object MenuCmd(string name, bool open)
        {
            if (string.IsNullOrEmpty(name)) throw new ControlException("name=<x:Name of a menu item>, for example CameraMenuItem.");
            System.Windows.Controls.MenuItem found = null;
            void Search(System.Windows.DependencyObject d)
            {
                if (found != null || d == null) return;
                if (d is System.Windows.Controls.MenuItem mi && mi.Name == name) { found = mi; return; }
                int n = System.Windows.Media.VisualTreeHelper.GetChildrenCount(d);
                for (int i = 0; i < n; i++) Search(System.Windows.Media.VisualTreeHelper.GetChild(d, i));
                if (d is System.Windows.Controls.MenuItem parent && parent.IsSubmenuOpen)
                    foreach (var item in parent.Items)
                        if (parent.ItemContainerGenerator.ContainerFromItem(item) is System.Windows.DependencyObject c) Search(c);
            }
            var windows = System.Windows.Application.Current.Windows.OfType<System.Windows.Window>()
                .OrderByDescending(w => w.Left == 0 && w.Top == 0).ToList();
            foreach (var w in windows) Search(w);
            if (found == null) throw new ControlException($"No open menu item named \"{name}\".");
            found.IsSubmenuOpen = open;
            return new { name, open, header = found.Header?.ToString() };
        }

        private static object AiFileCmd(string action, string client, string file, string mode)
        {
            var p = Roda.Ai.AiHub.Profiles.Find(client) ?? throw new ControlException("client=<profile id> (see ai).");
            if (string.IsNullOrEmpty(file) || !Path.IsPathFullyQualified(file)) throw new ControlException("file=<full path of a test copy>.");
            string fullFile = Path.GetFullPath(file);
            string tempRoot = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (!fullFile.StartsWith(tempRoot, StringComparison.OrdinalIgnoreCase))
                throw new ControlException("ai-file only accepts test copies inside the temporary folder.");
            string real = Roda.Ai.HookConnector.ExpandFile(p.State.File, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
            if (real != null && string.Equals(Path.GetFullPath(real), fullFile, StringComparison.OrdinalIgnoreCase))
                throw new ControlException("Not the client's own settings file: use the AI page for that.");
            string exe = Environment.ProcessPath;
            string before = File.Exists(file) ? File.ReadAllText(file) : null;
            bool connect = action == "connect" || (action == "preview" && mode != "disconnect");
            var plan = connect ? Roda.Ai.HookConnector.PlanConnect(p, before, exe) : Roda.Ai.HookConnector.PlanDisconnect(p, before, exe);
            if (action == "preview")
            {
                var owner = System.Windows.Application.Current.Windows.OfType<SettingsUI>().FirstOrDefault() ?? System.Windows.Application.Current.MainWindow;
                var w = new AiChangeWindow(owner, p.Name, file, plan, connect, before != null);
                w.Show();
                return new { shown = true, hwnd = new System.Windows.Interop.WindowInteropHelper(w).Handle.ToInt64(), plan.Changes, plan.Refusal };
            }
            if (plan.Refusal == null && plan.Changes) AiChangeWindow.Write(file, plan, before != null);
            return new
            {
                written = plan.Refusal == null && plan.Changes, plan.Refusal,
                state = Roda.Ai.HookConnector.StateOf(p, File.Exists(file) ? File.ReadAllText(file) : null, exe).ToString(),
                backup = File.Exists(file + Roda.Ai.HookConnector.BackupSuffix),
            };
        }

        /// <summary>Roda addition (7 Dec 2026): opens Roda Settings, on a page (desktop, menubar, ai), and gives its
        /// window handle for "picture window:&lt;hwnd&gt;".</summary>
        private static object SettingsCmd(string page, double scroll)
        {
            var ui = Program.Services?.GetService(typeof(Roda.Application.Interfaces.ISettingsUIService)) as Roda.Application.Interfaces.ISettingsUIService
                ?? throw new ControlException("Roda's settings service is not ready.");
            if (string.IsNullOrEmpty(page)) ui.Show(); else ui.Show(page.ToLowerInvariant());
            var window = System.Windows.Application.Current?.Windows.OfType<SettingsUI>().FirstOrDefault();
            if (window != null && scroll >= 0)
            {
                // the page's scroller: the last ScrollViewer drawn (the tab strip's comes first)
                System.Windows.Controls.ScrollViewer sv = null;
                void Find(System.Windows.DependencyObject d)
                {
                    if (d is System.Windows.Controls.ScrollViewer s && s.IsVisible && s.ScrollableHeight > 0) sv = s;
                    for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(d); i++) Find(System.Windows.Media.VisualTreeHelper.GetChild(d, i));
                }
                Find(window);
                sv?.ScrollToVerticalOffset(scroll);
            }
            long hwnd = window == null ? 0 : new System.Windows.Interop.WindowInteropHelper(window).Handle.ToInt64();
            return new { opened = true, page, hwnd };
        }

        private static string Arg(IDictionary<string, string> args, string name, string fallback) =>
            args.TryGetValue(name, out string v) && !string.IsNullOrWhiteSpace(v) ? v.Trim() : fallback;

        private static ActionCentreHost Host => ActionCentreHost.Instance
            ?? throw new ControlException("The status panel is off (Roda settings, Menu bar, \"Status panel\").");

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
                    doNotDisturb = new { manual = h.Center.Dnd.Manual, fullscreen = h.Center.Dnd.Fullscreen, presenting = h.Center.Dnd.Presenting },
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
            return new { panelShown = h.PanelShown, pinned = h.Pinned, pinnedClosed = h.PinnedClosed, note = action == "open" || action == "close" ? "the panel slides for about 0.2 seconds" : null };
        }

        // The action centre's timers (7 Dec 2026, 2170A-2184A): open [tab=timer|stopwatch|alarms|counts] [egg=true], close,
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
                ?? throw new ControlException("The program panel is off (Roda settings, Taskbar, \"Program panel\").");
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

        private static object WpfPicture(IntPtr h, string t)
        {
            var window = System.Windows.Application.Current?.Windows.OfType<System.Windows.Window>()
                .FirstOrDefault(w => new System.Windows.Interop.WindowInteropHelper(w).Handle == h)
                ?? throw new ControlException("wpf: one of Roda's own WPF windows (see windows).");
            // the window's own root visual (its template's border, at 0,0), so the content's margins are kept
            var content = (System.Windows.Media.VisualTreeHelper.GetChildrenCount(window) > 0
                              ? System.Windows.Media.VisualTreeHelper.GetChild(window, 0) as System.Windows.FrameworkElement : null)
                          ?? throw new ControlException("That window has no content to draw.");
            var dpi = System.Windows.Media.VisualTreeHelper.GetDpi(window);
            int w = (int)Math.Ceiling(content.ActualWidth * dpi.DpiScaleX), hgt = (int)Math.Ceiling(content.ActualHeight * dpi.DpiScaleY);
            if (w <= 0 || hgt <= 0) throw new ControlException("The window has not been drawn yet.");
            var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap(w, hgt, dpi.PixelsPerInchX, dpi.PixelsPerInchY, System.Windows.Media.PixelFormats.Pbgra32);
            var back = new System.Windows.Media.DrawingVisual();
            using (var dc = back.RenderOpen())
                dc.DrawRectangle(window.Background ?? System.Windows.Media.Brushes.White, null, new System.Windows.Rect(0, 0, content.ActualWidth, content.ActualHeight));
            rtb.Render(back);
            rtb.Render(content);
            string dir = Path.Combine(Path.GetTempPath(), "Roda", "pictures");
            Directory.CreateDirectory(dir);
            string file = Path.Combine(dir, $"{DateTime.Now:yyyyMMdd-HHmmss-fff}-{Regex.Replace(t, "[^a-z0-9]+", "-")}.png");
            var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
            enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
            using (var fs = File.Create(file)) enc.Save(fs);
            return new { file, width = w, height = hgt, note = "drawn from the window's own content (nothing in front of it)" };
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
                int i = t == "screen" ? Array.FindIndex(screens, s => s.Primary) : (int.TryParse(t.Substring(7), out int parsed) ? parsed : -1);
                if (i < 0 || i >= screens.Length) throw new ControlException($"screen: 0 to {screens.Length - 1}.");
                r = screens[i].Bounds;
            }
            else if (t.StartsWith("window:"))
            {
                if (!long.TryParse(t.Substring(7), out long hwndVal)) throw new ControlException("window:<numeric hwnd>");
                var h = new IntPtr(hwndVal);
                GetWindowThreadProcessId(h, out uint pid);
                if (pid != (uint)Environment.ProcessId) throw new ControlException("window: only Roda's own windows (see windows).");
                GetWindowRect(h, out RECT wr);
                r = System.Drawing.Rectangle.FromLTRB(wr.Left, wr.Top, wr.Right, wr.Bottom);
            }
            else if (t.StartsWith("wpf:"))
            {
                if (!long.TryParse(t.Substring(4), out long hwndVal)) throw new ControlException("wpf:<numeric hwnd>");
                // Roda addition (7 Dec 2026): a Roda window drawn from its own content, so windows in front of it are
                // never in the picture (Settings and the dialogs it opens)
                return WpfPicture(new IntPtr(hwndVal), t);
            }
            else if (t.StartsWith("rect:"))
            {
                string[] parts = t.Substring(5).Split(',');
                if (parts.Length != 4
                    || !int.TryParse(parts[0], out int rx)
                    || !int.TryParse(parts[1], out int ry)
                    || !int.TryParse(parts[2], out int rw)
                    || !int.TryParse(parts[3], out int rh))
                    throw new ControlException("rect:x,y,width,height");
                r = new System.Drawing.Rectangle(rx, ry, rw, rh);
            }
            else throw new ControlException("picture: panel, appbar, screen, screen:N, window:<hwnd> or rect:x,y,width,height.");
            if (r.Width <= 0 || r.Height <= 0) throw new ControlException("Nothing to take a picture of (empty rectangle).");
            if (r.Width > 16384 || r.Height > 16384 || (long)r.Width * r.Height > 67_108_864L)
                throw new ControlException("Picture rectangle is too large.");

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

        private static readonly HashSet<string> BlockedControlSettings = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            nameof(Settings.FileManager),
            nameof(Settings.EnableDeveloperTools),
            nameof(Settings.KeepDeveloperChannelOn),
            nameof(Settings.EnableMcpForUsers),   // 1982C: only the person ticks what AI programs may read
            nameof(Settings.AesopFenestraPath),   // a program Roda would start (card 3406)
        };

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
            if (BlockedControlSettings.Contains(prop.Name))
                throw new ControlException($"Setting \"{prop.Name}\" cannot be changed through the control channel.");

            string value = Arg(args, "value", null) ?? throw new ControlException("setting set needs value=...");
            if (prop.Name.Equals(nameof(Settings.Theme), StringComparison.OrdinalIgnoreCase)
                && (value.Contains("..") || value.IndexOfAny(new[] { '\\', '/', ':' }) >= 0))
                throw new ControlException("Theme must be a plain theme name.");
            object converted;
            // 10 Dec 2026: a list setting (world clocks, counts) takes its lines split by ";;" (a line may hold "|" and ";")
            try { converted = prop.PropertyType == typeof(string[]) ? value.Split(";;", StringSplitOptions.RemoveEmptyEntries) : TypeDescriptor.GetConverter(prop.PropertyType).ConvertFromInvariantString(value); }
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
