// Roda addition (13 Dec 2026, roadmap 3aq, slice 2: 2933A, 2921A, 2572A). Licensed under the Apache License 2.0, like the
// rest of this tree. Roda writes a client only where none exists: otherwise it runs a program with its own interface
// (Erlend, 13 Dec 2026). The programs Roda knows how to start, which are on this PC, and which one a computer uses.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Microsoft.Win32;

namespace Roda.Machines
{
    public sealed class ClientProgram
    {
        public string Id { get; init; }

        /// <summary>The name in English; <see cref="Name"/> is the one shown.</summary>
        public string English { get; init; }

        /// <summary>"rdp" or "ssh" for a program that handles that one protocol; null for one that handles several itself.</summary>
        public string Protocol { get; init; }

        /// <summary>The program's file name; null for a program Windows brings.</summary>
        public string Exe { get; init; }

        /// <summary>The maker's page, for "Get it...".</summary>
        public string DownloadUrl { get; init; }

        public string Name => MachinesText.L(English);
        public bool IsWindowsOwn => Exe == null;
    }

    public static class ClientPrograms
    {
        public static readonly ClientProgram RemoteDesktopConnection = new ClientProgram { Id = "mstsc", English = "Remote Desktop Connection", Protocol = "rdp" };
        public static readonly ClientProgram WindowsSsh = new ClientProgram { Id = "ssh", English = "Windows' own ssh in Windows Terminal", Protocol = "ssh" };
        public static readonly ClientProgram Putty = new ClientProgram { Id = "putty", English = "PuTTY", Protocol = "ssh", Exe = "putty.exe", DownloadUrl = "https://www.chiark.greenend.org.uk/~sgtatham/putty/latest.html" };

        public static readonly ClientProgram WinScp = new ClientProgram { Id = "winscp", English = "WinSCP", Exe = "WinSCP.exe", DownloadUrl = "https://winscp.net/eng/download.php" };
        public static readonly ClientProgram FileZilla = new ClientProgram { Id = "filezilla", English = "FileZilla", Exe = "filezilla.exe", DownloadUrl = "https://filezilla-project.org/download.php?type=client" };
        public static readonly ClientProgram MRemoteNg = new ClientProgram { Id = "mremoteng", English = "mRemoteNG", Exe = "mRemoteNG.exe", DownloadUrl = "https://mremoteng.org/download" };
        public static readonly ClientProgram MobaXterm = new ClientProgram { Id = "mobaxterm", English = "MobaXterm", Exe = "MobaXterm.exe", DownloadUrl = "https://mobaxterm.mobatek.net/download.html" };

        /// <summary>The programs that take one protocol, Windows' own first: the order a computer's default follows.</summary>
        public static readonly IReadOnlyList<ClientProgram> OneProtocol = new[] { RemoteDesktopConnection, WindowsSsh, Putty };

        /// <summary>The programs that open an SSH computer's files, the first one found is used (2921A, 2572A).</summary>
        public static readonly IReadOnlyList<ClientProgram> FileProgramsOrder = new[] { WinScp, FileZilla };

        /// <summary>Programs that handle several protocols themselves: lines in the Tools box (2933A).</summary>
        public static readonly IReadOnlyList<ClientProgram> Several = new[] { MRemoteNg, MobaXterm, WinScp };

        public static IEnumerable<ClientProgram> For(string protocol) =>
            OneProtocol.Where(p => string.Equals(p.Protocol, protocol, StringComparison.OrdinalIgnoreCase));

        public static ClientProgram ById(string id) =>
            OneProtocol.Concat(Several).Concat(FileProgramsOrder).FirstOrDefault(p => p.Id == id);

        /// <summary>The program a computer opens with: its own choice, else the default for its protocol, else the first
        /// one found (Windows' own). <paramref name="found"/> says whether a program is on this PC.</summary>
        public static ClientProgram Choose(RemoteComputer pc, MachinesData data, Func<ClientProgram, bool> found)
        {
            var candidates = For(pc.Protocol).Where(found).ToList();
            string wanted = pc.OpenWith;
            if (wanted == null) data.DefaultPrograms.TryGetValue(pc.Protocol.ToLowerInvariant(), out wanted);
            return candidates.FirstOrDefault(p => p.Id == wanted) ?? candidates.FirstOrDefault();
        }

        /// <summary>The first file program found, or null.</summary>
        public static ClientProgram FileProgram(Func<ClientProgram, bool> found) => FileProgramsOrder.FirstOrDefault(found);

        // ---- finding a program on this PC ----

