// Roda addition (new file, 7 Dec 2026; the AI desktop folded into the shared base as one kind, 2295A, 2297A-2302A;
// from its own base's cards 1939C, 1975B, 1977A, 1981C, 2144A-2149A). Licensed under the Apache License 2.0.
// The AI kind of feature desktop, shown as the Code room. Its windows: an app its client profile of kind "ai" recognises
// (an AI app, or since 4324A a programming tool; not a terminal tool, 1988A), or a window an AI session reported from
// (a terminal running Claude Code, 1975B). Such a window comes to
// the AI screen when it opens, and also when its session first reports (2298A); afterwards it may stay where it is
// dragged. A new AI window goes behind the large one (it does not take the large place by itself).
// Its bar: one icon per session (the client's mark with a state dot, waiting first), then one plain icon per AI window
// with no session, at most six and the rest behind "+n" (2149A, 2133B). Its menu lines (2145A): the sessions and AI
// windows, Send to AI (the camera menu's three grabs), AI settings... Send to AI with an AI desktop on lands in the
// AI desktop's large window (1981C). Not in RodaPE.

#if !RODAPE
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using ManagedShell.Common.Logging;
using Roda.Ai;
using Roda.Common.Fanum;

namespace Roda.FeatureDesktops
{
    /// <summary>2751A: the quota file's reading as the Code bar's strip draws it. Pure, so it is tested.</summary>
    public static class AiQuotaBar
    {
        /// <summary>agy's model groups on the strip (3006A): the quota files the dispatcher writes, with the name each block carries.</summary>
        private static readonly (string Source, string Title)[] AgyGroups = { ("agy-gemini", "Gemini (agy)"), ("agy-claude", "Claude (agy)") };

        /// <summary>Claude's quota with agy's after it. An agy quota that has no reading is left out: there is nothing to say about it.</summary>
        public static BarQuota Read(DateTimeOffset now)
        {
            BarQuota main = From(ClaudeQuota.Read(), now);
            var more = new List<BarQuota>();
            foreach ((string source, string title) in AgyGroups)
            {
                BarQuota b = From(ClaudeQuota.Read(ClaudeQuota.DefaultPath(source)), now, terminal: false);
                if (b.Unknown) continue;
                b.Source = source;
                b.Title = title;
                more.Add(b);
            }
            main.More = more;
            return main;
        }

        public static BarQuota From(QuotaReading r, DateTimeOffset now, bool terminal = true)
        {
            if (r.WrittenAt != null) r.Age = now - r.WrittenAt.Value < TimeSpan.Zero ? TimeSpan.Zero : now - r.WrittenAt.Value;
            var windows = new List<BarQuotaWindow>();
            if (r.State == QuotaState.Ok)
            {
                if (r.FiveHour != null) windows.Add(new BarQuotaWindow { Name = "5 h", Percent = r.FiveHour.UsedPercent, Text = QuotaText.Percent(r.FiveHour) });
                if (r.SevenDay != null) windows.Add(new BarQuotaWindow { Name = "Week", Percent = r.SevenDay.UsedPercent, Text = QuotaText.Percent(r.SevenDay) });
            }
            bool unknown = r.State != QuotaState.Ok || windows.Count == 0;
            if (unknown && string.IsNullOrEmpty(r.Note)) r.Note = "The quota file has no limits in it.";
            if (unknown) r.State = QuotaState.Unknown;
            return new BarQuota
            {
                Unknown = unknown,
                Dim = r.IsStale,
                Windows = windows,
                AgeNote = r.IsStale ? QuotaText.AgeNote(r.Age) : null,
                Lines = QuotaText.HoverLines(r, now, terminal),
            };
        }
    }

    public sealed partial class FeatureDesktopHost
    {
        /// <summary>Opens the AI page of Roda's settings (2145A "AI settings..."); set by Roda.</summary>
        public static Action OpenAiSettings { get; set; }

        /// <summary>The windows sessions reported from, already sent to the AI screen once (2298A: only the first report).</summary>
        private readonly HashSet<long> _reported = new HashSet<long>();

        private static bool IsAi(FeatureDesktop d) => d != null && string.Equals(d.Kind, FeatureKinds.Ai, StringComparison.OrdinalIgnoreCase);

