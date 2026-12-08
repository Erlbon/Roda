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

        /// <summary>Console, RDP-Tcp#3 ... (the SESSIONNAME variable). Kept for "Copy all"; the header uses RemoteSession.</summary>
        public string SessionName { get; set; }

        /// <summary>2339B: the user came in over Remote Desktop (the header then says "remotely connected").</summary>
        public bool RemoteSession { get; set; }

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

        /// <summary>What Windows can use (a little under what is installed).</summary>
        public ulong? MemoryTotalBytes { get; set; }
        public ulong? MemoryFreeBytes { get; set; }

        /// <summary>2330A: the memory installed in the PC, for the "of 64 GB" (null: MemoryTotalBytes rounded).</summary>
        public ulong? MemoryInstalledBytes { get; set; }

        public string Cpu { get; set; }

        /// <summary>2331A: cores and threads (null = not known).</summary>
        public int? CpuCores { get; set; }
        public int? CpuThreads { get; set; }

        /// <summary>2337A: how busy the CPU was over the last few seconds, 0 to 1 (null until two readings).</summary>
        public double? CpuLoad { get; set; }

        /// <summary>2338B: °C, null when not known (the CPU's only while LibreHardwareMonitor or HWiNFO shares it).</summary>
        public double? CpuTemperature { get; set; }
        public double? GpuTemperature { get; set; }

        /// <summary>The graphics card's own memory (VRAM): its size, from the driver's entry, and what is in use now.</summary>
        public ulong? GpuMemoryTotalBytes { get; set; }
        public ulong? GpuMemoryUsedBytes { get; set; }

        /// <summary>Where the temperatures came from, for the log and "Copy all" (LibreHardwareMonitor, HWiNFO, AMD, NVIDIA).</summary>
        public string TemperatureSource { get; set; }

        public string Graphics { get; set; }

        /// <summary>The volumes (letters), each with the physical drive it is on where known (2336A).</summary>
        public List<DiskLine> Disks { get; set; } = new List<DiskLine>();

        /// <summary>The physical drives (2336A); empty when Windows' storage list cannot be read (the volumes then stand alone).</summary>
        public List<DriveFact> Drives { get; set; } = new List<DriveFact>();

        /// <summary>"0.4.605" (shown); null = no Roda row.</summary>
        public string RodaVersion { get; set; }

        /// <summary>2334A: the full version with the commit ("0.4.605+b12c0edb60"), for Copy.</summary>
        public string RodaVersionFull { get; set; }
    }

    public sealed class DriveFact
    {
        public DriveFact(int number, string name, ulong sizeBytes, string health)
        {
            Number = number;
            Name = name;
            SizeBytes = sizeBytes;
            Health = health;
        }

        /// <summary>Windows' disk number (as in Disk Management).</summary>
        public int Number { get; }

        /// <summary>The model, as Windows names it ("KINGSTON SFYRS1000G").</summary>
        public string Name { get; }

        public ulong SizeBytes { get; }

        /// <summary>Windows' word for its health: Healthy, Warning, Unhealthy; null = not known.</summary>
        public string Health { get; }

        /// <summary>°C from W11PPI's health file or LibreHardwareMonitor; null = the drive does not say.</summary>
        public double? Temperature { get; set; }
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
        public DiskLine(string name, ulong freeBytes, ulong sizeBytes, int? driveNumber = null)
        {
            Name = name;
            FreeBytes = freeBytes;
            SizeBytes = sizeBytes;
            DriveNumber = driveNumber;
        }

        public string Name { get; }
        public ulong FreeBytes { get; }
        public ulong SizeBytes { get; }

        /// <summary>The physical drive it is on (DriveFact.Number), or null.</summary>
        public int? DriveNumber { get; }
    }
}
