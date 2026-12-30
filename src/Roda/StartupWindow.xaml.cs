// Roda addition (new file, 16 Dec 2026, cards 3220A and 3221A). Licensed under the Apache License 2.0. Desktop build only.
// The Startup list: what starts by itself on this PC, read by Spoke-Vigil. It opens on what to look at, worst first,
// with filter buttons by kind; "Looks fine" is hidden until the box is ticked and the count says how many are hidden.
// "Keep" (3224B) is tied to the entry and its file. Turn off (3222B) and the administrator button (3226A) are built.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Roda.ActionCentre;
using Roda.Common;
using Roda.Common.Loading;
using Roda.Common.Localization;

namespace Roda
{
    public partial class StartupWindow : Window
    {
        private static StartupWindow _open;

        private readonly StartupKeepStore _keep = StartupKeepStore.Default();
        private readonly ListView _list = new ListView();
        private readonly CheckBox _showFine = new CheckBox { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
        private readonly TextBlock _status = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
        private readonly WaitLine _wait = new WaitLine { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 8, 0, 0) };
        private readonly WrapPanel _actions = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        private readonly Button _keepButton;
        private readonly Button _turnOffButton;
        private readonly Button _undoButton;
        private readonly Button _adminButton;
        private readonly StartupTurnOffLog _log = StartupTurnOffLog.Default();
        private readonly List<Button> _filters = new List<Button>();

        private StartupListResult _result = new StartupListResult();
        private StartupKind? _kind;
        private bool _showTurnedOff;
        private string _message = "";

        public static void ShowOne()
        {
            if (_open != null)
            {
                _open.Activate();
                return;
            }
            _open = new StartupWindow();
            _open.Closed += (s, e) => _open = null;
            _open.Show();
            _open.Activate();
        }

        private StartupWindow()
        {
            InitializeComponent();
            ButtonLook.Use(this);
            this.KeepInWorkArea();
            Title = Text("Startup programs");
            _keepButton = Btn("Keep", KeepSelected);
            _keepButton.IsEnabled = false;
            _turnOffButton = Btn("Turn off", TurnOffSelected);
            _undoButton = Btn("Undo", UndoSelected);
            _turnOffButton.IsEnabled = false;
            _undoButton.IsEnabled = false;
            _adminButton = Btn("Read the rest as administrator", ReadAsAdministrator);
            _adminButton.Visibility = Visibility.Collapsed;
            Build();
            Reload();
        }

        private static string Text(string english) => AutoTranslate.Text(english);

        private Button Btn(string english, Action click)
        {
            var b = new Button { Content = Text(english), Style = (Style)FindResource("RodaButtonStyle"), Margin = new Thickness(0, 0, 6, 0), Padding = new Thickness(10, 3, 10, 3) };
            b.Click += (s, e) => click();
            return b;
        }

        private void Build()
        {
            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            var close = Btn("Close", Close);
            DockPanel.SetDock(close, Dock.Right);
            head.Children.Add(close);
            var title = new TextBlock { Text = Text("Startup programs"), FontWeight = FontWeights.Bold, FontSize = RodaFonts.MediumTitleSize, VerticalAlignment = VerticalAlignment.Center };
            title.SetResourceReference(TextBlock.ForegroundProperty, "DialogWindowForeground");
            head.Children.Add(title);
            DockPanel.SetDock(head, Dock.Top);
            root.Children.Add(head);

            var bar = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            AddFilter(bar, "All", null);
            AddFilter(bar, "Programs", StartupKind.Programs);
            AddFilter(bar, "Services and drivers", StartupKind.ServicesAndDrivers);
            AddFilter(bar, "Scheduled tasks", StartupKind.ScheduledTasks);
            AddFilter(bar, "Browsers", StartupKind.Browsers);
            AddFilter(bar, "Add-ons", StartupKind.AddOns);
            AddFilter(bar, "Proxy and hosts", StartupKind.ProxyAndHosts);
            AddTurnedOffFilter(bar);
            bar.Children.Add(_showFine);
            _showFine.Checked += (s, e) => Fill();
            _showFine.Unchecked += (s, e) => Fill();
            DockPanel.SetDock(bar, Dock.Top);
            root.Children.Add(bar);

            _actions.Children.Add(_turnOffButton);
            _actions.Children.Add(_undoButton);
            _actions.Children.Add(_keepButton);
            _actions.Children.Add(Btn("Check again", Reload));
            _actions.Children.Add(_adminButton);
            DockPanel.SetDock(_actions, Dock.Bottom);
            root.Children.Add(_actions);

            _status.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarAmber");
            DockPanel.SetDock(_status, Dock.Bottom);
            root.Children.Add(_status);
            _wait.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty, "DialogWindowForeground");
            DockPanel.SetDock(_wait, Dock.Bottom);
            root.Children.Add(_wait);

