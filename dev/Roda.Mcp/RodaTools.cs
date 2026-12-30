// Roda addition (new file, 6 Dec 2026). Licensed under the Apache License 2.0.
// The MCP tools (1805A). The ones that look inside the running Roda go over its control channel (1804A); build, start,
// quit and test work without it.

using System.ComponentModel;
using System.Diagnostics;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Roda.Board;

namespace Roda.Mcp;

[McpServerToolType]
public static class RodaTools
{
    // ---- the running Roda (control channel) ----

    [McpServerTool(Name = "roda_status"), Description("Is Roda running and ready; its version, build (x64/x86), theme, " +
        "the action centre's state (panel open, pinned, alerts, do not disturb, full-screen windows), the app bar's state and every screen with its work area.")]
    public static string Status() => Ctl("status", new());

    [McpServerTool(Name = "roda_windows"), Description("Roda's own visible windows (handle, title, class, place and size in device pixels) and the screens.")]
    public static string Windows() => Ctl("windows", new());

    [McpServerTool(Name = "roda_panel"), Description("Drive the action centre without moving the user's pointer.")]
    public static string Panel([Description("open, close, pin, unpin or state")] string action) =>
        Ctl("panel", new() { ["action"] = action });

    [McpServerTool(Name = "roda_appbar"), Description("Drive the app bar (left edge) without moving the user's pointer; " +
        "the answer lists its lines (program name, pinned, number of windows) and its strips.")]
    public static string AppBar([Description("open, close, pin, unpin or state")] string action = "state") =>
        Ctl("appbar", new() { ["action"] = action });

    [McpServerTool(Name = "roda_alert"), Description("Post a test alert to the action centre, or clear all test alerts.")]
    public static string Alert(
        [Description("post or clear")] string action = "post",
        [Description("the alert's title")] string? title = null,
        [Description("a second line")] string? message = null,
        [Description("red, yellow, green, blue or neutral")] string colour = "yellow",
        [Description("normal or urgent")] string urgency = "normal")
    {
        var a = new Dictionary<string, string> { ["action"] = action, ["colour"] = colour, ["urgency"] = urgency };
        if (title != null) a["title"] = title;
        if (message != null) a["message"] = message;
        return Ctl("alert", a);
    }

    [McpServerTool(Name = "roda_picture"), Description("A picture (PNG) of part of the screen as it is now: the open panel or app bar, a whole " +
        "screen, one of Roda's windows, or a rectangle. Shows whatever is on screen there, other programs included.")]
    public static IEnumerable<ContentBlock> Picture(
        [Description("panel, appbar, screen (the main one), screen:N, window:<handle from roda_windows> or rect:x,y,width,height")] string target = "panel")
    {
        string reply = Ctl("picture", new() { ["target"] = target });
        var blocks = new List<ContentBlock> { new TextContentBlock { Text = reply } };
        try
        {
            using JsonDocument doc = JsonDocument.Parse(reply);
            if (doc.RootElement.GetProperty("ok").GetBoolean())
            {
                string file = doc.RootElement.GetProperty("result").GetProperty("file").GetString()!;
                blocks.Add(ImageContentBlock.FromBytes(File.ReadAllBytes(file), "image/png"));
            }
        }
        catch (Exception ex) { blocks.Add(new TextContentBlock { Text = "Could not read the picture: " + ex.Message }); }
        return blocks;
    }

    [McpServerTool(Name = "roda_log"), Description("The newest lines of Roda's log for today.")]
    public static string Log([Description("how many lines (1-2000)")] int lines = 40,
                             [Description("only errors and warnings")] bool errors = false) =>
        Ctl("log", new() { ["lines"] = lines.ToString(), ["errors"] = errors ? "true" : "false" });

    [McpServerTool(Name = "roda_setting"), Description("Read or change one of Roda's settings (applied at once and saved), or list them all.")]
    public static string Setting([Description("list, get or set")] string action = "list",
                                 [Description("the setting's name, e.g. Theme")] string? name = null,
                                 [Description("the new value (set only)")] string? value = null)
    {
        var a = new Dictionary<string, string> { ["action"] = action };
        if (name != null) a["name"] = name;
        if (value != null) a["value"] = value;
        return Ctl("setting", a);
    }

    // ---- building, starting and stopping (no control channel needed) ----

    [McpServerTool(Name = "roda_build"), Description("Build Roda (quits a running Roda of the same build first, since " +
        "its files would be in use). Returns the errors and warnings, or that it succeeded.")]
    public static string Build([Description("x64 (the default, the build to test) or rodape")] string platform = "x64")
    {
        string? running = RunningExe();
        if (running != null && SameFile(running, ExePath())) QuitRoda();
        return Dotnet($"build \"{Solution}\" -nologo -v:q -clp:NoSummary {PlatformArgs(platform)}", 600);
    }

