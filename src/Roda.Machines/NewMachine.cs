// Roda addition (7 Dec 2026, 1948B, 2116A). Licensed under the Apache License 2.0, like the rest of this tree.
// "New machine from a disk or disc...": a Hyper-V machine from a .vhdx/.vhd disk, or one that starts from an .iso.
// Made with Windows' own Hyper-V PowerShell commands (New-VM and friends). Other disk formats are only offered
// through a converter already on the PC; Roda brings none.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Text;
using System.Threading;

namespace Roda.Machines
{
    public sealed class NewMachineRequest
    {
        public string Name { get; set; }
        public string File { get; set; }
        public int MemoryGb { get; set; } = 4;
        public int Processors { get; set; } = 2;

        /// <summary>A Hyper-V switch name, or null for no network.</summary>
        public string Switch { get; set; }

        /// <summary>For an .iso: the new disk's size (it grows as it fills).</summary>
        public int NewDiskGb { get; set; } = 128;

        /// <summary>1 or 2; 0 = from the file (<see cref="NewMachine.GenerationFor"/>).</summary>
        public int Generation { get; set; }

        /// <summary>"Windows", "Linux" or "Off" (generation 2 only).</summary>
        public string SecureBoot { get; set; } = "Windows";

        /// <summary>2919A, 2920A: the file is copied into Hyper-V's own folder first.</summary>
        public bool CopyIn { get; set; }
    }

    public static class NewMachine
    {
        public static readonly string[] DiskExtensions = { ".vhdx", ".vhd", ".iso" };

        /// <summary>Disks of other programs that Hyper-V cannot use as they are; offered only through qemu-img when it
        /// is on the PC (1948B, 1945A).</summary>
        public static readonly string[] ConvertibleExtensions = { ".vmdk", ".qcow2", ".vdi", ".img", ".raw" };

        /// <summary>Converts a disk to .vhdx beside it with qemu-img (dynamic). Returns the new file; throws with
        /// qemu-img's message. Takes minutes for a big disk, so never on a window thread; <paramref name="cancel"/>
        /// stops qemu-img. Failed or stopped, it leaves no file.</summary>
        public static string ConvertToVhdx(string qemuImg, string file, CancellationToken cancel = default)
        {
            string target = Path.Combine(Path.GetDirectoryName(file), Path.GetFileNameWithoutExtension(file) + ".vhdx");
            if (File.Exists(target)) throw new InvalidOperationException(MachinesText.L("There is already a file {0}.", target));
            // written under another name, so the .vhdx is there only once it is whole, even if Roda ends meanwhile
            string part = target + ".part";
            var psi = new ProcessStartInfo(qemuImg) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true };
            foreach (var a in new[] { "convert", "-p", "-O", "vhdx", "-o", "subformat=dynamic", file, part }) psi.ArgumentList.Add(a);
            try
            {
                using var p = Process.Start(psi);
                using var stop = cancel.Register(() => p.Kill(true));
                var err = p.StandardError.ReadToEndAsync();
                p.StandardOutput.ReadToEnd();
                p.WaitForExit();
                cancel.ThrowIfCancellationRequested();
                if (p.ExitCode != 0) throw new InvalidOperationException("qemu-img: " + err.Result.Trim());
                File.Move(part, target);
                return target;
            }
            finally
            {
                File.Delete(part);
            }
        }

        /// <summary>Generation 2, except an old .vhd disk, which only boots as generation 1 (2116A).</summary>
        public static int GenerationFor(string file) =>
            string.Equals(Path.GetExtension(file), ".vhd", StringComparison.OrdinalIgnoreCase) ? 1 : 2;

        public static bool IsIso(string file) => string.Equals(Path.GetExtension(file), ".iso", StringComparison.OrdinalIgnoreCase);

        /// <summary>A first guess for Secure Boot from the file name; he can change it.</summary>
        public static string GuessSecureBoot(string file)
        {
            string name = Path.GetFileName(file ?? "").ToLowerInvariant();
            return name.Contains("win") || name.Contains("server") ? "Windows" : "Linux";
        }

        /// <summary>A name not taken by an existing machine: the file's name, then "name (2)" and so on.</summary>
        public static string SuggestName(string file, IEnumerable<string> taken)
        {
            string stem = Path.GetFileNameWithoutExtension(file ?? "");
            if (string.IsNullOrWhiteSpace(stem)) stem = "New machine";
            var set = new HashSet<string>(taken ?? Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase);
            if (!set.Contains(stem)) return stem;
            for (int i = 2; ; i++)
            {
                string candidate = $"{stem} ({i})";
                if (!set.Contains(candidate)) return candidate;
            }
        }

