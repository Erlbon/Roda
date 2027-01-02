// Roda addition (new file, 12 Dec 2026; card 2754B, the owner's choice "A, Jobs button" of 12 Dec 2026). Licensed under the
// Apache License 2.0.
// The Code room's Jobs button, on the room's bar left of the quota strip. An amber badge counts the jobs waiting for
// Allow (a real agent prompt never starts without it). A click opens the list under the bar:
//   Waiting for your OK  [Allow] [Cancel]    Queued  [Cancel]    Running    Done today (the newest five)
// and, at the foot, whether Spoke-Struo's dispatcher is running. The list is JobQueueSnapshot (Roda.Ai); Allow and Cancel
// call back to the host, which changes the job's file (JobQueue.Allow, JobQueue.Cancel) and shows the list again.
// Its own class so the drawing can be rendered and looked at without a bar (the scratch harness). Not in RodaPE.

#if !RODAPE
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Roda.Ai;
using Roda.Common.Localization;
using static Roda.FeatureDesktops.RoomBar;

namespace Roda.FeatureDesktops
{
    public sealed class JobsButton : Grid
    {
        private static readonly Brush Amber = Frozen(Color.FromRgb(0xF2, 0xB8, 0x4B));
        private static readonly Brush AmberText = Frozen(Color.FromRgb(0x2B, 0x1D, 0x00));
        private static readonly Brush Edge = Frozen(Color.FromRgb(0x3A, 0x4D, 0x7A));
        private static readonly Brush Divider = Frozen(Color.FromArgb(0x60, 0x3A, 0x4D, 0x7A));
        private static readonly Brush ClaudeBadge = Frozen(Color.FromRgb(0xD9, 0x77, 0x57));
        private static readonly Brush AgyBadge = Frozen(Color.FromRgb(0x4A, 0x7F, 0xD9));

        private readonly Button _button = new Button { Height = 26, Padding = new Thickness(6, 0, 6, 0), Focusable = false, Margin = new Thickness(0, 0, 6, 0) };
        private readonly Popup _popup = new Popup { Placement = PlacementMode.Bottom, StaysOpen = false, AllowsTransparency = true };
        private readonly Border _panel = new Border { BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Width = 540, Margin = new Thickness(0, 2, 0, 8) };
        private readonly StackPanel _body = new StackPanel();
        private readonly Border _badge = new Border { Background = Amber, CornerRadius = new CornerRadius(8), Padding = new Thickness(5, 0, 5, 0), Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
        private readonly TextBlock _badgeText = new TextBlock { Foreground = AmberText, FontSize = Roda.Common.RodaFonts.SmallSize, FontFamily = Roda.Common.RodaFonts.Small, FontWeight = FontWeights.SemiBold };
        private JobQueueSnapshot _shown;

        /// <summary>Set by the host: Allow (true) or Cancel (false) for a job id; the host changes the file and calls Show again.</summary>
        public Action<string, bool> JobAction { get; set; }

        /// <summary>Set by the host: Run again for a lost or failed job id (card 2984C); the host puts it in the queue and calls Show again.</summary>
        public Action<string> JobRerun { get; set; }

        /// <summary>Raised when the list is about to open, so the host reads the queue again first.</summary>
        public event Action Opening;

        public JobsButton()
        {
            VerticalAlignment = VerticalAlignment.Center;
            RoomBar.StyleFlat(_button);
            var label = new StackPanel { Orientation = Orientation.Horizontal };
            label.Children.Add(Text("Jobs"));
            _badge.Child = _badgeText;
            label.Children.Add(_badge);
            _button.Content = label;
            _button.Click += (s, e) => Toggle();
            Children.Add(_button);

            Roda.Common.ButtonLook.Use(_panel);
            _panel.SetResourceReference(Border.BackgroundProperty, "RodaBarBack");
            _panel.BorderBrush = Edge;
            _panel.Child = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = 460, Content = _body, Focusable = false };
            _panel.KeyDown += (s, e) =>
            {
                if (e.Key != System.Windows.Input.Key.Escape || !_inForm) return;
                e.Handled = true;   // out of the form or the open question, as their Cancel; the next Esc closes the list
                _askInstall = null;
                Build();
            };
            _popup.Child = _panel;
            Roda.Common.MenuKeyboard.Follow(_popup);
            _popup.PlacementTarget = _button;
            Children.Add(_popup);   // in the tree, so the bar's colours reach the list
        }