            var grid = new GridView();
            AddColumn(grid, "Mark", 100, nameof(Row.MarkText));
            AddColumn(grid, "Name", 220, nameof(Row.Name));
            AddColumn(grid, "Where", 260, nameof(Row.Where));
            AddColumn(grid, "Why", 460, nameof(Row.Reason));
            _list.View = grid;
            _list.SelectionChanged += (s, e) => UpdateButtons();
            root.Children.Add(_list);

            SelectFilter(0);
        }

        private void AddColumn(GridView grid, string english, double width, string path) =>
            grid.Columns.Add(new GridViewColumn { Header = Text(english), Width = width, DisplayMemberBinding = new System.Windows.Data.Binding(path) });

        private void AddFilter(Panel bar, string english, StartupKind? kind)
        {
            int index = _filters.Count;
            var b = Btn(english, () => { _kind = kind; _showTurnedOff = false; SelectFilter(index); Fill(); });
            _filters.Add(b);
            bar.Children.Add(b);
        }

        private void AddTurnedOffFilter(Panel bar)
        {
            int index = _filters.Count;
            var b = Btn("Turned off", () => { _showTurnedOff = true; SelectFilter(index); Fill(); });
            _filters.Add(b);
            bar.Children.Add(b);
        }

        private void UpdateButtons()
        {
            var r = _list.SelectedItem as Row;
            _keepButton.IsEnabled = r != null && r.Turned == null && r.Item.Mark != "Known";
            _turnOffButton.IsEnabled = r != null && r.Turned == null && StartupTurnOff.CanTurnOff(r.Item);
            _undoButton.IsEnabled = r?.Turned != null;
            _adminButton.Visibility = _result.Notes.Any(n => n.Contains("administrator")) ? Visibility.Visible : Visibility.Collapsed;
        }

        /// <summary>3226A: administrator rights for this read only.</summary>
        private async void ReadAsAdministrator()
        {
            StartupAdminResult result = await AsAdministrator("read", null);
            if (result.Error != null) _message = Text(result.Error);
            else { _result = result.List; _message = ""; }
            Fill();
        }

        /// <summary>One job as administrator, with the wait shown: the first time in a release, the protected copy of Roda is downloaded for it.</summary>
        private async Task<StartupAdminResult> AsAdministrator(string action, string id)
        {
            BeginWait("Waiting for Windows to ask for permission...");
            try
            {
                // the UAC prompt waits for the user: never on the UI thread
                return await Task.Run(() => StartupAdminLauncher.Run(action, id, () => Dispatcher.BeginInvoke(new Action(() =>
                    _wait.Step(Text("Roda first downloads a protected copy of itself to Program Files. Windows asks once for that, and once more for the job itself..."))))));
            }
            catch (Exception ex) { return new StartupAdminResult { Error = ex.Message }; }
            finally { EndWait(); }
        }

        /// <summary>The wheel and the clock, with the buttons off: one job at a time.</summary>
        private void BeginWait(string english)
        {
            _status.Text = "";
            _actions.IsEnabled = false;
            _wait.Visibility = Visibility.Visible;
            _wait.Begin(Text(english));
        }

        private void EndWait()
        {
            _wait.End("");
            _wait.Visibility = Visibility.Collapsed;
            _actions.IsEnabled = true;
        }

        /// <summary>Asks first, then does one turn off or undo as administrator. Only the action and the entry's id go to the elevated copy.</summary>
        private async void AskAndRunAsAdministrator(string action, string id, string title)
        {
            if (!await Ask(Text("This needs administrator rights. Do it as administrator now?"), Text(action == "turnoff" ? "Turn off" : "Undo"), RodaMessageImage.Default)) { _message = ""; Reload(); return; }
            StartupAdminResult result = await AsAdministrator(action, id);
            _message = result.Error != null ? Text(result.Error) : Text(action == "turnoff" ? "Turned off:" : "Put back:") + " " + title + ".";
            Reload();
        }

        private void SelectFilter(int index)
        {
            for (int i = 0; i < _filters.Count; i++)
            {
                bool on = i == index;
                _filters[i].FontWeight = on ? FontWeights.Bold : FontWeights.Normal;
                _filters[i].SetResourceReference(BackgroundProperty, on ? "RodaBarActive" : "DialogButtonNormalBackground");
                System.Windows.Automation.AutomationProperties.SetItemStatus(_filters[i], on ? Text("Selected") : "");
            }
        }

        private void Reload()
        {
            BeginWait("Reading what starts by itself...");
            _keepButton.IsEnabled = false;
            Task.Run(() => StartupList.Read(_keep)).ContinueWith(t => Dispatcher.BeginInvoke(new Action(() =>
            {
                EndWait();
                if (t.IsFaulted)
                {
                    _status.Text = Text("The list could not be read: ") + t.Exception.GetBaseException().Message;
                    return;
                }
                _result = t.Result;
                Fill();
            })));
        }

