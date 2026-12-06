using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Roda.InfoStamp
{
    /// <summary>One kind of row, as the settings page lists it (2015C: each can be ticked off).</summary>
    public sealed class StampKind
    {
        public StampKind(string key, string name, bool inPe)
        {
            Key = key;
            Name = name;
            InPe = inPe;
        }

        public string Key { get; }
        public string Name { get; }

        /// <summary>2024B: shown in RodaPE too.</summary>
        public bool InPe { get; }
    }

    /// <summary>
    /// The stamp's rows (2015C), in W11PPI's order and with its wording and colours, plus a Roda row; no "Updated" row,
    /// since the stamp is live (2019A, 2021B). The W11PPI-only rows come only when W11PPI's status file is there.
    /// </summary>
    public static class StampRows
    {
        public const string KindDomain = "domain";
        public const string KindUser = "user";
        public const string KindWindows = "windows";
        public const string KindUptime = "uptime";
        public const string KindNetwork = "network";
        public const string KindTailscale = "tailscale";
        public const string KindRdp = "rdp";
        public const string KindAccessGuard = "accessguard";
        public const string KindPasswords = "passwords";
        public const string KindPatch = "patch";
        public const string KindRestarts = "restarts";
        public const string KindDiskErrors = "diskerrors";
        public const string KindDriveHealth = "drivehealth";
        public const string KindRestartPending = "restartpending";
        public const string KindMemory = "memory";
        public const string KindCpu = "cpu";
        public const string KindGraphics = "graphics";
        public const string KindDisks = "disks";
        public const string KindRoda = "roda";

        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>Every kind, in the stamp's order (the host name is the title and is always there).</summary>
        public static IReadOnlyList<StampKind> Kinds { get; } = new[]
        {
            new StampKind(KindDomain, "Domain / workgroup", false),
            new StampKind(KindUser, "Signed in as", false),
            new StampKind(KindWindows, "Windows", false),
            new StampKind(KindUptime, "Up for", false),
            new StampKind(KindNetwork, "Network", true),
            new StampKind(KindTailscale, "Tailscale", true),
            new StampKind(KindRdp, "Remote Desktop", false),
            new StampKind(KindAccessGuard, "Access guard (W11PPI)", false),
            new StampKind(KindPasswords, "Install passwords (W11PPI)", false),
            new StampKind(KindPatch, "Patch window (W11PPI)", false),
            new StampKind(KindRestarts, "Unexpected restarts (W11PPI)", false),
            new StampKind(KindDiskErrors, "Disk errors (W11PPI)", false),
            new StampKind(KindDriveHealth, "Drive health (W11PPI)", false),
            new StampKind(KindRestartPending, "Restart pending", false),
            new StampKind(KindMemory, "Memory", true),
            new StampKind(KindCpu, "CPU", true),
            new StampKind(KindGraphics, "Graphics", true),
            new StampKind(KindDisks, "Disks", true),
            new StampKind(KindRoda, "Roda version", false),
        };

        /// <summary>All rows the facts give, before the ticks (Visible) are applied. <paramref name="pe"/>: only the PE's kinds.</summary>
        public static List<StampRow> Build(StampFacts f, DateTime now, bool pe)
        {
            var rows = new List<StampRow>();
            if (f == null) return rows;

            rows.Add(new StampRow(KindDomain, "Domain / workgroup", Or(f.DomainOrWorkgroup)));
            rows.Add(new StampRow(KindUser, "Signed in as",
                string.Format(Inv, "{0}\\{1}   ({2})", f.UserDomain, f.UserName, string.IsNullOrEmpty(f.SessionName) ? "session" : f.SessionName)));
            if (!string.IsNullOrEmpty(f.WindowsCaption))
            {
                string caption = f.WindowsCaption.Replace("Microsoft ", "");
                rows.Add(new StampRow(KindWindows, "Windows", string.Format(Inv, "{0} {1}  build {2}", caption, f.WindowsDisplayVersion, f.WindowsBuild)));
            }
            if (f.Uptime.HasValue)
            {
                TimeSpan up = f.Uptime.Value;
                DateTime since = now - up;
                rows.Add(new StampRow(KindUptime, "Up for", string.Format(Inv, "{0}d {1}h {2}m   (since {3:yyyy-MM-dd HH:mm})", up.Days, up.Hours, up.Minutes, since)));
            }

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
            Add(rows, W11ppiStatus.Passwords(f.InitialPasswordsJson, f.PasswordLastSet));
            Add(rows, W11ppiStatus.PatchWindow(f.PatchTaskExists, f.PatchNextRun, f.PatchStatusJson, now));
            rows.AddRange(W11ppiStatus.HealthEvents(f.HealthEventsJson, now));
            rows.AddRange(W11ppiStatus.DriveHealth(f.HealthDisksJson));

            rows.Add(f.RestartPending
                ? new StampRow(KindRestartPending, "Restart pending", "YES (will not restart by itself)", StampLevel.Warn)
                : new StampRow(KindRestartPending, "Restart pending", "no"));

            if (f.MemoryTotalBytes.HasValue && f.MemoryFreeBytes.HasValue)
            {
                double total = Math.Round(f.MemoryTotalBytes.Value / Gb, 1);
                double free = Math.Round(f.MemoryFreeBytes.Value / Gb, 1);
                rows.Add(new StampRow(KindMemory, "Memory", string.Format(Inv, "{0} GB used of {1} GB", Math.Round(total - free, 1), total)));
            }
            rows.Add(new StampRow(KindCpu, "CPU", Or(f.Cpu?.Trim())));
            if (!string.IsNullOrEmpty(f.Graphics)) rows.Add(new StampRow(KindGraphics, "Graphics", f.Graphics));

            bool first = true;
            foreach (DiskLine d in f.Disks ?? new List<DiskLine>())
            {
                int pc = d.SizeBytes > 0 ? (int)(100.0 * d.FreeBytes / d.SizeBytes) : 0;
                rows.Add(new StampRow(KindDisks, first ? "Disks" : "",
                    string.Format(Inv, "{0}  {1} GB free of {2} GB  ({3}%)", d.Name, Math.Round(d.FreeBytes / Gb), Math.Round(d.SizeBytes / Gb), pc),
                    pc < 10 ? StampLevel.Warn : StampLevel.Normal));
                first = false;
            }

            if (!string.IsNullOrEmpty(f.RodaVersion)) rows.Add(new StampRow(KindRoda, "Roda", f.RodaVersion));

            if (pe)
            {
                var peKinds = new HashSet<string>(Kinds.Where(k => k.InPe).Select(k => k.Key));
                rows = rows.Where(r => peKinds.Contains(r.Key)).ToList();
            }
            return rows;
        }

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
        public static string WithKind(string setting, string kind, bool shown)
        {
            List<string> hidden = HiddenKinds(setting);
            hidden.Remove(kind);
            if (!shown) hidden.Add(kind);
            // kept in the stamp's order, so the file reads the same way each time
            return string.Join(",", Kinds.Select(k => k.Key).Where(hidden.Contains));
        }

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

        private const double Gb = 1024.0 * 1024 * 1024;

        private static string Or(string s) => string.IsNullOrEmpty(s) ? "?" : s;

        private static void Add(List<StampRow> rows, StampRow row)
        {
            if (row != null) rows.Add(row);
        }
    }
}
