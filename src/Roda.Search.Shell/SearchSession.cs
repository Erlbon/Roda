using Roda.AppGrabber;
using Roda.Common;
using Roda.Common.Aliquid;
using Roda.Common.Loading;
using Roda.Common.Spokes;
using Roda.Common.Updates;
using Roda.Clock;
using ManagedShell.Common.Helpers;
using ManagedShell.Common.Logging;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using static Roda.Common.Localization.AutoTranslate;

namespace Roda.Search.Shell
{
    /// <summary>
    /// The searching behind Roda's search fields: the box in the menu bar (825B, 826A) and the search in the centre of
    /// the screen on Alt+Space (1629B, 11 Dec 2026). As you type (120 ms pause): a clock request, matching machines, up
    /// to MaxPrograms programs from the Programs list whose names hold every word, then the best MaxFiles files and
    /// folders from RodaSearchHost over the pipe, then "Show all N in the search window" (RodaFind). Enter opens the
    /// first matching program; with nothing chosen it does the same as Show all. When the helper is not running the
    /// files part offers "Turn on" (one UAC yes, 822A). Moved here from FileSearchBox on 11 Dec 2026 so both fields
    /// search the same way; the field and the list are the host's, and so is what "open" and "close" mean.
    /// </summary>
    internal sealed class SearchSession : IDisposable
    {
        private readonly int _maxPrograms;
        private readonly int _maxFiles;
        private readonly int _maxJobs;
        private readonly string _logName;
        private readonly IAppGrabber _appGrabber;
        private readonly ManagedShell.ShellManager _shell;
        private readonly TextBox _input;
        private readonly ListView _list;
        private readonly Func<bool> _isOpen;
        private readonly Action _close;
        private readonly ObservableCollection<SearchRow> _rows = new ObservableCollection<SearchRow>();
        private readonly DispatcherTimer _debounce;
        private readonly StaReader<List<ApplicationInfo>> _programReader;
        private List<ApplicationInfo> _programs;
        private readonly DispatcherTimer _wait;
        private DateTime? _askedAt;   // since when the helper has owed an answer
        private Task _asking = Task.CompletedTask;
        private int _generation;
        private bool _userMoved;
        private bool _turningOn;
        private string _turnOnProblem;   // why the last try did not turn it on

        /// <param name="input">The text field the user types in.</param>
        /// <param name="list">The list the rows are shown in.</param>
        /// <param name="isOpen">Whether the host shows the field now.</param>
        /// <param name="close">Closes the host (a row was chosen).</param>
        /// <param name="logName">Names the host in the log ("Search box").</param>
        /// <param name="maxJobs">How many of the parts' jobs it shows under "Do" (4259A).</param>
        public SearchSession(IAppGrabber appGrabber, ManagedShell.ShellManager shell, TextBox input, ListView list,
                             Func<bool> isOpen, Action close, int maxPrograms, int maxFiles, string logName, int maxJobs = 0)
        {
            _appGrabber = appGrabber;
            _shell = shell;
            _input = input;
            _list = list;
            _isOpen = isOpen;
            _close = close;
            _maxPrograms = maxPrograms;
            _maxFiles = maxFiles;
            _logName = logName;
            _maxJobs = maxJobs;
            if (appGrabber != null)
            {
                _programReader = new StaReader<List<ApplicationInfo>>(appGrabber.GetInstalledApps, logName + ": Programs list");
            }
            _list.ItemsSource = _rows;
            _debounce = new DispatcherTimer(DispatcherPriority.Input, _list.Dispatcher) { Interval = TimeSpan.FromMilliseconds(120) };
            _debounce.Tick += (s, e) =>
            {
                _debounce.Stop();
                RunSearch();
            };
            _wait = new DispatcherTimer(DispatcherPriority.Normal, _list.Dispatcher) { Interval = TimeSpan.FromMilliseconds(250) };
            _wait.Tick += (s, e) => ShowWait();
        }

        // ---- searching ----

        public void TextChanged()
        {
            _debounce.Stop();
            if (string.IsNullOrWhiteSpace(_input.Text))
            {
                _generation++;
                EndWait();
                _rows.Clear();
                return;
            }
            _debounce.Start();
        }

        public void Dispose()
        {
            _debounce.Stop();
            EndWait();
            _generation++;
        }

        /// <summary>From the first second on: a wheel and the time in the place of "Searching...".</summary>
        private void ShowWait()
        {
            if (!_isOpen())
            {
                EndWait();
                return;
            }
            TimeSpan waited = DateTime.UtcNow - _askedAt.Value;
            if (waited.TotalSeconds < 1) return;
            int last = _rows.Count - 1;
            if (_rows[last].Kind != SearchRowKind.Wait) _rows[last] = new SearchRow { Kind = SearchRowKind.Wait, Subtitle = _rows[last].Title };
            _rows[last].Time = WaitLine.Format(waited);
        }

        private void EndWait()
        {
            _wait.Stop();
            _askedAt = null;
        }

        private void PopulateQuickRows(string raw, string text)
        {
            ClockRow(raw);   // the leading space is what makes it a command (2558A), so not the trimmed text
            VolumeRow(text);
            BrightnessRow(text);
            AirplaneRow(text);
            RadioRow(text);
            DarkModeRow(text);
            PcRow(text);
            CalcRow(text);
            MachineRows(text);
            WindowRows(text);
        }