        private void BeginAi()
        {
            AiHub.Sessions.Changed += OnAiSessionChanged;
            AiHub.ProfilesChanged += FillWalls;
            JobQueue.Changed += ShowJobs;   // a write has come back: one made here, or Allow or Deny in the status panel (4262A)
            SendToAiHook.AiDesktopFront = AiFront;
            // 2751A: the quota file is read again every 30 seconds (and its age drawn again) while a Code bar is up
            _quotaTimer = new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Background, _dispatcher) { Interval = TimeSpan.FromSeconds(30) };
            _quotaTimer.Tick += (s, e) =>
            {
                if (!AllBars.Any(b => IsAi(b.Desktop))) return;
                AiQuota(true);
                AiJobs(true);
            };
            _quotaTimer.Start();
        }

        private void EndAi()
        {
            AiHub.Sessions.Changed -= OnAiSessionChanged;
            AiHub.ProfilesChanged -= FillWalls;
            JobQueue.Changed -= ShowJobs;
            if (SendToAiHook.AiDesktopFront == AiFront) SendToAiHook.AiDesktopFront = null;
            _quotaTimer?.Stop();
            _quotaTimer = null;
        }

        private System.Windows.Threading.DispatcherTimer _quotaTimer;
        // 2 Jan 2027: Spoke-Struo's files are read off the window thread, so a drive that does not answer cannot stop Roda
        private readonly Roda.Common.DriveRead _quotaRead = new Roda.Common.DriveRead(), _jobsRead = new Roda.Common.DriveRead();
        private BarQuota _quotaBar;
        private DateTime _quotaReadAt;

        /// <summary>2751A: what the Code bar's quota strip shows now, from Spoke-Struo's quota files (Claude's, and agy's when
        /// the dispatcher has read them, 3006A): the last reading, null before the first has come. The files are read again
        /// when that is older than 15 seconds, and always by the 30-second timer; every Code bar shows the new reading when it comes.</summary>
        private BarQuota AiQuota(bool reread = false)
        {
            DateTime t = DateTime.UtcNow;
            if (reread || t - _quotaReadAt > TimeSpan.FromSeconds(15))
            {
                _quotaReadAt = t;
                _quotaRead.Start(() =>
                {
                    try { return AiQuotaBar.Read(DateTimeOffset.Now); }
                    catch (Exception ex)
                    {
                        ShellLogger.Warning("Feature desktops: quota file: " + ex.Message);
                        return AiQuotaBar.From(new QuotaReading { Note = "The quota file cannot be read." }, DateTimeOffset.Now);
                    }
                }, read =>
                {
                    _quotaBar = read;
                    foreach (RoomBar bar in AllBars.Where(b => IsAi(b.Desktop))) bar.SetQuota(read);
                }, ex => ShellLogger.Warning("Feature desktops: AI quota: " + ex.Message));
            }
            return _quotaBar;
        }

        private JobQueueSnapshot _jobsSnapshot;
        private DateTime _jobsReadAt;

        /// <summary>2754B: the Code bar's Jobs list now, from Spoke-Struo's dispatcher folder: the last reading, null before
        /// the first has come. The folder is read again when that is older than 5 seconds (several bars may ask), always by
        /// the 30-second timer and when the list opens; every Code bar shows the new reading when it comes.</summary>
        private JobQueueSnapshot AiJobs(bool reread = false)
        {
            DateTime t = DateTime.UtcNow;
            if (reread || t - _jobsReadAt > TimeSpan.FromSeconds(5))
            {
                _jobsReadAt = t;
                _jobsRead.Start(() =>
                {
                    try { return JobQueue.Read(JobQueue.DefaultRoot(), DateTime.Now); }
                    catch (Exception ex)
                    {
                        ShellLogger.Warning("Feature desktops: job queue: " + ex.Message);
                        return new JobQueueSnapshot { FolderMissing = true };
                    }
                }, read =>
                {
                    _jobsSnapshot = read;
                    foreach (RoomBar b in AllBars.Where(x => IsAi(x.Desktop))) b.SetJobs(read);
                }, ex => ShellLogger.Warning("Feature desktops: job queue: " + ex.Message));
            }
            return _jobsSnapshot;
        }

        /// <summary>Every Code bar shows the queue again, read afresh.</summary>
        private void ShowJobs() => AiJobs(true);

        // 2 Jan 2027: what a click in the Jobs list writes is written off the window thread too (JobQueue.Write), in its turn
        private readonly Roda.Common.DriveRead _jobWrites = new Roda.Common.DriveRead();
        private readonly HashSet<string> _rerunsOut = new HashSet<string>();