        private void Toggle()
        {
            if (!_popup.IsOpen)
            {
                Opening?.Invoke();
                _askInstall = null;
                if (!_installing) { _footNote = null; _offerPowerShell = false; }
                Build();
            }
            Roda.Common.MenuKeyboard.Toggle(_popup);
        }

        public bool IsListOpen => _popup.IsOpen;

        /// <summary>Shows a queue: the badge and the tooltip, and the list when it is open. Null hides the button.</summary>
        public void Show(JobQueueSnapshot s)
        {
            if (s == null) { Visibility = Visibility.Collapsed; return; }
            Visibility = Visibility.Visible;
            string key = Key(s);
            if (key == _key) return;   // nothing changed: an open list is not drawn again under the mouse
            _key = key;
            _shown = s;
            int stopped = s.Running.Count(j => j.WaitingForSite != null), waiting = s.Waiting.Count + stopped;
            _badge.Visibility = waiting > 0 ? Visibility.Visible : Visibility.Collapsed;
            _badgeText.Text = waiting.ToString(CultureInfo.InvariantCulture);
            _button.ToolTip = stopped > 0 ? (waiting == 1 ? "1 job is waiting for you" : $"{waiting} jobs are waiting for you") : waiting > 0 ? (waiting == 1 ? "1 job is waiting for your OK" : $"{waiting} jobs are waiting for your OK") : "Jobs";
            if (_popup.IsOpen && !_inForm) Build();   // never under a form being typed in
        }

        private string _key;
        private bool _inForm;

        /// <summary>Set by the host: checks and queues the job the New job form describes, off the window thread; answers with an
        /// error to show, or null when it is queued.</summary>
        public Action<NewJob, Action<string>> JobCreate { get; set; }

        /// <summary>Set by the host: opens a finished Claude Code job's session in Spoke-Compitum; returns an error to show, or null.</summary>
        public Func<JobEntry, string> JobContinue { get; set; }

        /// <summary>Set by the host: true when Spoke-Compitum is on this PC.</summary>
        public Func<bool> CanContinue { get; set; }

        /// <summary>The quota as the form shows it beside the tool ("5 h 45%  ·  Week 27%"), by the quota file it was read from
        /// ("claude-code-cli", "agy-gemini", "agy-claude"); a source with no reading is not in it.</summary>
        public IReadOnlyDictionary<string, string> QuotaNotes { get; set; } = new Dictionary<string, string>();

        // ------------------------------------------------------------------------------------------- the New job form

        private static readonly string[] Models = { "", "haiku", "sonnet", "opus" };

        /// <summary>The New job form in the list's place: tool, model, name, prompt, work folder, when it starts, the quota
        /// limit, and whether it may start without a second OK. Queue job asks the host (JobCreate), then shows the list.</summary>
        private void ShowForm() => Roda.Common.IconFrame.KeepKeyboard(_body, DrawForm);

