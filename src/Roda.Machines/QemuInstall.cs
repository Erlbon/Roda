// Roda addition (10 Dec 2026, 2630A). Licensed under the Apache License 2.0, like the rest of this tree.
// Which QEMU Roda uses, and what it can do. Roda's own QEMU lives in C:\Roda\QEMU (fetched from a release of
// Erlbon/qemu, only on a yes); a QEMU already on the PC can be picked instead. Roda asks the QEMU itself what it has
// (its accelerators, its screens, its firmware) and greys out the rest.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Roda.Machines
{
    public sealed class QemuInstall
    {
        public string Exe { get; set; }
        public string Img { get; set; }
        public string Version { get; set; }

        /// <summary>edk2-x86_64-code.fd, or null (then only "Older systems (BIOS)" machines).</summary>
        public string UefiCode { get; set; }

        public bool HasWhpx { get; set; }
        public bool HasGtk { get; set; }
        public bool HasSdl { get; set; }
        public bool HasSpice { get; set; }

        /// <summary>"roda" (C:\Roda\QEMU), "chosen" (picked in Settings) or "found" (on the PATH, Program Files).</summary>
        public string Source { get; set; }

        public string Folder => Path.GetDirectoryName(Exe);
    }

    public static class QemuFinder
    {
        public const string ExeName = "qemu-system-x86_64.exe";
        private static readonly ConcurrentDictionary<string, (DateTime stamp, QemuInstall install)> Cache = new ConcurrentDictionary<string, (DateTime, QemuInstall)>(StringComparer.OrdinalIgnoreCase);

        /// <summary>The QEMU to use: the one picked in Settings, else Roda's own in C:\Roda\QEMU, else one on the PATH
        /// or in Program Files. Null when there is none.</summary>
        public static QemuInstall Find(string chosenExe)
        {
            foreach (var (exe, source) in Candidates(chosenExe))
            {
                if (string.IsNullOrEmpty(exe) || !File.Exists(exe)) continue;
                var install = Probe(exe);
                if (install == null) continue;
                install.Source = source;
                return install;
            }
            return null;
        }

        private static IEnumerable<(string exe, string source)> Candidates(string chosenExe)
        {
            if (!string.IsNullOrWhiteSpace(chosenExe)) yield return (chosenExe, "chosen");
            yield return (Path.Combine(RodaDrive.Qemu, ExeName), "roda");
            foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
            {
                string f = null;
                try { if (!string.IsNullOrWhiteSpace(dir)) f = Path.Combine(dir.Trim(), ExeName); } catch { }
                if (f != null) yield return (f, "found");
            }
            yield return (Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "qemu", ExeName), "found");
        }

        /// <summary>Asks a QEMU what it has. Kept per file until the file changes. Null when it does not run.</summary>
        public static QemuInstall Probe(string exe)
        {
            DateTime stamp;
            try { stamp = File.GetLastWriteTimeUtc(exe); } catch { return null; }
            if (Cache.TryGetValue(exe, out var cached) && cached.stamp == stamp) return Copy(cached.install);
            string folder = Path.GetDirectoryName(exe);
            string version = Run(exe, "-version");
            if (version == null || !version.Contains("QEMU")) return null;
            string accels = Run(exe, "-accel help") ?? "";
            string displays = Run(exe, "-display help") ?? "";
            string dataDirs = Run(exe, "-L help") ?? "";
            var install = new QemuInstall
            {
                Exe = exe,
                Version = ParseVersion(version),
                HasWhpx = Words(accels).Contains("whpx"),
                HasGtk = Words(displays).Contains("gtk"),
                HasSdl = Words(displays).Contains("sdl"),
                HasSpice = Words(displays).Contains("spice-app"),
                UefiCode = FindFirmware(folder, dataDirs),
            };
            string img = Path.Combine(folder, "qemu-img.exe");
            install.Img = File.Exists(img) ? img : null;
            Cache[exe] = (stamp, install);
            return Copy(install);
        }

        private static QemuInstall Copy(QemuInstall i) => new QemuInstall
        {
            Exe = i.Exe, Img = i.Img, Version = i.Version, UefiCode = i.UefiCode, HasWhpx = i.HasWhpx, HasGtk = i.HasGtk,
            HasSdl = i.HasSdl, HasSpice = i.HasSpice, Source = i.Source,
        };

        /// <summary>"QEMU emulator version 11.1.93 (v11.2.0-rc3-26-g...)" gives "11.1.93 (v11.2.0-rc3-26-g...)".</summary>
        public static string ParseVersion(string output)
        {
            string first = (output ?? "").Split('\n').FirstOrDefault()?.Trim() ?? "";
            const string marker = "version ";
            int i = first.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
            return i >= 0 ? first.Substring(i + marker.Length).Trim() : first;
        }

        /// <summary>The single words on lines of QEMU's "help" lists ("tcg", "whpx"; "gtk", "spice-app").</summary>
        public static HashSet<string> Words(string helpOutput) =>
            new HashSet<string>((helpOutput ?? "").Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0 && !l.Contains(' ')), StringComparer.OrdinalIgnoreCase);

        /// <summary>edk2-x86_64-code.fd in one of QEMU's data folders ("-L help"), or beside QEMU.</summary>
        public static string FindFirmware(string qemuFolder, string dataDirs)
        {
            var dirs = (dataDirs ?? "").Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
            dirs.AddRange(new[] { Path.Combine(qemuFolder, "share"), qemuFolder, Path.Combine(qemuFolder, "pc-bios") });
            foreach (var d in dirs)
            {
                try
                {
                    string f = Path.GetFullPath(Path.Combine(d.Replace('/', '\\'), "edk2-x86_64-code.fd"));
                    if (File.Exists(f)) return f;
                }
                catch
                {
                }
            }
            return null;
        }

        private static string Run(string exe, string arguments)
        {
            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo(exe, arguments)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    WorkingDirectory = Path.GetDirectoryName(exe),
                };
                psi.Environment["PATH"] = Path.GetDirectoryName(exe) + ";" + Environment.GetEnvironmentVariable("PATH");
                using var p = System.Diagnostics.Process.Start(psi);
                var err = p.StandardError.ReadToEndAsync();
                var outText = p.StandardOutput.ReadToEndAsync();
                if (!p.WaitForExit(15000))
                {
                    try { p.Kill(); } catch { }
                    return null;
                }
                return p.ExitCode == 0 ? outText.Result : null;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>The SPICE viewer (remote-viewer.exe) beside QEMU, on the PATH or from virt-viewer's installer;
        /// null when there is none (2633A: "Open in SPICE viewer" only where one is on the PC).</summary>
        public static string FindSpiceViewer(QemuInstall install)
        {
            if (install != null)
            {
                string beside = Path.Combine(install.Folder, "remote-viewer.exe");
                if (File.Exists(beside)) return beside;
            }
            foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
            {
                try
                {
                    if (string.IsNullOrWhiteSpace(dir)) continue;
                    string f = Path.Combine(dir.Trim(), "remote-viewer.exe");
                    if (File.Exists(f)) return f;
                }
                catch
                {
                }
            }
            try
            {
                string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
                foreach (var d in Directory.GetDirectories(pf, "VirtViewer*").OrderByDescending(d => d, StringComparer.OrdinalIgnoreCase))
                {
                    string f = Path.Combine(d, "bin", "remote-viewer.exe");
                    if (File.Exists(f)) return f;
                }
            }
            catch
            {
            }
            return null;
        }
    }
}
