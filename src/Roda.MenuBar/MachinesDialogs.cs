// Roda addition (7 Dec 2026, 1934B, 1951B, 1847C). Licensed under the Apache License 2.0, like the rest of this tree.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Roda.Machines;
using static Roda.Machines.MachinesText;

namespace Roda.MenuBar
{
    /// <summary>A one-line question in the theme's dialog look (folder names, Roda names).</summary>
    internal sealed class TextPrompt : Window
    {
        private readonly TextBox _box = new TextBox { MinWidth = 300, Margin = new Thickness(0, 6, 0, 10) };

        private TextPrompt(string title, string question, string text)
        {
            Title = title;
            SetResourceReference(StyleProperty, "RodaDialogWindow");
            SizeToContent = SizeToContent.WidthAndHeight;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Topmost = true;
            _box.Text = text ?? "";
            var ok = new Button { Content = L("OK"), IsDefault = true, MinWidth = 80, Margin = new Thickness(0, 0, 8, 0) };
            ok.Click += (s, e) => DialogResult = true;
            var cancel = new Button { Content = L("Cancel"), IsCancel = true, MinWidth = 80 };
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            buttons.Children.Add(ok);
            buttons.Children.Add(cancel);
            var panel = new StackPanel { Margin = new Thickness(14) };
            panel.Children.Add(new TextBlock { Text = question, TextWrapping = TextWrapping.Wrap, MaxWidth = 360 });
            panel.Children.Add(_box);
            panel.Children.Add(buttons);
            Content = panel;
            Loaded += (s, e) => { _box.Focus(); _box.SelectAll(); };
        }

        /// <summary>The text typed, or null when cancelled.</summary>
        public static string Ask(string title, string question, string text)
        {
            var dlg = new TextPrompt(title, question, text);
            return dlg.ShowDialog() == true ? dlg._box.Text : null;
        }
    }

    /// <summary>1948B, 2116A "New machine from a disk or disc...": one small window with sensible values to change;
    /// "Make and start" makes the machine, starts it and opens its screen. 2637A (10 Dec 2026): a "Run with" row picks
    /// Hyper-V or QEMU, shown only when both engines are there; the file picks first (.qcow2, .img, .vmdk, .vdi to
    /// QEMU; .vhdx, .vhd to Hyper-V; an .iso to Hyper-V where it is on, else QEMU).</summary>
    internal sealed class NewMachineWindow : Window
    {
        private static NewMachineWindow _open;

        private readonly TextBox _file = new TextBox { Width = 250, IsReadOnly = true };
        private readonly TextBox _name = new TextBox { Width = 290 };
        private readonly ComboBox _runWith = new ComboBox { Width = 290 };
        private readonly ComboBox _memory = new ComboBox { Width = 290 };
        private readonly ComboBox _cpu = new ComboBox { Width = 290 };
        private readonly ComboBox _switch = new ComboBox { Width = 290 };
        private readonly ComboBox _qemuNetwork = new ComboBox { Width = 290 };
        private readonly ComboBox _generation = new ComboBox { Width = 290 };
        private readonly ComboBox _firmware = new ComboBox { Width = 290 };
        private readonly ComboBox _guest = new ComboBox { Width = 290 };
        private readonly ComboBox _disk = new ComboBox { Width = 290 };
        private readonly ComboBox _secureBoot = new ComboBox { Width = 290 };
        private readonly TextBlock _note = new TextBlock { Opacity = 0.75, Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap, MaxWidth = 420 };
        private readonly TextBlock _problem = new TextBlock { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 8, 0, 0), TextWrapping = TextWrapping.Wrap, MaxWidth = 420 };
        private static readonly int[] MemoryGb = { 1, 2, 4, 8, 16, 32 };
        private static readonly int[] DiskGb = { 32, 64, 128, 256, 512 };
        private static readonly string[] SecureBootValues = { "Windows", "Linux", "Off" };   // what NewMachine takes
        private static readonly string[] GuestValues = { "linux", "windows", "other" };       // what QemuNewMachine takes
        private readonly Button _make = new Button { Content = L("Make and start"), IsDefault = true, MinWidth = 110, Margin = new Thickness(0, 0, 8, 0) };
        private readonly List<FrameworkElement> _runWithRow = new List<FrameworkElement>();
        private readonly List<FrameworkElement> _diskRow = new List<FrameworkElement>();
        private readonly List<FrameworkElement> _secureRow = new List<FrameworkElement>();
        private readonly List<FrameworkElement> _hyperVRows = new List<FrameworkElement>();
        private readonly List<FrameworkElement> _qemuRows = new List<FrameworkElement>();
        private readonly bool _hyperV;
        private readonly bool _qemu;