        private void DrawForm()
        {
            _inForm = true;
            _body.Children.Clear();

            var title = Text("New job");
            title.FontWeight = FontWeights.SemiBold;
            title.Margin = new Thickness(12, 8, 12, 4);
            _body.Children.Add(title);

            var grid = new Grid { Margin = new Thickness(12, 0, 12, 4) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _body.Children.Add(grid);
            int row = 0;
            Action<bool> Add(string label, UIElement field)
            {
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var l = Line(label, 0.7, new Thickness(0, 6, 8, 0));
                l.VerticalAlignment = VerticalAlignment.Top;
                l.TextWrapping = TextWrapping.Wrap;
                Grid.SetRow(l, row);
                Grid.SetRow(field, row);
                Grid.SetColumn(field, 1);
                grid.Children.Add(l);
                grid.Children.Add(field);
                row++;
                return on => l.Visibility = field.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            }

            // Tool (card 3004A): Claude Code CLI or Antigravity CLI (agy). The quota beside it follows the tool and, for agy, its model.
            var toolPick = new ComboBox { Width = 170, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 2, 0, 2) };
            toolPick.Items.Add("Claude Code CLI");
            toolPick.Items.Add("Antigravity CLI (agy)");
            toolPick.SelectedIndex = 0;
            var quotaNote = Line("", 0.7, new Thickness(8, 0, 0, 0));
            quotaNote.VerticalAlignment = VerticalAlignment.Center;
            var tool = new StackPanel { Orientation = Orientation.Horizontal };
            tool.Children.Add(toolPick);
            tool.Children.Add(quotaNote);
            Add("Tool", tool);

            var model = new WrapPanel { Margin = new Thickness(0, 3, 0, 2) };
            var modelRadios = new List<RadioButton>();
            foreach (string m in Models)
            {
                RadioButton r = Radio(m.Length == 0 ? "Default" : char.ToUpperInvariant(m[0]) + m.Substring(1), "model", m.Length == 0);
                r.Margin = new Thickness(0, 0, 14, 0);
                modelRadios.Add(r);
                model.Children.Add(r);
            }
            Action<bool> showClaudeModel = Add("Model", model);

            TextBox agyModel = Box(260);
            Action<bool> showAgyModel = Add("Model (agy slug, optional)", agyModel);

            // Mode (card 3005C): agy's --mode, and the tick box that approves every action. Ticked by default (13 Dec 2026: an unattended mode without it is not unattended) and marked dangerous.
            var modes = new WrapPanel { Margin = new Thickness(0, 3, 0, 2) };
            var modeRadios = new List<RadioButton>();
            foreach (string m in JobQueue.AgyModes)
            {
                RadioButton r = Radio(m, "mode", m == JobQueue.AgyModes[0]);
                r.Margin = new Thickness(0, 0, 14, 0);
                modeRadios.Add(r);
                modes.Children.Add(r);
            }
            TextBlock approveText = Text("Approve everything (dangerous: every command and edit runs without asking)");
            approveText.TextWrapping = TextWrapping.Wrap;
            approveText.MaxWidth = 300;
            var approveAll = new CheckBox { Content = approveText, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) };
            var modeHost = new StackPanel();
            modeHost.Children.Add(modes);
            modeHost.Children.Add(approveAll);
            approveAll.Checked += (s, e) => modes.IsEnabled = false;
            approveAll.Unchecked += (s, e) => modes.IsEnabled = true;
            approveAll.IsChecked = true;
            Action<bool> showMode = Add("Mode", modeHost);

            bool Agy() => toolPick.SelectedIndex == 1;
            void RefreshTool()
            {
                showClaudeModel(!Agy());
                showAgyModel(Agy());
                showMode(Agy());
                string source = Agy() ? JobQueue.AgyQuotaSource(agyModel.Text) : "claude-code-cli";
                quotaNote.Text = QuotaNotes.TryGetValue(source, out string note) ? note : "";
            }
            toolPick.SelectionChanged += (s, e) => RefreshTool();
            agyModel.TextChanged += (s, e) => RefreshTool();
            RefreshTool();

            TextBox name = Box(null), prompt = Box(null), folder = Box(null);
            prompt.AcceptsReturn = true;
            prompt.TextWrapping = TextWrapping.Wrap;
            prompt.MinHeight = 56;
            prompt.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            Add("Name", name);
            Add("Prompt", prompt);
            var folderRow = new DockPanel { LastChildFill = true };
            UIElement browse = Action("Browse...", false, () => BrowseFolder(folder));
            DockPanel.SetDock(browse, Dock.Right);
            ((FrameworkElement)browse).VerticalAlignment = VerticalAlignment.Center;
            folderRow.Children.Add(browse);
            folderRow.Children.Add(folder);
            Add("Work folder (optional)", folderRow);

            RadioButton next = Radio("At the next check", "start", true), after = Radio("After", "start", false), file = Radio("When a file appears", "start", false);
            TextBox clock = Box(54), path = Box(250);
            var starts = new StackPanel { Margin = new Thickness(0, 2, 0, 2) };
            starts.Children.Add(next);
            starts.Children.Add(Inline(after, clock, Text("(for example 20:00)")));
            starts.Children.Add(Inline(file, path));
            Add("Starts", starts);

            RadioButton none = Radio("No limit", "limit", true), five = Radio("Not while the 5-hour limit is above", "limit", false), reset = Radio("Wait for the 5-hour reset", "limit", false);
            TextBox fivePct = Box(44), weekPct = Box(44);
            fivePct.Text = "80";
            weekPct.Text = "90";
            var weekOn = new CheckBox { Content = Text("Also not while the week is above"), VerticalAlignment = VerticalAlignment.Center };
            var limits = new StackPanel { Margin = new Thickness(0, 2, 0, 2) };
            limits.Children.Add(none);
            limits.Children.Add(Inline(five, fivePct, Text("%")));
            limits.Children.Add(reset);
            limits.Children.Add(Inline(weekOn, weekPct, Text("%")));
            Add("Quota limit", limits);

