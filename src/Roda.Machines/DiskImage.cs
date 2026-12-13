// Roda addition (13 Dec 2026, roadmap 3aq, slice 2: 2877A, 2882A, 2883A, 2884A). Licensed under the Apache License 2.0,
// like the rest of this tree. What the New machine window needs to know about the file it was given: where it lies,
// how big it is, whether it is a Windows 11 disc, and the makers' download pages it offers.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Management;
using System.Text.Json;
using static Roda.Machines.MachinesText;

namespace Roda.Machines
{
    public enum ImageStorage { Internal, Network, Removable }

    /// <summary>One makers' download page shown under "Install from" (2877A).</summary>
    public sealed class InstallLink
    {
        public string Name { get; set; }
        public string Url { get; set; }
    }

    public static class DiskImage
    {
        /// <summary>The list of makers' pages, kept in a file beside Roda so it can be updated without a build.</summary>
        public const string LinksFileName = "install-links.json";

        /// <summary>Where an image lies. A network or USB disk is badly suited to running a machine from (2884A).</summary>
        public static ImageStorage StorageOf(string path)
        {
            string full = Path.GetFullPath(path);
            string root = Path.GetPathRoot(full);
            if (full.StartsWith(@"\\", StringComparison.Ordinal)) return ImageStorage.Network;
            switch (new DriveInfo(root).DriveType)
            {
                case DriveType.Network: return ImageStorage.Network;
                case DriveType.Removable:
                case DriveType.CDRom: return ImageStorage.Removable;
            }
            return OnUsbDisk(root) ? ImageStorage.Removable : ImageStorage.Internal;
        }

        /// <summary>An external USB hard disk counts as a fixed drive to Windows; its disk's interface says USB.</summary>
        private static bool OnUsbDisk(string root)
        {
            try
            {
                string letter = root.Substring(0, 2);
                using var partitions = new ManagementObjectSearcher($"ASSOCIATORS OF {{Win32_LogicalDisk.DeviceID='{letter}'}} WHERE AssocClass=Win32_LogicalDiskToPartition");
                foreach (ManagementObject partition in partitions.Get())
                {
                    using (partition)
                    {
                        using var disks = new ManagementObjectSearcher($"ASSOCIATORS OF {{Win32_DiskPartition.DeviceID='{partition["DeviceID"]}'}} WHERE AssocClass=Win32_DiskDriveToDiskPartition");
                        foreach (ManagementObject disk in disks.Get())
                        {
                            using (disk)
                            {
                                if (string.Equals(disk["InterfaceType"] as string, "USB", StringComparison.OrdinalIgnoreCase)) return true;
                            }
                        }
                    }
                }
            }
            catch (ManagementException)
            {
                // WMI answered no: the disk is taken as internal
            }
            return false;
        }

        /// <summary>"4.7 GB" or "620 MB", in the chosen language.</summary>
        public static string SizeText(long bytes) =>
            bytes >= 1_000_000_000
                ? L("{0} GB", (bytes / 1e9).ToString("0.#", System.Globalization.CultureInfo.CurrentCulture))
                : L("{0} MB", Math.Max(1, bytes / 1_000_000));

        /// <summary>A Windows 11 disc by its file name (2882A): "Win11_24H2_English_x64.iso", "windows 11 pro.iso".</summary>
        public static bool LooksLikeWindows11(string file)
        {
            string name = new string(Path.GetFileNameWithoutExtension(file ?? "").Where(char.IsLetterOrDigit).ToArray());
            return name.IndexOf("win11", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("windows11", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>Reads the links file; empty when it is missing or not readable. Only web pages are accepted.</summary>
        public static List<InstallLink> LoadLinks(string folder)
        {
            string file = Path.Combine(folder ?? "", LinksFileName);
            return File.Exists(file) ? ParseLinks(File.ReadAllText(file)) : new List<InstallLink>();
        }

        public static List<InstallLink> ParseLinks(string json)
        {
            try
            {
                return (JsonSerializer.Deserialize<List<InstallLink>>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new List<InstallLink>())
                    .Where(l => !string.IsNullOrWhiteSpace(l?.Name) && Uri.TryCreate(l.Url, UriKind.Absolute, out var u) && (u.Scheme == Uri.UriSchemeHttps || u.Scheme == Uri.UriSchemeHttp))
                    .ToList();
            }
            catch (JsonException)
            {
                return new List<InstallLink>();
            }
        }
    }
}
