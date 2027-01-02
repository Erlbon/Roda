// Roda addition (16 Dec 2026, 1953B-1957A). Licensed under the Apache License 2.0, like the rest of this tree.
// The container programs on the PC and their containers (section 3r): Docker Desktop, the plain Docker engine (on
// Windows, or in a WSL distribution), Podman, Kiri and Windows' own WSL containers (wslc). Roda installs none of them,
// and reading never starts a program or a container.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

namespace Roda.Machines
{
    /// <summary>A container program on the PC and how Roda reaches it.</summary>
    public sealed class ContainerProgram
    {
        /// <summary>The name on the lines' tag (1954A) and in "Start Docker Desktop" (1956A).</summary>
        public string Name { get; set; }

        public bool Running { get; set; }

        /// <summary>The pipe its Docker Engine API answers on (the name under \\.\pipe\), or null.</summary>
        public string Pipe { get; set; }

        /// <summary>Its command-line program, and the arguments that come before the command ("-H npipe:...", or
        /// "-d Ubuntu -e docker" for wsl.exe). Shell, logs, start and stop go through it.</summary>
        public string Cli { get; set; }

        public List<string> CliPrefix { get; set; } = new List<string>();

        /// <summary>The WSL distribution its engine runs in, where that is known: an engine of its own in one, or Kiri's.</summary>
        public string Distribution { get; set; }

        /// <summary>wslc puts "container" before start, stop and logs.</summary>
        public bool Wslc { get; set; }

        /// <summary>What "Start ..." runs while the program is stopped (1956A); null where Roda cannot start it.</summary>
        public string StartExe { get; set; }

        public List<string> StartArgs { get; set; } = new List<string>();

        /// <summary>The command line for one command on a container.</summary>
        public List<string> Args(params string[] command)
        {
            var args = new List<string>(CliPrefix);
            if (Wslc && command[0] != "exec") args.Add("container");
            args.AddRange(command);
            return args;
        }
    }

    public sealed class ContainerInfo
    {
        public string Id { get; set; }
        public string Image { get; set; }

        /// <summary>The compose project it belongs to (1955C), or null.</summary>
        public string Project { get; set; }

        /// <summary>The program's own words for its state: "Up 3 hours", "Exited (0) 11 days ago" (<see cref="OffTime"/>).</summary>
        public string Status { get; set; }

        /// <summary>The TCP ports this PC answers on for it.</summary>
        public List<ContainerPort> Ports { get; set; } = new List<ContainerPort>();

        public ContainerProgram Program { get; set; }

        /// <summary>For a Kiri machine: the Linux in it ("Ubuntu"), or null when it was made from an image.</summary>
        public string Linux { get; set; }
    }

    /// <summary>The lists the programs give, read without any process or pipe, so they are tested.</summary>
    public static class ContainerParse
    {
        public const string ComposeProject = "com.docker.compose.project";
        private const string KiriMachine = "dev.kiri.machine";

        /// <summary>The Docker Engine API's GET /containers/json (Docker, Podman and Kiri all answer it).</summary>
        public static List<Machine> FromEngineApi(string json, ContainerProgram program)
        {
            var list = new List<Machine>();
            using var doc = JsonDocument.Parse(json);
            foreach (var c in doc.RootElement.EnumerateArray()) list.Add(FromObject(c, program));
            return list;
        }

        /// <summary>A command line's JSON: "docker ps --format '{{json .}}'" writes one object a line, and wslc's
        /// "--format json" may write an array; lines that are not JSON are skipped.</summary>
        public static List<Machine> FromCli(string text, ContainerProgram program)
        {
            var list = new List<Machine>();
            string trimmed = (text ?? "").Trim();
            if (trimmed.StartsWith("["))
            {
                using var doc = JsonDocument.Parse(trimmed);
                foreach (var c in doc.RootElement.EnumerateArray()) list.Add(FromObject(c, program));
                return list;
            }
            foreach (var line in trimmed.Split('\n').Select(l => l.Trim()).Where(l => l.StartsWith("{")))
            {
                using var doc = JsonDocument.Parse(line);
                list.Add(FromObject(doc.RootElement, program));
            }
            return list;
        }