            TextBox stop = Box(54);
            stop.Text = "120";
            Add("Stop after", Inline(stop, Text("minutes (empty: never stopped)")));

            // Off unless ticked: it lets the job open pages that the AI tool chooses (Spoke-Struo's web tool, 26 Dec 2026)
            var web = new CheckBox { Content = Text("May read public web pages"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 4, 0, 2) };
            Add("Web", web);

            var allow = new CheckBox { Content = Text("Allow it to start (no second OK)"), IsChecked = true, VerticalAlignment = VerticalAlignment.Center };
            var error = new Border { Margin = new Thickness(12, 2, 12, 0) };

            var foot = new DockPanel { Margin = new Thickness(12, 6, 12, 2), LastChildFill = false };
            bool asked = false;   // the host has the job and has not answered: Queue job pressed again must not queue it twice
            UIElement queue = Action("Queue job", true, () =>
            {
                if (asked) return;
                var job = new NewJob
                {
                    Name = name.Text, Prompt = prompt.Text, WorkDir = folder.Text,
                    Tool = Agy() ? JobTool.Agy : JobTool.ClaudeCode,
                    Model = Agy() ? agyModel.Text : Models[modelRadios.FindIndex(r => r.IsChecked == true)],
                    AgyMode = JobQueue.AgyModes[modeRadios.FindIndex(r => r.IsChecked == true)],
                    ApproveEverything = approveAll.IsChecked == true,
                    Start = file.IsChecked == true ? JobStart.FileAppears : after.IsChecked == true ? JobStart.After : JobStart.NextCheck,
                    FilePath = path.Text,
                    Limit = five.IsChecked == true ? JobQuotaLimit.FiveHour : reset.IsChecked == true ? JobQuotaLimit.WaitForReset : JobQuotaLimit.None,
                    AllowNow = allow.IsChecked == true,
                    AllowWeb = web.IsChecked == true,
                };
                string problem = null;
                if (job.Start == JobStart.After)
                {
                    DateTime? at = JobQueue.NextClock(clock.Text, DateTime.Now);
                    if (at == null) problem = "Enter the time like 20:00"; else job.At = at.Value;
                }
                if (job.Limit == JobQuotaLimit.FiveHour)
                {
                    int? p = JobQueue.ParsePercent(fivePct.Text);
                    if (p == null) problem = problem ?? "A limit must be a whole number from 0 to 100"; else job.FiveHourPercent = p.Value;
                }
                if (weekOn.IsChecked == true)
                {
                    int? p = JobQueue.ParsePercent(weekPct.Text);
                    if (p == null) problem = problem ?? "A limit must be a whole number from 0 to 100"; else job.WeekPercent = p.Value;
                }
                if (stop.Text.Trim().Length > 0)
                {
                    int? m = JobQueue.ParseMinutes(stop.Text);
                    if (m == null) problem = problem ?? "The time limit must be a whole number of minutes"; else job.TimeLimitMinutes = m.Value;
                }
                void Answer(string trouble)
                {
                    asked = false;
                    if (trouble == null) { Build(); return; }
                    TextBlock shown = Text(trouble);
                    shown.Foreground = Frozen(Color.FromRgb(0xF2, 0x8B, 0x82));
                    shown.TextWrapping = TextWrapping.Wrap;
                    error.Child = shown;
                }
                if (problem != null || JobCreate == null) { Answer(problem); return; }
                asked = true;
                JobCreate(job, Answer);
            });
            UIElement cancel = Action("Cancel", false, () => Build());
            DockPanel.SetDock(queue, Dock.Right);
            DockPanel.SetDock(cancel, Dock.Right);
            foot.Children.Add(queue);
            foot.Children.Add(cancel);
            foot.Children.Insert(0, new Border { Child = allow, VerticalAlignment = VerticalAlignment.Center });
            _body.Children.Add(error);
            _body.Children.Add(new Border { BorderBrush = Divider, BorderThickness = new Thickness(0, 1, 0, 0), Margin = new Thickness(0, 6, 0, 0), Child = foot });
        }