    [McpServerTool(Name = "roda_start"), Description("Start the built Roda and wait until it is ready (up to 30 seconds). " +
        "It takes over the user's desktop: menu bar, RodaBar, action centre. Quits a running Roda first.")]
    public static string Start([Description("x64 (the default; Roda is 64-bit only)")] string platform = "x64")
    {
        string exe = ExePath();
        if (!File.Exists(exe)) return $"Not built yet: {exe} (roda_build first).";
        if (RunningExe() != null) QuitRoda();
        Process.Start(new ProcessStartInfo(exe) { WorkingDirectory = Path.GetDirectoryName(exe)!, UseShellExecute = false });
        var until = DateTime.UtcNow.AddSeconds(30);
        string last = "";
        while (DateTime.UtcNow < until)
        {
            Thread.Sleep(500);
            last = Ctl("status", new(), 1000);
            if (last.Contains("\"ready\":true")) return "Started and ready.\n" + last;
        }
        return RunningExe() != null
            ? "Started, but the control channel does not answer: is Developer channel ticked in Roda settings (Advanced)?\n" + last
            : "Roda did not stay running. Newest log lines:\n" + TailLog(30);
    }

    [McpServerTool(Name = "roda_quit"), Description("End the running Roda the clean way (as Exit Roda... in its menu): " +
        "Explorer's taskbar gets its own setting back. Never kill Roda instead.")]
    public static string Quit() => QuitRoda();

    [McpServerTool(Name = "roda_rebuild"), Description("The usual loop after a change: quit Roda, build it, start it and wait until ready.")]
    public static string Rebuild([Description("x64 (the default; Roda is 64-bit only)")] string platform = "x64")
    {
        string quit = RunningExe() != null ? QuitRoda() + "\n" : "";
        string build = Dotnet($"build \"{Solution}\" -nologo -v:q -clp:NoSummary {PlatformArgs(platform)}", 600);
        if (!build.StartsWith("OK")) return quit + build;
        return quit + build + "\n" + Start(platform);
    }

    [McpServerTool(Name = "roda_test"), Description("Run Roda's unit tests (all test projects, or the ones whose name contains the filter).")]
    public static string Test([Description("part of a test project's name, e.g. ActionCentre; empty for all")] string filter = "")
    {
        var sb = new StringBuilder();
        foreach (string proj in Directory.GetFiles(SourceDir, "*Tests.csproj", SearchOption.AllDirectories)
                     .Where(p => !p.Contains("\\bin\\") && Path.GetFileName(p).Contains(filter, StringComparison.OrdinalIgnoreCase)))
            sb.AppendLine(Path.GetFileNameWithoutExtension(proj) + ": " + Dotnet($"test \"{proj}\" -nologo -v:q", 600));
        return sb.Length == 0 ? "No test project matches." : sb.ToString();
    }

    // ---- the change board (no running Roda needed) ----

    [McpServerTool(Name = "roda_board_move"), Description("Move a card on a change board under the board's rule: Released " +
        "needs an approver and a linked PR or commit. Use this instead of editing board.json by hand. The approver is for " +
        "the owner to fill in, on the board.")]
    public static string BoardMove(
        [Description("the card's number")] string number,
        [Description("Idea, Decided, Building, Built or Released")] string column,
        [Description("the PR or commit to link first; kept even when the move is refused")] string? link = null,
        [Description("the board.json; the Roda repository's docs/board.json when empty")] string? board = null)
    {
        string path = string.IsNullOrWhiteSpace(board) ? Path.Combine(RepoRoot, "docs", "board.json") : board;
        if (!File.Exists(path)) return "There is no board at " + path;
        Board.Board data = BoardStore.Load(path);
        Card? card = BoardOps.Find(data, number);
        if (card == null) return "There is no card " + number + " on this board.";

        bool linked = !string.IsNullOrWhiteSpace(link) && link != card.Link;
        if (linked)
        {
            card.Link = link!;
            BoardOps.Log(card, DateTime.Now, "Link set to " + link);
        }
        string before = card.Column;
        string? refused = BoardOps.Move(card, BoardColumns.All.FirstOrDefault(c => c.Equals(column, StringComparison.OrdinalIgnoreCase)) ?? column, DateTime.Now);
        if (linked || card.Column != before) BoardStore.Save(path, data);
        return refused != null ? "Refused: " + refused : card.Number + ": " + before + " to " + card.Column;
    }

    // ---- helpers ----

    private static string RepoRoot
    {
        get
        {
            for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
                if (File.Exists(Path.Combine(d.FullName, "src", "Roda.sln"))) return d.FullName;
            throw new InvalidOperationException("Cannot find the Roda repository above " + AppContext.BaseDirectory);
        }
    }

    private static string SourceDir => Path.Combine(RepoRoot, "src");   // 1866A (6 Dec 2026): was "Cairo Desktop"
    private static string Solution => Path.Combine(SourceDir, "Roda.sln");

    // Roda is 64-bit only (6 Dec 2026, the owner: "drop x86 and arm64"); rodape is the same x64 build with RODAPE defined.
    private static string PlatformArgs(string platform) => platform.ToLowerInvariant() switch
    {
        "rodape" => "-p:Platform=x64 -p:RodaPE=true",
        _ => "-p:Platform=x64",
    };

    private static string ExePath() =>
        Path.Combine(SourceDir, "Roda", "bin", "x64", "Debug", "net10.0-windows", "win-x64", "Roda.exe");

