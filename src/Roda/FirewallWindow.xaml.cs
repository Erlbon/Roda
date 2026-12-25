// Roda addition (new file, 25 Dec 2026, card 4275B). Licensed under the Apache License 2.0. Desktop build only.
// The Firewall window, opened from the power tools menu: one line per program, with a switch for going online and one for being
// reached from outside. A switch shows what Windows' firewall comes to on the network the PC is on now, and after each change
// the firewall is read again, so what is shown is what Windows says and not what was asked for. The rules and what a switch
// does are ProgramFirewall's (Roda.Machines).

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using ManagedShell.Common.Logging;
using Roda.AppGrabber;
using Roda.Common;
using Roda.Common.Localization;
using Roda.Machines;

namespace Roda
{
    public partial class FirewallWindow : Window
    {
        /// <summary>A line of the list, in words.</summary>
        public sealed class Row : INotifyPropertyChanged
        {
            private readonly FirewallProgram _program;
            private readonly Action<Row, bool, bool> _switch;
            private ProgramFirewall _firewall;

            public Row(FirewallProgram program, ProgramFirewall firewall, Action<Row, bool, bool> @switch)
            {
                _program = program;
                _switch = @switch;
                _firewall = firewall;
                App = new ApplicationInfo { Name = program.Name, Path = program.Path };
            }

            public event PropertyChangedEventHandler PropertyChanged;

            public ProgramFirewall Firewall
            {
                get => _firewall;
                set
                {
                    _firewall = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
                }
            }

            public ApplicationInfo App { get; }
            public string Name => _program.Name;
            public string Path => _program.Path;
            public string Folder => System.IO.Path.GetDirectoryName(Path);
            public string Section => AutoTranslate.Text(_program.OfWindows ? "Parts of Windows" : "Programs");
            public string Spoken => $"{Name}, {Note}";
            public string OnlineSpoken => $"{Name}: {AutoTranslate.Text("Goes online")}";
            public string ReachedSpoken => $"{Name}: {AutoTranslate.Text("Reached from outside")}";

            // set by a click, the keyboard or a screen reader, and never by a change of what is shown
            public bool GoesOnline { get => IsOn(incoming: false); set => _switch(this, false, value); }
            public bool Reached { get => IsOn(incoming: true); set => _switch(this, true, value); }

            public bool CanSwitchOnline => CanSwitch(incoming: false);
            public bool CanSwitchReached => CanSwitch(incoming: true);
            public string Note => string.Join("\n", new[] { About(incoming: false), About(incoming: true) }.Where(t => t != null));

            public bool IsOn(bool incoming) => _firewall.Answer(Path, incoming) != FirewallAnswer.No;

            private bool CanSwitch(bool incoming) => _firewall.Plan(Path, incoming, !IsOn(incoming)) != null;

            /// <summary>What the switch alone does not say, or null.</summary>
            private string About(bool incoming)
            {
                var says = new List<string>();
                NetworkKinds open = _firewall.OpenOn(Path, incoming);
                if (!IsOn(incoming) && !CanSwitch(incoming) && _firewall.BlockedBy(Path, incoming) is string rule)
                    says.Add(string.Format(AutoTranslate.Text("the rule \"{0}\" blocks it, and Roda changes only its own rules."), rule));
                if (open != NetworkKinds.None && open != NetworkKinds.All) says.Add(string.Format(AutoTranslate.Text("only on {0} networks."), KindsText(open)));
                if (_firewall.Answer(Path, incoming) == FirewallAnswer.Part) says.Add(AutoTranslate.Text("only in part, as a rule names ports, addresses, users or the like."));
                return says.Count == 0 ? null : AutoTranslate.Text(incoming ? "Reached from outside" : "Goes online") + ": " + string.Join(" ", says);
            }
        }

        private static FirewallWindow _open;

        private readonly IAppGrabber _appGrabber;
        private readonly Func<ProgramFirewall> _read;
        private readonly Func<FirewallChange, bool?> _apply;

        public static void ShowOne(IAppGrabber appGrabber)
        {
            if (_open == null)
            {
                _open = new FirewallWindow(appGrabber, ProgramFirewall.Read, ProgramFirewall.Apply);
                _open.Closed += (s, e) => _open = null;
                _open.Show();
            }
            _open.Activate();
        }

        private FirewallWindow(IAppGrabber appGrabber, Func<ProgramFirewall> read, Func<FirewallChange, bool?> apply)
        {
            _appGrabber = appGrabber;
            _read = read;
            _apply = apply;
            InitializeComponent();
            this.KeepInWorkArea();
            Loaded += async (s, e) => await ListAsync();
        }

        /// <summary>The kinds of network, in the middle of a sentence: "private and public".</summary>
        private static string KindsText(NetworkKinds kinds) =>
            string.Join(AutoTranslate.Text(" and "), new[] { (NetworkKinds.Private, "private"), (NetworkKinds.Public, "public"), (NetworkKinds.Domain, "company") }
                .Where(k => kinds.HasFlag(k.Item1)).Select(k => AutoTranslate.Text(k.Item2)));