        /// <summary>2754B: Allow (allow = true) or Cancel for a job in the Jobs list: the job's file changes, and every Code
        /// bar shows the queue again when it has (JobQueue.Changed). A job that started in the meantime is left as it is;
        /// the list shows where it is now.</summary>
        private void AiJobAction(RoomBar bar, string id, bool allow)
        {
            DateTime now = DateTime.Now;
            JobQueue.Write(_jobWrites, () => allow ? JobQueue.Allow(JobQueue.DefaultRoot(), id, now) : JobQueue.Cancel(JobQueue.DefaultRoot(), id, now),
                ok => { if (!ok) ShellLogger.Warning("Feature desktops: job " + id + " is not in the queue any more"); },
                ex => ShellLogger.Warning("Feature desktops: job " + id + ": " + ex.Message));
        }

        /// <summary>2984C: Run again for a lost or failed job: it goes back into the queue (an agent prompt waits for Allow
        /// again), and every Code bar shows the queue again when it has.</summary>
        private void AiJobRerun(string id)
        {
            // on a drive that does not answer the button stays where it is: pressed again, it must not queue the job again
            if (!_rerunsOut.Add(id)) return;
            DateTime now = DateTime.Now;
            JobQueue.Write(_jobWrites, () => JobQueue.Rerun(JobQueue.DefaultRoot(), id, now), queued =>
            {
                _rerunsOut.Remove(id);
                if (queued == null) ShellLogger.Warning("Feature desktops: job " + id + " cannot be run again");
            }, ex =>
            {
                _rerunsOut.Remove(id);
                ShellLogger.Warning("Feature desktops: job " + id + ": " + ex.Message);
            });
        }

        /// <summary>2986C: registers (install) or removes the dispatcher's scheduled task by running Spoke-Struo's install.ps1
        /// or uninstall.ps1 from where the Spokes page put Spoke-Struo, hidden. Returns an error to show, or null. The Spokes page
        /// also calls it before it removes Spoke-Struo: the task would else look for the scripts every minute.</summary>
        public static Task<string> AiDispatcherChange(bool install) => Task.Run(() =>
        {
            string script = PartProgram?.Invoke("struo", System.IO.Path.Combine("dispatcher", install ? "install.ps1" : "uninstall.ps1"));
            if (script == null || !File.Exists(script)) return "Spoke-Struo is not on this PC. Add it on the Spokes page.";
            try
            {
                using var p = Process.Start(new ProcessStartInfo("powershell.exe", $"-NoProfile -ExecutionPolicy Bypass -File \"{script}\"") { CreateNoWindow = true, UseShellExecute = false, RedirectStandardError = true, RedirectStandardOutput = true });
                Task<string> err = p.StandardError.ReadToEndAsync();
                p.StandardOutput.ReadToEndAsync();
                if (!p.WaitForExit(30000))
                {
                    p.Kill(true);
                    return "The dispatcher could not be changed: it took more than 30 seconds";
                }
                if (p.ExitCode == 0) return null;
                if (install && PowerShellMissing(System.IO.Path.GetDirectoryName(script))) return JobsButton.NeedsPowerShell;
                string line = err.Result.Trim().Split('\n')[0].Trim();
                if (line.Length == 0) return $"The dispatcher could not be changed: the script ended with exit code {p.ExitCode}";
                return $"The dispatcher could not be changed: {line}";
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception || ex is IOException) { return $"The dispatcher could not be changed: {ex.Message}"; }
        });

        /// <summary>True when Spoke-Struo's own search (Find-Pwsh in its common.ps1) finds no PowerShell that can run the jobs, so
        /// that Roda and the scripts never disagree on the places and the version.</summary>
        private static bool PowerShellMissing(string dispatcherFolder)
        {
            const int missing = 7;
            string common = System.IO.Path.Combine(dispatcherFolder, "common.ps1").Replace("'", "''");
            using var p = Process.Start(new ProcessStartInfo("powershell.exe", $"-NoProfile -ExecutionPolicy Bypass -Command \"$ErrorActionPreference = 'Stop'; . '{common}'; if (-not (Find-Pwsh)) {{ exit {missing} }}\"") { CreateNoWindow = true, UseShellExecute = false });
            if (p.WaitForExit(30000)) return p.ExitCode == missing;
            p.Kill(true);
            return false;
        }

        /// <summary>Installs a program of Install programs by its winget id, with its progress window; false when it was not
        /// installed. Set by Roda's start.</summary>
        public static Func<string, Task<bool>> InstallProgram { get; set; }

