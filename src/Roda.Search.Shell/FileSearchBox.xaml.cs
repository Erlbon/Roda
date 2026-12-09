using Roda.AppGrabber;
using Roda.Application.Interfaces;
using Roda.Common;
using Roda.Clock;
using ManagedShell.Common.Helpers;
using ManagedShell.Common.Logging;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace Roda.Search.Shell
{
    /// <summary>
    /// Roda's search box in the menu bar (desktop build, 825B, 826A). As you type (120 ms pause): up to 5 programs from
    /// the Programs list whose names hold every word, then the best 10 files and folders from RodaSearchHost over the
    /// pipe, then "Show all N in the search window" (RodaFind). Enter with nothing chosen does the same as Show all.
    /// When the helper is not running the files part offers "Turn on" (one UAC yes, 822A).
    /// </summary>
    public partial class FileSearchBox : UserControl
    {
        private const int MaxPrograms = 5;
        private const int MaxFiles = 10;

        private readonly IAppGrabber _appGrabber;
        private readonly ObservableCollection<SearchRow> _rows = new ObservableCollection<SearchRow>();
        private readonly DispatcherTimer _debounce;
        private readonly StaReader<List<ApplicationInfo>> _programReader;
        private List<ApplicationInfo> _programs;
        private int _generation;
        private bool _turningOn;

        internal IMenuBar Host;

        public FileSearchBox(IMenuBar host, IAppGrabber appGrabber)
        {
            InitializeComponent();
            Roda.Common.PanelColumn.Follow(RodaSearchMenu);   // 2360A (7 Dec 2026): opens in the action centre's column
            Host = host;
            _appGrabber = appGrabber;
            if (appGrabber != null)
            {
                _programReader = new StaReader<List<ApplicationInfo>>(appGrabber.GetInstalledApps, "Roda search box: Programs list");
            }
            lstResults.ItemsSource = _rows;
            _debounce = new DispatcherTimer(DispatcherPriority.Input, Dispatcher) { Interval = TimeSpan.FromMilliseconds(120) };
            _debounce.Tick += (s, e) =>
            {
                _debounce.Stop();
                RunSearch();
            };
        }

        // ---- searching ----

        private void searchStr_TextChanged(object sender, TextChangedEventArgs e)
        {
            _debounce.Stop();
            if (string.IsNullOrWhiteSpace(searchStr.Text))
            {
                _generation++;
                _rows.Clear();
                return;
            }
            _debounce.Start();
        }

        private void RunSearch()
        {
            string text = searchStr.Text.Trim();
            int generation = ++_generation;
            if (text.Length == 0)
            {
                _rows.Clear();
                return;
            }

            // Programs: quick and on this thread (matching only; the list itself is read in the background each time
            // the box opens).
            var programRows = FindPrograms(text);

            _rows.Clear();
            ClockRow(text);
            MachineRows(text);
            if (programRows.Count > 0)
            {
                _rows.Add(SearchRow.Header("Programs"));
                foreach (var row in programRows) _rows.Add(row);
            }
            _rows.Add(SearchRow.Header("Files and folders"));
            _rows.Add(SearchRow.Message(_turningOn ? "Turning on fast file search..." : "Searching..."));
            SelectFirst();   // a clock request is chosen, so Enter acts on it

            // Files: from RodaSearchHost, off the UI thread.
            var query = new SearchQuery { Text = text, MaxResults = MaxFiles };
            Task.Run(() => SearchPipe.Ask(new PipeRequest { Op = "search", Query = query }, 400))
                .ContinueWith(t =>
                {
                    if (generation != _generation) return; // the text changed meanwhile
                    ShowFiles(text, t.IsFaulted ? null : t.Result);
                }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        // Roda addition (6 Dec 2026, 1923B): the clock's requests come first ("timer 25", "stopwatch", "until 24.12",
        // "since 1.1.2026", "25.10.1917 os"); the search for programs and files runs below them as before.
        private SearchRow ClockRow(string text)
        {
            ClockRequest request = ClockRequests.Parse(text, DateTime.Now);
            if (request == null) return null;
            _rows.Add(SearchRow.Header("Clock"));
            bool timer = request.Kind == ClockRequestKind.Timer || request.Kind == ClockRequestKind.Stopwatch;
            bool task = request.Kind == ClockRequestKind.Task;   // 2551A (9 Dec 2026)
            if (timer && !ClockHub.TimersAvailable)
            {
                _rows.Add(SearchRow.Message("Timers live in the action centre, which is off (Menu bar settings)"));
                return null;
            }
            if (task && !ClockHub.TasksAvailable)
            {
                _rows.Add(SearchRow.Message("Tasks live in the status panel, which is off (Menu bar settings)"));
                return null;
            }
            var row = new SearchRow
            {
                Kind = SearchRowKind.Clock,
                Title = request.Text,
                Subtitle = timer ? "Enter: start it" : task ? "Enter: add it" : "Enter: copy " + request.CopyText,
                ToolTip = request.Text,
                Payload = request
            };
            _rows.Add(row);
            return row;
        }

        // Roda addition (7 Dec 2026, 1813B, 2117A): machines and remote computers whose names match come next, under
        // the clock; the first one is chosen, so Enter connects to it. Desktop build only (RodaPE has no Machines).
        private static List<Roda.Machines.Machine> FindMachines(string text)
        {
#if RODAPE
            return new List<Roda.Machines.Machine>();
#else
            var service = Roda.Machines.MachinesHost.Service;
            return service == null
                ? new List<Roda.Machines.Machine>()
                : Roda.Machines.MachineSearch.Match(text, service.Current.All);
#endif
        }

        private void MachineRows(string text)
        {
            var found = FindMachines(text);
            if (found.Count == 0) return;
            _rows.Add(SearchRow.Header(Roda.Common.Localization.DisplayString.Translate("Machines")));
            foreach (var m in found)
            {
                _rows.Add(new SearchRow
                {
                    Kind = SearchRowKind.Machine,
                    Title = Roda.Machines.MachineSearch.Label(m),
                    Subtitle = Roda.Common.Localization.DisplayString.Translate("Enter: connect"),
                    ToolTip = m.DisplayName != m.InternalName ? m.InternalName : m.DisplayName,
                    Payload = m
                });
            }
        }

        private void ConnectMachine(Roda.Machines.Machine m)
        {
            Close();
            Roda.Machines.MachinesHost.Service?.Connect(m);
        }

        private static void RunClockRequest(ClockRequest request)
        {
            switch (request.Kind)
            {
                case ClockRequestKind.Timer:
                    ClockHub.Timers.StartCountdown(request.Duration);
                    ClockHub.ShowTimers?.Invoke();   // the live card shows it (2175A)
                    break;
                case ClockRequestKind.Stopwatch:
                    ClockHub.Timers.StartStopwatch();
                    ClockHub.ShowTimers?.Invoke();
                    break;
                case ClockRequestKind.Task:
                    ClockHub.Tasks.Add(request.TaskText, request.Due);
                    ClockHub.ShowTasks?.Invoke();   // the status panel opens on the list, with the new task in it
                    break;
                default:
                    try { Clipboard.SetText(request.CopyText); }
                    catch (Exception ex) { ShellLogger.Warning("Search box: could not copy: " + ex.Message); }
                    break;
            }
        }

        private List<SearchRow> FindPrograms(string text)
        {
            var rows = new List<SearchRow>();
            var words = text.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            if (_programs == null || words.Length == 0) return rows;

            foreach (var app in _programs)
            {
                string name = app?.Name;
                if (string.IsNullOrEmpty(name)) continue;
                if (!words.All(w => name.IndexOf(w, StringComparison.CurrentCultureIgnoreCase) >= 0)) continue;
                rows.Add(new SearchRow
                {
                    Kind = SearchRowKind.Program,
                    Title = name,
                    Subtitle = "Program",
                    ToolTip = app.Path,
                    Icon = SafeIcon(app),
                    Payload = app
                });
                if (rows.Count >= MaxPrograms) break;
            }
            return rows;
        }

        private void ShowFiles(string text, PipeResponse response)
        {
            // Drop the "Searching..." row, keep programs and the group title.
            for (int i = _rows.Count - 1; i >= 0; i--)
            {
                if (_rows[i].IsMessage) _rows.RemoveAt(i);
            }

            if (response == null)
            {
#if RODAPE
                // 861A: in the PE Roda starts the helper itself; until it has read the disks it does not answer. No
                // "Turn on" (there is no logon task in the PE): start it again in case it stopped, and say so.
                _rows.Add(SearchRow.Message("File search is starting (reading the disks)... type again in a moment"));
                Task.Run(() => { try { HostControl.StartLocal(); } catch (Exception ex) { ShellLogger.Warning($"Search box: helper start: {ex.Message}"); } });
                SelectFirst();
                return;
#endif
                if (_turningOn)
                {
                    _rows.Add(SearchRow.Message("Turning on fast file search..."));
                }
                else
                {
                    _rows.Add(new SearchRow
                    {
                        Kind = SearchRowKind.TurnOn,
                        Title = "Fast file search is off - Turn on",
                        Subtitle = "Asks once for administrator rights",
                        ToolTip = "Starts Roda's file search helper now and at every logon (Task Scheduler task \"Roda search\")."
                    });
                }
                SelectFirst();
                return;
            }

            if (!string.IsNullOrEmpty(response.Error))
            {
                _rows.Add(SearchRow.Message(response.Error));
                SelectFirst();
                return;
            }

            var result = response.Result ?? new SearchResult();
            foreach (var hit in result.Hits.Take(MaxFiles))
            {
                _rows.Add(FileRow(hit));
            }

            bool stillReading = result.Drives != null && result.Drives.Any(d => d.State == DriveState.Waiting || d.State == DriveState.Loading);
            if (result.Hits.Count == 0)
            {
                _rows.Add(SearchRow.Message(stillReading ? "No files found yet - still reading the drives" : "No files or folders found"));
            }
            else if (stillReading)
            {
                _rows.Add(SearchRow.Message("Still reading the drives; more may come"));
            }

            int total = Math.Max(result.TotalMatches, result.Hits.Count);
            _rows.Add(new SearchRow
            {
                Kind = SearchRowKind.ShowAll,
                Title = total > 0 ? $"Show all {total:N0} in the search window" : "Open the search window",
                Subtitle = "Filters, sorting and copying",
                Payload = text
            });
            SelectFirst();
        }

        private static SearchRow FileRow(SearchHit hit)
        {
            string path = hit.FullPath;
            string details = hit.IsDirectory ? "Folder" : SizeText.Format(hit.Size);
            if (hit.ModifiedUtc != DateTime.MinValue)
            {
                details += ", " + hit.ModifiedUtc.ToLocalTime().ToString("dd.MM.yyyy HH:mm");
            }
            return new SearchRow
            {
                Kind = SearchRowKind.File,
                Title = hit.Name,
                Subtitle = hit.Folder + "  (" + details + ")",
                ToolTip = path,
                Icon = SafeIcon(path, hit.IsDirectory),
                Payload = hit
            };
        }

        private static System.Windows.Media.ImageSource SafeIcon(ApplicationInfo app)
        {
            try { return app.Icon; }
            catch { return null; }
        }

        private static System.Windows.Media.ImageSource SafeIcon(string path, bool isDirectory)
        {
            try
            {
                return IconImageConverter.GetImageFromAssociatedIcon(path, ManagedShell.Common.Enums.IconSize.Large);
            }
            catch
            {
                return null;
            }
        }

        // ---- choosing a row ----

        private void Row_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (sender is FrameworkElement fe && fe.DataContext is SearchRow row)
            {
                e.Handled = true;
                Activate(row);
            }
        }

        private void Activate(SearchRow row)
        {
            switch (row.Kind)
            {
                case SearchRowKind.Program:
                    Close();
                    try { _appGrabber.LaunchProgram((ApplicationInfo)row.Payload); }
                    catch (Exception ex) { ShellLogger.Warning($"Search box: could not start {row.Title}: {ex.Message}"); }
                    break;

                case SearchRowKind.File:
                    Close();
                    var hit = (SearchHit)row.Payload;
                    if (!ShellHelper.StartProcess(hit.FullPath))
                    {
                        RodaMessage.Show("Could not open " + hit.FullPath, "Search", MessageBoxButton.OK, RodaMessageImage.Error);
                    }
                    break;

                case SearchRowKind.ShowAll:
                    Close();
                    OpenWindow(row.Payload as string);
                    break;

                case SearchRowKind.TurnOn:
                    TurnOn();
                    break;

                case SearchRowKind.Clock:
                    Close();
                    RunClockRequest((ClockRequest)row.Payload);
                    searchStr.Text = "";   // done; a file search keeps its text (Erlend, 6 Dec 2026)
                    break;

                case SearchRowKind.Machine:
                    ConnectMachine((Roda.Machines.Machine)row.Payload);
                    break;
            }
        }

        private void TurnOn()
        {
            if (_turningOn) return;
            _turningOn = true;
            RunSearch();
            Task.Run(() => HostControl.TurnOn())
                .ContinueWith(t =>
                {
                    _turningOn = false;
                    bool on = !t.IsFaulted && t.Result;
                    if (!on)
                    {
                        ShellLogger.Info("Search box: fast file search was not turned on (UAC no, or the helper did not start)");
                    }
                    if (!string.IsNullOrWhiteSpace(searchStr.Text)) RunSearch();
                }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        private static void OpenWindow(string text)
        {
            try { HostControl.OpenWindow(text); }
            catch (Exception ex) { ShellLogger.Warning($"Search box: could not open {HostControl.WindowExeName}: {ex.Message}"); }
        }

        private void Close()
        {
            RodaSearchMenu.IsSubmenuOpen = false;
        }

        // ---- keys ----

        private void searchStr_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            switch (e.Key)
            {
                case Key.Down:
                    MoveSelection(+1);
                    e.Handled = true;
                    break;
                case Key.Up:
                    MoveSelection(-1);
                    e.Handled = true;
                    break;
                case Key.Return:
                    e.Handled = true;
                    if (_debounce.IsEnabled)
                    {
                        // Enter before the pause ran out: a clock request runs (1923B), anything else is searched in
                        // the window.
                        _debounce.Stop();
                        Close();
                        ClockRequest quick = ClockRequests.Parse(searchStr.Text.Trim(), DateTime.Now);
                        bool needsTimers = quick != null && (quick.Kind == ClockRequestKind.Timer || quick.Kind == ClockRequestKind.Stopwatch);
                        // "task manager" typed fast is a search for the program, not a task to add (see SelectFirst)
                        if (quick != null && quick.Kind == ClockRequestKind.Task
                            && (!ClockHub.TasksAvailable || FindPrograms(searchStr.Text.Trim()).Count > 0))
                            quick = null;
                        if (quick != null && (!needsTimers || ClockHub.TimersAvailable))
                        {
                            RunClockRequest(quick);
                            searchStr.Text = "";
                        }
                        else if (FindMachines(searchStr.Text.Trim()) is { Count: > 0 } machines)
                        {
                            ConnectMachine(machines[0]);   // 2117A: a matching machine first
                        }
                        else OpenWindow(searchStr.Text.Trim());
                    }
                    else if (lstResults.SelectedItem is SearchRow row && row.CanActivate)
                    {
                        Activate(row);
                    }
                    else if (!string.IsNullOrWhiteSpace(searchStr.Text))
                    {
                        Close();
                        OpenWindow(searchStr.Text.Trim());
                    }
                    break;
            }
        }

        /// <summary>Nothing is chosen until the user presses Down, so Enter right away means "Show all" (826A); a clock
        /// request is the exception and is chosen at once (1923B).</summary>
        private void SelectFirst()
        {
            lstResults.SelectedIndex = -1;
            // Roda change (6 Dec 2026, 1923B): a clock request stays chosen when the files arrive, so Enter acts on it
            // Roda change (9 Dec 2026, 2551A): "task ..." is the exception to the exception when a program matches the
            // same words ("task manager", "task scheduler"): then nothing is chosen, as for any other search, and the
            // "Add the task" row is one press of Down away.
            bool programs = _rows.Any(r => r.Kind == SearchRowKind.Program);
            foreach (SearchRow r in _rows)
            {
                if (r.Kind != SearchRowKind.Clock || !r.CanActivate) continue;
                if (programs && r.Payload is ClockRequest c && c.Kind == ClockRequestKind.Task) break;
                lstResults.SelectedItem = r;
                return;
            }
            // 2117A: otherwise the first matching machine, so Enter connects to it
            foreach (SearchRow r in _rows)
            {
                if (r.Kind == SearchRowKind.Machine) { lstResults.SelectedItem = r; return; }
            }
        }

        private void MoveSelection(int step)
        {
            int count = _rows.Count;
            if (count == 0) return;
            int i = lstResults.SelectedIndex;
            for (int n = 0; n < count; n++)
            {
                i += step;
                if (i < 0 || i >= count)
                {
                    if (step < 0) lstResults.SelectedIndex = -1; // up past the first row: back to nothing chosen
                    return;
                }
                if (_rows[i].CanActivate)
                {
                    lstResults.SelectedIndex = i;
                    lstResults.ScrollIntoView(_rows[i]);
                    return;
                }
            }
        }

        private void searchStr_PreviewLostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
        {
            if (RodaSearchMenu.IsKeyboardFocusWithin)
            {
                e.Handled = true;
            }
        }

        private void btnClearSearch_Click(object sender, RoutedEventArgs e)
        {
            searchStr.Clear();
            FocusSearchBox();
        }

        // ---- opening ----

        private void RodaSearchMenu_SubmenuOpened(object sender, RoutedEventArgs e)
        {
            // Roda change (4 Dec 2026, the search-box freeze): the Programs list is read again each time the box
            // opens, but on a background STA thread, never here. It was read here through ProgramList, which scans
            // both Start menu folders and asks the Store-app catalog (PackageManager); in RodaPE that read never came
            // back and froze the UI thread, and with it both bars. Until a read is done the box uses the last list.
            ReadProgramsInBackground();
            searchStr.Dispatcher.BeginInvoke(new Action(FocusSearchBox), DispatcherPriority.Render);
            if (!string.IsNullOrWhiteSpace(searchStr.Text)) RunSearch();
        }

        private void ReadProgramsInBackground()
        {
            if (_programReader == null) return;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            bool started = _programReader.Start(
                list => Dispatcher.BeginInvoke(new Action(() =>
                {
                    ShellLogger.Info($"Search box: Programs list read in {clock.ElapsedMilliseconds} ms ({list?.Count ?? 0} programs)");
                    _programs = list;
                    // Show the fresh programs if the box is open with text in it and the user has not chosen a row yet.
                    if (RodaSearchMenu.IsSubmenuOpen && lstResults.SelectedIndex < 0 && !string.IsNullOrWhiteSpace(searchStr.Text)) RunSearch();
                })),
                ex => ShellLogger.Warning($"Search box: could not read the Programs list: {ex.GetType().Name}: {ex.Message}"));

            if (!started)
            {
                ShellLogger.Info($"Search box: the Programs list is still being read (started earlier); the box goes on without waiting");
                return;
            }

            // A read that takes long is logged once, so a hang shows in the log (the box works without it meanwhile).
            var slow = new DispatcherTimer(DispatcherPriority.Background, Dispatcher) { Interval = TimeSpan.FromSeconds(10) };
            slow.Tick += (s, e) =>
            {
                slow.Stop();
                if (_programReader.IsBusy) ShellLogger.Warning("Search box: the Programs list has taken over 10 s and is still being read (see the AppGrabberService lines)");
            };
            slow.Start();
        }

        private void FocusSearchBox()
        {
            searchStr.Focusable = true;
            searchStr.Focus();
            Keyboard.Focus(searchStr);
        }

        internal void ToggleSearch()
        {
            RodaSearchMenu.IsSubmenuOpen = !RodaSearchMenu.IsSubmenuOpen;
        }
    }
}