        private async Task ListAsync()
        {
            Again.IsEnabled = false;
            Line.Begin("Reading the firewall's rules...");
            try
            {
                (ProgramFirewall firewall, List<FirewallProgram> programs) = await Task.Run(() =>
                {
                    ProgramFirewall read = _read();
                    return (read, read.Programs(StartMenu(), IsThere, NameOf));
                });
                Show(firewall, programs);
                Line.End("");
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"Firewall window: the rules could not be read: {ex}");
                Line.End("Windows' firewall rules could not be read, so Roda cannot tell what the programs may do.");
            }
            Again.IsEnabled = true;
        }

        /// <summary>The Start menu's programs; a file with several shortcuts goes by the one that starts it plainly.</summary>
        private IEnumerable<(string, string)> StartMenu() =>
            _appGrabber.GetInstalledApps().Where(a => !a.IsStoreApp && !a.IsHelper && a.Target?.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) == true)
                .OrderBy(a => !string.IsNullOrEmpty(a.Arguments)).Select(a => (a.Name, Environment.ExpandEnvironmentVariables(a.Target)));

        // the firewall knows a program on a network drive by another name than its letter
        private static bool IsThere(string path) => new System.IO.DriveInfo(path).DriveType != System.IO.DriveType.Network && System.IO.File.Exists(path);

        private static string NameOf(string path)
        {
            string name = FileVersionInfo.GetVersionInfo(path).FileDescription;
            return string.IsNullOrWhiteSpace(name) ? System.IO.Path.GetFileName(path) : name.Trim();
        }

        private void Show(ProgramFirewall firewall, List<FirewallProgram> programs)
        {
            Say(firewall);
            var view = new ListCollectionView(programs.Select(p => new Row(p, firewall, Switch)).ToList());
            view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(Row.Section)));
            Items.ItemsSource = view;
        }

        private void Say(ProgramFirewall firewall)
        {
            var now = firewall.ProfilesNow.ToList();
            Meaning.Text = string.Join(" ", new[]
            {
                now.All(p => p.OutgoingOpen) ? "A program may go online unless a rule stops it." : "A program may go online only when a rule lets it.",
                now.Any(p => p.IncomingOpen) ? "Others can reach it unless a rule stops them." : "Others can reach it only when a rule lets them in.",
                "A rule that blocks wins over one that allows.",
            }.Select(AutoTranslate.Text).Append(string.Format(AutoTranslate.Text("The switches show what counts now, on {0} networks."), KindsText(firewall.Now))));

            var warnings = new List<string>();
            if (now.Any(p => !p.On)) warnings.Add(AutoTranslate.Text("Windows' firewall is off on the network the PC is on now, so it stops nothing there."));
            if (firewall.OtherFirewall != null) warnings.Add(string.Format(AutoTranslate.Text("{0} is a firewall too. Roda cannot see what it stops; the switches show Windows' own firewall only."), firewall.OtherFirewall));
            if (now.Any(p => !p.LocalRules)) warnings.Add(AutoTranslate.Text("A company policy decides here. Rules made on this PC do not count, Roda's neither."));
            if (now.Any(p => p.NothingIn)) warnings.Add(AutoTranslate.Text("The firewall is set to let nothing in from outside, whatever the rules say."));
            var general = firewall.ForEveryProgramInPart.Select(r => r.Name).Distinct().ToList();
            if (general.Count > 0) warnings.Add(string.Format(AutoTranslate.Text("Rules for every program at once, for some ports or addresses, are not in the switches: {0}."), string.Join(", ", general.Take(3)) + (general.Count > 3 ? ", ..." : "")));
            Warning.Text = string.Join("\n", warnings);
            Warning.Visibility = warnings.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private async void Switch(Row row, bool incoming, bool on)
        {
            IInputElement focused = Keyboard.FocusedElement;
            Items.IsEnabled = Again.IsEnabled = false;
            Line.Begin("Waiting for Windows to ask, and for your answer...");
            string said;
            try
            {
                (bool? made, ProgramFirewall firewall) = await Task.Run(() =>
                {
                    // read again first: the PC can be on another kind of network than when the window was opened
                    FirewallChange change = _read().Plan(row.Path, incoming, on);
                    return (change == null ? false : _apply(change), _read());
                });
                Say(firewall);
                foreach (Row r in ((ListCollectionView)Items.ItemsSource).SourceCollection) r.Firewall = firewall;
                said = made == null ? "You answered No, so nothing was changed."
                    : made == false ? "Windows did not make the change. The switch shows what counts."
                    : row.IsOn(incoming) != on ? "The change was made, but something else in the firewall still decides. The switch shows what counts."
                    : "";
            }
            catch (TimeoutException)
            {
                row.Firewall = row.Firewall;
                said = "Windows is not done with the change yet. Press Check again in a moment.";
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"Firewall window: the rules could not be read after a change: {ex}");
                row.Firewall = row.Firewall;
                said = "Windows' firewall rules could not be read after the change. Press Check again.";
            }
            Line.End(said);
            Items.IsEnabled = Again.IsEnabled = true;
            focused?.Focus();
        }

        private void WindowsOwn_Click(object sender, RoutedEventArgs e)
        {
            try { Process.Start(new ProcessStartInfo("wf.msc") { UseShellExecute = true })?.Dispose(); }
            catch (Win32Exception ex) { ShellLogger.Warning($"Firewall window: Windows' own window did not open: {ex.Message}"); }
        }

        private async void Again_Click(object sender, RoutedEventArgs e) => await ListAsync();

        private void Close_Click(object sender, RoutedEventArgs e) => Close();
    }
}