    private static bool SameFile(string a, string b) =>
        string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);

    /// <summary>The path of the Roda.exe running in this session, or null.</summary>
    private static string? RunningExe()
    {
        int session = Process.GetCurrentProcess().SessionId;
        foreach (Process p in Process.GetProcessesByName("Roda"))
        {
            try { if (p.SessionId == session) return p.MainModule?.FileName ?? ""; }
            catch { return ""; }
        }
        return null;
    }

    private static string QuitRoda()
    {
        string? running = RunningExe();
        if (running == null) return "Roda was not running.";
        string exe = File.Exists(running) ? running : ExePath();
        using Process? q = Process.Start(new ProcessStartInfo(exe, "/quit") { UseShellExecute = false });
        if (q == null) return "Could not run Roda.exe /quit.";
        if (!q.WaitForExit(25000))
            return "Roda did not end within 25 seconds. Do not kill it: Explorer's taskbar would stay hidden.";
        return q.ExitCode switch
        {
            0 => "Roda ended cleanly.",
            2 => "Roda was not running.",
            _ => $"Roda did not end cleanly (exit code {q.ExitCode}). Do not kill it: Explorer's taskbar would stay hidden.",
        };
    }

    private static string Ctl(string cmd, Dictionary<string, string> args, int timeoutMs = 5000)
    {
        try
        {
            string pipeName = "Roda.Control." + Process.GetCurrentProcess().SessionId;
            using var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.CurrentUserOnly);
            pipe.Connect(timeoutMs);
            var w = new StreamWriter(pipe, new UTF8Encoding(false)) { AutoFlush = true };
            var r = new StreamReader(pipe, Encoding.UTF8);
            w.WriteLine(JsonSerializer.Serialize(new { cmd, args }));
            Task<string?> answer = r.ReadLineAsync();
            if (!answer.Wait(30000))
                return "{\"ok\":false,\"error\":\"Roda took the command but gave no answer within 30 seconds.\"}";
            return answer.Result ?? "{\"ok\":false,\"error\":\"Roda closed the channel without an answer.\"}";
        }
        catch (Exception ex) when (ex is TimeoutException or IOException or UnauthorizedAccessException)
        {
            string why = RunningExe() == null
                ? "Roda is not running (roda_start)."
                : "Roda is running, but its control channel is off: tick Developer channel in Roda settings, Advanced.";
            return JsonSerializer.Serialize(new { ok = false, error = why });
        }
    }

    private static string TailLog(int lines)
    {
        // 2775A: an installed Roda logs in <Roda folder>\Home\<account>\Logs (the folder from HKCU\Software\Roda "Folder");
        // a build being tested, before an installed Roda moved them, in %LOCALAPPDATA%\Roda\Logs
        using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Roda");
        string root = key?.GetValue("Folder") as string ?? Path.Combine(Path.GetPathRoot(Environment.SystemDirectory)!, "Roda");
        string dir = Path.Combine(root, "Home", Environment.UserName, "Logs");
        if (!Directory.Exists(dir))
            dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Roda", "Logs");
        if (!Directory.Exists(dir)) return "(no log)";
        var newest = new DirectoryInfo(dir).GetFiles("*.log").Where(f => !f.Name.Contains("Backup"))
            .OrderByDescending(f => f.LastWriteTime).FirstOrDefault();
        if (newest == null) return "(no log)";
        using var fs = new FileStream(newest.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        return string.Join("\n", new StreamReader(fs).ReadToEnd().Split('\n').TakeLast(lines));
    }

    /// <summary>Runs dotnet; "OK" plus warnings when it succeeded, else the error lines.</summary>
    // Roda change (6 Dec 2026): the tests target net10.0 like Roda, so they run on the installed .NET 10 as they are
    // (no DOTNET_ROLL_FORWARD any more).
    private static string Dotnet(string arguments, int timeoutSeconds)
    {
        var psi = new ProcessStartInfo("dotnet", arguments)
        {
            UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true,
            WorkingDirectory = SourceDir, CreateNoWindow = true,
        };
        using Process p = Process.Start(psi)!;
        var output = new StringBuilder();
        p.OutputDataReceived += (s, e) => { if (e.Data != null) lock (output) output.AppendLine(e.Data); };
        p.ErrorDataReceived += (s, e) => { if (e.Data != null) lock (output) output.AppendLine(e.Data); };
        p.BeginOutputReadLine();
        p.BeginErrorReadLine();
        if (!p.WaitForExit(timeoutSeconds * 1000)) { try { p.Kill(true); } catch { } return $"dotnet {arguments}: no end after {timeoutSeconds} s, stopped."; }
        p.WaitForExit();
        string all = output.ToString();
        var important = all.Split('\n').Select(l => l.TrimEnd())
            .Where(l => l.Contains(" error ") || l.Contains(" warning ") || l.Contains("Passed!") || l.Contains("Failed!") || l.Contains("Failed "))
            .Distinct().Take(60).ToList();
        return (p.ExitCode == 0 ? "OK" : $"FAILED (exit code {p.ExitCode})") + (important.Count > 0 ? "\n" + string.Join("\n", important) : "");
    }
}