        private void RunSearch()
        {
            string raw = _input.Text;
            string text = raw.Trim();
            int generation = ++_generation;
            _userMoved = false;
            if (text.Length == 0)
            {
                EndWait();
                _rows.Clear();
                return;
            }

            // Programs: quick and on this thread (matching only; the list itself is read in the background each time
            // the field opens).
            var programRows = FindPrograms(text);

            _rows.Clear();
            PopulateQuickRows(raw, text);
            JobRows(text);
            if (programRows.Count > 0)
            {
                _rows.Add(SearchRow.Header("Programs"));
                foreach (var row in programRows) _rows.Add(row);
            }
            if (ShowsGuides) GuideRows(text);
            SettingsRows(text);
            _rows.Add(SearchRow.Header("Files and folders"));
            _rows.Add(SearchRow.Message(_turningOn ? "Turning on fast file search..." : "Searching..."));
            SelectFirst();
            _askedAt ??= DateTime.UtcNow;
            _wait.Start();
            ShowWait();

            // Files: from RodaSearchHost, off the UI thread.
            var query = new SearchQuery { Text = text, MaxResults = _maxFiles };
            // One at a time: the helper has three places, and a slow answer to each letter would fill them.
            var asked = _asking.ContinueWith(_ => generation == Volatile.Read(ref _generation) ? SearchPipe.Ask(new PipeRequest { Op = "search", Query = query }) : null,
                TaskScheduler.Default);
            _asking = asked;
            asked.ContinueWith(t =>
                {
                    if (t.IsFaulted) _ = t.Exception;   // observe fault to prevent UnobservedTaskException
                    if (generation != _generation) return;   // the text changed meanwhile
                    EndWait();
                    if (!_isOpen()) return;
                    ShowFiles(text, t.IsFaulted ? null : t.Result);
                }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        // Roda addition (6 Dec 2026, 1923B): the clock's requests come first ("timer 25", "stopwatch", "until 24.12",
        // "since 1.1.2026", "25.10.1917 os"); the search for programs and files runs below them as before.
        private SearchRow ClockRow(string text)
        {
            ClockRequest request = ClockRequests.ParseTyped(text, DateTime.Now);
            if (request == null) return null;
            request.Text = Text(request.Text);
            request.CopyText = Text(request.CopyText);
            _rows.Add(SearchRow.Header("Clock"));
            bool timer = request.Kind == ClockRequestKind.Timer || request.Kind == ClockRequestKind.Stopwatch;
            bool task = request.Kind == ClockRequestKind.Task;   // 2551A (9 Dec 2026)
            if (timer && !ClockHub.TimersAvailable)
            {
                _rows.Add(SearchRow.Message("Timers live in the status panel, which is off (Menu bar settings)"));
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
                Subtitle = timer ? Text("Enter: start it") : task ? Text("Enter: add it") : Text("Enter: copy ") + request.CopyText,
                ToolTip = request.Text,
                Payload = request
            };
            _rows.Add(row);
            return row;
        }

        // Roda addition (11 Dec 2026, 1629B; the owner: "Also add volume control. Vol 0 mutes, Vol 100 is full"): "vol 40"
        // sets the speaker to 40 %, "vol 0" mutes it. Chosen, so Enter does it.
        private void VolumeRow(string text)
        {
            int? percent = VolumeLogic.Command(text);
            if (percent == null || !SpeakerVolume.Available) return;
            string subtitle = "Enter: do it";
            try
            {
                var current = SpeakerVolume.Current?.Invoke();
                if (current != null)
                    subtitle = current.Value.Muted ? "Enter: do it (now muted)" : $"Enter: do it (now {current.Value.Percent} %)";
            }
            catch { /* no speaker: the log says so when Enter is pressed */ }
            _rows.Add(SearchRow.Header("Volume"));
            _rows.Add(new SearchRow
            {
                Kind = SearchRowKind.Volume,
                Title = Text(percent == 0 ? "Mute the sound" : $"Set the volume to {percent} %"),
                Subtitle = Text(subtitle),
                ToolTip = text,
                Payload = percent.Value
            });
        }

        private void SetVolume(int percent)
        {
            _close();
            _input.Text = "";   // done, like a clock command
            try { SpeakerVolume.Set?.Invoke(percent); }
            catch (Exception ex) { ShellLogger.Warning($"{_logName}: could not set the volume: {ex.Message}"); }
        }

        // Roda addition (11 Dec 2026, 1629B; the owner: "Screen brightness can also go here"): "bri 60" sets every screen
        // that allows it to 60 %. Chosen, so Enter does it.
        private void BrightnessRow(string text)
        {
            int? percent = QuickCommands.Brightness(text);
            if (percent == null) return;
            _rows.Add(SearchRow.Header("Screen brightness"));
            _rows.Add(new SearchRow
            {
                Kind = SearchRowKind.Brightness,
                Title = Text($"Set the screen brightness to {percent} %"),
                Subtitle = Text("Enter: do it (every screen that allows it)"),
                ToolTip = text,
                Payload = percent.Value
            });
        }

        private void SetBrightness(int percent)
        {
            _close();
            _input.Text = "";
            string logName = _logName;
            // external monitors answer slowly (DDC/CI), so off the UI thread
            Task.Run(() => Roda.ActionCentre.ScreenBrightness.Set(percent)).ContinueWith(t =>
            {
                if (t.IsFaulted || t.Result == 0)
                {
                    // nothing would take it: Windows' display page, where its own slider is when there is one
                    ShellLogger.Warning($"{logName}: no screen let Roda set its brightness");
                    ShellHelper.StartProcess("ms-settings:display");
                }
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        // Roda addition (11 Dec 2026, 1629B; the owner: "And airplane mode"): "airplane mode" switches it, "airplane on"
        // and "airplane off" turn it that way. Not in RodaPE (no radios to speak of, and no Settings app).
        private void AirplaneRow(string text)
        {
#if !RODAPE
            SwitchRequest? request = QuickCommands.Airplane(text);
            if (request == null) return;
            bool? isOn = Roda.ActionCentre.AirplaneMode.IsOn();
            bool turnOn = request == SwitchRequest.On || (request == SwitchRequest.Toggle && isOn != true);
            _rows.Add(SearchRow.Header("Airplane mode"));
            _rows.Add(new SearchRow
            {
                Kind = SearchRowKind.Airplane,
                Title = Text(turnOn ? "Turn airplane mode on" : "Turn airplane mode off"),
                Subtitle = Text(isOn == null ? "Enter: do it" : isOn == true ? "Enter: do it (now on)" : "Enter: do it (now off)"),
                ToolTip = text,
                Payload = turnOn
            });
#endif
        }

        private void SetAirplane(bool on)
        {
            _close();
            _input.Text = "";
            if (!Roda.ActionCentre.AirplaneMode.Set(on))
                ShellHelper.StartProcess("ms-settings:network-airplanemode");   // Windows' own switch, then
        }

        // Roda addition (11 Dec 2026, 1629B; the owner: "Add Wi-Fi and Bluetooth on/off too"): "wifi off", "bluetooth on".
        // Not in RodaPE (no Windows radio switches there).
        private void RadioRow(string text)
        {
#if !RODAPE
            var request = QuickCommands.Radio(text);
            if (request == null) return;
            bool wifi = request.Value.Radio == PcRadio.WiFi;
            _rows.Add(SearchRow.Header(wifi ? "Wi-Fi" : "Bluetooth"));
            _rows.Add(new SearchRow
            {
                Kind = SearchRowKind.Radio,
                Title = Text(wifi ? (request.Value.On ? "Turn Wi-Fi on" : "Turn Wi-Fi off")
                                  : (request.Value.On ? "Turn Bluetooth on" : "Turn Bluetooth off")),
                Subtitle = Text("Enter: do it"),
                ToolTip = text,
                Payload = request.Value
            });
#endif
        }

        private void SetRadio((PcRadio Radio, bool On) request)
        {
            _close();
            _input.Text = "";
            Task<bool> switching = OperatingSystem.IsWindowsVersionAtLeast(10, 0, 10240)
                ? Roda.ActionCentre.Radios.SetAsync(request.Radio, request.On)
                : Task.FromResult(false);
            switching.ContinueWith(t =>
            {
                if (t.IsFaulted || !t.Result)
                    // a switch on the PC, airplane mode or no such radio: Windows' own page shows why
                    ShellHelper.StartProcess(request.Radio == PcRadio.WiFi ? "ms-settings:network-wifi" : "ms-settings:bluetooth");
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        // Roda addition (11 Dec 2026, 1629B; the owner: "Add dark mode on/off too"): "dark mode" switches it, "dark mode on"
        // and "dark mode off" turn it that way. It is Roda's light/dark switch: Windows and Roda's theme go together.
        private void DarkModeRow(string text)
        {
            SwitchRequest? request = QuickCommands.DarkMode(text);
            if (request == null || !LightDarkSwitch.Available) return;
            bool? isDark = null;
            try { isDark = LightDarkSwitch.IsLight == null ? (bool?)null : !LightDarkSwitch.IsLight(); }
            catch { /* unknown: said as no "now" */ }
            bool dark = request == SwitchRequest.On || (request == SwitchRequest.Toggle && isDark != true);
            _rows.Add(SearchRow.Header("Dark mode"));
            _rows.Add(new SearchRow
            {
                Kind = SearchRowKind.DarkMode,
                Title = Text(dark ? "Turn dark mode on" : "Turn dark mode off"),
                Subtitle = Text(isDark == null ? "Enter: do it" : isDark == true ? "Enter: do it (now on)" : "Enter: do it (now off)"),
                ToolTip = text,
                Payload = dark
            });
        }

        private void SetDarkMode(bool dark)
        {
            _close();
            _input.Text = "";
            try { LightDarkSwitch.Set?.Invoke(!dark); }
            catch (Exception ex) { ShellLogger.Warning($"{_logName}: could not switch dark mode: {ex.Message}"); }
        }

        // Roda addition (16 Dec 2026, 913): the system menu's commands by typing ("lock", "restart"), chosen so Enter does
        // it; restart, shut down and sign out still ask first, as from the menu. "my ip" lists the PC's addresses to copy.
        private void PcRow(string text)
        {
            PcCommand? command = QuickCommands.Pc(text);
            if (command == null) return;
            if (command == PcCommand.MyIp)
            {
                IpRows(text);
                return;
            }
            string title;
            switch (command.Value)
            {
                case PcCommand.Lock: title = "Lock the PC"; break;
                case PcCommand.Sleep: title = "Put the PC to sleep"; break;
                case PcCommand.Hibernate:
                    if (!PowerHelper.CanHibernate()) return;   // hibernation is off: the row would do nothing
                    title = "Hibernate the PC";
                    break;
                case PcCommand.SwitchUser: title = "Switch user"; break;
                case PcCommand.SignOut: title = "Sign out"; break;
                case PcCommand.Restart: title = "Restart the PC"; break;
                case PcCommand.EmptyRecycleBin:
                    if (RecycleBin.IsEmpty()) return;   // 900: nothing in it, so the row would do nothing
                    title = "Empty the Recycle Bin";
                    break;
                default: title = "Shut down the PC"; break;
            }
            bool asks = command == PcCommand.SignOut || command == PcCommand.Restart || command == PcCommand.ShutDown;
            _rows.Add(SearchRow.Header("System"));
            _rows.Add(new SearchRow
            {
                Kind = SearchRowKind.Pc,
                Title = Text(title),
                Subtitle = Text(asks ? "Enter: do it (asks first)" : "Enter: do it"),
                ToolTip = text,
                Payload = command.Value
            });
        }

        private void RunPc(PcCommand command)
        {
            _close();
            _input.Text = "";
            switch (command)
            {
                case PcCommand.Lock: ShellHelper.Lock(); break;
                case PcCommand.Sleep: SystemPower.SleepOrExplain(); break;
                case PcCommand.Hibernate: PowerHelper.Hibernate(); break;
                case PcCommand.SwitchUser: SystemPower.SwitchUser(); break;
                case PcCommand.SignOut: SystemPower.ShowLogOffConfirmation(); break;
                case PcCommand.Restart: SystemPower.ShowRebootConfirmation(); break;
                case PcCommand.ShutDown: SystemPower.ShowShutdownConfirmation(); break;
                case PcCommand.EmptyRecycleBin:
                    int hr = RecycleBin.Empty();
                    if (hr != 0) ShellLogger.Warning($"{_logName}: emptying the Recycle Bin answered 0x{hr:X8}.");
                    break;
            }
        }

        // 913: the IPv4 address of each network that is up, those with a way out (a gateway) first; Enter copies it
        private void IpRows(string text)
        {
            var found = new List<(string Address, string Network, bool WayOut)>();
            try
            {
                foreach (var n in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (n.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up
                        || n.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Loopback) continue;
                    var p = n.GetIPProperties();
                    bool wayOut = p.GatewayAddresses.Any(g => g.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork
                                                             && !g.Address.Equals(System.Net.IPAddress.Any));
                    foreach (var a in p.UnicastAddresses)
                        if (a.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                            found.Add((a.Address.ToString(), n.Name, wayOut));
                }
            }
            catch (Exception ex) { ShellLogger.Warning($"{_logName}: could not read the network addresses: {ex.Message}"); }
            _rows.Add(SearchRow.Header("IP address"));
            if (found.Count == 0)
            {
                _rows.Add(SearchRow.Message("No network is connected"));
                return;
            }
            foreach (var f in found.OrderBy(f => f.WayOut ? 0 : 1))
            {
                _rows.Add(new SearchRow
                {
                    Kind = SearchRowKind.Calc,
                    Title = f.Address,
                    Subtitle = Text($"{f.Network}. Enter: copy it"),
                    ToolTip = text,
                    Payload = f.Address
                });
            }
        }

        // Roda addition (11 Dec 2026, 1629B): a sum's answer ("250*1,08" gives "= 270"), chosen so Enter copies it. No
        // space first: Calculator only answers what has an operator or a bracket, so names and bare numbers stay
        // searches.
        private void CalcRow(string text)
        {
            double? value = Calculator.Evaluate(text);
            if (value == null) return;
            var culture = System.Globalization.CultureInfo.CurrentCulture;
            string copy = Calculator.CopyText(value.Value, culture);
            _rows.Add(SearchRow.Header("Calculator"));
            _rows.Add(new SearchRow
            {
                Kind = SearchRowKind.Calc,
                Title = Calculator.Display(value.Value, culture),
                Subtitle = Text("Enter: copy ") + copy,
                ToolTip = text,
                Payload = copy
            });
        }

        private void CopyAnswer(string copy)
        {
            if (!Roda.Common.ClipboardWrite.TrySetText(copy))
                ShellLogger.Warning($"{_logName}: could not copy because the clipboard stayed busy.");
        }

        // Roda addition (11 Dec 2026, 1629B; the owner: "add switching to open windows by name"): open windows whose
        // title or program name holds every word, the one used last first, as many as there are program rows. The
        // first is chosen, so Enter switches to it (to its desktop first if it is on another).
        private List<Roda.ActionCentre.OpenWindow> FindWindows(string text)
        {
            try { return Roda.ActionCentre.OpenWindows.Find(_shell, text, _maxPrograms); }
            catch (Exception ex)
            {
                ShellLogger.Warning($"{_logName}: could not read the open windows: {ex.Message}");
                return new List<Roda.ActionCentre.OpenWindow>();
            }
        }

        private void WindowRows(string text)
        {
            var found = FindWindows(text);
            if (found.Count == 0) return;
            _rows.Add(SearchRow.Header("Open windows"));
            foreach (var w in found)
            {
                _rows.Add(new SearchRow
                {
                    Kind = SearchRowKind.Window,
                    Title = w.Title,
                    Subtitle = w.ProgramName,
                    ToolTip = w.ExePath,
                    Icon = w.Icon as System.Windows.Media.ImageSource,
                    Payload = w
                });
            }
        }

        private void SwitchTo(Roda.ActionCentre.OpenWindow w)
        {
            _close();
            try { Roda.ActionCentre.OpenWindows.GoTo(w.Handle); }
            catch (Exception ex) { ShellLogger.Warning($"{_logName}: could not switch to a window of {w.ProgramName}: {ex.Message}"); }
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
            _rows.Add(SearchRow.Header("Machines"));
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
            var window = (System.Windows.Interop.HwndSource)PresentationSource.FromVisual(_input);
            string screen = System.Windows.Forms.Screen.FromHandle(window.Handle).DeviceName;
            _close();
            Roda.Machines.MachineSearch.Run(Roda.Machines.MachinesHost.Service, m, screen);
        }

        // 4259A (25 Dec 2026): what Roda's parts can do. A part that is not on this PC has an Add button, which opens
        // the Spokes page at it. Nothing is chosen, so Enter still means "Show all".
        private void JobRows(string text)
        {
#if !RODAPE
            if (_maxJobs == 0) return;
            var found = SpokeJobs.Match(SpokeJobs.Parts(), text, _maxJobs);
            if (found.Count == 0) return;
            _rows.Add(SearchRow.Header("Do"));
            foreach (var (part, job) in found)
            {
                bool there = SpokeJobs.IsThere(part);
                _rows.Add(new SearchRow
                {
                    Kind = SearchRowKind.Job,
                    Title = job.ShownText,
                    Subtitle = there ? part.ShownName : string.Format(Roda.Common.Localization.DisplayString.Translate("{0}, not on this PC"), part.ShownName),
                    ToolTip = Roda.Common.Localization.DisplayString.Translate(part.About),
                    ButtonText = there ? null : Roda.Common.Localization.DisplayString.Translate("Add"),
                    Payload = (part, job)
                });
            }
#endif
        }

        private void RunJob((PartEntry Part, PartJob Job) row)
        {
            _close();
            if (SpokeJobs.IsThere(row.Part)) SpokeJobs.Start(row.Part, row.Job);
            else SpokeJobs.Add(row.Part);
        }

        private void RunClockRequest(ClockRequest request)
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
                    if (!Roda.Common.ClipboardWrite.TrySetText(request.CopyText))
                        ShellLogger.Warning($"{_logName}: could not copy because the clipboard stayed busy.");
                    break;
            }
        }

        private List<SearchRow> FindPrograms(string text)
        {
            var rows = new List<SearchRow>();
            var words = text.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            if (_programs == null || words.Length == 0) return rows;

            // 879: every typed word starts a word of the name. 878: names that start with the text first, then the most
            // started (Roda's count plus Windows'), then A to Z.
            // 1629B: what was picked for these letters before goes first, the latest pick at the top.
            List<string> picked = SearchPicks.PickedFor(text);
            var found = _programs
                .Where(app => !string.IsNullOrEmpty(app?.Name) && NameMatch.EachWordStartsAWord(app.Name, words))
                .OrderBy(app => { int at = picked.IndexOf(ProgramSorter.KeyOf(app)); return at < 0 ? int.MaxValue : at; })
                .ThenBy(app => app.Name.StartsWith(text, StringComparison.CurrentCultureIgnoreCase) ? 0 : 1)
                .ThenByDescending(LaunchCounts.Count)
                .ThenBy(app => app.Name, StringComparer.CurrentCultureIgnoreCase)
                .Take(_maxPrograms);
            foreach (var app in found)
            {
                rows.Add(new SearchRow
                {
                    Kind = SearchRowKind.Program,
                    Title = app.Name,
                    Subtitle = app.KindTag ?? Text("Program"),
                    ToolTip = app.Path,
                    Icon = SafeIcon(app),
                    Payload = app
                });
            }
            return rows;
        }

        /// <summary>4261A: the guides that point at Roda's own buttons, for the search in the centre.</summary>
        public bool ShowsGuides { get; set; }

        // Nothing is chosen, so Enter still means "Show all".
        private void GuideRows(string text)
        {
#if !RODAPE
            var guides = Roda.ActionCentre.Guide.Match(text);
            if (guides.Count == 0) return;
            _rows.Add(SearchRow.Header("Show me how"));
            foreach (var guide in guides)
            {
                _rows.Add(new SearchRow
                {
                    Kind = SearchRowKind.Guide,
                    Title = Roda.Common.Localization.DisplayString.Translate(guide.Title),
                    Subtitle = Roda.Common.Localization.DisplayString.Translate("Points at the button on your screen"),
                    Payload = guide
                });
            }
#endif
        }

        // 881 (16 Dec 2026): Windows Settings pages whose name or extra words match ("bluetooth", "night light"), under the
        // programs. Not where Windows Settings cannot open (484; the Settings menu greys its lines the same way,
        // 2049A) and not in the PE (no Settings app). Nothing is chosen, so Enter still means
        // "Show all".
        private void SettingsRows(string text)
        {
#if !RODAPE
            if (!Roda.Common.WindowsAppsHost.SettingsCanOpen) return;
            var pages = Roda.Common.WindowsSettings.SettingsMenuRules.SearchLinks(
                Roda.Common.WindowsSettings.WindowsSettingsPages.All, text, Roda.Common.WindowsSettings.PcParts.Last, MaxSettings);
            if (pages.Count == 0) return;
            _rows.Add(SearchRow.Header("Settings"));
            foreach (var page in pages)
            {
                _rows.Add(new SearchRow
                {
                    Kind = SearchRowKind.Settings,
                    Title = page.ShownName,
                    Subtitle = page.Path.Length > 0 ? page.Path : Text("Windows Settings"),
                    ToolTip = page.Target,
                    Payload = page
                });
            }
#endif
        }

        private const int MaxSettings = 4;

        private void ShowFiles(string text, PipeResponse response)
        {
            ShowFileRows(text, response);
            WebRow(text);
        }

        // Roda addition (11 Dec 2026, 1629B): the last row searches the web for the text, in the browser. Bing (the owner:
        // "Might as well use straight bing"). Not for a sum or a clock command, which are answered here, and not in the
        // PE, which has no browser to open it in.
        private const string WebSearchAddress = "https://www.bing.com/search?q=";

        private void WebRow(string text)
        {
#if !RODAPE
            if (_rows.Any(r => r.Kind == SearchRowKind.Calc || r.Kind == SearchRowKind.Clock || r.Kind == SearchRowKind.Volume
                || r.Kind == SearchRowKind.Brightness || r.Kind == SearchRowKind.Airplane || r.Kind == SearchRowKind.Radio
                || r.Kind == SearchRowKind.DarkMode || r.Kind == SearchRowKind.Pc)) return;
            _rows.Add(SearchRow.Header("Web"));
            _rows.Add(new SearchRow
            {
                Kind = SearchRowKind.Web,
                Title = Text($"Search the web for \"{text}\""),
                Subtitle = Text("Bing, in your browser"),
                ToolTip = WebSearchAddress + Uri.EscapeDataString(text),
                Payload = text
            });
#endif
        }

        private void ShowFileRows(string text, PipeResponse response)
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
                Task.Run(() => { try { AliquidPrograms.StartLocal(); } catch (Exception ex) { ShellLogger.Warning($"{_logName}: helper start: {ex.Message}"); } });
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
                        Title = Text("Fast file search is off - Turn on"),
                        Subtitle = _turnOnProblem ?? Text("Downloads the helper and asks once for administrator rights"),
                        ToolTip = _turnOnProblem ?? Text("Starts Roda's file search helper now and each time you sign in.")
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
            foreach (var hit in result.Hits.Take(_maxFiles))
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
                Title = Text(total > 0 ? $"Show all {total:N0} in the search window" : "Open the search window"),
                Subtitle = Text("Filters, sorting and copying"),
                Payload = text
            });
            SelectFirst();
        }

        private static SearchRow FileRow(SearchHit hit)
        {
            string path = hit.FullPath;
            string details = hit.IsDirectory ? Text("Folder") : UpdateRules.SizeText(hit.Size);
            if (hit.ModifiedUtc != DateTime.MinValue)
            {
                details += ", " + hit.ModifiedUtc.ToLocalTime().ToString("dd.MM.yyyy HH:mm");
            }
            var row = new SearchRow
            {
                Kind = SearchRowKind.File,
                Title = hit.Name,
                Subtitle = hit.Folder + "  (" + details + ")",
                ToolTip = path,
                Payload = hit
            };
            LoadIcon(row, path, hit.IsDirectory);
            return row;
        }

        private static System.Windows.Media.ImageSource SafeIcon(ApplicationInfo app)
        {
            try { return app.Icon; }
            catch { return null; }
        }

        /// <summary>2833 (B2, 12 Dec 2026): a file's icon comes through other programs' icon handlers. It is loaded on
        /// Roda's icon worker (a time limit per icon, plain icons for a kind of file that missed twice), no longer on
        /// the UI thread while the list is filled; the row shows it when it comes.</summary>
        private static void LoadIcon(SearchRow row, string path, bool isDirectory)
        {
            IconWork.Shared.Run(IconWork.KindOf(path, isDirectory), () =>
            {
                var icon = IconImageConverter.GetImageFromHIcon(ShellIcons.ForFile(path, ManagedShell.Common.Enums.IconSize.Large));
                if (icon != null && !icon.IsFrozen && icon.CanFreeze) icon.Freeze();
                return icon;
            }).ContinueWith(done =>
            {
                System.Windows.Media.ImageSource icon = done.Status == TaskStatus.RanToCompletion ? done.Result : null;
                if (icon == null)
                {
                    try
                    {
                        icon = IconImageConverter.GetDefaultIcon();   // the plain icon, as for a program without one
                        if (icon != null && !icon.IsFrozen && icon.CanFreeze) icon.Freeze();
                    }
                    catch (Exception ex) { ShellLogger.Debug($"SearchSession: no plain icon either: {ex.Message}"); }
                }
                if (icon != null) row.Icon = icon;
            }, TaskScheduler.Default);
        }

        // ---- choosing a row ----

        public void Activate(SearchRow row)
        {
            switch (row.Kind)
            {
                case SearchRowKind.Program:
                    var picked = (ApplicationInfo)row.Payload;
                    string typed = _input.Text.Trim();   // before _close, which may empty the field
                    // only letters that start words of the program's own name are kept, never anything else that was typed
                    if (NameMatch.EachWordStartsAWord(picked.Name, typed.Split((char[])null, StringSplitOptions.RemoveEmptyEntries)))
                        SearchPicks.Record(typed, picked);
                    _close();
                    try { _appGrabber.LaunchProgram((ApplicationInfo)row.Payload); }
                    catch (Exception ex) { ShellLogger.Warning($"{_logName}: could not start {row.Title}: {ex.Message}"); }
                    break;

                case SearchRowKind.File:
                    _close();
                    OpenFile(((SearchHit)row.Payload).FullPath);
                    break;

                case SearchRowKind.ShowAll:
                    _close();
                    OpenWindow(row.Payload as string);
                    break;

                case SearchRowKind.TurnOn:
                    TurnOn();
                    break;

                case SearchRowKind.Clock:
                    _close();
                    RunClockRequest((ClockRequest)row.Payload);
                    _input.Text = "";   // done; a file search keeps its text (the owner, 6 Dec 2026)
                    break;

                case SearchRowKind.Machine:
                    ConnectMachine((Roda.Machines.Machine)row.Payload);
                    break;

                case SearchRowKind.Calc:
                    _close();
                    CopyAnswer((string)row.Payload);   // the sum stays in the field, to change it
                    break;

                case SearchRowKind.Volume:
                    SetVolume((int)row.Payload);
                    break;

                case SearchRowKind.Brightness:
                    SetBrightness((int)row.Payload);
                    break;

                case SearchRowKind.Airplane:
                    SetAirplane((bool)row.Payload);
                    break;

                case SearchRowKind.Radio:
                    SetRadio(((PcRadio, bool))row.Payload);
                    break;

                case SearchRowKind.DarkMode:
                    SetDarkMode((bool)row.Payload);
                    break;

                case SearchRowKind.Window:
                    SwitchTo((Roda.ActionCentre.OpenWindow)row.Payload);
                    break;

                case SearchRowKind.Pc:
                    RunPc((PcCommand)row.Payload);
                    break;

                case SearchRowKind.Job:
                    RunJob(((PartEntry, PartJob))row.Payload);
                    break;

                case SearchRowKind.Settings:
                    _close();
                    var page = (Roda.Common.WindowsSettings.SettingsPage)row.Payload;
                    if (!ShellHelper.StartProcess(page.Target))
                        ShellLogger.Warning($"{_logName}: could not open the Settings page {page.Name} ({page.Target})");
                    break;

                case SearchRowKind.Guide:
                    _close();
                    Roda.ActionCentre.GuideOverlay.Start((Roda.ActionCentre.Guide)row.Payload);
                    break;

                case SearchRowKind.Web:
                    _close();
                    string address = WebSearchAddress + Uri.EscapeDataString((string)row.Payload);
                    if (!ShellHelper.StartProcess(address))
                    {
                        ShellLogger.Warning($"{_logName}: could not open the browser for {address}");
                    }
                    break;
            }
        }

        private void TurnOn()
        {
            if (_turningOn) return;
            _turningOn = true;
            _turnOnProblem = null;
            RunSearch();
            Task.Run(() => AliquidPrograms.TurnOn())
                .ContinueWith(t =>
                {
                    _turningOn = false;
                    string problem = t.IsFaulted ? t.Exception.InnerException.Message : t.Result.Problem;
                    if (problem != null)
                    {
                        _turnOnProblem = Text("The helper was not turned on:") + " " + problem;
                        ShellLogger.Warning($"{_logName}: fast file search was not turned on: {problem}");
                    }
                    if (!string.IsNullOrWhiteSpace(_input.Text)) RunSearch();
                }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        private void OpenFile(string path)
        {
            const int noProgram = 1155;            // ERROR_NO_ASSOCIATION
            const int programGone = -2147221003;   // CO_E_APPNOTFOUND: linked to a program that is no longer there
            try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true })?.Dispose(); }
            catch (Win32Exception ex) when (ex.NativeErrorCode is noProgram or programGone) { ShellHelper.ShowOpenWithDialog(path); }
            catch (Win32Exception ex)
            {
                ShellLogger.Warning($"{_logName}: could not open {path}: {ex.Message}");
                RodaMessage.Show("Could not open " + path, "Search", MessageBoxButton.OK, RodaMessageImage.Error);
            }
        }

        private void OpenWindow(string text)
        {
            try { AliquidPrograms.OpenWindow(text); }
            catch (Exception ex) { ShellLogger.Warning($"{_logName}: could not open {AliquidPrograms.WindowExeName}: {ex.Message}"); }
        }

        // ---- keys ----

        /// <summary>The field's PreviewKeyDown: Up and Down move through the rows, Enter acts.</summary>
        public void PreviewKeyDown(System.Windows.Input.KeyEventArgs e)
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
                        // Enter before the debounce pause ran out: the rows are still those of the earlier text
                        _debounce.Stop();
                        RunSearch();
                    }
                    if (_list.SelectedItem is SearchRow row && row.CanActivate)
                    {
                        Activate(row);
                    }
                    else if (!string.IsNullOrWhiteSpace(_input.Text))
                    {
                        _close();
                        OpenWindow(_input.Text.Trim());
                    }
                    break;
            }
        }

