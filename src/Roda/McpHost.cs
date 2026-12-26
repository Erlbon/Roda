// Roda addition (26 Dec 2026, 1982C). Licensed under the Apache License 2.0. Desktop build only.
// Roda's MCP server for the user's own AI programs, read only. Two halves:
//   "Roda.exe --mcp": the MCP server a program starts; it speaks MCP on standard input and output and asks the running Roda
//     for each tool's data over a pipe (Roda.Common/Mcp). Started with no Roda, or with the tick off, it answers that Roda
//     is not there. It never starts Roda.
//   McpHost: inside the running Roda. It listens on that pipe only while "Let AI programs read this" is ticked in Roda's
//     settings (AI page), and answers from what Roda already knows. Never the clipboard, the text inside windows, files,
//     account names, tokens or mail. Window titles and alerts can hold private text; the tick says so.
// Not in safe mode, not in RodaPE.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows.Forms;
using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using Roda.ActionCentre;
using Roda.Common;
using Roda.Common.Mcp;
using Roda.DynamicDesktop.InfoStamp;
using Roda.Infrastructure.Services;

namespace Roda
{
    internal static class McpHost
    {
        private static readonly JsonSerializerOptions Json = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        private static readonly object Gate = new object();
        private static readonly object WindowThread = new object();
        private static readonly Dictionary<string, (long At, string Json)> Recent = new Dictionary<string, (long, string)>();
        private static McpPipeServer _server;
        private static MediaSessions _media;
        private static IServiceProvider _services;

        /// <summary>True when the command line is --mcp: runs the stdio server until the client closes it.</summary>
        internal static bool TryRunFromCommandLine(string[] args, out int exitCode)
        {
            exitCode = 0;
            // "--mcp" and not "/mcp": Git Bash turns a leading "/word" into a path
            if (!args.Any(a => a.Equals("--mcp", StringComparison.OrdinalIgnoreCase))) return false;
            new McpStdioServer(tool => McpPipe.Ask(McpPipe.PipeName, tool)).Run(Console.OpenStandardInput(), Console.OpenStandardOutput());
            return true;
        }

        /// <summary>The ids of the --mcp helpers that run from <paramref name="folder"/>. A helper is a Roda.exe that can stay open for
        /// days, so a move or an uninstall of the folder has to end it, and must not take it for a second Roda.</summary>
        internal static List<int> HelperIds(string folder)
        {
            string prefix = folder.TrimEnd('\\') + "\\";
            var ids = new List<int>();
            try
            {
                using var search = new System.Management.ManagementObjectSearcher("SELECT ProcessId, ExecutablePath, CommandLine FROM Win32_Process WHERE Name = 'Roda.exe'");
                foreach (System.Management.ManagementBaseObject o in search.Get())
                {
                    string exe = o["ExecutablePath"] as string, command = o["CommandLine"] as string;
                    if (exe != null && command != null && exe.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && command.Contains("--mcp")) ids.Add(Convert.ToInt32(o["ProcessId"]));
                }
            }
            catch (System.Management.ManagementException) { }
            return ids;
        }

        internal static void EndHelpers(string folder)
        {
            foreach (int id in HelperIds(folder))
            {
                try
                {
                    using var p = System.Diagnostics.Process.GetProcessById(id);
                    p.Kill();
                    p.WaitForExit(2000);
                }
                catch (Exception e) when (e is ArgumentException || e is InvalidOperationException || e is System.ComponentModel.Win32Exception) { }
            }
        }

