using System;
using System.Collections.Generic;

namespace Roda.InfoStamp
{
    /// <summary>
    /// What the stamp knows about the PC, as read from Windows (StampReader) or made up by a test. Null or empty = not known
    /// (the row is left out, or shows "?", as W11PPI's panel). The text of W11PPI's status files is kept as it is and read
    /// by StampRows, so the rules can be tested without files.
    /// </summary>
    public sealed class StampFacts
    {
        public string HostName { get; set; }

        /// <summary>"workgroup WORKGROUP" or the domain's name.</summary>
        public string DomainOrWorkgroup { get; set; }

        public string UserDomain { get; set; }
        public string UserName { get; set; }

        /// <summary>Console, RDP-Tcp#3 ... (the SESSIONNAME variable); empty shows "session".</summary>
        public string SessionName { get; set; }

        public string WindowsCaption { get; set; }
        public string WindowsDisplayVersion { get; set; }
        public string WindowsBuild { get; set; }

        public TimeSpan? Uptime { get; set; }

        public List<NetLine> Networks { get; set; } = new List<NetLine>();

        public bool TailscaleInstalled { get; set; }
        public string TailscaleAddress { get; set; }

        /// <summary>fDenyTSConnections: 0 on, 1 off, null not known.</summary>
        public int? RdpDeny { get; set; }
        public int RdpPort { get; set; } = 3389;

        /// <summary>%ProgramData%\W11PPI is there: W11PPI set this PC up, so Remote Desktop off is an error (red), as on its panel.</summary>
        public bool W11ppiPresent { get; set; }

        // W11PPI's status files (null = the file is not there; then the row is not shown, as on a PC without W11PPI)
        public string AccessGuardJson { get; set; }
        public string InitialPasswordsJson { get; set; }
        public Dictionary<string, DateTime?> PasswordLastSet { get; set; } = new Dictionary<string, DateTime?>(StringComparer.OrdinalIgnoreCase);
        public bool PatchTaskExists { get; set; }
        public DateTime? PatchNextRun { get; set; }
        public string PatchStatusJson { get; set; }
        public string HealthEventsJson { get; set; }
        public string HealthDisksJson { get; set; }

        public bool RestartPending { get; set; }

        public ulong? MemoryTotalBytes { get; set; }
        public ulong? MemoryFreeBytes { get; set; }

        public string Cpu { get; set; }
        public string Graphics { get; set; }

        public List<DiskLine> Disks { get; set; } = new List<DiskLine>();

        /// <summary>"0.4.1 (build 2026-12-06#02)" or similar; null = no Roda row.</summary>
        public string RodaVersion { get; set; }
    }

    public sealed class NetLine
    {
        public NetLine(string alias, string address, string gateway)
        {
            Alias = alias;
            Address = address;
            Gateway = gateway;
        }

        public string Alias { get; }
        public string Address { get; }
        public string Gateway { get; }
    }

    public sealed class DiskLine
    {
        public DiskLine(string name, ulong freeBytes, ulong sizeBytes)
        {
            Name = name;
            FreeBytes = freeBytes;
            SizeBytes = sizeBytes;
        }

        public string Name { get; }
        public ulong FreeBytes { get; }
        public ulong SizeBytes { get; }
    }
}