        /// <summary>What Enter acts on right away: a command, a machine, an open window or a program, in that order. With
        /// none of them nothing is chosen, and Enter means "Show all" (826A).</summary>
        private void SelectFirst()
        {
            if (_userMoved) return;   // the files arrived after the user pressed Down: the choice stays
            _list.SelectedIndex = -1;
            // Roda change (6 Dec 2026, 1923B): a clock request stays chosen when the files arrive, so Enter acts on it
            // 2558A (9 Dec 2026): a command starts with a space, so it never collides with a program's name and is
            // always the chosen row.
            foreach (SearchRow r in _rows)
            {
                if (r.Kind != SearchRowKind.Clock || !r.CanActivate) continue;
                _list.SelectedItem = r;
                return;
            }
            // 1629B: a volume command, so Enter sets it
            foreach (SearchRow r in _rows)
            {
                if (r.Kind == SearchRowKind.Volume || r.Kind == SearchRowKind.Brightness || r.Kind == SearchRowKind.Airplane
                    || r.Kind == SearchRowKind.Radio || r.Kind == SearchRowKind.DarkMode || r.Kind == SearchRowKind.Pc)
                {
                    _list.SelectedItem = r;
                    return;
                }
            }
            // 1629B: a sum's answer, so Enter copies it
            foreach (SearchRow r in _rows)
            {
                if (r.Kind == SearchRowKind.Calc) { _list.SelectedItem = r; return; }
            }
            // 2117A: otherwise the first matching machine, so Enter connects to it
            foreach (SearchRow r in _rows)
            {
                if (r.Kind == SearchRowKind.Machine) { _list.SelectedItem = r; return; }
            }
            // 1629B: otherwise the first matching open window, so Enter switches to it
            foreach (SearchRow r in _rows)
            {
                if (r.Kind == SearchRowKind.Window) { _list.SelectedItem = r; return; }
            }
            // 28 Dec 2026: otherwise the best matching program, so a few letters and Enter start it (1629B)
            foreach (SearchRow r in _rows)
            {
                if (r.Kind == SearchRowKind.Program) { _list.SelectedItem = r; return; }
            }
        }

