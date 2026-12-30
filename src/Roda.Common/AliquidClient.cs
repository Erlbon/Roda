// Roda addition (22 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
// Roda's side of Spoke-Aliquid, the file search: starting its two programs (RodaFind.exe, RodaSearchHost.exe) and asking
// the helper over the pipe. Roda loads none of Aliquid's code, so a new Aliquid needs no new Roda. The messages are the
// ones Aliquid's README names; the helper that answers can be older or newer than this Roda, so fields are only added.
using ManagedShell.Common.Logging;
using Roda.Common.Localization;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Roda.Common.Aliquid
{
    /// <summary>One request line to the search helper.</summary>
    public sealed class PipeRequest
    {
        /// <summary>"search" or "status".</summary>
        public string Op { get; set; }
        public SearchQuery Query { get; set; }
    }

    public sealed class SearchQuery
    {
        public string Text { get; set; } = "";
        public int MaxResults { get; set; }
    }

    public sealed class PipeResponse
    {
        public SearchResult Result { get; set; }
        public string Error { get; set; }
    }

    public sealed class SearchResult
    {
        public List<SearchHit> Hits { get; set; } = new List<SearchHit>();
        /// <summary>All matches before the result limit.</summary>
        public int TotalMatches { get; set; }
        public List<DriveStatus> Drives { get; set; } = new List<DriveStatus>();
    }

    public sealed class SearchHit
    {
        public string Name { get; set; }
        public string Folder { get; set; }
        public long Size { get; set; }
        public DateTime ModifiedUtc { get; set; }
        public bool IsDirectory { get; set; }

        public string FullPath => Folder.EndsWith("\\", StringComparison.Ordinal) ? Folder + Name : Folder + "\\" + Name;
    }

    /// <summary>Sent as its number.</summary>
    public enum DriveState { Waiting, Loading, Ready, Locked, Failed }

    public sealed class DriveStatus
    {
        public DriveState State { get; set; }
    }

    /// <summary>The per-user pipe to the search helper (822A): one JSON line each way per connection.</summary>
    public static class SearchPipe
    {
        public static readonly JsonSerializerOptions Json = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

        /// <summary>Sends one request; null when the helper is not running or did not answer in time.
        /// The time is long: a helper at rest has its memory taken out by Windows, and its first answer can take 20 seconds.</summary>
        public static PipeResponse Ask(PipeRequest request, int connectTimeoutMs = 400, int readTimeoutMs = 60000)
        {
            try
            {
                using var id = WindowsIdentity.GetCurrent();
                using var pipe = new NamedPipeClientStream(".", "Roda.Search." + id.User.Value, PipeDirection.InOut, PipeOptions.None,
                    TokenImpersonationLevel.Impersonation);
                pipe.Connect(connectTimeoutMs);
                var writer = new StreamWriter(pipe, new UTF8Encoding(false), 4096, leaveOpen: true) { AutoFlush = true };
                writer.WriteLine(JsonSerializer.Serialize(request, Json));
                var reader = new StreamReader(pipe, new UTF8Encoding(false), false, 65536, leaveOpen: true);
                string line = reader.ReadLineAsync().WaitAsync(TimeSpan.FromMilliseconds(readTimeoutMs)).GetAwaiter().GetResult();
                return line == null ? null : JsonSerializer.Deserialize<PipeResponse>(line, Json);
            }
            catch (TimeoutException) { return null; }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            catch (JsonException) { return null; }
        }

        public static bool HostRunning() => Ask(new PipeRequest { Op = "status" }) != null;
    }

    /// <summary>Starts Aliquid's programs.</summary>
    public static class AliquidPrograms
    {
        public const string WindowExeName = "RodaFind.exe";
        private const string HostExeName = "RodaSearchHost.exe";
        private const int HelperIsAnotherVersion = 3; // RodaSearchHost --after-update

        /// <summary>The folder Aliquid runs from: beside Roda.exe, where Roda's setup puts its starting copy, until
        /// Roda's start-up names the Spoke Manager, which knows a newer one.</summary>
        public static Func<string> Folder { get; set; } = () => AppContext.BaseDirectory;

        private static string HostExe => Path.Combine(Folder(), HostExeName);

        /// <summary>Opens the search window, optionally with a search already typed.</summary>
        public static void OpenWindow(string query = null)
        {
            var args = new List<string>();
            if (!string.IsNullOrWhiteSpace(query)) args.AddRange(new[] { "--query", query });
#if !RODAPE
            args.AddRange(new[] { "--kept", KeptSearches.FilePath });   // 4256A: gives the window its "Keep this search" button
#endif
            Open(args);
        }

        /// <summary>4256A: the search window with a kept search, which it runs again; with <paramref name="edit"/> its
        /// button saves the search back.</summary>
        public static void OpenKept(string name, bool edit)
        {
            var args = new List<string> { "--kept", KeptSearches.FilePath, "--search", name };
            if (edit) args.Add("--edit");
            Open(args);
        }

        /// <summary>3292A: the "Find duplicates" window, on <paramref name="drive"/> or (null) in the user's own folders.</summary>
        public static void OpenDuplicates(string czkawkaExe, string workFolder, string drive)
        {
            var args = new List<string> { "--duplicates", "--czkawka", czkawkaExe, "--work", workFolder };
            if (drive != null) args.AddRange(new[] { "--drive", drive });
            Open(args);
        }

        private static void Open(List<string> args)
        {
            string theme = ThemeFile(Settings.Instance.Theme, AppContext.BaseDirectory, RodaPaths.DataFolder);
            if (theme != null) args.AddRange(new[] { "--theme-file", theme });
#if !RODAPE
            args.AddRange(new[] { "--roda", Environment.ProcessPath });   // its "Turn on" button has Roda do it (/fast-search=on)
#endif
            var start = new ProcessStartInfo(Path.Combine(Folder(), WindowExeName)) { UseShellExecute = false };
            foreach (string a in args) start.ArgumentList.Add(a);
            Process.Start(start)?.Dispose();
        }

        /// <summary>The file of the theme in use, for the window's colours; null when it is not there.</summary>
        public static string ThemeFile(string saved, params string[] folders)
        {
            string name = ThemeNames.ToDisplay(saved);
            foreach (string folder in folders)
            {
                string file = Path.Combine(folder, "Themes", name + ".xaml");
                if (File.Exists(file)) return file;
            }
            return null;
        }

        /// <summary>RodaPE (861A): starts the helper in this session, with no logon task. Everything in the PE runs as
        /// SYSTEM, which may read the volumes. Does nothing when one already answers.</summary>
        public static void StartLocal()
        {
            if (SearchPipe.HostRunning()) return;
            Process.Start(new ProcessStartInfo(HostExe) { UseShellExecute = false, CreateNoWindow = true })?.Dispose();
        }

        /// <summary>Puts this Aliquid's release in the protected folder, has the copy there make its logon task, and starts it: one
        /// UAC yes. Never the copy in <see cref="Folder"/>, which any program of the user's can swap before that yes.
        /// Problem: why it is not on; null when it is, and when the user said no.</summary>
        public static (bool On, string Problem) TurnOn()
        {
            ProtectedCopy copy = ProtectedFolder.EnsureAsync("aliquid", ProtectedFolder.TagOf(HostExe)).GetAwaiter().GetResult();
            if (copy.NoRelease) return (false, AutoTranslate.Text("this Spoke-Aliquid is not a release on GitHub, so there is nothing to check it against"));
            if (copy.Cancelled) return (false, null);
            if (copy.Problem != null) return (false, copy.Problem);
            for (int i = 0; i < 40; i++)
            {
                if (SearchPipe.HostRunning()) return (true, null);
                Thread.Sleep(250);
            }
            return (false, AutoTranslate.Text("the helper is in place but does not answer"));
        }

        /// <summary>After a new Aliquid is in place: the helper runs from a protected copy, which only an administrator can
        /// replace. Asks for that (UAC) only when fast search is on and its copy is another version. After a no the
        /// older helper goes on answering.</summary>
        public static void RenewHelper()
        {
            try
            {
                using var p = Process.Start(new ProcessStartInfo(HostExe, "--after-update") { UseShellExecute = false, CreateNoWindow = true });
                if (!p.WaitForExit(60000) || p.ExitCode != HelperIsAnotherVersion) return;
                string problem = TurnOn().Problem;
                if (problem != null) ShellLogger.Warning($"Aliquid: the search helper was not renewed: {problem}");
            }
            catch (Win32Exception ex) { ShellLogger.Warning($"Aliquid: the search helper could not be renewed: {ex.Message}"); } // blocked by a virus scanner, say
        }

        /// <summary>Closes the search windows that run from the folder, so its files can be replaced.</summary>
        public static async Task CloseWindowsAsync(string folder)
        {
            foreach (var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(WindowExeName)))
            {
                using (p)
                {
                    try
                    {
                        if (!string.Equals(Path.GetDirectoryName(p.MainModule?.FileName), folder.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) continue;
                        p.CloseMainWindow();
                    }
                    catch (Exception ex) when (ex is Win32Exception || ex is InvalidOperationException) { continue; } // run as administrator, or just closed
                    using var limit = new CancellationTokenSource(5000);
                    try { await p.WaitForExitAsync(limit.Token); }
                    catch (OperationCanceledException) { } // it asks something: the update then says the file is in use
                }
            }
        }
    }
}