        /// <summary>The New job form's Queue job: checks the job (its work folder can lie on any drive) and writes its file
        /// (JobQueue.Validate, JobQueue.Enqueue), and every Code bar shows the queue again. <paramref name="then"/> gets an
        /// error for the form to show, or null.</summary>
        private void AiJobCreate(NewJob job, Action<string> then)
        {
            DateTime now = DateTime.Now;
            JobQueue.Write(_jobWrites, () =>
            {
                string problem = JobQueue.Validate(job);
                if (problem == null) JobQueue.Enqueue(JobQueue.DefaultRoot(), job, now);
                return problem;
            }, then, ex => then($"The job could not be saved: {ex.Message}"));
        }

        private const string CompitumPart = "compitum";

        /// <summary>Continues a finished Claude Code job by hand: Spoke-Compitum opens its session, in the folder it ran in.
        /// Returns an error for the list to show, or null.</summary>
        private string AiJobContinue(JobEntry job)
        {
            string exe = PartExe(CompitumPart, "Compitum.exe");
            if (exe == null) return "Spoke-Compitum is not on this PC. Add it on the Spokes page.";
            if (!Directory.Exists(job.SessionFolder)) return $"The job's folder is not there any more: {job.SessionFolder}";
            try
            {
                var start = new ProcessStartInfo(exe) { WorkingDirectory = job.SessionFolder, UseShellExecute = false };
                start.ArgumentList.Add("--continue");
                start.ArgumentList.Add(job.SessionId);
                using (Process.Start(start)) { }
                return null;
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception || ex is IOException) { return $"Compitum could not be started: {ex.Message}"; }
        }