        private static bool _picking;

        // The file dialog comes first, alone; the form opens only once a file is picked, so Cancel opens nothing.
        public static void ShowFor()
        {
            if (_open != null) { _open.Activate(); return; }
            if (_picking) return;
            var window = new NewMachineWindow();
            _picking = true;
            string file;
            try { file = window.PickFile(); }
            finally { _picking = false; }
            if (file == null) return;
            _open = window;
            _open.Closed += (s, e) => _open = null;
            _open.Show();
            _open.UseFile(file);
        }

        private NewMachineWindow()
        {
            Title = L("New machine from a disk or disc");
            SetResourceReference(StyleProperty, "RodaDialogWindow");
            SizeToContent = SizeToContent.WidthAndHeight;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ShowInTaskbar = true;
            Topmost = true;

            var snap = MachinesMenu.Service.Current;
            _hyperV = snap.HyperV == HyperVAvailability.Ready;
            // QEMU counts as there when it is on the PC, or when it can be fetched (2630A: offered at the first make)
            _qemu = snap.Qemu != null || !_hyperV;

            // the lists show translated words; the values are taken by position (MemoryGb, DiskGb, SecureBootValues)
            _runWith.Items.Add("Hyper-V");
            _runWith.Items.Add("QEMU");
            _runWith.SelectedIndex = _hyperV ? 0 : 1;
            _runWith.SelectionChanged += (s, e) => EngineChanged();
            foreach (var gb in MemoryGb) _memory.Items.Add(L("{0} GB", gb));
            _memory.SelectedIndex = Array.IndexOf(MemoryGb, 4);
            for (int i = 1; i <= Math.Max(1, Environment.ProcessorCount); i++) _cpu.Items.Add(i.ToString());
            _cpu.SelectedItem = Math.Min(2, Environment.ProcessorCount).ToString();
            if (_hyperV) foreach (var sw in NewMachine.Switches()) _switch.Items.Add(sw);
            _switch.Items.Add(L("No network"));   // always the last item
            _switch.SelectedIndex = 0;
            _qemuNetwork.Items.Add(L("QEMU's built-in network (no driver, no administrator rights)"));
            _qemuNetwork.Items.Add(L("No network"));
            _qemuNetwork.SelectedIndex = 0;
            _generation.Items.Add(L("Generation 2 (UEFI)"));
            _generation.Items.Add(L("Generation 1 (BIOS; old disks and systems)"));
            _generation.SelectedIndex = 0;
            _generation.SelectionChanged += (s, e) => ShowRows();
            _firmware.Items.Add(L("Modern (UEFI)"));                       // 2634C
            _firmware.Items.Add(L("Older systems (BIOS)"));
            _firmware.SelectedIndex = 0;
            _guest.Items.Add(L("Linux or another system with virtio drivers"));
            _guest.Items.Add(L("Windows 10 or Server (devices Windows knows)"));   // 2639A: no TPM, so not Windows 11
            _guest.Items.Add(L("Other"));
            _guest.SelectedIndex = 0;
            foreach (var gb in DiskGb) _disk.Items.Add(L("{0} GB, grows as it fills", gb));
            _disk.SelectedIndex = Array.IndexOf(DiskGb, Qemu() ? 64 : 128);
            foreach (var v in SecureBootValues) _secureBoot.Items.Add(L(v));
            _secureBoot.SelectedIndex = 0;

            var browse = new Button { Content = "...", Width = 32, Margin = new Thickness(8, 0, 0, 0) };
            browse.Click += (s, e) => Browse();
            var fileRow = new StackPanel { Orientation = Orientation.Horizontal };
            fileRow.Children.Add(_file);
            fileRow.Children.Add(browse);

            var rows = new DialogRows();
            rows.Row(L("Disk or disc"), fileRow);
            _runWithRow.AddRange(rows.Row(L("Run with"), _runWith));
            rows.Row(L("Name"), _name);
            rows.Row(L("Memory"), _memory);
            rows.Row(L("Processors"), _cpu);
            _hyperVRows.AddRange(rows.Row(L("Network"), _switch));
            _qemuRows.AddRange(rows.Row(L("Network"), _qemuNetwork));
            _hyperVRows.AddRange(rows.Row(L("Kind"), _generation));
            _qemuRows.AddRange(rows.Row(L("Kind"), _firmware));
            _qemuRows.AddRange(rows.Row(L("System inside"), _guest));
            _diskRow.AddRange(rows.Row(L("New disk"), _disk));
            _secureRow.AddRange(rows.Row(L("Secure Boot"), _secureBoot));

            var panel = new StackPanel { Margin = new Thickness(14) };
            panel.Children.Add(rows.Grid);
            panel.Children.Add(_note);
            panel.Children.Add(_problem);
            _make.Click += (s, e) => Make();
            var cancel = new Button { Content = L("Cancel"), IsCancel = true, MinWidth = 80 };
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
            buttons.Children.Add(_make);
            buttons.Children.Add(cancel);
            panel.Children.Add(buttons);
            Content = panel;
            ShowRows();
        }