        /// <summary>Picks the work folder. The list stays open meanwhile: a popup that is not kept open closes when the dialog takes focus, and the form would be lost.</summary>
        private void BrowseFolder(TextBox folder)
        {
            var dlg = new Microsoft.Win32.OpenFolderDialog();
            if (Directory.Exists(folder.Text)) dlg.InitialDirectory = folder.Text;
            _popup.StaysOpen = true;
            try
            {
                if (dlg.ShowDialog(Window.GetWindow(this)) == true) folder.Text = dlg.FolderName;
            }
            finally { _popup.StaysOpen = false; }
        }

        private static UIElement Inline(UIElement first, params UIElement[] rest)
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 1, 0, 1) };
            p.Children.Add(first);
            foreach (UIElement e in rest)
            {
                if (e is FrameworkElement f) { f.Margin = new Thickness(8, 0, 0, 0); f.VerticalAlignment = VerticalAlignment.Center; }
                p.Children.Add(e);
            }
            return p;
        }

        private static RadioButton Radio(string label, string group, bool on) =>
            new RadioButton { Content = Text(label), GroupName = group, IsChecked = on, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 2, 0, 2) };

        private static TextBox Box(double? width)
        {
            var b = new TextBox { Margin = new Thickness(0, 2, 0, 2) };
            if (width != null) { b.Width = width.Value; b.HorizontalAlignment = HorizontalAlignment.Left; }
            return b;
        }

        /// <summary>What the list shows, as one text: the jobs by state, and the dispatcher's heartbeat to the minute.</summary>
        private static string Key(JobQueueSnapshot s) =>
            (s.FolderMissing ? "m" : "") + (s.DispatcherRunning ? "r" : "s") + Clock(s.Heartbeat) +
            "|" + string.Join(",", s.Waiting.Select(j => j.Id)) + "|" + string.Join(",", s.Queued.Select(j => j.Id)) +
            "|" + string.Join(",", s.Running.Select(j => j.Id + j.WaitingForSite)) + "|" + string.Join(",", s.Today.Select(j => j.Id + j.State));

        // ------------------------------------------------------------------------------------------------ the list

        internal void Build() => Roda.Common.IconFrame.KeepKeyboard(_body, DrawList);

        private void DrawList()
        {
            _inForm = false;
            _body.Children.Clear();
            JobQueueSnapshot s = _shown;
            if (s == null) return;

            var head = new Grid { Margin = new Thickness(12, 8, 12, 4) };
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var title = Text("Jobs");
            title.FontWeight = FontWeights.SemiBold;
            head.Children.Add(title);
            UIElement newJob = Action("New job", true, ShowForm);
            Grid.SetColumn(newJob, 1);
            head.Children.Add(newJob);
            _body.Children.Add(head);

            if (s.FolderMissing)
                _body.Children.Add(Line("There is no job queue yet. The dispatcher makes it when it first runs.", 0.75, new Thickness(12, 10, 12, 10)));
            else if (s.Count == 0)
                _body.Children.Add(Line("No jobs", 0.75, new Thickness(12, 10, 12, 10)));
            else
            {
                Section("Waiting for your OK", s.Waiting, allow: true, cancel: true);
                Section("Queued", s.Queued, allow: false, cancel: true);
                Section("Running", s.Running, allow: false, cancel: false);
                Section("Done today", s.Today, allow: false, cancel: false);
            }

            string foot;
            if (s.DispatcherRunning) foot = $"Dispatcher running, last check {Clock(s.Heartbeat)}";
            else if (s.Heartbeat != null) foot = $"Dispatcher not running, last check {Clock(s.Heartbeat)}";
            else foot = "Dispatcher not running: no check yet";
            if (_askInstall != null)
                foot = _askInstall.Value ? "Register the Spoke-Struo dispatcher in Task Scheduler?" : "Remove the Spoke-Struo dispatcher from Task Scheduler? Jobs in the queue will not start.";
            var f = Line(foot, _askInstall == null ? 0.7 : 0.9, new Thickness(12, 6, 12, 6));
            f.FontSize = Roda.Common.RodaFonts.SmallSize;
            f.VerticalAlignment = VerticalAlignment.Center;
            f.TextWrapping = TextWrapping.Wrap;
            var footRow = new DockPanel { LastChildFill = true };
            if (DispatcherChange != null && !_installing)
            {
                UIElement ask = _offerPowerShell ? Action("Install PowerShell 7", true, InstallPowerShellAndStart)
                    : _askInstall == null
                    ? Action(s.DispatcherRunning ? "Remove" : "Start it", !s.DispatcherRunning, () => { _askInstall = !s.DispatcherRunning; _footNote = null; Build(); })
                    : DispatcherAnswer(_askInstall.Value);
                DockPanel.SetDock(ask, Dock.Right);
                ((FrameworkElement)ask).Margin = new Thickness(0, 0, 8, 0);
                footRow.Children.Add(ask);
            }
            if (_askInstall != null) _inForm = true;   // an open question is not drawn over by the next reading
            footRow.Children.Add(f);
            _body.Children.Add(new Border { BorderBrush = Divider, BorderThickness = new Thickness(0, 1, 0, 0), Child = footRow });
            if (_footNote != null)
            {
                var n = Line(_footNote, 0.85, new Thickness(12, 0, 12, 6));
                n.FontSize = Roda.Common.RodaFonts.SmallSize;
                n.TextWrapping = TextWrapping.Wrap;
                _body.Children.Add(n);
            }
        }

        // Card 2986C: the foot's Start it / Remove. It asks first (registering a task changes the system's scheduled tasks).
        private bool? _askInstall;
        private string _footNote;

        /// <summary>Set by the host: registers (true) or removes (false) the dispatcher's scheduled task; returns an error to show, or null.</summary>
        public Func<bool, Task<string>> DispatcherChange { get; set; }

        /// <summary>What DispatcherChange answers when the jobs have no PowerShell to run in: the foot then offers to install it.</summary>
        public const string NeedsPowerShell = "The jobs need PowerShell 7.5 or newer, which is not on this PC.";

        /// <summary>Set by the host: installs PowerShell 7; false when it was not installed.</summary>
        public Func<Task<bool>> InstallPowerShell { get; set; }

        private bool _offerPowerShell, _installing;

        /// <summary>Installs PowerShell 7, then starts the dispatcher, which the person has said yes to already. The list stays
        /// open under the install's own window, as for the folder dialog, so that it can say how it went.</summary>
        private async void InstallPowerShellAndStart()
        {
            _offerPowerShell = false;
            _installing = true;
            _footNote = "Installing PowerShell 7...";
            Build();
            _popup.StaysOpen = true;
            bool installed = await InstallPowerShell();
            string error = installed ? await DispatcherChange(true) : "PowerShell 7 was not installed.";
            _popup.StaysOpen = false;
            _installing = false;
            _offerPowerShell = !installed;
            _footNote = error == NeedsPowerShell ? "No PowerShell 7.5 or newer was found after the install. Get it from aka.ms/powershell."
                : error ?? Registered;
            if (!_inForm) Build();   // a New job form opened meanwhile keeps what is typed in it
        }

        private const string Registered = "The dispatcher is registered. The first check comes within a minute.";

        private UIElement DispatcherAnswer(bool install)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(Action("Yes", true, async () =>
            {
                _askInstall = null;
                string error = await DispatcherChange(install);
                _offerPowerShell = error == NeedsPowerShell;
                _footNote = error != null ? error : install ? Registered : "The dispatcher is removed.";
                Build();
            }));
            row.Children.Add(Action("Cancel", false, () => { _askInstall = null; Build(); }));
            return row;
        }

        private static string Clock(DateTime? t) => t?.ToString("HH:mm", CultureInfo.InvariantCulture) ?? "-";

        private void Section(string title, List<JobEntry> jobs, bool allow, bool cancel)
        {
            if (jobs.Count == 0) return;
            var h = Line(title, 0.7, new Thickness(12, 8, 12, 2));
            h.FontSize = Roda.Common.RodaFonts.SmallSize;
            _body.Children.Add(h);
            foreach (JobEntry j in jobs) _body.Children.Add(Row(j, allow, cancel));
        }

        private UIElement Row(JobEntry j, bool allow, bool cancel)
        {
            var grid = new Grid { Margin = new Thickness(12, 5, 12, 5) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            if (j.IsClaude || j.IsAgy)
            {
                var mark = new Border { Width = 16, Height = 16, CornerRadius = new CornerRadius(4), Background = j.IsAgy ? AgyBadge : ClaudeBadge, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 1, 8, 0), Child = new TextBlock { Text = j.IsAgy ? "A" : "C", Foreground = Brushes.White, FontSize = Roda.Common.RodaFonts.SmallSize, FontFamily = Roda.Common.RodaFonts.Small, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
                Grid.SetColumn(mark, 0);
                grid.Children.Add(mark);
            }
            else grid.ColumnDefinitions[0].Width = new GridLength(0);

            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var title = Line(j.Name, 1, new Thickness(0));
            AutoTranslate.SetKeep(title, true);
            title.FontWeight = FontWeights.SemiBold;
            title.ToolTip = j.Id;
            text.Children.Add(title);
            var parts = new WrapPanel { Orientation = Orientation.Horizontal };
            FrameworkElement status = AiStatusIcon.Draw(AiStatusIcon.Of(j), 14);
            status.Margin = new Thickness(0, 1, 6, 0);
            parts.Children.Add(status);
            for (int i = 0; i < j.Parts.Count; i++)
            {
                if (i > 0) parts.Children.Add(Line("  ·  ", 0.5, new Thickness(0)));
                parts.Children.Add(Line(j.Parts[i], 0.75, new Thickness(0)));
            }
            text.Children.Add(parts);
            if (!string.IsNullOrEmpty(j.Prompt))
            {
                var p = Line(j.Prompt, 0.75, new Thickness(0, 1, 0, 0));
                AutoTranslate.SetKeep(p, true);
                p.FontStyle = FontStyles.Italic;
                p.TextTrimming = TextTrimming.CharacterEllipsis;
                p.ToolTip = j.Prompt;
                text.Children.Add(p);
            }
            if (!string.IsNullOrEmpty(j.Answer))
            {
                var a = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 1, 0, 0), Opacity = 0.85, ToolTip = j.Answer };
                a.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");
                if (j.State == JobState.Done)
                {
                    AutoTranslate.SetKeep(a, true);
                    a.Inlines.Add(new System.Windows.Documents.Run(AutoTranslate.Text("Answer: ")));
                }
                a.Inlines.Add(new System.Windows.Documents.Run(j.Answer));
                if (j.State == JobState.Done && !string.IsNullOrWhiteSpace(j.AnswerText))
                {
                    // 3009B: the whole answer opens in a window of its own
                    a.Cursor = Cursors.Hand;
                    a.TextDecorations = System.Windows.TextDecorations.Underline;
                    a.MouseLeftButtonUp += (s, e) => new AnswerWindow(j).Show();
                    Roda.Common.IconFrame.MakeKeyboardButton(a, () => new AnswerWindow(j).Show(), "Answer: " + j.Answer,
                        focused => a.SetResourceReference(TextBlock.ForegroundProperty, focused ? "RodaBarAmber" : "RodaBarText"));
                }
                text.Children.Add(a);
            }
            Grid.SetColumn(text, 1);
            grid.Children.Add(text);

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(10, 0, 0, 0) };
            string id = j.Id;
            if (allow) buttons.Children.Add(Action("Allow", true, () => JobAction?.Invoke(id, true)));
            if (cancel) buttons.Children.Add(Action("Cancel", false, () => JobAction?.Invoke(id, false)));
            if (j.SessionId != null && CanContinue?.Invoke() == true)
                buttons.Children.Add(Action("Continue in Compitum", false, () => { _footNote = JobContinue?.Invoke(j); Build(); }));
            if (j.CanRerun) buttons.Children.Add(Action("Run again", false, () => JobRerun?.Invoke(id)));
            Grid.SetColumn(buttons, 2);
            grid.Children.Add(buttons);

            return new Border { BorderBrush = Divider, BorderThickness = new Thickness(0, 1, 0, 0), Child = grid };
        }

        private static UIElement Action(string label, bool primary, Action click)
        {
            var b = new Button { Content = new TextBlock { Text = label, FontSize = Roda.Common.RodaFonts.NoteSize }, Padding = new Thickness(9, 1, 9, 1), Margin = new Thickness(4, 0, 0, 0) };
            b.SetResourceReference(FrameworkElement.StyleProperty, primary ? "RodaButtonHot" : "RodaButton");
            b.Click += (s, e) => click();
            return b;
        }

        private static TextBlock Text(string s)
        {
            var t = new TextBlock { Text = s, VerticalAlignment = VerticalAlignment.Center };
            t.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");
            return t;
        }

        private static TextBlock Line(string s, double opacity, Thickness margin)
        {
            TextBlock t = Text(s);
            t.Opacity = opacity;
            t.Margin = margin;
            return t;
        }
    }
}
#endif
