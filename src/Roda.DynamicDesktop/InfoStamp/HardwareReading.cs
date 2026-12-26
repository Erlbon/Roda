// Roda addition (26 Dec 2026, 1982C). Licensed under the Apache License 2.0.
// What the info stamp's last readings say about the PC's hardware, for Roda's MCP server. No names of people or PCs, no
// addresses: the processor, graphics card and disks only.
#if !RODAPE
using System.Collections.Generic;

namespace Roda.DynamicDesktop.InfoStamp
{
    public sealed record HardwareReading(
        string Processor, int? Cores, int? Threads, double? ProcessorLoadPercent, double? ProcessorTemperatureC,
        string Graphics, double? GraphicsTemperatureC, ulong? GraphicsMemoryTotalBytes, ulong? GraphicsMemoryUsedBytes,
        ulong? MemoryTotalBytes, ulong? MemoryFreeBytes, double? UptimeSeconds,
        IReadOnlyList<DiskReading> Volumes, IReadOnlyList<DriveReading> Drives);

    public sealed record DiskReading(string Name, ulong FreeBytes, ulong SizeBytes);

    public sealed record DriveReading(string Model, ulong SizeBytes, string Health, double? TemperatureC);
}
#endif