        /// <summary>The switches Hyper-V has, "Default Switch" first when it is there. Reading only.</summary>
        public static List<string> Switches()
        {
            var list = new List<string>();
            try
            {
                using var searcher = new ManagementObjectSearcher(@"root\virtualization\v2", "SELECT ElementName FROM Msvm_VirtualEthernetSwitch");
                foreach (ManagementObject sw in searcher.Get())
                {
                    using (sw)
                    {
                        if (sw["ElementName"] is string n && !string.IsNullOrWhiteSpace(n)) list.Add(n);
                    }
                }
            }
            catch
            {
            }
            return list.OrderBy(n => n == "Default Switch" ? 0 : 1).ThenBy(n => n, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        // The values arrive as environment variables, so no file name or machine name is ever quoted into the
        // command itself. Prints the new machine's GUID on success.
        private const string Script = @"
$ErrorActionPreference = 'Stop'
$name = $env:RODA_VM_NAME; $file = $env:RODA_VM_FILE; $switch = $env:RODA_VM_SWITCH; $sb = $env:RODA_VM_SECUREBOOT
$mem = [int64]$env:RODA_VM_MEM_GB * 1GB; $cpu = [int]$env:RODA_VM_CPU; $gen = [int]$env:RODA_VM_GEN
if ($env:RODA_VM_COPY -eq '1') {
  $dest = Join-Path (Get-VMHost).VirtualHardDiskPath ($name + [IO.Path]::GetExtension($file))
  if (Test-Path -LiteralPath $dest) { throw ""A file with this name is already in Hyper-V's folder: $dest"" }
  Copy-Item -LiteralPath $file -Destination $dest
  $file = $dest
}
$net = @{}; if ($switch) { $net.SwitchName = $switch }
if ([IO.Path]::GetExtension($file) -ieq '.iso') {
  $vhd = Join-Path (Get-VMHost).VirtualHardDiskPath ($name + '.vhdx')
  if (Test-Path -LiteralPath $vhd) { throw ""A disk with this name is already in Hyper-V's folder: $vhd"" }
  $vm = New-VM -Name $name -Generation $gen -MemoryStartupBytes $mem -NewVHDPath $vhd -NewVHDSizeBytes ([int64]$env:RODA_VM_DISK_GB * 1GB) @net
  Add-VMDvdDrive -VM $vm -Path $file
  if ($gen -eq 2) { Set-VMFirmware -VM $vm -FirstBootDevice (Get-VMDvdDrive -VM $vm) }
} else {
  $vm = New-VM -Name $name -Generation $gen -MemoryStartupBytes $mem -VHDPath $file @net
}
Set-VMProcessor -VM $vm -Count $cpu
if ($gen -eq 2) {
  if ($sb -eq 'Off') { Set-VMFirmware -VM $vm -EnableSecureBoot Off }
  elseif ($sb -eq 'Linux') { Set-VMFirmware -VM $vm -SecureBootTemplate MicrosoftUEFICertificateAuthority }
}
Write-Output ('ID=' + $vm.Id.Guid)
";

        /// <summary>Makes the machine. Returns its GUID, or throws with Hyper-V's own message.</summary>
        public static string Create(NewMachineRequest r)
        {
            var psi = new ProcessStartInfo(Remote.PowerShellPath,
                "-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand " + Convert.ToBase64String(Encoding.Unicode.GetBytes(Script)))
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            psi.Environment["RODA_VM_NAME"] = r.Name;
            psi.Environment["RODA_VM_FILE"] = r.File;
            psi.Environment["RODA_VM_SWITCH"] = r.Switch ?? "";
            psi.Environment["RODA_VM_SECUREBOOT"] = r.SecureBoot ?? "Windows";
            psi.Environment["RODA_VM_MEM_GB"] = r.MemoryGb.ToString();
            psi.Environment["RODA_VM_CPU"] = r.Processors.ToString();
            psi.Environment["RODA_VM_GEN"] = (r.Generation == 1 || r.Generation == 2 ? r.Generation : GenerationFor(r.File)).ToString();
            psi.Environment["RODA_VM_DISK_GB"] = r.NewDiskGb.ToString();
            psi.Environment["RODA_VM_COPY"] = r.CopyIn ? "1" : "0";

            using var p = Process.Start(psi);
            var stdout = p.StandardOutput.ReadToEndAsync();
            var stderr = p.StandardError.ReadToEndAsync();
            if (!p.WaitForExit(180000))
            {
                try { p.Kill(); } catch { }
                throw new InvalidOperationException(MachinesText.L("Hyper-V did not finish making the machine within 3 minutes."));
            }
            string id = stdout.Result.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.StartsWith("ID="))?.Substring(3);
            if (p.ExitCode != 0 || string.IsNullOrEmpty(id))
            {
                string err = stderr.Result.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0 && !l.StartsWith("+") && !l.StartsWith("At line"));
                throw new InvalidOperationException(string.IsNullOrEmpty(err) ? MachinesText.L("Hyper-V did not make the machine.") : err);
            }
            return id.ToLowerInvariant();
        }

        /// <summary>Converters already on the PC (1948B): qemu-img, if it is on the path. Roda brings none.</summary>
        public static string FindQemuImg()
        {
            foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
            {
                try
                {
                    if (string.IsNullOrWhiteSpace(dir)) continue;
                    string f = Path.Combine(dir.Trim(), "qemu-img.exe");
                    if (File.Exists(f)) return f;
                }
                catch
                {
                }
            }
            string program = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "qemu", "qemu-img.exe");
            return File.Exists(program) ? program : null;
        }
    }
}