        private void MoveSelection(int step)
        {
            int count = _rows.Count;
            if (count == 0) return;
            _userMoved = true;
            int i = _list.SelectedIndex;
            for (int n = 0; n < count; n++)
            {
                i += step;
                if (i < 0 || i >= count)
                {
                    if (step < 0) _list.SelectedIndex = -1; // up past the first row: back to nothing chosen
                    return;
                }
                if (_rows[i].CanActivate)
                {
                    _list.SelectedIndex = i;
                    _list.ScrollIntoView(_rows[i]);
                    return;
                }
            }
        }

        // ---- opening ----

        /// <summary>The host has just shown the field: read the Programs list again and search for any text left in it.</summary>
        public void Opened()
        {
            // Roda change (4 Dec 2026, the search-box freeze): the Programs list is read again each time the field
            // opens, but on a background STA thread, never here. It was read here through ProgramList, which scans
            // both Start menu folders and asks the Store-app catalog (PackageManager); in RodaPE that read never came
            // back and froze the UI thread, and with it both bars. Until a read is done the field uses the last list.
            ReadProgramsInBackground();
            if (!string.IsNullOrWhiteSpace(_input.Text)) RunSearch();
        }

        private void ReadProgramsInBackground()
        {
            if (_programReader == null) return;
            var clock = Stopwatch.StartNew();
            bool started = _programReader.Start(
                list => _list.Dispatcher.BeginInvoke(new Action(() =>
                {
                    ShellLogger.Info($"{_logName}: Programs list read in {clock.ElapsedMilliseconds} ms ({list?.Count ?? 0} programs)");
                    _programs = list;
                    // Show the fresh programs if the field is open with text in it and the user has not chosen a row yet.
                    if (_isOpen() && !_userMoved && !string.IsNullOrWhiteSpace(_input.Text)) RunSearch();
                })),
                ex => ShellLogger.Warning($"{_logName}: could not read the Programs list: {ex.GetType().Name}: {ex.Message}"));

            if (!started)
            {
                ShellLogger.Info($"{_logName}: the Programs list is still being read (started earlier); the field goes on without waiting");
                return;
            }

            // A read that takes long is logged once, so a hang shows in the log (the field works without it meanwhile).
            var slow = new DispatcherTimer(DispatcherPriority.Background, _list.Dispatcher) { Interval = TimeSpan.FromSeconds(10) };
            slow.Tick += (s, e) =>
            {
                slow.Stop();
                if (_programReader.IsBusy) ShellLogger.Warning($"{_logName}: the Programs list has taken over 10 s and is still being read (see the AppGrabberService lines)");
            };
            slow.Start();
        }
    }
}
