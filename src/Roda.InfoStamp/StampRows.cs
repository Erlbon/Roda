using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Roda.InfoStamp
{
    /// <summary>One kind of row, as the settings page lists it (2015C: each can be ticked off), and its group (2335A).</summary>
    public sealed class StampKind
    {
        public StampKind(string key, string name, string group, bool inPe)
        {
            Key = key;
            Name = name;
            Group = group;
            InPe = inPe;
        }

        public string Key { get; }
        public string Name { get; }

        /// <summary>The group heading it is shown under; empty for the header's user (2339B).</summary>
        public string Group { get; }

        /// <summary>2024B: shown in RodaPE too.</summary>
        public bool InPe { get; }
    }

    /// <summary>
    /// The stamp's rows. Built from W11PPI's rows (2015C) and changed by cards 2326-2339 (7 Dec 2026): sorted into groups
    /// with headings (2335A: This PC, Reach, Load, Storage, Security); the user in the header (2339B); the domain row only for
    /// a domain or a named workgroup (2326B); a shorter uptime (2328A); no virtual adapters in Network (2329A); memory in
    /// whole GB with a percent (2330A); the CPU's name trimmed, with its cores (2331A); the drives with their volumes under
    /// them, with bars (2332A, 2336A); restart pending only when it is (2333A); CPU and memory bars (2337A); temperatures
    /// (2338B). No "Updated" row: the stamp is live.
    /// </summary>
    public static class StampRows
    {
        public const string KindUser = "user";
        public const string KindDomain = "domain";
        public const string KindWindows = "windows";
        public const string KindUptime = "uptime";
        public const string KindRestartPending = "restartpending";
        public const string KindRoda = "roda";
        public const string KindNetwork = "network";
        public const string KindTailscale = "tailscale";
        public const string KindRdp = "rdp";
        public const string KindCpu = "cpu";
        public const string KindTemperature = "temperature";
        public const string KindMemory = "memory";
        public const string KindGraphics = "graphics";
        public const string KindVideoMemory = "vram";
        public const string KindDisks = "disks";
        public const string KindAccessGuard = "accessguard";
        public const string KindPasswords = "passwords";
        public const string KindPatch = "patch";
        public const string KindRestarts = "restarts";
        public const string KindDiskErrors = "diskerrors";

        public const string GroupPc = "This PC";
        public const string GroupReach = "Reach";
        public const string GroupLoad = "Load";
        public const string GroupStorage = "Storage";
        public const string GroupSecurity = "Security";

        /// <summary>
        /// The groups, in the stamp's order (2335A). The owner, 7 Dec 2026: no "W11PPI" heading; W11PPI's rows go where one
        /// looks for them: the access check in Reach under Remote Desktop, unexpected restarts in This PC, disk errors in
        /// Storage, the install passwords and the updates in Security.
        /// </summary>
        public static IReadOnlyList<string> Groups { get; } = new[] { GroupPc, GroupReach, GroupLoad, GroupStorage, GroupSecurity };

        /// <summary>A yellow CPU or graphics temperature from here (°C).</summary>
        public const double HotCelsius = 85;

        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private const double GiB = 1024.0 * 1024 * 1024;

        /// <summary>Every kind, in the stamp's order (the host name is the header and is always there).</summary>
        public static IReadOnlyList<StampKind> Kinds { get; } = new[]
        {
            new StampKind(KindUser, "Signed-in user (in the header)", "", false),
            new StampKind(KindDomain, "Domain or workgroup", GroupPc, false),
            new StampKind(KindWindows, "Windows", GroupPc, false),
            new StampKind(KindUptime, "Up for", GroupPc, false),
            new StampKind(KindRestarts, "Unexpected restarts", GroupPc, false),
            new StampKind(KindRestartPending, "Restart pending", GroupPc, false),
            new StampKind(KindRoda, "Roda version", GroupPc, false),
            new StampKind(KindNetwork, "Network", GroupReach, true),
            new StampKind(KindTailscale, "Tailscale", GroupReach, true),
            new StampKind(KindRdp, "Remote Desktop", GroupReach, false),
            new StampKind(KindAccessGuard, "Access check", GroupReach, false),
            new StampKind(KindCpu, "CPU", GroupLoad, true),
            new StampKind(KindTemperature, "Temperatures (the CPU's needs LibreHardwareMonitor or HWiNFO running)", GroupLoad, false),
            new StampKind(KindMemory, "Memory", GroupLoad, true),
            new StampKind(KindGraphics, "Graphics", GroupLoad, true),
            new StampKind(KindVideoMemory, "Video memory in use", GroupLoad, true),
            new StampKind(KindDisks, "Drives and volumes", GroupStorage, true),
            new StampKind(KindDiskErrors, "Disk errors", GroupStorage, false),
            new StampKind(KindPasswords, "Install passwords", GroupSecurity, false),
            new StampKind(KindPatch, "Updates", GroupSecurity, false),
        };

        private static readonly Dictionary<string, string> GroupByKey = Kinds.ToDictionary(k => k.Key, k => k.Group, StringComparer.OrdinalIgnoreCase);

        /// <summary>The group a kind is shown under; "" for an unknown kind.</summary>
        public static string GroupOf(string key) => key != null && GroupByKey.TryGetValue(key, out string g) ? g : "";

        /// <summary>
        /// 2339B: the header on one line, "WORKSTATION · alex", "WORKSTATION · CORP\anna" for a user of another domain, and
        /// "remotely connected" added for a Remote Desktop session (at the machine, nothing is said). With the user ticked
        /// off, the host name alone.
        /// </summary>
        public static string Title(StampFacts f, IEnumerable<string> hidden)
        {
            string host = f?.HostName ?? Environment.MachineName;
            if (f == null || (hidden != null && hidden.Contains(KindUser, StringComparer.OrdinalIgnoreCase)) || string.IsNullOrEmpty(f.UserName)) return host;
            string user = string.IsNullOrEmpty(f.UserDomain) || string.Equals(f.UserDomain, host, StringComparison.OrdinalIgnoreCase)
                ? f.UserName
                : f.UserDomain + "\\" + f.UserName;
            return host + " · " + user + (f.RemoteSession ? ", remotely connected" : "");
        }

        /// <summary>All rows the facts give, in their groups, before the ticks (Visible) are applied. <paramref name="pe"/>: only the PE's kinds.</summary>
        public static List<StampRow> Build(StampFacts f, DateTime now, bool pe)
        {
            var rows = new List<StampRow>();
            if (f == null) return rows;

            // ---- This PC
            StampRow domain = DomainRow(f.DomainOrWorkgroup);
            if (domain != null) rows.Add(domain);
            if (!string.IsNullOrEmpty(f.WindowsCaption))
                rows.Add(new StampRow(KindWindows, "Windows", WindowsText(f.WindowsCaption, f.WindowsDisplayVersion, f.WindowsBuild)));
            if (f.Uptime.HasValue) rows.Add(new StampRow(KindUptime, "Up for", UptimeText(f.Uptime.Value, now)));
            List<StampRow> health = W11ppiStatus.HealthEvents(f.HealthEventsJson, now).ToList();
            rows.AddRange(health.Where(r => r.Key == KindRestarts));
            if (f.RestartPending) rows.Add(new StampRow(KindRestartPending, "Restart", "pending (will not restart by itself)", StampLevel.Warn));
            if (!string.IsNullOrEmpty(f.RodaVersion)) rows.Add(new StampRow(KindRoda, "Roda", f.RodaVersion) { CopyValue = f.RodaVersionFull });

            // ---- Reach
            rows.AddRange(Network(f.Networks));
            if (f.TailscaleInstalled)
            {
                rows.Add(string.IsNullOrEmpty(f.TailscaleAddress)
                    ? new StampRow(KindTailscale, "Tailscale", "installed, not connected", StampLevel.Warn)
                    : new StampRow(KindTailscale, "Tailscale", f.TailscaleAddress));
            }
            if (f.RdpDeny == 0) rows.Add(new StampRow(KindRdp, "Remote Desktop", string.Format(Inv, "on, port {0}", f.RdpPort)));
            // red only where W11PPI set the PC up for remote use; elsewhere off is how Windows comes (2015C: sensible without W11PPI)
            else if (f.RdpDeny == 1) rows.Add(f.W11ppiPresent ? new StampRow(KindRdp, "Remote Desktop", "OFF", StampLevel.Bad) : new StampRow(KindRdp, "Remote Desktop", "off"));
            else rows.Add(new StampRow(KindRdp, "Remote Desktop", "?", StampLevel.Warn));
            Add(rows, W11ppiStatus.AccessGuard(f.AccessGuardJson, now));

            // ---- Load
            var cpu = new StampRow(KindCpu, "CPU", CpuText(f.Cpu, f.CpuCores, f.CpuThreads), f.CpuLoad >= 0.9 ? StampLevel.Warn : StampLevel.Normal);
            if (f.CpuLoad.HasValue) { cpu.Figure = Percent(f.CpuLoad.Value); cpu.BarValue = Clamp(f.CpuLoad.Value); cpu.Bar = StampBar.Fill; }
            rows.Add(cpu);
            if (f.CpuTemperature.HasValue) rows.Add(TemperatureRow(f.CpuTemperature.Value));
            StampRow memory = MemoryRow(f.MemoryTotalBytes, f.MemoryFreeBytes, f.MemoryInstalledBytes);
            if (memory != null) rows.Add(memory);
            if (!string.IsNullOrEmpty(f.Graphics))
            {
                rows.Add(new StampRow(KindGraphics, "Graphics", f.Graphics.Trim()));
                StampRow vram = VideoMemoryRow(f.GpuMemoryTotalBytes, f.GpuMemoryUsedBytes);
                if (vram != null) rows.Add(vram);
                if (f.GpuTemperature.HasValue) rows.Add(TemperatureRow(f.GpuTemperature.Value));
            }

            // ---- Storage (2336A)
            rows.AddRange(Storage(f.Drives, f.Disks, W11ppiStatus.HealthDisks(f.HealthDisksJson)));
            rows.AddRange(health.Where(r => r.Key == KindDiskErrors));

            // ---- Security (W11PPI's rows, only where its status files are)
            Add(rows, W11ppiStatus.Passwords(f.InitialPasswordsJson, f.PasswordLastSet));
            Add(rows, W11ppiStatus.PatchWindow(f.PatchTaskExists, f.PatchNextRun, f.PatchStatusJson, now));

            if (pe)
            {
                var peKinds = new HashSet<string>(Kinds.Where(k => k.InPe).Select(k => k.Key));
                rows = rows.Where(r => peKinds.Contains(r.Key)).ToList();
            }
            return rows;
        }

        // ------------------------------------------------------------------ the rows' words

        /// <summary>2326B: "Domain corp.example" or "Workgroup HOME"; nothing for Windows' own default, WORKGROUP.</summary>
        public static StampRow DomainRow(string domainOrWorkgroup)
        {
            if (string.IsNullOrWhiteSpace(domainOrWorkgroup)) return null;
            const string wg = "workgroup ";
            if (domainOrWorkgroup.StartsWith(wg, StringComparison.OrdinalIgnoreCase))
            {
                string name = domainOrWorkgroup.Substring(wg.Length).Trim();
                if (name.Length == 0 || name.Equals("WORKGROUP", StringComparison.OrdinalIgnoreCase)) return null;
                return new StampRow(KindDomain, "Workgroup", name);
            }
            return new StampRow(KindDomain, "Domain", domainOrWorkgroup.Trim());
        }

        /// <summary>"11 IoT Enterprise LTSC 25H2 (26200)": the label already says Windows.</summary>
        public static string WindowsText(string caption, string displayVersion, string build)
        {
            string c = (caption ?? "").Replace("Microsoft ", "").Trim();
            if (c.StartsWith("Windows ", StringComparison.OrdinalIgnoreCase)) c = c.Substring("Windows ".Length);
            string text = string.IsNullOrEmpty(displayVersion) ? c : c + " " + displayVersion;
            return string.IsNullOrEmpty(build) ? text : text + " (" + build + ")";
        }

        /// <summary>
        /// 2328A: no parts that are zero, no date when it is today, no minutes past a day: "1 h 12 min, since 18:04",
        /// "3 d 4 h, since Thu 3 Dec 14:10".
        /// </summary>
        public static string UptimeText(TimeSpan up, DateTime now)
        {
            if (up < TimeSpan.Zero) up = TimeSpan.Zero;
            string span = up.Days > 0
                ? up.Days.ToString(Inv) + " d" + (up.Hours > 0 ? " " + up.Hours.ToString(Inv) + " h" : "")
                : up.Hours > 0
                    ? up.Hours.ToString(Inv) + " h " + up.Minutes.ToString(Inv) + " min"
                    : up.Minutes.ToString(Inv) + " min";
            DateTime since = now - up;
            string when = since.Date == now.Date ? since.ToString("HH:mm", Inv) : since.ToString("ddd d MMM HH:mm", Inv);
            return span + ", since " + when;
        }

        /// <summary>
        /// 2331A: the CPU's name without the marks and tails ("(R)", "(TM)", "with Radeon Graphics", "6-Core Processor",
        /// "CPU @ 3.20GHz"), and its cores: "AMD Ryzen 5 PRO 4650G, 6 cores / 12 threads".
        /// </summary>
        public static string CpuText(string name, int? cores, int? threads)
        {
            string s = (name ?? "").Trim();
            s = Regex.Replace(s, @"\((R|TM)\)", "", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"\s+with\s+.*Graphics\s*$", "", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"\s+\d+-Core\s+Processor\s*$", "", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"\s+(CPU\s*)?@\s*[\d.]+\s*GHz\s*$", "", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"\s+(CPU|Processor)\s*$", "", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"\s{2,}", " ").Trim();
            if (s.Length == 0) s = "?";
            if (cores > 0 && threads > 0)
                s += cores == threads ? string.Format(Inv, ", {0} cores", cores) : string.Format(Inv, ", {0} cores / {1} threads", cores, threads);
            else if (cores > 0)
                s += string.Format(Inv, ", {0} cores", cores);
            return s;
        }

        /// <summary>2330A: "17 GB used of 64 GB", 27 %, in whole GB, of the memory installed.</summary>
        public static StampRow MemoryRow(ulong? total, ulong? free, ulong? installed)
        {
            if (!total.HasValue || !free.HasValue || total.Value == 0) return null;
            double used = total.Value - Math.Min(free.Value, total.Value);
            double share = used / total.Value;
            double of = Math.Round((installed ?? total.Value) / GiB);
            var r = new StampRow(KindMemory, "Memory", string.Format(Inv, "{0} GB used of {1} GB", Math.Round(used / GiB), of),
                share >= 0.9 ? StampLevel.Warn : StampLevel.Normal)
            {
                Figure = Percent(share),
                BarValue = Clamp(share),
                Bar = StampBar.Fill,
            };
            return r;
        }

        /// <summary>
        /// A line under the graphics card: "video memory  1.3 GB used of 8 GB", 16 %, a bar; yellow from 90 %. One decimal
        /// under 10 GB, since cards are small. Nothing when either number is not known.
        /// </summary>
        public static StampRow VideoMemoryRow(ulong? total, ulong? used)
        {
            if (!total.HasValue || !used.HasValue || total.Value == 0) return null;
            double share = (double)Math.Min(used.Value, total.Value) / total.Value;
            return new StampRow(KindVideoMemory, "", string.Format(Inv, "video memory {0} used of {1}", Gb(used.Value), Gb(total.Value)),
                share >= 0.9 ? StampLevel.Warn : StampLevel.Normal)
            {
                Sub = true,
                Figure = Percent(share),
                BarValue = Clamp(share),
                Bar = StampBar.Fill,
            };
        }

        private static string Gb(ulong bytes)
        {
            double gb = bytes / GiB;
            return (gb < 10 ? Math.Round(gb, 1).ToString("0.#", Inv) : Math.Round(gb).ToString("0", Inv)) + " GB";
        }

        /// <summary>2338B: a line under the CPU or the graphics card: "temperature  48 °C", yellow from 85 °C.</summary>
        public static StampRow TemperatureRow(double celsius)
            => new StampRow(KindTemperature, "", "temperature", celsius >= HotCelsius ? StampLevel.Warn : StampLevel.Normal)
            {
                Sub = true,
                Figure = Degrees(celsius),
                BarValue = Clamp(celsius / 100.0),
                Bar = StampBar.Heat,
            };

        /// <summary>
        /// 2336A: each physical drive on its own line (name and size; healthy, or what is wrong, in red; its temperature),
        /// with its volumes under it: "C:  319 GB free of 442 GB", 72 %, a bar of how full it is (yellow under 10 % free).
        /// A volume whose drive is not known stands on its own. Without Windows' drive list, the volumes stand alone and a
        /// drive W11PPI finds problems with gets a red line of its own.
        /// </summary>
        public static List<StampRow> Storage(IList<DriveFact> drives, IList<DiskLine> volumes, IList<DriveHealthEntry> health)
        {
            var rows = new List<StampRow>();
            drives ??= new List<DriveFact>();
            volumes ??= new List<DiskLine>();
            health ??= new List<DriveHealthEntry>();
            var known = new HashSet<int>(drives.Select(d => d.Number));

            // a drive with letters comes in the order of its first letter; one without letters after them
            foreach (DriveFact d in drives.OrderBy(d => volumes.Where(v => v.DriveNumber == d.Number).Select(v => v.Name).DefaultIfEmpty("~").Min(), StringComparer.OrdinalIgnoreCase).ThenBy(d => d.Number))
            {
                DriveHealthEntry h = MatchHealth(d.Name, health);
                double? temp = d.Temperature ?? h?.Temperature;
                StampLevel level = StampLevel.Normal;
                string state;
                if (h != null && h.Problems.Count > 0)
                {
                    state = string.Join(", ", h.Problems);
                    level = StampLevel.Bad;
                }
                else if (string.IsNullOrEmpty(d.Health) || d.Health.Equals("Healthy", StringComparison.OrdinalIgnoreCase))
                {
                    state = string.IsNullOrEmpty(d.Health) && h == null ? "" : "healthy";
                }
                else
                {
                    state = d.Health.ToLowerInvariant();
                    level = d.Health.Equals("Warning", StringComparison.OrdinalIgnoreCase) ? StampLevel.Warn : StampLevel.Bad;
                }
                if (temp.HasValue) state = state.Length == 0 ? Degrees(temp.Value) : state + ", " + Degrees(temp.Value);
                rows.Add(new StampRow(KindDisks, DriveLabel(d.Name, d.SizeBytes), state, level));
                foreach (DiskLine v in volumes.Where(v => v.DriveNumber == d.Number).OrderBy(v => v.Name, StringComparer.OrdinalIgnoreCase))
                    rows.Add(VolumeRow(v, sub: true));
            }
            foreach (DiskLine v in volumes.Where(v => !v.DriveNumber.HasValue || !known.Contains(v.DriveNumber.Value)).OrderBy(v => v.Name, StringComparer.OrdinalIgnoreCase))
                rows.Add(VolumeRow(v, sub: false));
            if (drives.Count == 0)
            {
                foreach (DriveHealthEntry h in health.Where(x => x.Problems.Count > 0))
                    rows.Add(new StampRow(KindDisks, h.Name, string.Join(", ", h.Problems), StampLevel.Bad));
            }
            return rows;
        }

        private static StampRow VolumeRow(DiskLine v, bool sub)
        {
            double free = v.SizeBytes > 0 ? (double)v.FreeBytes / v.SizeBytes : 0;
            return new StampRow(KindDisks, v.Name, string.Format(Inv, "{0} GB free of {1} GB", Math.Round(v.FreeBytes / GiB), Math.Round(v.SizeBytes / GiB)),
                free < 0.1 ? StampLevel.Warn : StampLevel.Normal)
            {
                Sub = sub,
                Figure = Percent(free),
                BarValue = Clamp(1 - free),
                Bar = StampBar.Fill,
            };
        }

        /// <summary>"Kingston 1 TB", "Samsung 500 GB": the maker (the model's first word) and the size as drives are sold.</summary>
        public static string DriveLabel(string model, ulong sizeBytes)
        {
            string first = (model ?? "").Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "Drive";
            // a maker in capitals is written as a name ("KINGSTON"); a short acronym (WDC) or a model number stays as it is
            if (first.Length > 3 && first.All(char.IsLetter) && first.ToUpperInvariant() == first)
                first = first.Substring(0, 1) + first.Substring(1).ToLowerInvariant();
            string size;
            if (sizeBytes >= 1e12)
            {
                double tb = Math.Round(sizeBytes / 1e12, 1);
                size = tb.ToString(tb == Math.Floor(tb) ? "0" : "0.0", Inv) + " TB";
            }
            else
            {
                size = Math.Round(sizeBytes / 1e9).ToString("0", Inv) + " GB";
            }
            return sizeBytes == 0 ? first : first + " " + size;
        }

        /// <summary>W11PPI's entry for a drive: the same model name (its file uses Windows' FriendlyName).</summary>
        private static DriveHealthEntry MatchHealth(string model, IList<DriveHealthEntry> health)
        {
            if (string.IsNullOrEmpty(model)) return null;
            return health.FirstOrDefault(h => string.Equals(h.Name?.Trim(), model.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>2329A: Hyper-V's, WSL's, Docker's and other virtual machines' adapters, which nobody reaches the PC by.</summary>
        public static bool IsVirtualAdapter(string name, string description)
        {
            string s = (name ?? "") + " | " + (description ?? "");
            foreach (string w in new[] { "vEthernet", "Hyper-V", "WSL", "Docker", "VirtualBox", "VMware", "Virtual Adapter", "Virtual Ethernet", "Loopback" })
                if (s.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        // ------------------------------------------------------------------ ticks

        /// <summary>The rows whose kind is not ticked off. <paramref name="hidden"/> is the setting's list (HiddenKinds).</summary>
        public static List<StampRow> Visible(IEnumerable<StampRow> rows, IEnumerable<string> hidden)
        {
            var off = new HashSet<string>(hidden ?? Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase);
            // a kind is shown or hidden with all its lines, so the label stays on its first line
            return rows.Where(r => !off.Contains(r.Key)).ToList();
        }

        /// <summary>The setting's text ("cpu,graphics") as a list of kinds; unknown or empty parts are dropped.</summary>
        public static List<string> HiddenKinds(string setting)
        {
            if (string.IsNullOrWhiteSpace(setting)) return new List<string>();
            var known = new HashSet<string>(Kinds.Select(k => k.Key));
            return setting.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Trim().ToLowerInvariant()).Where(known.Contains).Distinct().ToList();
        }

        /// <summary>The setting's text with one kind ticked on or off.</summary>
        public static string WithKind(string setting, string kind, bool shown) => WithKinds(setting, new[] { kind }, shown);

        /// <summary>The setting's text with several kinds (a whole group, 2335A) ticked on or off.</summary>
        public static string WithKinds(string setting, IEnumerable<string> kinds, bool shown)
        {
            List<string> hidden = HiddenKinds(setting);
            foreach (string kind in kinds)
            {
                hidden.Remove(kind);
                if (!shown) hidden.Add(kind);
            }
            // kept in the stamp's order, so the file reads the same way each time
            return string.Join(",", Kinds.Select(k => k.Key).Where(hidden.Contains));
        }

        /// <summary>Whether a group's own tick, just toggled to <paramref name="tickNow"/>, ticks its rows on. WPF turns a half tick into "off", so the tick alone cannot tell: a toggle on a half-ticked group (some rows on) ticks all of them on.</summary>
        public static bool GroupShownAfterToggle(string setting, IEnumerable<string> kinds, bool? tickNow)
        {
            List<string> hidden = HiddenKinds(setting);
            List<string> all = kinds.ToList();
            int on = all.Count(k => !hidden.Contains(k));
            return (on > 0 && on < all.Count) || tickNow == true;
        }

        /// <summary>The kinds of a group, as the settings page ticks them together.</summary>
        public static IEnumerable<string> KindsOf(string group) => Kinds.Where(k => k.Group == group).Select(k => k.Key);

        /// <summary>Up to four lines, as W11PPI: "Ethernet: 192.168.1.20  gw 192.168.1.1"; none at all is red.</summary>
        private static IEnumerable<StampRow> Network(IEnumerable<NetLine> nets)
        {
            var lines = new List<string>();
            foreach (NetLine n in nets ?? Enumerable.Empty<NetLine>())
            {
                if (string.IsNullOrEmpty(n.Address)) continue;
                if (n.Address.StartsWith("169.254.", StringComparison.Ordinal)) lines.Add(n.Alias + ": no address yet (169.254)");
                else lines.Add(n.Alias + ": " + n.Address + (string.IsNullOrEmpty(n.Gateway) ? "" : "  gw " + n.Gateway));
            }
            if (lines.Count == 0)
            {
                yield return new StampRow(KindNetwork, "Network", "NO NETWORK", StampLevel.Bad);
                yield break;
            }
            int i = 0;
            foreach (string l in lines.Take(4))
            {
                yield return new StampRow(KindNetwork, i == 0 ? "Network" : "", l);
                i++;
            }
        }

        private static string Percent(double share) => Math.Round(Clamp(share) * 100).ToString("0", Inv) + " %";

        private static string Degrees(double c) => Math.Round(c).ToString("0", Inv) + " °C";

        private static double Clamp(double v) => v < 0 ? 0 : v > 1 ? 1 : v;

        private static void Add(List<StampRow> rows, StampRow row)
        {
            if (row != null) rows.Add(row);
        }
    }
}