        private static readonly Dictionary<string, (string path, DateTime at)> Cache = new Dictionary<string, (string, DateTime)>();
        private static readonly object CacheLock = new object();
        private const char Quote = (char)34;   // App Paths values may be quoted

        public static bool IsOnThisPc(ClientProgram p) => p.IsWindowsOwn || Locate(p.Exe) != null;

        /// <summary>The program's file: the place Windows registered it, then the folders on the path, then the program
        /// folders one and two levels down. The answer is kept for half a minute, so a panel that draws often does not
        /// walk the disk each time.</summary>
        public static string Locate(string exe)
        {
            lock (CacheLock)
            {
                if (Cache.TryGetValue(exe, out var hit) && DateTime.UtcNow - hit.at < TimeSpan.FromSeconds(30)) return hit.path;
                string path = Search(exe);
                Cache[exe] = (path, DateTime.UtcNow);
                return path;
            }
        }

        private static string Search(string exe)
        {
            foreach (var hive in new[] { Registry.LocalMachine, Registry.CurrentUser })
            {
                using var key = hive.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\" + exe);
                if (key?.GetValue(null) is string registered && File.Exists(registered.Trim(Quote))) return registered.Trim(Quote);
            }
            foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                string file = Path.Combine(dir.Trim(), exe);
                if (File.Exists(file)) return file;
            }
            var roots = new[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs"),
            }.Where(r => !string.IsNullOrEmpty(r) && Directory.Exists(r)).Distinct();
            foreach (var root in roots)
            {
                foreach (var first in Directory.EnumerateDirectories(root))
                {
                    string at = Path.Combine(first, exe);
                    if (File.Exists(at)) return at;
                    foreach (var second in Directory.EnumerateDirectories(first))
                    {
                        at = Path.Combine(second, exe);
                        if (File.Exists(at)) return at;
                    }
                }
            }
            return null;
        }

        // ---- starting them ----

        /// <summary>Opens a computer with its program. Windows' own two go through <see cref="Remote"/>.</summary>
        public static void Open(RemoteComputer pc, ClientProgram program)
        {
            if (program == null || program.Id == RemoteDesktopConnection.Id) Remote.ConnectRdp(pc);
            else if (program.Id == WindowsSsh.Id) Remote.ConnectSsh(pc);
            else Start(program.Exe, PuttyArguments(pc));
        }

        /// <summary>Opens an SSH computer's files in the file program: its address as an sftp:// link. Roda moves
        /// no file and holds no password.</summary>
        public static void OpenFiles(RemoteComputer pc, ClientProgram program) => Start(program.Exe, new[] { SftpUrl(pc) });

        public static void StartProgram(ClientProgram program) => Start(program.Exe, Array.Empty<string>());

        private static void Start(string exe, IEnumerable<string> args)
        {
            var psi = new ProcessStartInfo(Locate(exe) ?? exe) { UseShellExecute = false };
            foreach (var a in args) psi.ArgumentList.Add(a);
            using var p = Process.Start(psi);
        }

        /// <summary>PuTTY's arguments for a computer: "-ssh", the port, then user@host. Null when a part could not be given
        /// safely (a name that starts with "-" would be read as an option).</summary>
        public static string[] PuttyArguments(RemoteComputer pc)
        {
            string host = (pc.Address ?? "").Trim();
            string user = (pc.User ?? "").Trim();
            if (!Remote.IsSafeSshToken(host) || (user.Length > 0 && !Remote.IsSafeSshToken(user))) throw new ArgumentException("This computer's address or user name cannot be given to PuTTY.");
            var args = new List<string> { "-ssh" };
            if (pc.Port > 0 && pc.Port != 22 && pc.Port <= 65535) { args.Add("-P"); args.Add(pc.Port.ToString()); }
            args.Add(user.Length > 0 ? user + "@" + host : host);
            return args.ToArray();
        }

        /// <summary>"sftp://user@host:port/" for WinSCP and FileZilla.</summary>
        public static string SftpUrl(RemoteComputer pc)
        {
            string host = (pc.Address ?? "").Trim();
            if (!Remote.IsSafeSshToken(host)) throw new ArgumentException("This computer's address cannot be opened as a link.");
            string user = string.IsNullOrWhiteSpace(pc.User) ? "" : Uri.EscapeDataString(pc.User.Trim()) + "@";
            string port = pc.Port > 0 && pc.Port != 22 && pc.Port <= 65535 ? ":" + pc.Port : "";
            return "sftp://" + user + host + port + "/";
        }
    }
}