        public static MachineState State(string state) => (state ?? "").Trim().ToLowerInvariant() switch
        {
            "running" => MachineState.Running,
            "paused" => MachineState.Paused,
            "restarting" => MachineState.Starting,
            "removing" => MachineState.Stopping,
            _ => MachineState.Off,
        };

        // the API writes Id, Names ["/web-1"] and Labels {...}; the command lines ID, Names "web-1" and Labels "a=b,c=d"
        private static Machine FromObject(JsonElement c, ContainerProgram program)
        {
            string id = Text(c, "Id");
            var names = Prop(c, "Names");
            string name = names?.ValueKind == JsonValueKind.Array ? names.Value.EnumerateArray().Select(n => n.GetString()).FirstOrDefault()
                : names?.ValueKind == JsonValueKind.String ? names.Value.GetString().Split(',')[0] : null;
            name = (name ?? "").TrimStart('/');
            if (name.Length == 0) name = id.Length > 12 ? id.Substring(0, 12) : id;
            // Kiri's own rule: its snapshots carry the label too, so the container's name must fit it
            string machine = program.Name == "Kiri" && Label(c, KiriMachine) is string own && name == "machine-" + own ? own : null;
            return new Machine
            {
                Id = "container:" + program.Name.ToLowerInvariant() + ":" + name,
                Kind = machine != null ? MachineKind.KiriMachine : MachineKind.Container,
                InternalName = machine ?? name,
                State = State(Text(c, "State")),
                Engine = program.Name,
                Container = new ContainerInfo { Id = id, Image = Text(c, "Image"), Project = Label(c, ComposeProject), Status = Text(c, "Status"), Ports = Ports(c), Program = program, Linux = machine != null ? LinuxName(Label(c, KiriMachine + ".distro")) : null },
            };
        }

        // "ubuntu", or "custom" for a machine made from an image
        private static string LinuxName(string distro) =>
            string.IsNullOrEmpty(distro) || distro == "custom" ? null : char.ToUpperInvariant(distro[0]) + distro.Substring(1);

        // the API writes [{"IP":"0.0.0.0","PrivatePort":80,"PublicPort":8080,"Type":"tcp"}]; the command lines
        // "0.0.0.0:8080->80/tcp, [::]:8080->80/tcp, 6379/tcp", neighbours joined as "0.0.0.0:6080-6081->6080-6081/tcp"
        private static List<ContainerPort> Ports(JsonElement c)
        {
            var list = new List<ContainerPort>();
            var ports = Prop(c, "Ports");
            if (ports?.ValueKind == JsonValueKind.Array)
            {
                foreach (var p in ports.Value.EnumerateArray().Where(p => p.ValueKind == JsonValueKind.Object))
                    if (Number(p, "PublicPort") is int open && open > 0 && Text(p, "Type") != "udp") list.Add(new ContainerPort(Text(p, "IP"), open, Number(p, "PrivatePort")));
            }
            else if (ports?.ValueKind == JsonValueKind.String)
            {
                foreach (System.Text.RegularExpressions.Match m in PortText.Matches(ports.Value.GetString()))
                {
                    int Part(string name, int otherwise) => m.Groups[name].Success ? int.Parse(m.Groups[name].Value) : otherwise;
                    int from = Part("from", 0), to = Part("to", from), inside = Part("inside", 0);
                    for (int i = 0; i <= to - from && i < 100; i++) list.Add(new ContainerPort(m.Groups["ip"].Value.Trim('[', ']'), from + i, inside + i));
                }
            }
            return list;
        }

        private static readonly System.Text.RegularExpressions.Regex PortText = new System.Text.RegularExpressions.Regex(
            @"(?<ip>\[[^\]]*\]|[\d.]+|::):(?<from>\d{1,5})(?:-(?<to>\d{1,5}))?->(?<inside>\d{1,5})(?:-\d{1,5})?/tcp");

        private static int Number(JsonElement c, string name) => Prop(c, name) is JsonElement v && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out int n) ? n : 0;