        private void Fill()
        {
            if (_showTurnedOff)
            {
                var protectedLog = StartupTurnOffLog.Protected();
                var asAdministrator = protectedLog.Items.Where(StartupTurnOff.IsMine).Select(t => new Row(t, inProtectedList: true));
                _list.ItemsSource = _log.Items.Select(t => new Row(t, inProtectedList: false)).Concat(asAdministrator).ToList();
                _status.Text = string.Join(" ", new[] { _message, Text(_log.Damaged), Text(protectedLog.Damaged) }.Where(m => !string.IsNullOrEmpty(m)));
                UpdateButtons();
                return;
            }
            var inKind = _result.Items.Where(i => _kind == null || i.Kind == _kind).ToList();
            int fine = inKind.Count(i => i.LooksFine);
            _showFine.Content = Text("Show \"Looks fine\" too") + " (" + fine + ")";
            _list.ItemsSource = inKind.Where(i => _showFine.IsChecked == true || !i.LooksFine).Select(i => new Row(i)).ToList();
            _status.Text = (_message + " " + string.Join(" ", _result.Notes)).Trim();
            UpdateButtons();
        }

        private void KeepSelected()
        {
            if (!(_list.SelectedItem is Row r)) return;
            _keep.Keep(r.Item.Id, r.Item.Where);
            Reload();
        }

        private Task<bool> Ask(string message, string title, RodaMessageImage image) =>
            RodaMessage.AskAsync(this, message, title, image, Text("Yes"));

        private async void TurnOffSelected()
        {
            if (!(_list.SelectedItem is Row r)) return;
            if (StartupTurnOff.IsRiskyDriver(r.Item) &&
                !await Ask(Text("This is a driver that starts when Windows starts. Turning it off can stop Windows from starting. Turn it off anyway?"),
                    Text("Turn off"), RodaMessageImage.Warning))
                return;
            string error = StartupTurnOff.TurnOff(r.Item, _log, StartupQuarantine.QuarantineFolder);
            if (error == StartupTurnOff.NeedsAdmin)
            {
                string instead = StartupTurnOff.NotAsAdministrator(r.Item, StartupTurnOff.EveryonesStartup);
                if (instead == null) AskAndRunAsAdministrator("turnoff", r.Item.Id, r.Item.Name);
                else RodaMessage.Show(Text(instead) + Environment.NewLine + Environment.NewLine + r.Item.OffWhere, Text("Turn off"), RodaMessageImage.Information);
                return;
            }
            _message = error != null ? Text(error) : Text("Turned off:") + " " + r.Item.Name + ". " + Text("You can undo it under \"Turned off\".");
            Reload();
        }

        private void UndoSelected()
        {
            if (!(_list.SelectedItem is Row r) || r.Turned == null) return;
            if (r.InProtectedList)
            {
                AskAndRunAsAdministrator("undo", r.Turned.Key, r.Turned.Title);
                return;
            }
            string error = StartupTurnOff.Undo(r.Turned, _log);
            if (error == StartupTurnOff.NeedsAdmin)
            {
                RodaMessage.Show(StartupTurnOff.ByHand(r.Turned), Text("Undo"), RodaMessageImage.Information);
                return;
            }
            _message = error != null ? Text(error) : Text("Put back:") + " " + r.Turned.Title + ".";
            Reload();
        }

        private sealed class Row
        {
            public Row(StartupListItem item) { Item = item; }
            public Row(TurnedOff turned, bool inProtectedList)
            {
                Turned = turned;
                InProtectedList = inProtectedList;
                Item = new StartupListItem { Id = turned.Id, Mark = "Known", Name = turned.Title, Where = turned.Where,
                    Reason = AutoTranslate.Text("Turned off on") + " " + turned.When.ToString("d MMM yyyy HH:mm") };
            }
            public StartupListItem Item { get; }
            public TurnedOff Turned { get; }
            public bool InProtectedList { get; }
            public string MarkText => Turned != null ? AutoTranslate.Text("Turned off") : AutoTranslate.Text(Item.Mark == "Suspicious" ? "Suspicious" : Item.Mark == "LookAtThis" ? "Look at this" : Item.Mark == "Known" ? "Kept" : "Looks fine");
            public string Name => Item.Name;
            public string Where => Item.Where;
            public string Reason => Item.Reason;
            public override string ToString() => $"{Name}, {MarkText}";   // what a screen reader calls its row
        }

        private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                Close();
            }
        }

        private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed && e.OriginalSource is System.Windows.Controls.Border)
            {
                try { DragMove(); } catch (InvalidOperationException) { }
            }
        }
    }
}