        private bool Qemu() => _runWith.SelectedIndex == 1;

        private void EngineChanged()
        {
            _disk.SelectedIndex = Array.IndexOf(DiskGb, Qemu() ? 64 : 128);
            Problem(null);
            ShowRows();
        }

        private void ShowRows()
        {
            bool qemu = Qemu();
            bool iso = NewMachine.IsIso(_file.Text);
            foreach (var e in _runWithRow) e.Visibility = _hyperV && _qemu ? Visibility.Visible : Visibility.Collapsed;
            foreach (var e in _hyperVRows) e.Visibility = qemu ? Visibility.Collapsed : Visibility.Visible;
            foreach (var e in _qemuRows) e.Visibility = qemu ? Visibility.Visible : Visibility.Collapsed;
            foreach (var e in _diskRow) e.Visibility = iso ? Visibility.Visible : Visibility.Collapsed;
            foreach (var e in _secureRow) e.Visibility = !qemu && _generation.SelectedIndex == 0 ? Visibility.Visible : Visibility.Collapsed;
            _note.Text = qemu
                ? (iso || string.IsNullOrEmpty(_file.Text) ? L("Made in its own folder in {0}; change anything later in the machine's Settings.", RodaDrive.Machines)
                    : L("Made in its own folder in {0}. The disk stays where it is and is only read; changes are kept in the machine's folder.", RodaDrive.Machines))
                : L("Made in Hyper-V's own folders; change anything later in Hyper-V Manager.");
        }

        private void Problem(string text)
        {
            _problem.Text = text;
            _problem.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
        }

        /// <summary>2628A (11 Dec 2026): "Get it..." after a line that names a missing part; opens the Spokes page at it.</summary>
        internal static void AddGetIt(TextBlock line, string partId)
        {
            if (Roda.MenuBar.Spokes.SpokeManager.ShowPage == null) return;
            var link = new System.Windows.Documents.Hyperlink(new System.Windows.Documents.Run(L("Get it...")));
            link.Click += (s, e) => Roda.MenuBar.Spokes.SpokeManager.ShowPage?.Invoke(partId);
            line.Inlines.Add(new System.Windows.Documents.Run(" "));
            line.Inlines.Add(link);
        }

        private void Browse()
        {
            string file = PickFile();
            if (file != null) UseFile(file);
        }