        private static string Label(JsonElement c, string key)
        {
            var labels = Prop(c, "Labels");
            if (labels?.ValueKind == JsonValueKind.Object)
                return labels.Value.EnumerateObject().Where(p => p.Name == key).Select(p => p.Value.GetString()).FirstOrDefault();
            if (labels?.ValueKind == JsonValueKind.String)
                return labels.Value.GetString().Split(',').Select(kv => kv.Split('=', 2)).Where(kv => kv.Length == 2 && kv[0] == key).Select(kv => kv[1]).FirstOrDefault();
            return null;
        }

        private static string Text(JsonElement c, string name) => Prop(c, name) is JsonElement v && v.ValueKind == JsonValueKind.String ? v.GetString() : "";

        private static JsonElement? Prop(JsonElement c, string name) =>
            c.EnumerateObject().Where(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)).Select(p => (JsonElement?)p.Value).FirstOrDefault();
    }

    public static class Containers
    {
        /// <summary>The running containers that stop when this WSL distribution is stopped: those of the engine in it, and for
        /// Docker Desktop's own distribution all of Docker Desktop's.</summary>
        public static List<Machine> RunningIn(Machine distribution, IEnumerable<Machine> containers) =>
            containers.Where(c => c.State == MachineState.Running && c.Container?.Program is ContainerProgram p &&
                (string.Equals(p.Distribution, distribution.InternalName, StringComparison.OrdinalIgnoreCase)
                    || (p.Name == "Docker Desktop" && string.Equals(distribution.InternalName, "docker-desktop", StringComparison.OrdinalIgnoreCase)))).ToList();

        /// <summary>The WSL distribution Kiri's engine runs in, from its setup.json: its own, or the person's Ubuntu when
        /// that was chosen at setup. Its own ("kiri") when the file does not say.</summary>
        public static string KiriDistribution(string setupJson)
        {
            try
            {
                string name = (string)JsonNode.Parse(setupJson)?["distro"];
                return string.IsNullOrWhiteSpace(name) ? "kiri" : name;
            }
            catch (Exception ex) when (ex is JsonException || ex is InvalidOperationException) { return "kiri"; }
        }

        private static string ReadKiriSetup()
        {
            try { return File.ReadAllText(Path.Combine(LocalAppData, "Kiri", "setup.json")); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { return "{}"; }
        }

        private static string ProgramFiles => Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        private static string LocalAppData => Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

        /// <summary>The container programs on Windows' side, from the pipes that are open and the files that are there
        /// (no process starts). A program that is installed and stopped is listed, not running (1956A); the plain
        /// engine on Windows (dockerd) only while it runs, as Roda cannot start it.</summary>
        public static List<ContainerProgram> Find(ICollection<string> pipes, Func<string, bool> exists, bool dockerdRuns)
        {
            var found = new List<ContainerProgram>();

            string desktop = Path.Combine(ProgramFiles, "Docker", "Docker", "Docker Desktop.exe");
            if (exists(desktop) || pipes.Contains("dockerDesktopLinuxEngine"))
                found.Add(new ContainerProgram
                {
                    Name = "Docker Desktop",
                    Pipe = "dockerDesktopLinuxEngine",
                    Running = pipes.Contains("dockerDesktopLinuxEngine"),
                    Cli = Path.Combine(ProgramFiles, "Docker", "Docker", "resources", "bin", "docker.exe"),
                    CliPrefix = { "-H", "npipe:////./pipe/dockerDesktopLinuxEngine" },
                    StartExe = exists(desktop) ? desktop : null,
                });

            // Kiri (Apache-2.0): its own window, kiri-win.exe, serves the Docker API on \\.\pipe\kiri and carries it into
            // its engine in WSL; a per-user install in %LOCALAPPDATA%\Kiri, with its own docker.exe
            string kiri = Path.Combine(LocalAppData, "Kiri", "kiri-win.exe");
            if (exists(kiri) || pipes.Contains("kiri"))
                found.Add(new ContainerProgram
                {
                    Name = "Kiri",
                    Pipe = "kiri",
                    Running = pipes.Contains("kiri"),
                    Cli = Path.Combine(LocalAppData, "Kiri", "bin", "docker.exe"),
                    CliPrefix = { "-H", "npipe:////./pipe/kiri" },
                    StartExe = exists(kiri) ? kiri : null,
                });

            string podman = Path.Combine(ProgramFiles, "RedHat", "Podman", "podman.exe");
            string podmanPipe = pipes.Where(p => p.StartsWith("podman-machine-", StringComparison.OrdinalIgnoreCase)).OrderBy(p => p).FirstOrDefault();
            if (exists(podman) || podmanPipe != null)
                found.Add(new ContainerProgram
                {
                    Name = "Podman",
                    Pipe = podmanPipe,
                    Running = podmanPipe != null,
                    Cli = podman,
                    StartExe = exists(podman) ? podman : null,
                    StartArgs = { "machine", "start" },
                });

            if (dockerdRuns && pipes.Contains("docker_engine"))
                found.Add(new ContainerProgram { Name = "Docker", Pipe = "docker_engine", Running = true, Cli = "docker.exe", CliPrefix = { "-H", "npipe:////./pipe/docker_engine" } });

            string wslc = Path.Combine(ProgramFiles, "WSL", "wslc.exe");
            if (exists(wslc)) found.Add(new ContainerProgram { Name = "WSL containers", Cli = wslc, Wslc = true });

            return found;
        }

        /// <summary>Reads every container program and its containers. <paramref name="wsl"/> is the reading of the WSL
        /// distributions: a running one with its own Docker engine is a program of its own. A container that two
        /// programs list (Kiri and Podman also answer on docker_engine) is listed once, under the first.</summary>
        public static (List<ContainerProgram> programs, List<Machine> containers) Read(IEnumerable<Machine> wsl)
        {
            var programs = Find(PipeNames(), File.Exists, Process.GetProcessesByName("dockerd").Length > 0);
            foreach (var kiri in programs.Where(p => p.Name == "Kiri")) kiri.Distribution = KiriDistribution(ReadKiriSetup());
            var containers = new List<Machine>();
            var seen = new HashSet<string>();
            // one program's answer that cannot be read leaves out that program only
            void Add(Func<IEnumerable<Machine>> parse)
            {
                try
                {
                    foreach (var c in parse()) if (seen.Add(c.Container.Id)) containers.Add(c);
                }
                catch (Exception ex) when (ex is JsonException || ex is InvalidOperationException) { }
            }

            foreach (var p in programs.Where(p => p.Running && p.Pipe != null))
            {
                string json = Get(p.Pipe, "/containers/json?all=1");
                if (json == null) p.Running = false;
                else Add(() => ContainerParse.FromEngineApi(json, p));
            }

            var wslc = programs.FirstOrDefault(p => p.Wslc);
            if (wslc != null)
            {
                string text = Terminal.Capture(wslc.Cli, wslc.Args("list", "--all", "--no-trunc", "--format", "json"), Encoding.UTF8);
                wslc.Running = text != null;
                if (text != null) Add(() => ContainerParse.FromCli(text, wslc));
            }

            foreach (var distro in wsl.Where(d => d.State == MachineState.Running && !d.Hidden && d.WslVersion == 2))
            {
                var p = new ContainerProgram { Name = "Docker (" + distro.InternalName + ")", Distribution = distro.InternalName, Running = true, Cli = Wsl.WslPath, CliPrefix = { "-d", distro.InternalName, "-e", "docker" } };
                string text = Terminal.Capture(Wsl.WslPath, new[] { "-d", distro.InternalName, "-e", "sh", "-c", "docker info --format '{{.OperatingSystem}}' && docker ps -a --no-trunc --format '{{json .}}'" }, Encoding.UTF8);
                int before = containers.Count;
                Add(() => WslEngine(text, p) ?? new List<Machine>());
                // a distribution whose docker reaches another program (Kiri's, or Docker Desktop's WSL integration) adds nothing new
                if (containers.Count > before) programs.Add(p);
            }
            return (programs, containers);
        }

        /// <summary>What a WSL distribution's "docker info" and "docker ps" wrote: its containers, or null when it has no
        /// engine of its own (no docker, its engine is down, or docker there is Docker Desktop's).</summary>
        public static List<Machine> WslEngine(string text, ContainerProgram program)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            int end = text.IndexOf('\n');
            string system = (end < 0 ? text : text.Substring(0, end)).Trim();
            if (system.Length == 0 || system.Contains("Docker Desktop", StringComparison.OrdinalIgnoreCase)) return null;
            return ContainerParse.FromCli(end < 0 ? "" : text.Substring(end + 1), program);
        }

        /// <summary>Whether a program that ran still does, from its open pipe, or for an engine in a WSL distribution from the
        /// distributions that run now; null when that cannot be told here. Starts neither a program nor a distribution.</summary>
        public static bool? StillRuns(ContainerProgram p, ICollection<string> pipes, ICollection<string> runningDistributions)
        {
            if (p.Pipe != null) return pipes == null || pipes.Count == 0 ? null : pipes.Contains(p.Pipe);
            return p.Distribution == null || runningDistributions == null ? null : runningDistributions.Contains(p.Distribution);
        }

        internal static List<string> PipeNames()
        {
            const string prefix = @"\\.\pipe\";
            try
            {
                return Directory.GetFiles(prefix).Select(p => p.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ? p.Substring(prefix.Length) : p).ToList();
            }
            catch (Exception ex) when (ex is IOException || ex is ArgumentException)
            {
                return new List<string>();   // a pipe name Windows lists but .NET cannot take spoils the whole listing
            }
        }

        // the Docker Engine API over a named pipe; null when nothing answers in time
        private static string Get(string pipe, string path)
        {
            var handler = new SocketsHttpHandler
            {
                ConnectCallback = async (context, token) =>
                {
                    var stream = new NamedPipeClientStream(".", pipe, PipeDirection.InOut, PipeOptions.Asynchronous);
                    await stream.ConnectAsync(2000, token);
                    return stream;
                },
            };
            using var http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(5) };
            try
            {
                return http.GetStringAsync("http://localhost" + path).GetAwaiter().GetResult();
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException || ex is IOException || ex is TimeoutException)
            {
                return null;
            }
        }

        /// <summary>Start, stop or restart a container; null when done, otherwise why not.</summary>
        public static string Run(Machine m, string verb)
        {
            var p = m.Container.Program;
            if (p.Wslc && verb == "restart") return Run(m, "stop") ?? Run(m, "start");
            return Terminal.RunForError(p.Cli, p.Args(verb, m.Container.Id), 60000);
        }

        /// <summary>A shell in the container, in Windows Terminal (1811B): bash where there is one, else sh.</summary>
        public static void OpenShell(Machine m)
        {
            var p = m.Container.Program;
            Terminal.Open(m.DisplayName, p.Cli, p.Args("exec", "-i", "-t", m.Container.Id, "sh", "-c", "command -v bash >/dev/null && exec bash || exec sh").ToArray());
        }

        /// <summary>A Kiri machine's terminal (4470A), by Kiri's own command: it knows the machine's user and home folder.</summary>
        public static void OpenKiriMachine(Machine m) =>
            Terminal.Open(m.DisplayName, Path.Combine(Path.GetDirectoryName(m.Container.Program.Cli), "kiri.exe"), "machine", "shell", m.InternalName);

        /// <summary>Its live logs in Windows Terminal (1811B).</summary>
        public static void OpenLogs(Machine m)
        {
            var p = m.Container.Program;
            Terminal.Open(MachinesText.L("Logs of {0}", m.DisplayName), p.Cli, p.Args("logs", "--follow", "--tail", "200", m.Container.Id).ToArray());
        }

        /// <summary>1956A: starts a container program that is not running; null when started, otherwise why not.</summary>
        public static string StartProgram(ContainerProgram p)
        {
            if (p.StartArgs.Count > 0) return Terminal.RunForError(p.StartExe, p.StartArgs, 300000);
            using var started = Process.Start(new ProcessStartInfo(p.StartExe) { UseShellExecute = true });
            return null;
        }
    }
}
