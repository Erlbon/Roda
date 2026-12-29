// Roda addition (17 Dec 2026, review cards 3402 and 3404, ROADMAP section 3bb, option A). Licensed under the Apache
// License 2.0, like the rest of this tree.
//
// Roda runs a few programs with administrator rights: PEroxide's python.exe (Clean), RodaPrograms.exe (the program
// helper), Spoke-Sincere's sincere.exe (the sensors) and Spoke-Aliquid's RodaSearchHost.exe (fast file search).
// Started from a folder the signed-in user can write to, any program of the user's could swap a file there and be run as
// administrator. So those programs run only from %ProgramFiles%\Roda, where only administrators can write.
// One elevated step makes that copy: Windows' own powershell.exe runs a fixed script that downloads the release from
// GitHub, checks it against the release's SHA256SUMS and unpacks it into a locked folder. Roda never gives that step a
// path or a hash from a folder the user can write to; it only says which part and which release tag. Before Roda elevates
// a program it asks IsProtected, which reads the folder's owner and ACL again.
//
// Why not HelperPlace (Spoke-Aliquid): it lives in a Spoke repository, and Roda.Common cannot depend on that. The rule
// for who may write is the same (AccessProblem is a copy of its rule).
using ManagedShell.Common.Logging;
using Roda.Common.Updates;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Roda.Common
{
    /// <summary>What <see cref="ProtectedFolder.EnsureAsync"/> found. Folder: the protected copy to elevate from.
    /// NoRelease: this release is not on GitHub, so there is nothing to check a copy against (a build of the owner's own);
    /// the caller runs as before and says so. Problem: why there is no protected copy; Cancelled: Windows' question was
    /// answered No.</summary>
    public readonly record struct ProtectedCopy(string Folder, bool NoRelease, string Problem, bool Cancelled);

    public static class ProtectedFolder
    {
        /// <param name="Task">The Windows task that runs the program; empty for a program that Roda starts itself.</param>
        /// <param name="MakeTask">What the program is started with to make that task; PERSON becomes the account Roda runs as,
        /// which is not the administrator's when somebody else types the password.</param>
        private sealed record Place(string Name, string Folder, string Repository, string Asset, string Check, string Task = "", string MakeTask = "");

        // The only parts that are ever elevated. The elevated script is given the name and looks the rest up here.
        private static readonly Place[] Places =
        {
            new("peroxide", "PEroxide", "Erlbon/Ianitor", "peroxide-engine*.zip", "python.exe"),
            new("roda", "Roda", "Erlbon/Roda", "roda-*-x64.zip", "RodaPrograms.exe"),
            new("sincere", "Sincere", "Erlbon/Spoke-Sincere", "Spoke-Sincere-*-sensors.zip", "sincere.exe", "Spoke-Sincere sensors", "serve --install"),
            new("aliquid", "SearchHost", "Erlbon/Spoke-Aliquid", "Spoke-Aliquid-*-win-x64.zip", "RodaSearchHost.exe", "Roda search", "--install PERSON"),
        };

        private const string TagFile = ".roda-tag";
        private const string ErrorFile = "install-error.txt";

        /// <summary>%ProgramFiles%\Roda: made by the elevated step, written only by administrators and SYSTEM.</summary>
        public static string Root => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Roda");

        /// <summary>The protected folder of a part, or a file in it.</summary>
        public static string PathOf(string part, params string[] below) =>
            Path.Combine(new[] { Root, Find(part).Folder }.Concat(below).ToArray());

        private static Place Find(string part) =>
            Places.FirstOrDefault(p => p.Name == part) ?? throw new ArgumentException("not a part that is elevated: " + part);

        /// <summary>The release tag of the running Roda ("roda-0.4.1090"); null when the version cannot be read.</summary>
        public static string RunningTag
        {
            get
            {
                string text = Assembly.GetEntryAssembly()?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
                var version = UpdateRules.ParseVersion(text);
                return version == null ? null : UpdateRules.TagPrefix + version;
            }
        }

        /// <summary>The release tag a Spoke's program says it is from ("v0.1.0.4").</summary>
        public static string TagOf(string exe) => "v" + FileVersionInfo.GetVersionInfo(exe).ProductVersion.Split('+')[0];

        // ---- is it protected ----------------------------------------------------------------------------------------------

        /// <summary>True only for an existing file or folder inside %ProgramFiles%\Roda whose folders there are owned by
        /// administrators (or SYSTEM, or Windows' installer) and can be written only by them. Roda elevates nothing else.</summary>
        public static bool IsProtected(string path) => WhyNot(path, Root, AccessProblemOf) == null;

        /// <summary>Null when the path is protected; otherwise why not. <paramref name="accessProblem"/> reads a folder's
        /// owner and ACL (a parameter so the rule can be tried on temporary folders).</summary>
        internal static string WhyNot(string path, string root, Func<string, string> accessProblem)
        {
            if (string.IsNullOrWhiteSpace(path)) return "no path";
            try
            {
                string text = path.Trim().Trim('"');
                if (text.Split('/', '\\').Contains("..")) return "the path goes up a folder (..)";
                string full = Path.GetFullPath(text);
                string top = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
                if (!full.StartsWith(top + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) return "it is not inside " + top;
                if (!File.Exists(full) && !Directory.Exists(full)) return "it is not there";

                string[] below = full.Substring(top.Length + 1).Split(Path.DirectorySeparatorChar);
                if (below.Length < 2) return "it is not inside one of the part folders";
                string folder = top;
                for (int i = -1; i < below.Length; i++)
                {
                    if (i >= 0) folder = Path.Combine(folder, below[i]);
                    if ((File.GetAttributes(folder) & FileAttributes.ReparsePoint) != 0) return "a link, not a file or folder: " + folder;
                }
                return accessProblem(top) ?? accessProblem(Path.Combine(top, below[0]));
            }
            catch (Exception ex) when (ex is ArgumentException || ex is NotSupportedException || ex is PathTooLongException
                || ex is IOException || ex is UnauthorizedAccessException)
            {
                return ex.Message;
            }
        }

        private static string AccessProblemOf(string folder) =>
            AccessProblemOf(new DirectoryInfo(folder).GetAccessControl(AccessControlSections.Owner | AccessControlSections.Access));

        private static string AccessProblemOf(FileSystemSecurity security)
        {
            var rules = security.GetAccessRules(true, true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>()
                .Select(r => ((SecurityIdentifier)r.IdentityReference, (int)r.FileSystemRights, r.AccessControlType == AccessControlType.Allow));
            return AccessProblem((SecurityIdentifier)security.GetOwner(typeof(SecurityIdentifier)), rules);
        }

        private static readonly SecurityIdentifier LocalSystem = new(WellKnownSidType.LocalSystemSid, null);
        private static readonly SecurityIdentifier Administrators = new(WellKnownSidType.BuiltinAdministratorsSid, null);
        private static readonly SecurityIdentifier Users = new(WellKnownSidType.BuiltinUsersSid, null);
        private static readonly SecurityIdentifier TrustedInstaller = new("S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464");

        // Everything that lets a file or folder be changed, replaced or taken over, with the generic forms Windows keeps
        // on inherit-only entries (GENERIC_WRITE, GENERIC_ALL).
        private const int WriteRights = (int)(FileSystemRights.WriteData | FileSystemRights.AppendData
            | FileSystemRights.WriteExtendedAttributes | FileSystemRights.WriteAttributes | FileSystemRights.Delete
            | FileSystemRights.DeleteSubdirectoriesAndFiles | FileSystemRights.ChangePermissions
            | FileSystemRights.TakeOwnership) | 0x40000000 | 0x10000000;

        private static bool Trusted(SecurityIdentifier sid) =>
            sid != null && (sid.Equals(LocalSystem) || sid.Equals(Administrators) || sid.Equals(TrustedInstaller));

        /// <summary>Null when only administrators, SYSTEM and Windows' own installer own the folder and may write to it;
        /// otherwise who else can.</summary>
        internal static string AccessProblem(SecurityIdentifier owner, IEnumerable<(SecurityIdentifier Sid, int Rights, bool Allow)> rules)
        {
            if (!Trusted(owner)) return "owned by " + (owner?.Value ?? "nobody");
            foreach (var (sid, rights, allow) in rules)
                if (allow && (rights & WriteRights) != 0 && !Trusted(sid)) return "writable by " + sid.Value;
            return null;
        }

        /// <summary>True when the protected copy of the part is the release <paramref name="tag"/> and passes
        /// <see cref="IsProtected"/>. The tag was written by the elevated step and sits in the locked folder.</summary>
        public static bool IsCurrent(string part, string tag)
        {
            try
            {
                string check = PathOf(part, Find(part).Check);
                return IsProtected(check) && IsProtected(PathOf(part, TagFile)) && File.ReadAllText(PathOf(part, TagFile)) == tag;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { return false; }
        }

        // ---- a folder for what an administrator step keeps ----------------------------------------------------------------

        /// <summary>For a step that already runs as administrator: the folder <paramref name="name"/> in %ProgramFiles%\Roda,
        /// made when it is not there, which everyone can read and only administrators and SYSTEM can write. One that somebody
        /// else made or may write to, or a link, is not used and not repaired, since what lies in it may be theirs: throws.</summary>
        public static string Locked(string name) => Locked(name, Root, AccessProblemOf, Lock);

        internal static string Locked(string name, string root, Func<string, string> accessProblem, Action<string> lockFolder)
        {
            static bool IsLink(string path) => (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;
            string folder = Path.Combine(root, name);
            // the root itself is locked again, as the install step does: the search helper's setup may have made it with the rights of Program Files
            if (!Directory.Exists(root) || (!IsLink(root) && accessProblem(root) != null)) lockFolder(root);
            if (!Directory.Exists(folder)) lockFolder(folder);
            foreach (string path in new[] { root, folder })
            {
                string problem = IsLink(path) ? "a link, not a folder" : accessProblem(path);
                if (problem != null) throw new IOException($"Not done: only administrators may be able to write to {path}, and that is not so: {problem}.");
            }
            return folder;
        }

        /// <summary>Why a file in a <see cref="Locked(string)"/> folder is not to be trusted as administrator (a link, or others own or
        /// may write it), or null.</summary>
        public static string FileProblem(string file)
        {
            string problem = (File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0 ? "a link, not a file"
                : AccessProblemOf(new FileInfo(file).GetAccessControl(AccessControlSections.Owner | AccessControlSections.Access));
            return problem == null ? null : $"Not done: only administrators may be able to write to {file}, and that is not so: {problem}.";
        }

        private static void Lock(string folder)
        {
            var info = new DirectoryInfo(folder);
            if (info.Exists) info.SetAccessControl(LockedRights());
            else info.Create(LockedRights());
        }

        /// <summary>The same rights as Lock-Folder in the elevated script.</summary>
        internal static DirectorySecurity LockedRights()
        {
            var rights = new DirectorySecurity();
            rights.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
            rights.SetOwner(Administrators);
            foreach (var (sid, right) in new[] { (LocalSystem, FileSystemRights.FullControl), (Administrators, FileSystemRights.FullControl), (Users, FileSystemRights.ReadAndExecute) })
                rights.AddAccessRule(new FileSystemAccessRule(sid, right, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
            return rights;
        }

        // ---- making it ----------------------------------------------------------------------------------------------------

        /// <summary>
        /// The protected copy of a part at a release, made when it is not there yet or is another release. Asks GitHub
        /// whether the release exists (as the signed-in user; only to avoid a Windows question that cannot succeed), then
        /// runs the install step: one Windows question. Never elevates anything from a folder the user can write to.
        /// </summary>
        /// <param name="askingWindows">Called just before Windows' question, so the caller can say it is coming.</param>
        public static async Task<ProtectedCopy> EnsureAsync(string part, string tag, Action askingWindows = null, CancellationToken cancel = default)
        {
            var place = Find(part);
            string folder = PathOf(part);
            if (tag == null || !TagOk(tag)) return new ProtectedCopy(null, true, null, false);
            if (IsCurrent(part, tag) && (place.Task.Length == 0 || StartTask(place.Task))) return new ProtectedCopy(folder, false, null, false);

            var (exists, sums, error) = await ReleaseFetch.SumsOfTagAsync(place.Repository, tag, cancel).ConfigureAwait(false);
            if (error != null) return new ProtectedCopy(null, false, "Roda could not ask GitHub: " + error, false);
            if (!exists)
            {
                ShellLogger.Warning($"Protected: {place.Repository} has no release {tag} on GitHub; {part} is not copied to a protected place");
                return new ProtectedCopy(null, true, null, false);
            }
            if (!UpdateRules.SumsLines(sums).Any(l => ReleaseRules.NameFits(l.name, place.Asset)))
                return new ProtectedCopy(null, false, $"the release {tag} has no {place.Asset} or no SHA256SUMS", false);

            askingWindows?.Invoke();
            var (ok, problem, cancelled) = await Task.Run(() => RunStep(Script(part, tag), $"the install step for {part} {tag}"), cancel).ConfigureAwait(false);
            if (!ok) return new ProtectedCopy(null, false, problem, cancelled);
            if (!IsCurrent(part, tag))
                return new ProtectedCopy(null, false, "the copy in " + folder + " did not pass Roda's check: " + (WhyNot(PathOf(part, place.Check), Root, AccessProblemOf) ?? "it is not release " + tag), false);
            ShellLogger.Info($"Protected: {part} {tag} is in {folder}");
            return new ProtectedCopy(folder, false, null, false);
        }

        /// <summary>The program to elevate after <see cref="EnsureAsync"/>: the file in the protected copy (only when it passes
        /// <see cref="IsProtected"/>), or <paramref name="ownProgram"/> when this release is not on GitHub (nothing to check
        /// against; the caller logs it). Null when nothing may be elevated: <paramref name="problem"/> says why, and is null
        /// when Windows' question was answered No.</summary>
        public static string ProgramToElevate(ProtectedCopy copy, string part, string file, string ownProgram, out string problem)
        {
            problem = copy.Problem;
            if (copy.Cancelled || copy.Problem != null) return null;
            if (copy.Folder == null) return ownProgram;
            string protectedFile = PathOf(part, file);
            string why = WhyNot(protectedFile, Root, AccessProblemOf);
            if (why == null) return protectedFile;
            problem = "the copy in " + copy.Folder + " did not pass Roda's check: " + why;
            return null;
        }

        /// <summary>Has Windows run a part's task, as the user. False when Windows does not, for example when there is no such task.</summary>
        public static bool StartTask(string name)
        {
            var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "schtasks.exe"), $"/Run /TN \"{name}\"")
            { UseShellExecute = false, CreateNoWindow = true };
            using Process p = Process.Start(start);
            p.WaitForExit();
            if (p.ExitCode != 0) ShellLogger.Warning($"Protected: Windows did not start the task {name} ({p.ExitCode})");
            return p.ExitCode == 0;
        }

        private static bool TagOk(string tag) => System.Text.RegularExpressions.Regex.IsMatch(tag, "^[A-Za-z0-9][A-Za-z0-9._-]{0,63}$");

        /// <summary>Takes a part with a Windows task away: the task and the folder. Null when it is done, or when the person said no; otherwise why not.</summary>
        public static Task<string> RemoveAsync(string part)
        {
            Find(part);
            return Task.Run(() =>
            {
                (bool ok, string problem, bool cancelled) = RunStep(Functions + $"\ntry {{ Remove-Part '{part}' }} catch {{ Write-Failure $_.Exception.Message; exit 1 }}\n", $"removing {part}");
                return ok || cancelled ? null : problem;
            });
        }

        private static (bool Ok, string Problem, bool Cancelled) RunStep(string script, string what)
        {
            string powershell = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");
            string encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
            try
            {
                var start = new ProcessStartInfo(powershell, "-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand " + encoded)
                {
                    UseShellExecute = true,
                    Verb = "runas",
                    WindowStyle = ProcessWindowStyle.Hidden,
                };
                using Process p = Process.Start(start);
                p.WaitForExit();
                if (p.ExitCode == 0) return (true, null, false);
                string why = null;
                try { why = File.ReadAllText(Path.Combine(Root, ErrorFile)).Trim(); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { }
                ShellLogger.Warning($"Protected: {what} ended with {p.ExitCode}: {why ?? "no reason written"}");
                return (false, "the administrator step failed: " + (why ?? "exit code " + p.ExitCode), false);
            }
            catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)   // ERROR_CANCELLED: no at the UAC prompt
            {
                return (false, "Roda did not get administrator rights", true);
            }
            catch (Win32Exception ex)
            {
                ShellLogger.Warning($"Protected: {what} could not be started: {ex.Message}");
                return (false, "the install step could not be started: " + ex.Message, false);
            }
        }

        // ---- the elevated script ------------------------------------------------------------------------------------------
        // Kept to .NET calls: no command is taken from a folder the user can write to (AdministratorScript), and
        // nothing is read from the user's folders.

        internal static string Script(string part, string tag)
        {
            Find(part);
            if (!TagOk(tag)) throw new ArgumentException("not a release tag: " + tag);
            using var person = WindowsIdentity.GetCurrent();
            return Functions + $"\n$person = '{person.User.Value}'\ntry {{ Install-Part '{part}' '{tag}' }} catch {{ Write-Failure $_.Exception.Message; exit 1 }}\n";
        }

        internal static string Functions =>
            AdministratorScript.OnlyWindowsCommands + "\n$ErrorActionPreference = 'Stop'\n$root = Join-Path ([Environment]::GetFolderPath('ProgramFiles')) 'Roda'\n"
            + "$Parts = @{ " + string.Join("; ", Places.Select(p => $"'{p.Name}' = @{{ Folder = '{p.Folder}'; Repo = '{p.Repository}'; Asset = '{p.Asset}'; Check = '{p.Check}'; Task = '{p.Task}'; MakeTask = '{p.MakeTask}' }}")) + " }\n"
            + $"$TagFile = '{TagFile}'\n$ErrorFile = '{ErrorFile}'\n"
            + Body;

        private const string Body = """
$sys = New-Object System.Security.Principal.SecurityIdentifier('S-1-5-18')
$adm = New-Object System.Security.Principal.SecurityIdentifier('S-1-5-32-544')
$usr = New-Object System.Security.Principal.SecurityIdentifier('S-1-5-32-545')
$sep = [System.IO.Path]::DirectorySeparatorChar
[void][System.Reflection.Assembly]::LoadWithPartialName('System.IO.Compression')
[void][System.Reflection.Assembly]::LoadWithPartialName('System.Net.Http')
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

# Administrators and SYSTEM: everything. Users: read and run. Nothing inherited from above.
function Lock-Folder([string]$path) {
    $sec = New-Object System.Security.AccessControl.DirectorySecurity
    $sec.SetAccessRuleProtection($true, $false)
    $sec.SetOwner($adm)
    foreach ($rule in @(@($sys, 'FullControl'), @($adm, 'FullControl'), @($usr, 'ReadAndExecute'))) {
        $sec.AddAccessRule((New-Object System.Security.AccessControl.FileSystemAccessRule($rule[0], $rule[1], 'ContainerInherit,ObjectInherit', 'None', 'Allow')))
    }
    if ([System.IO.Directory]::Exists($path)) { (New-Object System.IO.DirectoryInfo($path)).SetAccessControl($sec) }
    else { [void][System.IO.Directory]::CreateDirectory($path, $sec) }
}

function Get-Bytes([string]$url, [string]$prefix) {
    if (-not $url.StartsWith($prefix, [System.StringComparison]::Ordinal)) { throw "not an address Roda uses: $url" }
    $http = New-Object System.Net.Http.HttpClient
    $http.Timeout = [TimeSpan]::FromMinutes(30)
    $http.DefaultRequestHeaders.UserAgent.ParseAdd('Roda-protected-install')
    try { $bytes = $http.GetByteArrayAsync($url).GetAwaiter().GetResult() } finally { $http.Dispose() }
    if ($null -eq $bytes -or $bytes.Length -eq 0) { throw "nothing came from $url" }
    return ,$bytes
}

function Get-Text([byte[]]$bytes) { [System.Text.Encoding]::UTF8.GetString($bytes) }

function Get-Hash([byte[]]$bytes) {
    $sha = [System.Security.Cryptography.SHA256]::Create()
    try { ([System.BitConverter]::ToString($sha.ComputeHash($bytes)) -replace '-', '').ToLowerInvariant() } finally { $sha.Dispose() }
}

function Move-Away([string]$final, [string]$old) {
    try { [System.IO.Directory]::Move($final, $old) } catch { throw "a file in $final is in use by another program" }
}

# Makes the folder from the zip's bytes: hashed once, unpacked from the same bytes, in a folder only administrators
# can write; an earlier copy goes only when the new one is whole, and comes back if the swap fails.
function Install-Zip([string]$root, [string]$folder, [string]$check, [string]$tag, [byte[]]$zip, [string]$want, [string]$task) {
    if (-not $want -or (Get-Hash $zip) -ne $want.ToLowerInvariant()) { throw 'the download does not match the release SHA256SUMS' }
    Lock-Folder $root
    $final = [System.IO.Path]::GetFullPath([System.IO.Path]::Combine($root, $folder))
    $staging = $final + '.new'
    $old = $final + '.old'
    foreach ($d in @($staging, $old)) { if ([System.IO.Directory]::Exists($d)) { [System.IO.Directory]::Delete($d, $true) } }
    Lock-Folder $staging
    try {
        $archive = New-Object System.IO.Compression.ZipArchive((New-Object System.IO.MemoryStream(, $zip)))
        $base = $staging + $sep
        foreach ($entry in $archive.Entries) {
            $target = [System.IO.Path]::GetFullPath([System.IO.Path]::Combine($staging, $entry.FullName))
            if ($entry.FullName.Contains(':') -or -not $target.StartsWith($base, [System.StringComparison]::OrdinalIgnoreCase)) { throw "the package holds a file outside its folder: $($entry.FullName)" }
            if ($entry.FullName.EndsWith('/')) { [void][System.IO.Directory]::CreateDirectory($target); continue }
            [void][System.IO.Directory]::CreateDirectory([System.IO.Path]::GetDirectoryName($target))
            $in = $entry.Open()
            $out = [System.IO.File]::Create($target)
            try { $in.CopyTo($out) } finally { $out.Dispose(); $in.Dispose() }
        }
        if (-not [System.IO.File]::Exists([System.IO.Path]::Combine($staging, $check))) { throw "the package has no $check" }
        [System.IO.File]::WriteAllText([System.IO.Path]::Combine($staging, $TagFile), $tag)
        if ($task) { Stop-Task $task ([System.IO.Path]::Combine($final, $check)) }
        if ([System.IO.Directory]::Exists($final)) { Move-Away $final $old }
        try { [System.IO.Directory]::Move($staging, $final) }
        catch { if ([System.IO.Directory]::Exists($old)) { [System.IO.Directory]::Move($old, $final) }; throw }
    }
    catch { if ([System.IO.Directory]::Exists($staging)) { [System.IO.Directory]::Delete($staging, $true) }; throw }
    try { if ([System.IO.Directory]::Exists($old)) { [System.IO.Directory]::Delete($old, $true) } } catch { }
}

# The one file the release's SHA256SUMS lists with a name like this, and its hash.
function Find-InSums([string]$sums, [string]$like) {
    $found = @(foreach ($line in ($sums -split "`n")) {
        if ($line -match '^([0-9A-Fa-f]{64})\s+\*?([A-Za-z0-9][A-Za-z0-9._-]*)\s*$' -and $Matches[2] -like $like) { @{ Name = $Matches[2]; Hash = $Matches[1] } }
    })
    if ($found.Count -ne 1) { throw "the release's SHA256SUMS does not list exactly one file named like $like" }
    return $found[0]
}

function Install-Part([string]$part, [string]$tag) {
    if (-not $Parts.ContainsKey($part)) { throw "not a part Roda installs: $part" }
    if ($tag -notmatch '^[A-Za-z0-9][A-Za-z0-9._-]{0,63}$') { throw "not a release tag: $tag" }
    $p = $Parts[$part]
    $download = 'https://github.com/' + $p.Repo + '/releases/download/' + $tag + '/'
    try { $sums = Get-Bytes ($download + 'SHA256SUMS.txt') $download } catch { $sums = Get-Bytes ($download + 'SHA256SUMS') $download }
    $file = Find-InSums (Get-Text $sums) $p.Asset
    $zip = Get-Bytes ($download + $file.Name) $download
    Install-Zip $root $p.Folder $p.Check $tag $zip $file.Hash $p.Task
    if (-not $p.Task) { return }
    $folder = [System.IO.Path]::Combine($root, $p.Folder)
    try {
        Remove-Task $p.Task   # also one that somebody else made under this name
        Add-Task ([System.IO.Path]::Combine($folder, $p.Check)) $p.MakeTask
    }
    catch { [System.IO.File]::Delete([System.IO.Path]::Combine($folder, $TagFile)); throw }   # not whole without its task: the next try starts over
}

# The program just installed makes its own Windows task.
function Add-Task([string]$exe, [string]$how) {
    $words = @(foreach ($word in $how.Split(' ')) {
        if ($word -ceq 'PERSON') { (New-Object System.Security.Principal.SecurityIdentifier($person)).Translate([System.Security.Principal.NTAccount]).Value } else { $word }
    })
    & $exe $words | Out-Null   # the pipe is what makes PowerShell wait for a program without a console; $null = does not
    if ($LASTEXITCODE -ne 0) { throw "$exe $how ended with $LASTEXITCODE" }
}

$schtasks = [System.IO.Path]::Combine([Environment]::SystemDirectory, 'schtasks.exe')

# Ends the task's program and waits until it has let go of its file.
function Stop-Task([string]$name, [string]$exe) {
    $null = & $schtasks /End /TN $name
    for ($i = 0; [System.IO.File]::Exists($exe); $i++) {
        try { [System.IO.File]::Open($exe, 'Open', 'ReadWrite', 'None').Dispose(); return }
        catch { if ($i -eq 20) { throw "$exe is in use by another program" } }
        [System.Threading.Thread]::Sleep(500)
    }
}

function Remove-Task([string]$name) {
    $null = & $schtasks /End /TN $name   # it may have been started again
    $null = & $schtasks /Delete /TN $name /F
}

# The folder is moved first, which goes whole or not at all: with a file in use the helper and its task stay as they were.
function Remove-Part([string]$part) {
    $p = $Parts[$part]
    $final = [System.IO.Path]::Combine($root, $p.Folder)
    $old = $final + '.old'
    if ([System.IO.Directory]::Exists($old)) { [System.IO.Directory]::Delete($old, $true) }
    Stop-Task $p.Task ([System.IO.Path]::Combine($final, $p.Check))
    Move-Away $final $old
    Remove-Task $p.Task
    try { [System.IO.Directory]::Delete($old, $true) } catch { }   # as after an install: the next one takes it
}

function Write-Failure([string]$message) {
    try { Lock-Folder $root; [System.IO.File]::WriteAllText([System.IO.Path]::Combine($root, $ErrorFile), $message) } catch { }
}
""";
    }
}