        private string PickFile()
        {
            string qemuKinds = "*.qcow2;*.img;*.vmdk;*.vdi;*.raw";
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = L("A disk or disc for the new machine"),
                Filter = _qemu
                    ? L("Disks and discs") + $" (*.iso;*.vhdx;*.vhd;{qemuKinds})|*.iso;*.vhdx;*.vhd;{qemuKinds}"
                    : L("Disks and discs") + " (*.vhdx;*.vhd;*.iso)|*.vhdx;*.vhd;*.iso|" + L("Other programs' disks, converted with qemu-img") + $" ({qemuKinds})|{qemuKinds}",
            };
            return (IsVisible ? dlg.ShowDialog(this) : dlg.ShowDialog()) == true ? dlg.FileName : null;
        }

        private void UseFile(string file)
        {
            Problem(null);
            // 2637A: the file picks the engine first
            _runWith.SelectedIndex = _hyperV && _qemu ? (QemuCommandLine.EngineFor(file, true, true) == "qemu" ? 1 : 0) : _hyperV ? 0 : 1;
            bool converted = false;
            if (!Qemu() && NewMachine.ConvertibleExtensions.Contains(System.IO.Path.GetExtension(file).ToLowerInvariant()))
            {
                // 1948B: other formats only through a converter already on the PC; Roda brings none
                string qemuImg = NewMachine.FindQemuImg();
                if (qemuImg == null)
                {
                    Problem(L("Hyper-V cannot use this kind of disk as it is, and no converter is on this PC (qemu-img, part of QEMU). Roda brings none."));
                    return;
                }
                if (MessageBox.Show(this, L("Hyper-V cannot use this disk as it is. Convert it with qemu-img to a new .vhdx file beside it? The original is not changed."),
                        Title, MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return;
                try
                {
                    Cursor = System.Windows.Input.Cursors.Wait;
                    file = NewMachine.ConvertToVhdx(qemuImg, file);
                    converted = true;   // disks from other programs mostly start with BIOS: generation 1 below
                }
                catch (Exception ex)
                {
                    Problem(ex.Message);
                    return;
                }
                finally
                {
                    Cursor = null;
                }
            }
            _file.Text = file;
            _file.ToolTip = file;
            var snap = MachinesMenu.Service.Current;
            _name.Text = NewMachine.SuggestName(file, snap.VirtualMachines.Concat(snap.QemuMachines).Select(m => m.InternalName));
            _generation.SelectedIndex = converted || NewMachine.GenerationFor(file) == 1 ? 1 : 0;
            _secureBoot.SelectedIndex = Math.Max(0, Array.IndexOf(SecureBootValues, NewMachine.GuessSecureBoot(file)));
            // a disk from another program mostly starts with BIOS; a disc starts the modern way
            _firmware.SelectedIndex = NewMachine.IsIso(file) ? 0 : 1;
            _guest.SelectedIndex = NewMachine.GuessSecureBoot(file) == "Windows" ? 1 : 0;
            ShowRows();
        }

        private void Make()
        {
            string file = _file.Text;
            string name = _name.Text.Trim();
            if (string.IsNullOrEmpty(file) || !System.IO.File.Exists(file)) { Problem(L("Pick a disk or disc first.")); return; }
            if (name.Length == 0) { Problem(L("Give the machine a name.")); return; }
            var snap = MachinesMenu.Service.Current;
            if (snap.VirtualMachines.Concat(snap.QemuMachines).Any(m => string.Equals(m.InternalName, name, StringComparison.OrdinalIgnoreCase)))
            {
                Problem(L("A machine with this name exists already."));
                return;
            }
            if (Qemu()) MakeQemu(file, name);
            else MakeHyperV(file, name);
        }

        private void Busy(bool busy)
        {
            _make.IsEnabled = !busy;
            _make.Content = busy ? L("Making...") : L("Make and start");
            if (busy) Problem(null);
        }

        private void MakeHyperV(string file, string name)
        {
            if (NewMachine.ConvertibleExtensions.Contains(System.IO.Path.GetExtension(file).ToLowerInvariant()))
            {
                Problem(L("Hyper-V cannot use this disk as it is: run it with QEMU, or pick it again to convert it."));
                return;
            }
            var request = new NewMachineRequest
            {
                Name = name,
                File = file,
                MemoryGb = MemoryGb[Math.Max(0, _memory.SelectedIndex)],
                Processors = int.Parse((string)_cpu.SelectedItem),
                Switch = _switch.SelectedIndex == _switch.Items.Count - 1 ? null : _switch.SelectedItem as string,
                Generation = _generation.SelectedIndex == 1 ? 1 : 2,
                NewDiskGb = DiskGb[Math.Max(0, _disk.SelectedIndex)],
                SecureBoot = SecureBootValues[Math.Max(0, _secureBoot.SelectedIndex)],
            };
            Busy(true);
            System.Threading.Tasks.Task.Run(() =>
            {
                try
                {
                    string id = NewMachine.Create(request);
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        Close();
                        MachinesMenu.Service.Connect(new Machine { Id = "hyperv:" + id, Kind = MachineKind.HyperV, InternalName = name, State = MachineState.Off, Engine = "Hyper-V" });
                    }));
                }
                catch (Exception ex)
                {
                    Dispatcher.BeginInvoke(new Action(() => { Problem(ex.Message); Busy(false); }));
                }
            });
        }

        private void MakeQemu(string file, string name)
        {
            var install = MachinesMenu.Service.Current.Qemu ?? QemuFinder.Find(MachinesMenu.Service.Store.Data.QemuPath);
            if (install == null)
            {
                // 2630A: the first QEMU machine offers Roda's QEMU (fetched only on a yes, after the size is shown)
                Problem(L("There is no QEMU on this PC yet. Get Roda's QEMU, or pick one on this PC, in QEMU settings; then make the machine."));
                AddGetIt(_problem, "qemu");   // 2628A: "Get it..." opens the Spokes page at QEMU
                QemuSettingsWindow.ShowFor();
                return;
            }
            var request = new QemuNewMachine
            {
                Name = name,
                File = file,
                Modern = _firmware.SelectedIndex == 0,
                Guest = GuestValues[Math.Max(0, _guest.SelectedIndex)],
                MemoryGb = MemoryGb[Math.Max(0, _memory.SelectedIndex)],
                Processors = int.Parse((string)_cpu.SelectedItem),
                NewDiskGb = DiskGb[Math.Max(0, _disk.SelectedIndex)],
                Network = _qemuNetwork.SelectedIndex == 0,
            };
            Busy(true);
            System.Threading.Tasks.Task.Run(() =>
            {
                try
                {
                    string folder = Roda.Machines.Qemu.Create(request, install);
                    var service = MachinesMenu.Service;
                    service.RefreshNow(true);
                    var made = service.Current.QemuMachines.FirstOrDefault(m => string.Equals(m.QemuFolder, folder, StringComparison.OrdinalIgnoreCase));
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        Close();
                        if (made != null) service.Connect(made);
                    }));
                }
                catch (Exception ex)
                {
                    Dispatcher.BeginInvoke(new Action(() => { Problem(ex.Message); Busy(false); }));
                }
            });
        }
    }

    /// <summary>1934B "Add a remote computer...": a computer typed in, and, to tick, the ones Windows already knows
    /// (Remote Desktop Connection's list, .rdp files in Documents, hosts in .ssh\config). Names, addresses and user
    /// names only: the password is asked by Windows' own program and kept in Credential Manager.</summary>
    internal sealed class AddRemoteComputerWindow : Window
    {
        private static AddRemoteComputerWindow _open;

        private readonly MachinesStore _store;
        private readonly RemoteComputer _editing;
        private readonly TextBox _name = new TextBox { Width = 260 };
        private readonly TextBox _address = new TextBox { Width = 260 };
        private readonly TextBox _user = new TextBox { Width = 260 };
        private readonly ComboBox _protocol = new ComboBox { Width = 260 };
        private readonly ComboBox _screens = new ComboBox { Width = 260 };
        private readonly ScreenDrawingPicker _screenDrawing;
        private readonly List<FrameworkElement> _screensRow = new List<FrameworkElement>();
        private readonly ComboBox _gateway = new ComboBox { Width = 178 };
        private readonly List<string> _gatewayIds = new List<string>();
        private readonly StackPanel _devicesPanel = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
        private readonly CheckBox _devClipboard = new CheckBox { Content = L("Clipboard"), Margin = new Thickness(0, 2, 12, 2) };
        private readonly CheckBox _devAudio = new CheckBox { Content = L("Sound from remote computer"), Margin = new Thickness(0, 2, 12, 2) };
        private readonly CheckBox _devMic = new CheckBox { Content = L("Microphone"), Margin = new Thickness(0, 2, 12, 2) };
        private readonly CheckBox _devPrinters = new CheckBox { Content = L("Printers"), Margin = new Thickness(0, 2, 12, 2) };
        private readonly CheckBox _devSmartCards = new CheckBox { Content = L("Smart cards"), Margin = new Thickness(0, 2, 12, 2) };
        private readonly CheckBox _devUsb = new CheckBox { Content = L("USB devices"), Margin = new Thickness(0, 2, 12, 2) };
        private readonly List<(CheckBox box, RemoteComputer pc)> _found = new List<(CheckBox, RemoteComputer)>();
        private readonly TextBlock _problem = new TextBlock { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap };

        public static void ShowFor(MachinesStore store, RemoteComputer editing = null)
        {
            if (_open != null) { _open.Activate(); return; }
            _open = new AddRemoteComputerWindow(store, editing);
            _open.Closed += (s, e) => _open = null;
            _open.Show();
        }

        private AddRemoteComputerWindow(MachinesStore store, RemoteComputer editing)
        {
            _store = store;
            _editing = editing;
            Title = editing == null ? L("Add a remote computer") : L("Edit remote computer");
            SetResourceReference(StyleProperty, "RodaDialogWindow");
            SizeToContent = SizeToContent.WidthAndHeight;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ShowInTaskbar = true;
            Topmost = true;

            _protocol.Items.Add(L("Remote Desktop (opens Remote Desktop Connection)"));
            _protocol.Items.Add(L("SSH (opens Windows Terminal)"));
            _protocol.Items.Add(L("VNC (opens Spoke-Quadrum)"));
            _protocol.Items.Add(L("Quadrum (LAN / Tailscale, opens Spoke-Quadrum)"));
            _protocol.SelectedIndex = editing?.Kind == MachineKind.Ssh ? 1
                : editing?.Kind == MachineKind.Vnc ? 2
                : editing?.Kind == MachineKind.Quadrum ? 3 : 0;
            _protocol.SelectionChanged += (s, e) => { ReloadGateways(SelectedGatewayId()); UpdateProtocolVisibility(); };
            _name.Text = editing?.Name ?? "";
            _address.Text = editing?.Address ?? "";
            _user.Text = editing?.User ?? "";

            // 2563A: Screens picker (this screen, all screens, or picked on a drawing)
            _screens.Items.Add(L("This screen"));
            _screens.Items.Add(L("All screens"));
            _screens.Items.Add(L("Pick screens..."));
            string screenMode = (editing?.Screens?.Mode ?? "this").Trim().ToLowerInvariant();
            _screens.SelectedIndex = screenMode == "all" ? 1 : screenMode == "selected" ? 2 : 0;
            _screens.SelectionChanged += (s, e) => UpdateProtocolVisibility();
            _screenDrawing = new ScreenDrawingPicker(editing?.Screens?.MonitorIndices);

            var dev = editing?.Devices ?? new RemoteDeviceOptions();
            _devClipboard.IsChecked = dev.Clipboard;
            _devAudio.IsChecked = dev.AudioPlayback;
            _devMic.IsChecked = dev.Microphone;
            _devPrinters.IsChecked = dev.Printers;
            _devSmartCards.IsChecked = dev.SmartCards;
            _devUsb.IsChecked = dev.Usb;

            var panel = new StackPanel { Margin = new Thickness(14), MaxWidth = 460 };
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            List<FrameworkElement> Row(int r, string label, FrameworkElement content)
            {
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var l = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 4, 12, 4) };
                Grid.SetRow(l, r);
                grid.Children.Add(l);
                content.Margin = new Thickness(0, 4, 0, 4);
                Grid.SetRow(content, r);
                Grid.SetColumn(content, 1);
                grid.Children.Add(content);
                return new List<FrameworkElement> { l, content };
            }
            Row(0, L("Name in Roda"), _name);
            Row(1, L("Address"), _address);
            Row(2, L("User name"), _user);
            Row(3, L("Connect with"), _protocol);

            // 2567A: Saved gateway picker + "Gateways..." manager button
            var gwRow = new StackPanel { Orientation = Orientation.Horizontal };
            gwRow.Children.Add(_gateway);
            var manageGw = new Button { Content = L("Gateways..."), Margin = new Thickness(6, 0, 0, 0), Padding = new Thickness(6, 2, 6, 2) };
            manageGw.Click += (s, e) =>
            {
                string keepId = SelectedGatewayId();
                var dlg = new GatewaysWindow(_store) { Owner = this };
                dlg.ShowDialog();
                ReloadGateways(keepId);
            };
            gwRow.Children.Add(manageGw);
            Row(4, L("Gateway"), gwRow);
            _screensRow.AddRange(Row(5, L("Screens"), _screens));
            panel.Children.Add(grid);
            panel.Children.Add(_screenDrawing);

            ReloadGateways(editing?.GatewayId);

            // 2562A: Per-computer device sharing choices for RDP (clipboard & sound on; sensitive devices off)
            _devicesPanel.Children.Add(new TextBlock { Text = L("Share with this computer"), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) });
            var devWrap = new WrapPanel();
            devWrap.Children.Add(_devClipboard);
            devWrap.Children.Add(_devAudio);
            devWrap.Children.Add(_devMic);
            devWrap.Children.Add(_devPrinters);
            devWrap.Children.Add(_devSmartCards);
            devWrap.Children.Add(_devUsb);
            _devicesPanel.Children.Add(devWrap);
            panel.Children.Add(_devicesPanel);
            UpdateProtocolVisibility();

            panel.Children.Add(new TextBlock
            {
                Text = L("No password here: Windows asks for it when you connect, and keeps it in Credential Manager if you tick \"Remember me\"."),
                TextWrapping = TextWrapping.Wrap, Opacity = 0.75, Margin = new Thickness(0, 6, 0, 0),
            });

            if (editing == null)
            {
                var already = new HashSet<string>(store.Data.Computers.Select(c => c.Protocol + "|" + c.Address), StringComparer.OrdinalIgnoreCase);
                var found = RemoteImport.FindAll().Where(f => !already.Contains(f.Computer.Protocol + "|" + f.Computer.Address)).ToList();
                if (found.Count > 0)
                {
                    panel.Children.Add(new TextBlock { Text = L("Found on this PC: tick the ones to add"), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 14, 0, 4) });
                    var list = new StackPanel();
                    foreach (var f in found)
                    {
                        var pc = f.Computer;
                        string where = string.IsNullOrWhiteSpace(pc.User) ? pc.Address : L("{0} at {1}", pc.User, pc.Address);
                        string kind = pc.Kind == MachineKind.Ssh ? "SSH" : L("Remote Desktop");
                        var box = new CheckBox { Content = L("{0}  ({1}: {2}; from {3})", pc.Name, kind, where, L(f.Source)), Margin = new Thickness(0, 2, 0, 2) };
                        _found.Add((box, pc));
                        list.Children.Add(box);
                    }
                    panel.Children.Add(new ScrollViewer { Content = list, MaxHeight = 240, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
                }
            }

            panel.Children.Add(_problem);
            var ok = new Button { Content = editing == null ? L("Add") : L("Save"), IsDefault = true, MinWidth = 80, Margin = new Thickness(0, 0, 8, 0) };
            ok.Click += (s, e) => Save();
            var cancel = new Button { Content = L("Cancel"), IsCancel = true, MinWidth = 80 };
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
            buttons.Children.Add(ok);
            buttons.Children.Add(cancel);
            panel.Children.Add(buttons);
            Content = panel;
            Loaded += (s, e) => _address.Focus();
        }

        private string SelectedGatewayId() =>
            _gateway.SelectedIndex > 0 && _gateway.SelectedIndex - 1 < _gatewayIds.Count
                ? _gatewayIds[_gateway.SelectedIndex - 1]
                : null;

        private void ReloadGateways(string selectId)
        {
            bool isRdp = _protocol.SelectedIndex == 0;
            _gateway.Items.Clear();
            _gatewayIds.Clear();
            _gateway.Items.Add(L("None"));
            int pick = 0;
            foreach (var gw in _store.Data.Gateways)
            {
                if (!isRdp && gw.IsRdGateway) continue; // RD Gateways apply to RDP; SSH jump hosts work for all
                _gatewayIds.Add(gw.Id);
                string kindText = gw.IsSshJump ? L("SSH jump host") : L("RD Gateway");
                _gateway.Items.Add($"{gw.DisplayName} ({kindText})");
                if (string.Equals(gw.Id, selectId, StringComparison.OrdinalIgnoreCase))
                    pick = _gatewayIds.Count;
            }
            _gateway.SelectedIndex = pick;
        }

        private void UpdateProtocolVisibility()
        {
            bool isRdp = _protocol.SelectedIndex == 0;
            bool isQuadrum = _protocol.SelectedIndex == 3;
            bool showScreens = isRdp || isQuadrum;
            _devicesPanel.Visibility = isRdp ? Visibility.Visible : Visibility.Collapsed;
            foreach (var el in _screensRow) el.Visibility = showScreens ? Visibility.Visible : Visibility.Collapsed;
            _screenDrawing.Visibility = showScreens && _screens.SelectedIndex == 2 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void Save()
        {
            var ticked = _found.Where(f => f.box.IsChecked == true).Select(f => f.pc).ToList();
            bool typed = !string.IsNullOrWhiteSpace(_address.Text);
            if (!typed && ticked.Count == 0)
            {
                _problem.Text = L("Type an address, or tick a computer found on this PC.");
                _problem.Visibility = Visibility.Visible;
                return;
            }
            string protocol = _protocol.SelectedIndex == 1 ? "ssh"
                : _protocol.SelectedIndex == 2 ? "vnc"
                : _protocol.SelectedIndex == 3 ? "quadrum"
                : "rdp";
            string gatewayId = SelectedGatewayId();
            _store.Update(d =>
            {
                if (typed)
                {
                    var pc = _editing != null ? d.Computers.FirstOrDefault(c => c.Id == _editing.Id) : null;
                    if (pc == null)
                    {
                        pc = new RemoteComputer();
                        d.Computers.Add(pc);
                    }
                    string address = _address.Text.Trim();
                    string user = string.IsNullOrWhiteSpace(_user.Text) ? null : _user.Text.Trim();
                    // a changed address, user or kind no longer matches the alias or .rdp file it came from
                    if (pc.Protocol != protocol || pc.Address != address || pc.User != user) { pc.SshAlias = null; pc.RdpFile = null; }
                    pc.Address = address;
                    pc.Name = string.IsNullOrWhiteSpace(_name.Text) ? address : _name.Text.Trim();
                    pc.User = user;
                    pc.Protocol = protocol;
                    pc.GatewayId = gatewayId;
                    if (protocol == "rdp")
                    {
                        pc.Devices = new RemoteDeviceOptions
                        {
                            Clipboard = _devClipboard.IsChecked == true,
                            AudioPlayback = _devAudio.IsChecked == true,
                            Microphone = _devMic.IsChecked == true,
                            Printers = _devPrinters.IsChecked == true,
                            SmartCards = _devSmartCards.IsChecked == true,
                            Usb = _devUsb.IsChecked == true,
                            Drives = pc.Devices?.Drives ?? new List<string>(),
                        };
                    }
                    if (protocol == "rdp" || protocol == "quadrum")
                    {
                        pc.Screens = new RemoteScreenOptions
                        {
                            Mode = _screens.SelectedIndex == 1 ? "all" : _screens.SelectedIndex == 2 ? "selected" : "this",
                            MonitorIndices = _screens.SelectedIndex == 2 ? _screenDrawing.SelectedIndices : new List<int>(),
                        };
                    }
                }
                d.Computers.AddRange(ticked);
            });
            Close();
        }
    }
}
#endif
