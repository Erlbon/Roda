// Roda addition (13 Dec 2026, roadmap 3aq, slice 2: 2933A, 2921A, 2572A). Licensed under the Apache License 2.0, like the
// rest of this tree. Roda writes a client only where none exists: otherwise it runs a program with its own interface
// (the owner, 13 Dec 2026). The programs Roda knows how to start, which are on this PC, and which one a computer uses.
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

        /// <summary>The <see cref="RemoteComputer.Protocol"/>s whose entries the program opens ("rdp", "sqlserver", "sftp"...);
        /// empty for a program that only shows as a line in Tools.</summary>
        public IReadOnlyList<string> Protocols { get; init; } = Array.Empty<string>();

        /// <summary>The program's file name; null for a program Windows brings.</summary>
        public string Exe { get; init; }

        /// <summary>The Roda part that brings the program (spokes.json); "Get ..." then adds it. Null for another maker's.</summary>
        public string PartId { get; init; }

        /// <summary>The maker's page, for "Get it...".</summary>
        public string DownloadUrl { get; init; }

        /// <summary>Where the program lies when Windows has no App Paths entry for it: folders under Program Files, with
        /// "*" for a name that changes with the version ("Microsoft SQL Server Management Studio */Common7/IDE").</summary>
        public IReadOnlyList<string> InFolders { get; init; } = Array.Empty<string>();

        public string Name => MachinesText.L(English);
        public bool IsWindowsOwn => Exe == null;
    }

    public static class ClientPrograms
    {
        public static readonly ClientProgram RemoteDesktopConnection = new ClientProgram { Id = "mstsc", English = "Remote Desktop Connection", Protocols = new[] { "rdp" } };
        public static readonly ClientProgram SpokeQuadrum = new ClientProgram { Id = "quadrum", English = "Spoke-Quadrum", Protocols = new[] { "rdp" }, Exe = QuadrumLauncher.ExeName, PartId = "quadrum" };
        public static readonly ClientProgram WindowsSsh = new ClientProgram { Id = "ssh", English = "Windows' own ssh in Windows Terminal", Protocols = new[] { "ssh" } };
        public static readonly ClientProgram Putty = new ClientProgram { Id = "putty", English = "PuTTY", Protocols = new[] { "ssh" }, Exe = "putty.exe", DownloadUrl = "https://www.chiark.greenend.org.uk/~sgtatham/putty/latest.html" };

        // 2978A: the programs a database entry opens in (the page addresses are from memory, not opened)
        public static readonly ClientProgram Ssms = new ClientProgram
        {
            Id = "ssms", English = "SQL Server Management Studio", Protocols = new[] { "sqlserver" }, Exe = "Ssms.exe",
            DownloadUrl = "https://learn.microsoft.com/en-us/ssms/install/install",
            InFolders = new[] { "Microsoft SQL Server Management Studio */Common7/IDE", "Microsoft SQL Server Management Studio */Release/Common7/IDE" },
        };
        public static readonly ClientProgram DBeaver = new ClientProgram { Id = "dbeaver", English = "DBeaver", Protocols = new[] { "sqlserver", "postgresql" }, Exe = "dbeaver.exe", DownloadUrl = "https://dbeaver.io/download/" };

        // 2981A: the programs a file server entry opens in; Explorer opens a share (SMB)
        public static readonly ClientProgram FileExplorer = new ClientProgram { Id = "explorer", English = "File Explorer", Protocols = new[] { "smb" } };
        public static readonly ClientProgram WinScp = new ClientProgram { Id = "winscp", English = "WinSCP", Protocols = new[] { "ftp", "ftps", "sftp", "webdav" }, Exe = "WinSCP.exe", DownloadUrl = "https://winscp.net/eng/download.php" };
        public static readonly ClientProgram FileZilla = new ClientProgram { Id = "filezilla", English = "FileZilla", Protocols = new[] { "ftp", "ftps", "sftp" }, Exe = "filezilla.exe", DownloadUrl = "https://filezilla-project.org/download.php?type=client" };
        public static readonly ClientProgram MRemoteNg = new ClientProgram { Id = "mremoteng", English = "mRemoteNG", Exe = "mRemoteNG.exe", DownloadUrl = "https://mremoteng.org/download" };
        public static readonly ClientProgram MobaXterm = new ClientProgram { Id = "mobaxterm", English = "MobaXterm", Exe = "MobaXterm.exe", DownloadUrl = "https://mobaxterm.mobatek.net/download.html" };

        /// <summary>The programs that open an entry of a protocol, Windows' own first: the order an entry's default follows.</summary>
        public static readonly IReadOnlyList<ClientProgram> Handlers = new[] { RemoteDesktopConnection, SpokeQuadrum, WindowsSsh, Putty, Ssms, DBeaver, FileExplorer, WinScp, FileZilla };

        /// <summary>The programs that open an SSH computer's files, the first one found is used (2921A, 2572A).</summary>
        public static readonly IReadOnlyList<ClientProgram> FileProgramsOrder = new[] { WinScp, FileZilla };

        /// <summary>Programs that handle several protocols themselves: lines in the Tools box (2933A).</summary>
        public static readonly IReadOnlyList<ClientProgram> Several = new[] { MRemoteNg, MobaXterm, WinScp };

        public static IEnumerable<ClientProgram> For(string protocol) =>
            Handlers.Where(p => p.Protocols.Contains(protocol, StringComparer.OrdinalIgnoreCase));

        public static ClientProgram ById(string id) => Handlers.Concat(Several).FirstOrDefault(p => p.Id == id);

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

        /// <summary>Folders Windows keeps closed (Program Files\WindowsApps) are passed over: opening the Machines menu threw
        /// on them (six errors in the log of 13 Dec 2026).</summary>
        private static readonly EnumerationOptions Readable = new EnumerationOptions { IgnoreInaccessible = true, AttributesToSkip = 0 };

        public static bool IsOnThisPc(ClientProgram p) =>
            p.IsWindowsOwn
            || (p.Id == SpokeQuadrum.Id && QuadrumLauncher.FindExe() != null)
            || Locate(p) != null;

        public static string Locate(ClientProgram p) => Locate(p.Exe, p.InFolders);

        /// <summary>The program's file: the place Windows registered it, then the folders on the path, then the program
        /// folders one and two levels down. The answer is kept for half a minute, so a panel that draws often does not
        /// walk the disk each time.</summary>
        public static string Locate(string exe, IReadOnlyList<string> inFolders = null)
        {
            lock (CacheLock)
            {
                if (Cache.TryGetValue(exe, out var hit) && DateTime.UtcNow - hit.at < TimeSpan.FromSeconds(30)) return hit.path;
            }
            string path = Search(exe, inFolders);   // the disk walk is outside the lock, so another caller is not held up by it
            lock (CacheLock) Cache[exe] = (path, DateTime.UtcNow);
            return path;
        }

        private static string Search(string exe, IReadOnlyList<string> inFolders)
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
                string found = FindUnder(root, inFolders, exe);
                if (found != null) return found;
                foreach (var first in Directory.EnumerateDirectories(root, "*", Readable))
                {
                    string at = Path.Combine(first, exe);
                    if (File.Exists(at)) return at;
                    foreach (var second in Directory.EnumerateDirectories(first, "*", Readable))
                    {
                        at = Path.Combine(second, exe);
                        if (File.Exists(at)) return at;
                    }
                }
            }
            return null;
        }

        /// <summary>The program's file in the first of <paramref name="patterns"/> that exists under <paramref name="root"/>
        /// (a folder path with "/" between folder names and "*" standing for part of a name), or null.</summary>
        public static string FindUnder(string root, IEnumerable<string> patterns, string exe)
        {
            foreach (var pattern in patterns ?? Array.Empty<string>())
            {
                var dirs = new List<string> { root };
                foreach (var part in pattern.Split('/'))
                {
                    dirs = dirs.SelectMany(d => Directory.EnumerateDirectories(d, part, Readable)).ToList();
                }
                foreach (var dir in dirs)
                {
                    string at = Path.Combine(dir, exe);
                    if (File.Exists(at)) return at;
                }
            }
            return null;
        }

        // ---- starting them ----

        /// <summary>Opens an entry with its program. Windows' own Remote Desktop and ssh go through <see cref="Remote"/>; a
        /// database or file server entry needs a program (null is for a computer only).</summary>
        public static void Open(RemoteComputer pc, ClientProgram program)
        {
            if (program == null || program.Id == RemoteDesktopConnection.Id) Remote.ConnectRdp(pc);
            else if (program.Id == WindowsSsh.Id) Remote.ConnectSsh(pc);
            else if (program.Id == FileExplorer.Id) OpenShare(pc);
            else Start(program, ArgumentsFor(pc, program));
        }

        /// <summary>2935D: a Citrix entry is an .ica file or a Workspace address, and Windows hands either to what is installed
        /// for it (Citrix Workspace for the file, the browser for the address). Only an existing .ica file or an http(s)
        /// address is started; Roda holds no password.</summary>
        public static void OpenIca(RemoteComputer pc)
        {
            string target = IcaTarget(pc, File.Exists);
            using var p = Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
        }

        /// <summary>The file or address a Citrix entry starts; throws where it would start anything else.</summary>
        public static string IcaTarget(RemoteComputer pc, Func<string, bool> fileExists)
        {
            string value = (pc.Address ?? "").Trim();
            if (value.EndsWith(".ica", StringComparison.OrdinalIgnoreCase))
            {
                if (!fileExists(value)) throw new FileNotFoundException("The .ica file of this entry is not there.", value);
                return value;
            }
            if (Uri.TryCreate(value, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)) return uri.AbsoluteUri;
            throw new ArgumentException("A Citrix entry is an .ica file or an http(s) address.");
        }

        /// <summary>The port of TailRemote's page over Tailscale (its own CLI prints https://&lt;MagicDNS name&gt;:7443).</summary>
        public const int TailRemotePort = 7443;

        /// <summary>TailRemote (AGPL-3.0) runs as its own program on the other computer and is seen in a web browser, so Roda
        /// opens its page in the default browser and carries none of its code (13 Dec 2026). Tailscale's certificate is made
        /// for the MagicDNS name, so a short name is widened to the peer's MagicDNS name when the tailnet lists it.</summary>
        public static void OpenTailRemote(RemoteComputer pc, IEnumerable<TailscalePeer> peers)
        {
            using var p = Process.Start(new ProcessStartInfo(TailRemoteLink(pc, peers)) { UseShellExecute = true });
        }

        /// <summary>The page a TailRemote entry opens: https://host:port/. The address is a name or an address, with ":port"
        /// when not 7443, or such a link. Throws for anything else, and for a link with a query: TailRemote's LAN mode puts
        /// its secret token there, and Roda keeps no secrets.</summary>
        public static string TailRemoteLink(RemoteComputer pc, IEnumerable<TailscalePeer> peers)
        {
            string value = (pc.Address ?? "").Trim();
            if (!value.Contains("://", StringComparison.Ordinal)) value = "https://" + value;
            if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps
                || uri.UserInfo.Length > 0 || uri.Query.Length > 0
                || (uri.HostNameType != UriHostNameType.Dns && uri.HostNameType != UriHostNameType.IPv4 && uri.HostNameType != UriHostNameType.IPv6))
                throw new ArgumentException("A TailRemote entry is a Tailscale name or address, with :port when it is not 7443.");
            string host = uri.Host;
            if (uri.HostNameType == UriHostNameType.Dns && !host.Contains('.'))
                host = peers?.FirstOrDefault(p => !string.IsNullOrEmpty(p.DnsName) && p.Matches(host))?.DnsName ?? host;
            int port = uri.IsDefaultPort ? TailRemotePort : uri.Port;
            return "https://" + host + ":" + port + "/";
        }

        /// <summary>What a program is given to open an entry.</summary>
        public static string[] ArgumentsFor(RemoteComputer pc, ClientProgram program) => program.Id switch
        {
            "ssms" => SsmsArguments(pc),
            "dbeaver" => DbeaverArguments(pc),
            "winscp" or "filezilla" => new[] { FileUrl(pc) },
            _ => PuttyArguments(pc),
        };

        /// <summary>SQL Server Management Studio: -S server (with ",port"), -d database, -U user. No -U means Windows sign-in
        /// (Microsoft's page "Use Command-Line Parameters to Open SQL Server Management Studio"; the comma before the port is
        /// SQL Server's own way of writing it and was not tried).</summary>
        public static string[] SsmsArguments(RemoteComputer pc)
        {
            string server = SafeToken(pc.Address, "address");
            var args = new List<string> { "-S", pc.Port > 0 && pc.Port <= 65535 ? server + "," + pc.Port : server };
            if (!string.IsNullOrWhiteSpace(pc.Path)) { args.Add("-d"); args.Add(SafeToken(pc.Path, "database")); }
            if (!string.IsNullOrWhiteSpace(pc.User)) { args.Add("-U"); args.Add(SafeToken(pc.User, "user name")); }
            return args.ToArray();
        }

        /// <summary>DBeaver: -con "driver=...|host=...|port=...|database=...|user=...|name=...|connect=true" (DBeaver's page
        /// "Command line"). Its driver names for PostgreSQL and SQL Server are not checked.</summary>
        public static string[] DbeaverArguments(RemoteComputer pc)
        {
            var parts = new List<string>
            {
                "driver=" + (string.Equals(pc.Protocol, "postgresql", StringComparison.OrdinalIgnoreCase) ? "PostgreSQL" : "SQL Server"),
                "host=" + SafeToken(pc.Address, "address"),
            };
            if (pc.Port > 0 && pc.Port <= 65535) parts.Add("port=" + pc.Port);
            if (!string.IsNullOrWhiteSpace(pc.Path)) parts.Add("database=" + SafeToken(pc.Path, "database"));
            if (!string.IsNullOrWhiteSpace(pc.User)) parts.Add("user=" + SafeToken(pc.User, "user name"));
            if (!string.IsNullOrWhiteSpace(pc.Name)) parts.Add("name=" + pc.Name.Replace("|", " ").Trim());
            parts.Add("connect=true");
            return new[] { "-con", string.Join("|", parts) };
        }

        private static string SafeToken(string value, string what)
        {
            string token = (value ?? "").Trim();
            if (!Remote.IsSafeSshToken(token) || token.Contains('|')) throw new ArgumentException("The " + what + " of this entry cannot be given to a program safely.");
            return token;
        }

        /// <summary>The address of a file server in the form WinSCP and FileZilla take: scheme://user@host:port/path. FTPS is
        /// FTP over TLS asked for explicitly ("ftpes", port 21); WebDAV is "https" (WinSCP only).</summary>
        public static string FileUrl(RemoteComputer pc)
        {
            string host = SafeToken(pc.Address, "address");
            string scheme = pc.Protocol?.ToLowerInvariant() switch
            {
                "ftps" => "ftpes",
                "webdav" => "https",
                var other => other,
            };
            string user = string.IsNullOrWhiteSpace(pc.User) ? "" : Uri.EscapeDataString(pc.User.Trim()) + "@";
            string port = pc.Port > 0 && pc.Port <= 65535 ? ":" + pc.Port : "";
            string path = string.Join("/", (pc.Path ?? "").Split(new[] { '/', (char)92 }, StringSplitOptions.RemoveEmptyEntries).Select(Uri.EscapeDataString));
            return scheme + "://" + user + host + port + "/" + path;
        }

        /// <summary>A share in Explorer: \\server\share\folder. A port does not apply to it.</summary>
        public static string SharePath(RemoteComputer pc)
        {
            string host = SafeToken(pc.Address, "address");
            string rest = string.Join(((char)92).ToString(), (pc.Path ?? "").Split(new[] { '/', (char)92 }, StringSplitOptions.RemoveEmptyEntries));
            return new string((char)92, 2) + host + (rest.Length > 0 ? (char)92 + rest : "");
        }

        private static void OpenShare(RemoteComputer pc)
        {
            using var p = Process.Start(new ProcessStartInfo(SharePath(pc)) { UseShellExecute = true });
        }

        /// <summary>Opens an SSH computer's files in the file program: its address as an sftp:// link. Roda moves
        /// no file and holds no password.</summary>
        public static void OpenFiles(RemoteComputer pc, ClientProgram program) => Start(program, new[] { SftpUrl(pc) });

        public static void StartProgram(ClientProgram program) => Start(program, Array.Empty<string>());

        private static void Start(ClientProgram program, IEnumerable<string> args)
        {
            var psi = new ProcessStartInfo(Locate(program) ?? program.Exe) { UseShellExecute = false };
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