        /// <summary>4432B: the Code bar's button. A Compitum window of the room takes the large place; else Compitum is started,
        /// and one already running elsewhere comes to the front (it keeps one window).</summary>
        private void AiOpenCompitum(RoomBar bar)
        {
            FeatureDesktop d = bar.Desktop;
            IntPtr open = OrderOf(d).All.Select(k => new IntPtr(k)).Concat(MinimisedOf(d)).FirstOrDefault(IsCompitum);
            if (open != IntPtr.Zero) { BringToLarge(d, open); return; }
            string exe = PartExe(CompitumPart, "Compitum.exe");
            if (exe == null) return;
            try
            {
                using (Process.Start(new ProcessStartInfo(exe) { WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), UseShellExecute = false })) { }
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception || ex is IOException)
            {
                ShellLogger.Warning("Feature desktops: Compitum: " + ex.Message);
                bar.SetNote($"Compitum could not be started: {ex.Message}");
            }
        }

        private static bool IsCompitum(IntPtr hwnd) => System.IO.Path.GetFileName(Native.ProgramPath(hwnd, out _) ?? "").Equals("Compitum.exe", StringComparison.OrdinalIgnoreCase);

        /// <summary>1981C: the AI desktop's large window takes a send, or 0 without an AI desktop.</summary>
        private long AiFront()
        {
            FeatureDesktop d = Present().FirstOrDefault(IsAi);
            return d == null ? 0 : OrderOf(d).Front;
        }

        /// <summary>"ai" when a running AI session reported from this window (a terminal), else null.</summary>
        private static string SessionKindOf(IntPtr hwnd)
        {
            long k = hwnd.ToInt64();
            return AiHub.Sessions.All.Any(s => s.Hwnd == k && s.State != AiState.Ended) ? FeatureKinds.Ai : null;
        }

        private void OnAiSessionChanged(AiStateChange c) => _dispatcher.BeginInvoke(new Action(() =>
        {
            try
            {
                // 2298A: a terminal comes to the AI screen when its session first reports; afterwards it may be moved
                foreach (AiSession s in AiHub.Sessions.All.Where(s => s.Hwnd != 0 && s.State != AiState.Ended))
                {
                    if (!_reported.Add(s.Hwnd)) continue;
                    var h = new IntPtr(s.Hwnd);
                    if (IsWindow(h) && Present().Any(IsAi)) Guard(h, WindowEvent.Opened);
                }
                _reported.RemoveWhere(k => !IsWindow(new IntPtr(k)));
                if (AllBars.Any(b => IsAi(b.Desktop))) ArrangeSoon();   // the icons and their state dots
            }
            catch (Exception ex) { ShellLogger.Warning("Feature desktops: AI session: " + ex.Message); }
        }));

        /// <summary>The AI bar's icons (2149A): sessions by state, then AI windows with no session; six at most.</summary>
        private List<BarProgram> AiBarPrograms(FeatureDesktop d, List<IntPtr> windows, RoomBar bar)
        {
            List<BarIcon> all = AiIcons(windows);
            IntPtr large = windows.Count > 0 ? windows[0] : IntPtr.Zero;
            string compitum = PartExe(CompitumPart, "Compitum.exe");
            bar.ShowCompitum(compitum == null ? null : IconOf(compitum), large != IntPtr.Zero && IsCompitum(large));
            // Compitum's button stands for its window (4432B), so it has no second icon
            if (compitum != null) all.RemoveAll(i => i.Session == null && IsCompitum(new IntPtr(i.Hwnd)));
            var (shown, more) = BarIcons.Split(all);
            var list = new List<BarProgram>();
            foreach (BarIcon icon in shown)
            {
                string name = AiHub.Profiles.Find(icon.Client)?.Name ?? icon.Label;
                FrameworkElement mark = ClientIcon(icon.Client, name, icon.State, icon.Dim);
                mark.Tag = icon.Client + ":" + icon.State + ":" + icon.Dim;
                list.Add(new BarProgram { Window = new IntPtr(icon.Hwnd), Name = icon.Label, Picture = mark, Front = icon.Hwnd != 0 && new IntPtr(icon.Hwnd) == large });
            }
            if (more > 0)
                list.Add(new BarProgram { Name = "+" + more, Click = () => bar.OpenMenu(), Hover = () => new[] { "All sessions and windows" } });
            return list;
        }

        private List<BarIcon> AiIcons(List<IntPtr> windows)
        {
            var infos = windows.Select(w =>
            {
                string path = Native.ProgramPath(w, out uint pid);
                ClientProfile p = null;
                try { p = AiHub.Profiles.ForWindow(path, WinApi.WindowAppId(w) ?? WinApi.ProcessAppId(pid), FeatureKinds.Ai); }
                catch (Exception ex) { ShellLogger.Warning("Feature desktops: AI profile of a window: " + ex.Message); }
                return new AiWindowInfo { Hwnd = w.ToInt64(), Client = p?.Id, ClientName = p?.Name, Title = WinApi.Title(w) };
            }).ToList();
            return BarIcons.All(AiHub.Sessions.All, infos, DateTime.Now, id => AiHub.Profiles.Find(id)?.Name);
        }

        /// <summary>2145A: the AI kind's own lines in its menu: the sessions and windows (a click brings one
        /// forward), Send to AI, AI settings...</summary>
        private void FillAiMenu(FeatureDesktop d, ItemsControl menu)
        {
            List<BarIcon> all = AiIcons(OrderOf(d).All.Select(k => new IntPtr(k)).Concat(MinimisedOf(d)).ToList());
            menu.Items.Add(new MenuItem { Header = all.Count == 0 ? "No windows or sessions yet" : "Sessions and windows", IsEnabled = false });
            foreach (BarIcon icon in all)
            {
                string name = AiHub.Profiles.Find(icon.Client)?.Name ?? icon.Label;
                var item = new MenuItem { Header = icon.Label, Icon = ClientIcon(icon.Client, name, icon.State, icon.Dim) };
                var hwnd = new IntPtr(icon.Hwnd);
                item.IsEnabled = hwnd != IntPtr.Zero;
                item.Click += (s, e) => BringToLarge(d, hwnd);
                menu.Items.Add(item);
            }
            menu.Items.Add(new Separator());
            var send = new MenuItem { Header = "Send to AI", IsEnabled = SendToAiHook.GrabAndSend != null && SendToAiHook.Picture != null };
            foreach (var (header, kind) in new[] { ("Crop an area", GrabKind.Crop), ("Window in front", GrabKind.Window), ("Whole screen", GrabKind.Screen) })
            {
                var item = new MenuItem { Header = header };
                GrabKind chosen = kind;
                item.Click += (s, e) => SendToAiHook.GrabAndSend?.Invoke(chosen);
                send.Items.Add(item);
            }
            menu.Items.Add(send);
            var settings = new MenuItem { Header = "AI settings...", IsEnabled = OpenAiSettings != null };
            settings.Click += (s, e) => OpenAiSettings?.Invoke();
            menu.Items.Add(settings);
        }

        /// <summary>The AI bar's icons for the control channel: hwnd, client, state, dim, label.</summary>
        public IReadOnlyList<BarIcon> AiIconsForControl()
        {
            FeatureDesktop d = Present().FirstOrDefault(IsAi);
            return d == null ? Array.Empty<BarIcon>() : AiIcons(OrderOf(d).All.Select(k => new IntPtr(k)).ToList());
        }

        #region The client marks (2130B, 2130A)

        private static readonly Dictionary<string, Color> ClientColours = new Dictionary<string, Color>(StringComparer.OrdinalIgnoreCase)
        {
            ["claude-code"] = Color.FromRgb(0xD9, 0x77, 0x57),
            ["claude-app"] = Color.FromRgb(0xD9, 0x77, 0x57),
            ["chatgpt"] = Color.FromRgb(0x10, 0xA3, 0x7F),
            ["codex-cli"] = Color.FromRgb(0x10, 0xA3, 0x7F),
            ["copilot"] = Color.FromRgb(0x2F, 0x6F, 0xDF),
            ["gemini"] = Color.FromRgb(0x42, 0x85, 0xF4),
            ["gemini-cli"] = Color.FromRgb(0x42, 0x85, 0xF4),
            ["agy"] = Color.FromRgb(0x4A, 0x7F, 0xD9),   // as its badge in the Jobs list
            ["lm-studio"] = Color.FromRgb(0x6B, 0x5B, 0xD6),
            ["ollama"] = Color.FromRgb(0x55, 0x5E, 0x6E),
            // 4324A: the programming tools; programs with the same first letter differ in colour
            ["vs-code"] = Color.FromRgb(0x00, 0x78, 0xC8),
            ["visual-studio"] = Color.FromRgb(0x86, 0x3C, 0xB4),
            ["cursor"] = Color.FromRgb(0x55, 0x5E, 0x6E),
            ["antigravity"] = Color.FromRgb(0x2F, 0x6F, 0xDF),
            ["antigravity-ide"] = Color.FromRgb(0x1E, 0x8E, 0x5A),
            ["git-gui"] = Color.FromRgb(0xD9, 0x4A, 0x2B),
            ["github-desktop"] = Color.FromRgb(0x86, 0x3C, 0xB4),
            ["zed"] = Color.FromRgb(0x2F, 0x6F, 0xDF),
            ["intellij-idea"] = Color.FromRgb(0xD6, 0x33, 0x6C),
            ["pycharm"] = Color.FromRgb(0x1E, 0x8E, 0x5A),
            ["phpstorm"] = Color.FromRgb(0x86, 0x3C, 0xB4),
            ["webstorm"] = Color.FromRgb(0x00, 0x8C, 0xA8),
            ["rider"] = Color.FromRgb(0xD6, 0x33, 0x6C),
            ["rubymine"] = Color.FromRgb(0xB5, 0x65, 0x0B),
            ["rustrover"] = Color.FromRgb(0x1E, 0x8E, 0x5A),
            ["clion"] = Color.FromRgb(0xD6, 0x33, 0x6C),
            ["goland"] = Color.FromRgb(0x00, 0x8C, 0xA8),
            ["dataspell"] = Color.FromRgb(0x1E, 0x8E, 0x5A),
            ["mps"] = Color.FromRgb(0x00, 0x8C, 0xA8),
        };

        /// <summary>The client's mark: a rounded square in its colour with its first letter (2130B), and the icon of its state (2130A; a shape for each since 26 Dec 2026, it was a dot).</summary>
        public static FrameworkElement ClientIcon(string client, string name, AiState? state, bool dim)
        {
            var g = new Grid { Width = 20, Height = 20, Opacity = dim ? 0.45 : 1 };
            Color c = client != null && ClientColours.TryGetValue(client, out Color k) ? k : Color.FromRgb(0x7A, 0x86, 0xA0);
            g.Children.Add(new Border
            {
                Width = 16, Height = 16, CornerRadius = new CornerRadius(4), Background = new SolidColorBrush(c),
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = string.IsNullOrEmpty(name) ? "?" : name.Substring(0, 1).ToUpperInvariant(),
                    Foreground = Brushes.White, FontSize = Roda.Common.RodaFonts.SmallSize, FontWeight = FontWeights.Bold,
                    FontFamily = Application.Current?.TryFindResource("SmallFontFamily") as FontFamily ?? SystemFonts.MessageFontFamily,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                },
            });
            if (state != null)
            {
                // on a piece of the bar's own ground, so that the thin lines do not run into the letter's square
                var icon = new Border
                {
                    Padding = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(0, 0, -2, -1), Child = AiStatusIcon.Draw(AiStatusIcon.Of(state.Value), 10),
                };
                icon.SetResourceReference(Border.BackgroundProperty, "RodaBarBack");
                g.Children.Add(icon);
            }
            return g;
        }

        #endregion
    }
}
#endif