        /// <summary>Runs the pipe while the tick is on, and follows the tick: off ends it and every connection at once.</summary>
        internal static void Attach(Settings settings, IServiceProvider services)
        {
            _services = services;
            settings.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(Settings.EnableMcpForUsers)) Follow(settings.EnableMcpForUsers);
            };
            Follow(settings.EnableMcpForUsers);
        }

        private static void Follow(bool on)
        {
            lock (Gate)
            {
                if (on && _server == null)
                {
                    _media = new MediaSessions();
                    _server = new McpPipeServer(McpPipe.PipeName, Provide, Environment.IsPrivilegedProcess);
                    if (_server.Start()) ManagedShell.Common.Logging.ShellLogger.Info($"MCP: open on pipe {McpPipe.PipeName} (ticked in settings).");
                }
                else if (!on && _server != null)
                {
                    _server.Dispose();
                    _media.Dispose();
                    _server = null;
                    _media = null;
                    lock (Recent) Recent.Clear();
                    ManagedShell.Common.Logging.ShellLogger.Info("MCP: closed (tick taken away).");
                }
            }
        }

        /// <summary>One answer a second at most per tool, so that a client that asks all the time costs Roda one look a second.</summary>
        private static string Provide(string tool)
        {
            lock (Recent)
                if (Recent.TryGetValue(tool, out var c) && Environment.TickCount64 - c.At < 1000) return c.Json;
            string json = tool switch
            {
                "roda_windows" => OnWindowThread(Windows),
                "roda_alerts" => OnWindowThread(Alerts),
                "roda_screens" => Screens(),
                "roda_hardware" => Hardware(),
                "roda_now_playing" => NowPlaying(),
                _ => throw new McpRefusal("Unknown request."),
            };
            lock (Recent) Recent[tool] = (Environment.TickCount64, json);
            return json;
        }

        /// <summary>On Roda's window thread, behind the others in line, and given up after two seconds: a busy Roda says so.</summary>
        private static string OnWindowThread(Func<string> read)
        {
            Dispatcher ui = System.Windows.Application.Current?.Dispatcher ?? throw new McpRefusal("Roda is closing.");
            if (!System.Threading.Monitor.TryEnter(WindowThread, 500)) throw new McpRefusal("Roda is busy just now. Try again in a moment.");
            try
            {
                DispatcherOperation<string> op = ui.InvokeAsync(read, DispatcherPriority.Background);
                if (op.Wait(TimeSpan.FromSeconds(2)) != DispatcherOperationStatus.Completed)
                {
                    op.Abort();
                    throw new McpRefusal("Roda is busy just now. Try again in a moment.");
                }
                return op.Task.GetAwaiter().GetResult();
            }
            finally { System.Threading.Monitor.Exit(WindowThread); }
        }

        private static string Windows()
        {
            var shell = _services.GetRequiredService<ShellManagerService>().ShellManager;
            Screen[] screens = Screen.AllScreens;
            IntPtr front = GetAncestor(GetForegroundWindow(), GA_ROOT);
            var windows = OpenWindows.All(shell).Take(150).Select(w => new
            {
                title = Clip(w.Title, 300),
                program = w.ProgramName,
                screen = ScreenIndex(screens, w.Handle),
                minimised = IsIconic(w.Handle),
                inFront = w.Handle == front,
                onEveryDesktop = w.OnEveryDesktop,
            }).ToList();
            return JsonSerializer.Serialize(new { windows }, Json);
        }

        private static int ScreenIndex(Screen[] screens, IntPtr window)
        {
            string device = Screen.FromHandle(window).DeviceName;
            return Array.FindIndex(screens, s => s.DeviceName == device);
        }

        private static string Alerts()
        {
            ActionCentreHost host = ActionCentreHost.Instance ?? throw new McpRefusal("Roda's status panel is off, so there are no alerts to read.");
            AlertCenter center = host.Center;
            var alerts = center.Visible.Take(50).Select(a => new
            {
                source = a.Source,
                group = a.Group,
                title = Clip(a.Title, 300),
                message = Clip(a.Message, 500),
                colour = a.Colour.ToString().ToLowerInvariant(),
                urgency = a.Urgency.ToString().ToLowerInvariant(),
                time = a.Created.ToString("s"),
                waitsForAnAnswer = a.WaitingSince != null,
            }).ToList();
            return JsonSerializer.Serialize(new { doNotDisturb = center.Dnd.Any, heldBack = center.HeldCount, alerts }, Json);
        }

        private static string Screens() => JsonSerializer.Serialize(new
        {
            screens = Screen.AllScreens.Select((s, i) => new
            {
                index = i,
                main = s.Primary,
                bounds = new { x = s.Bounds.X, y = s.Bounds.Y, width = s.Bounds.Width, height = s.Bounds.Height },
                workArea = new { x = s.WorkingArea.X, y = s.WorkingArea.Y, width = s.WorkingArea.Width, height = s.WorkingArea.Height },
            }).ToList(),
        }, Json);

        private static string Hardware()
        {
            HardwareReading reading;
            try { reading = InfoStampService.Current?.HardwareNow(); }
            catch (TimeoutException) { throw new McpRefusal("Roda is reading the hardware just now. Try again in a moment."); }
            if (reading == null) throw new McpRefusal("Roda's info stamp is off or has not read yet, so it has no hardware readings. The person can turn the info stamp on in Roda's settings.");
            return JsonSerializer.Serialize(reading, Json);
        }

        private static string NowPlaying()
        {
            var players = (_media?.Snapshot ?? Array.Empty<MediaSession>()).Select(p => new
            {
                program = Program(p.AppId),
                title = Clip(p.Title, 200),
                artist = Clip(p.Artist, 200),
                state = p.Playing ? "playing" : p.Paused ? "paused" : "stopped",
            }).ToList();
            return JsonSerializer.Serialize(new { players }, Json);
        }

        /// <summary>Windows' id of a player without a path in it: a page run as an app has the page's address in its id, a desktop program may have its file.</summary>
        private static string Program(string appId)
        {
            int address = appId?.IndexOf('/') ?? -1;
            return System.IO.Path.GetFileName(address < 0 ? appId : appId.Substring(0, address).TrimEnd('_', '.'));
        }

        private static string Clip(string text, int max) => text == null || text.Length <= max ? text : text.Substring(0, max) + "…";

        private const uint GA_ROOT = 2;
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr h, uint flags);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr h);
    }
}
#endif
