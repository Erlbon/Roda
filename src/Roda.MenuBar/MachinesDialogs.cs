// Roda addition (7 Dec 2026, 1934B, 1951B, 1847C). Licensed under the Apache License 2.0, like the rest of this tree.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Microsoft.Win32;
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

    /// <summary>2911A-2915A, 2918A-2920A: one small window. Name and Install from (Browse), a line of links to the makers'
    /// download pages, the question about where the file lives, the engine in one line, and Create; the rest sits
    /// behind "More options" with values worked out. Create makes the machine, starts it and opens its screen. 2637A: the
    /// file picks the engine (.qcow2, .img, .vmdk, .vdi to QEMU; .vhdx, .vhd to Hyper-V; an .iso to Hyper-V where it is on,
    /// else QEMU); a "Run with" row in More options changes it when both engines are there.</summary>
    internal sealed class NewMachineWindow : Window
    {
        private static NewMachineWindow _open;

        private readonly TextBox _file = new TextBox { Width = 290, IsReadOnly = true };
        private readonly TextBox _name = new TextBox { Width = 370 };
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
        private readonly TextBlock _engineLine = new TextBlock { Margin = new Thickness(0, 10, 0, 0), TextWrapping = TextWrapping.Wrap, MaxWidth = 440 };
        private readonly TextBlock _qemuMissing = new TextBlock { Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap, MaxWidth = 440, Visibility = Visibility.Collapsed };
        private readonly TextBlock _windows11 = new TextBlock { Margin = new Thickness(0, 8, 0, 0), TextWrapping = TextWrapping.Wrap, MaxWidth = 440, Visibility = Visibility.Collapsed };
        private readonly TextBlock _problem = new TextBlock { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 8, 0, 0), TextWrapping = TextWrapping.Wrap, MaxWidth = 440 };
        private readonly StackPanel _placeAsk = new StackPanel { Margin = new Thickness(0, 10, 0, 0), Visibility = Visibility.Collapsed };
        private readonly RadioButton _asIs = new RadioButton { Content = L("Run it as it is"), GroupName = "place", IsChecked = true, Margin = new Thickness(0, 0, 0, 2) };
        private readonly RadioButton _copy = new RadioButton { GroupName = "place" };
        private readonly TextBlock _placeNote = new TextBlock { Margin = new Thickness(0, 10, 0, 0), TextWrapping = TextWrapping.Wrap, MaxWidth = 440, Visibility = Visibility.Collapsed };
        private static readonly int[] MemoryGb = { 1, 2, 4, 8, 16, 32 };
        private static readonly int[] DiskGb = { 32, 64, 128, 256, 512 };
        private static readonly string[] SecureBootValues = { "Windows", "Linux", "Off" };   // what NewMachine takes
        private static readonly string[] GuestValues = { "linux", "windows", "other" };       // what QemuNewMachine takes
        private readonly Button _make = new Button { IsDefault = true, MinWidth = 110, Margin = new Thickness(0, 0, 8, 0), IsEnabled = false };
        private readonly List<FrameworkElement> _runWithRow = new List<FrameworkElement>();
        private readonly List<FrameworkElement> _diskRow = new List<FrameworkElement>();
        private readonly List<FrameworkElement> _secureRow = new List<FrameworkElement>();
        private readonly List<FrameworkElement> _hyperVRows = new List<FrameworkElement>();
        private readonly List<FrameworkElement> _qemuRows = new List<FrameworkElement>();
        private readonly bool _hyperV;
        private readonly bool _qemu;
        private ImageStorage _storage = ImageStorage.Internal;
        private string _suggested = "";
        private bool _busy;

        // 2912A: the window opens at once; Browse is beside an empty "Install from" and Create waits for a file
        public static void ShowFor()
        {
            if (_open != null) { _open.Activate(); return; }
            _open = new NewMachineWindow();
            _open.Closed += (s, e) => _open = null;
            _open.Show();
        }

        private NewMachineWindow()
        {
            Title = L("New machine");
            SetResourceReference(StyleProperty, "RodaDialogWindow");
            SizeToContent = SizeToContent.WidthAndHeight;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ShowInTaskbar = true;
            Topmost = true;

            var snap = MachinesMenu.Service.Current;
            _hyperV = snap.HyperV == HyperVAvailability.Ready;
            // QEMU counts as there when it is on the PC, or when it can be fetched (2915A: "Get it and create")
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

            var browse = new Button { Content = L("Browse..."), MinWidth = 70, Margin = new Thickness(8, 0, 0, 0) };
            browse.Click += (s, e) => Browse();
            var fileRow = new StackPanel { Orientation = Orientation.Horizontal };
            fileRow.Children.Add(_file);
            fileRow.Children.Add(browse);

            var top = new DialogRows();
            top.Row(L("Name"), _name);
            top.Row(L("Install from"), fileRow);

            var panel = new StackPanel { Margin = new Thickness(14) };
            panel.Children.Add(top.Grid);
            AddLinks(panel);
            _copy.Checked += (s, e) => ShowRows();
            _asIs.Checked += (s, e) => ShowRows();
            _placeAsk.Children.Add(_copy);
            _placeAsk.Children.Add(_asIs);
            panel.Children.Add(_placeAsk);
            panel.Children.Add(_placeNote);
            panel.Children.Add(_windows11);
            panel.Children.Add(_engineLine);
            panel.Children.Add(_qemuMissing);

            var rows = new DialogRows();
            _runWithRow.AddRange(rows.Row(L("Run with"), _runWith));
            rows.Row(L("Memory"), _memory);
            rows.Row(L("Processors"), _cpu);
            _hyperVRows.AddRange(rows.Row(L("Network"), _switch));
            _qemuRows.AddRange(rows.Row(L("Network"), _qemuNetwork));
            _hyperVRows.AddRange(rows.Row(L("Kind"), _generation));
            _qemuRows.AddRange(rows.Row(L("Kind"), _firmware));
            _qemuRows.AddRange(rows.Row(L("System inside"), _guest));
            _diskRow.AddRange(rows.Row(L("New disk"), _disk));
            _secureRow.AddRange(rows.Row(L("Secure Boot"), _secureBoot));
            var more = new StackPanel();
            more.Children.Add(rows.Grid);
            more.Children.Add(_note);
            panel.Children.Add(new Expander { Header = L("More options"), Content = more, Margin = new Thickness(0, 12, 0, 0) });

            panel.Children.Add(_problem);
            _make.Click += (s, e) => Make();
            var cancel = new Button { Content = L("Cancel"), IsCancel = true, MinWidth = 80 };
            cancel.Click += (s, e) => Close();
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
            buttons.Children.Add(_make);
            buttons.Children.Add(cancel);
            panel.Children.Add(buttons);
            Content = panel;
            ShowRows();
        }

        // 2913A: links to the makers' download pages; Roda downloads nothing. The list is a file beside Roda.
        private void AddLinks(StackPanel panel)
        {
            var links = DiskImage.LoadLinks(AppContext.BaseDirectory);
            if (links.Count == 0) return;
            var line = new TextBlock { Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap, MaxWidth = 440 };
            line.Inlines.Add(new System.Windows.Documents.Run(L("Get a disc to install from:")));
            foreach (var link in links)
            {
                var url = link.Url;
                var hyperlink = new System.Windows.Documents.Hyperlink(new System.Windows.Documents.Run(link.Name));
                hyperlink.Click += (s, e) => MachineActions.OpenUrl(url);
                line.Inlines.Add(new System.Windows.Documents.Run("  "));
                line.Inlines.Add(hyperlink);
            }
            panel.Children.Add(line);
        }

        private bool Qemu() => _runWith.SelectedIndex == 1;

        private void EngineChanged()
        {
            _disk.SelectedIndex = Array.IndexOf(DiskGb, Qemu() ? 64 : 128);
            Problem(null);
            ShowRows();
        }

        private static bool QemuIsMissing() =>
            MachinesMenu.Service.Current.Qemu == null && QemuFinder.Find(MachinesMenu.Service.Store.Data.QemuPath) == null;

        private void ShowRows()
        {
            bool qemu = Qemu();
            bool iso = NewMachine.IsIso(_file.Text);
            bool hasFile = _file.Text.Length > 0;
            foreach (var e in _runWithRow) e.Visibility = _hyperV && _qemu ? Visibility.Visible : Visibility.Collapsed;
            foreach (var e in _hyperVRows) e.Visibility = qemu ? Visibility.Collapsed : Visibility.Visible;
            foreach (var e in _qemuRows) e.Visibility = qemu ? Visibility.Visible : Visibility.Collapsed;
            foreach (var e in _diskRow) e.Visibility = iso ? Visibility.Visible : Visibility.Collapsed;
            foreach (var e in _secureRow) e.Visibility = !qemu && _generation.SelectedIndex == 0 ? Visibility.Visible : Visibility.Collapsed;

            // 2914A: the engine in one line; 2915A: QEMU missing is said at once and Create offers to fetch it
            _engineLine.Text = L("Runs with {0}", qemu ? "QEMU" : "Hyper-V");
            bool missing = qemu && QemuIsMissing();
            _qemuMissing.Visibility = missing ? Visibility.Visible : Visibility.Collapsed;
            if (missing) _qemuMissing.Text = L("QEMU is not on this PC yet. Create asks once, then fetches Roda's QEMU and makes the machine.");
            if (!_busy) _make.Content = missing ? L("Get it and create") : L("Create");
            _make.IsEnabled = hasFile && !_busy;

            _note.Text = qemu
                ? (iso || !hasFile || PlaceCopies() ? L("Made in its own folder in {0}; change anything later in the machine's Settings.", RodaDrive.Machines)
                    : L("Made in its own folder in {0}. It runs the disk where it lies, so changes go into that file; change anything later in the machine's Settings.", RodaDrive.Machines))
                : L("Made in Hyper-V's own folders; change anything later in Hyper-V Manager.");
        }

        /// <summary>The file is copied first: it lies on a network or USB disk (2920A), or the copy was picked (2919A).</summary>
        private bool PlaceCopies() => _file.Text.Length > 0 && (_storage != ImageStorage.Internal || !NewMachine.IsIso(_file.Text) && _copy.IsChecked == true);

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
            return dlg.ShowDialog(this) == true ? dlg.FileName : null;
        }

        private void UseFile(string file)
        {
            Problem(null);
            // 2637A, 2914A: the file picks the engine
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
            string suggestion = NewMachine.SuggestName(file, snap.VirtualMachines.Concat(snap.QemuMachines).Select(m => m.InternalName));
            if (_name.Text.Length == 0 || _name.Text == _suggested) _name.Text = suggestion;
            _suggested = suggestion;
            _generation.SelectedIndex = converted || NewMachine.GenerationFor(file) == 1 ? 1 : 0;
            _secureBoot.SelectedIndex = Math.Max(0, Array.IndexOf(SecureBootValues, NewMachine.GuessSecureBoot(file)));
            // a disk from another program mostly starts with BIOS; a disc starts the modern way
            _firmware.SelectedIndex = NewMachine.IsIso(file) ? 0 : 1;
            _guest.SelectedIndex = NewMachine.GuessSecureBoot(file) == "Windows" ? 1 : 0;
            ShowPlace(file);
            _windows11.Text = L("Windows 11's installer asks for a TPM, which a machine made here does not have, so it may stop. You can go on.");
            _windows11.Visibility = DiskImage.LooksLikeWindows11(file) ? Visibility.Visible : Visibility.Collapsed;
            ShowRows();
        }

        // 2919A, 2920A: on a network or USB disk Roda says it copies the file first; on an internal disk it asks
        private void ShowPlace(string file)
        {
            _storage = DiskImage.StorageOf(file);
            string size = DiskImage.SizeText(new System.IO.FileInfo(file).Length);
            bool iso = NewMachine.IsIso(file);
            _placeAsk.Visibility = _storage == ImageStorage.Internal && !iso ? Visibility.Visible : Visibility.Collapsed;
            _copy.Content = L("Copy it into Roda's folders ({0})", size);
            _placeNote.Visibility = _storage != ImageStorage.Internal ? Visibility.Visible : Visibility.Collapsed;
            _placeNote.Text = L("This file is on a network or USB disk, which is badly suited to running a machine from. Roda copies it into its own folder first ({0}).", size);
        }

        private async void Make()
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
            bool copy = PlaceCopies();
            if (!Qemu()) { MakeHyperV(file, name, copy); return; }
            if (QemuIsMissing() && !await GetQemu()) return;
            MakeQemu(file, name, copy);
        }

        private void Busy(bool busy)
        {
            _busy = busy;
            ShowRows();
            if (busy) { _make.Content = L("Making..."); Problem(null); }
        }

        /// <summary>2915A: one yes fetches Roda's QEMU through the Spokes page's download, then the machine is made.
        /// False when it was not fetched (the reason is shown, with "Get it...").</summary>
        private async System.Threading.Tasks.Task<bool> GetQemu()
        {
            var manager = Roda.MenuBar.Spokes.SpokeManager.Instance;
            var part = manager.Find("qemu");
            Busy(true);
            try
            {
                _make.Content = L("Asking GitHub...");
                var lookup = part == null ? null : manager.LookupOf(part);
                if (part != null && (lookup == null || lookup.Error != null)) lookup = await manager.LookUpAsync(part);
                var state = part == null ? null : manager.StateOf(part);
                if (part == null || state == null || !state.CanAdd && !state.CanUpdate || lookup?.File == null || lookup.Release == null)
                {
                    Problem(lookup?.Error != null ? L("Roda's QEMU cannot be fetched now: {0}", L(lookup.Error)) : L("Roda's QEMU cannot be fetched now."));
                    AddGetIt(_problem, "qemu");
                    return false;
                }
                string question = L("Download {0} {1} ({2}) from github.com/{3} and put it in {4}?",
                    part.ShownName, lookup.Release.Version?.ToString() ?? lookup.Release.Tag, Roda.Common.Updates.UpdateRules.SizeText(lookup.File.Size), lookup.Release.Repository, manager.FolderOf(part));
                if (MessageBox.Show(this, question, L("Add a part"), MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return false;
                string error = await manager.InstallAsync(part, new Progress<double>(p => _make.Content = L("Downloading {0}... {1} %", part.ShownName, Math.Round(p * 100))));
                if (error != null)
                {
                    Problem(L("Roda's QEMU was not put in place: {0}", L(error)));
                    AddGetIt(_problem, "qemu");
                    return false;
                }
                MachinesMenu.Service.RefreshNow(true);
                return true;
            }
            finally
            {
                Busy(false);
            }
        }

        private void MakeHyperV(string file, string name, bool copy)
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
                CopyIn = copy,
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
                    Dispatcher.BeginInvoke(new Action(() => { Busy(false); Problem(ex.Message); }));
                }
            });
        }

        private void MakeQemu(string file, string name, bool copy)
        {
            var install = MachinesMenu.Service.Current.Qemu ?? QemuFinder.Find(MachinesMenu.Service.Store.Data.QemuPath);
            if (!RodaFolderQuestion.EnsureChosen(this)) return;   // 2773: the machine's folder goes in the Roda folder
            var request = new QemuNewMachine
            {
                Name = name,
                File = file,
                CopyIn = copy,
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
                    Dispatcher.BeginInvoke(new Action(() => { Busy(false); Problem(ex.Message); }));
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
        private readonly string _newProtocol;
        private readonly TextBox _name = new TextBox { Width = 260 };
        private readonly TextBox _address = new TextBox { Width = 260 };
        private readonly TextBox _user = new TextBox { Width = 260 };
        private readonly ComboBox _protocol = new ComboBox { Width = 260 };
        private readonly ComboBox _screens = new ComboBox { Width = 260 };
        private readonly ScreenDrawingPicker _screenDrawing;
        private readonly List<FrameworkElement> _screensRow = new List<FrameworkElement>();
        private readonly ComboBox _gateway = new ComboBox { Width = 178 };
        private readonly List<string> _gatewayIds = new List<string>();
        private readonly TextBox _mac = new TextBox { Width = 260 };
        private readonly CheckBox _wakeFirst = new CheckBox { Content = L("Wake first when connecting"), Margin = new Thickness(0, 4, 0, 0) };
        private readonly ComboBox _wakeRelay = new ComboBox { Width = 260 };
        private readonly List<string> _wakeRelayIds = new List<string>();
        private readonly List<FrameworkElement> _wakeRelayRow = new List<FrameworkElement>();
        private List<FrameworkElement> _userRow;
        private List<FrameworkElement> _gatewayRow;
        private readonly TextBlock _passwordNote = new TextBlock { TextWrapping = TextWrapping.Wrap, Opacity = 0.75, Margin = new Thickness(0, 6, 0, 0) };
        private readonly StackPanel _devicesPanel = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
        private readonly CheckBox _devClipboard = new CheckBox { Content = L("Clipboard"), Margin = new Thickness(0, 2, 12, 2) };
        private readonly CheckBox _devAudio = new CheckBox { Content = L("Sound from remote computer"), Margin = new Thickness(0, 2, 12, 2) };
        private readonly CheckBox _devMic = new CheckBox { Content = L("Microphone"), Margin = new Thickness(0, 2, 12, 2) };
        private readonly CheckBox _devPrinters = new CheckBox { Content = L("Printers"), Margin = new Thickness(0, 2, 12, 2) };
        private readonly CheckBox _devSmartCards = new CheckBox { Content = L("Smart cards"), Margin = new Thickness(0, 2, 12, 2) };
        private readonly CheckBox _devUsb = new CheckBox { Content = L("USB devices"), Margin = new Thickness(0, 2, 12, 2) };
        private readonly WrapPanel _devDrivesWrap = new WrapPanel { Margin = new Thickness(0, 2, 0, 0) };
        private readonly List<(CheckBox box, string drive)> _devDrives = new List<(CheckBox, string)>();
        private readonly StackPanel _foundSection = new StackPanel { Visibility = Visibility.Collapsed };
        private readonly StackPanel _foundList = new StackPanel();
        private readonly HashSet<string> _foundKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly List<(CheckBox box, RemoteComputer pc)> _found = new List<(CheckBox, RemoteComputer)>();
        private readonly TextBlock _scanStatus = new TextBlock { Visibility = Visibility.Collapsed, Opacity = 0.78, Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap };
        private readonly Button _lookBtn = new Button { Content = L("Look on this network"), Padding = new Thickness(8, 3, 8, 3), Margin = new Thickness(0, 0, 8, 0) };
        private readonly TextBlock _problem = new TextBlock { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap };
        private CancellationTokenSource _scanCts;
        private string _pendingGatewayHost;

        /// <summary><paramref name="protocol"/> ("rdp" or "ssh") is what a new computer starts as: the Add menu has a line for each.</summary>
        public static void ShowFor(MachinesStore store, RemoteComputer editing = null, string protocol = null)
        {
            if (_open != null)
            {
                if (_open._editing == editing && (editing != null || _open._newProtocol == protocol)) { _open.Activate(); return; }
                _open.Close();
            }
            _open = new AddRemoteComputerWindow(store, editing, protocol);
            _open.Closed += (s, e) => _open = null;
            _open.Show();
        }

        private AddRemoteComputerWindow(MachinesStore store, RemoteComputer editing, string protocol)
        {
            _store = store;
            _editing = editing;
            _newProtocol = protocol;
            Title = editing == null ? L("Add a remote computer") : L("Edit remote computer");
            SetResourceReference(StyleProperty, "RodaDialogWindow");
            SizeToContent = SizeToContent.WidthAndHeight;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ShowInTaskbar = true;
            Topmost = true;
            AllowDrop = true;
            DragOver += OnRdpDragOver;
            Drop += OnRdpDrop;
            Closed += (s, e) => { try { _scanCts?.Cancel(); _scanCts?.Dispose(); } catch { } };

            _protocol.Items.Add(L("Remote Desktop (opens Remote Desktop Connection)"));
            _protocol.Items.Add(L("SSH (opens Windows Terminal)"));
            _protocol.Items.Add(L("VNC (opens Spoke-Quadrum)"));
            _protocol.Items.Add(L("Quadrum (LAN / Tailscale, opens Spoke-Quadrum)"));
            _protocol.Items.Add(L("TailRemote (Tailscale, opens in your browser)"));
            string initialProto = editing?.Protocol ?? protocol ?? "rdp";
            _protocol.SelectedIndex = string.Equals(initialProto, "ssh", StringComparison.OrdinalIgnoreCase) ? 1
                : string.Equals(initialProto, "vnc", StringComparison.OrdinalIgnoreCase) ? 2
                : string.Equals(initialProto, "quadrum", StringComparison.OrdinalIgnoreCase) ? 3
                : string.Equals(initialProto, "tailremote", StringComparison.OrdinalIgnoreCase) ? 4 : 0;
            _protocol.SelectionChanged += (s, e) => { ReloadGateways(SelectedGatewayId()); UpdateProtocolVisibility(); };
            _name.Text = editing?.Name ?? "";
            _address.Text = editing?.Address ?? "";
            _user.Text = editing?.User ?? "";
            _mac.Text = editing?.MacAddress ?? "";
            _mac.ToolTip = L("Learned automatically on your local network, or type it as 00:11:22:33:44:55");
            _wakeFirst.IsChecked = editing?.WakeBeforeConnect == true;

            AutomationProperties.SetName(_name, L("Name in Roda"));
            AutomationProperties.SetName(_address, L("Address"));
            AutomationProperties.SetName(_user, L("User name"));
            AutomationProperties.SetName(_protocol, L("Connect with"));
            AutomationProperties.SetName(_gateway, L("Gateway"));
            AutomationProperties.SetName(_screens, L("Screens"));
            AutomationProperties.SetName(_mac, L("MAC address"));
            AutomationProperties.SetName(_wakeRelay, L("Wake through"));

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
            BuildDriveCheckboxes(dev.Drives);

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
            _userRow = Row(2, L("User name"), _user);
            Row(3, L("Connect with"), _protocol);

            // 2567A: Saved gateway picker + "Gateways..." manager button
            var gwRow = new StackPanel { Orientation = Orientation.Horizontal };
            gwRow.Children.Add(_gateway);
            var manageGw = new Button { Content = L("Gateways..."), Margin = new Thickness(6, 0, 0, 0), Padding = new Thickness(6, 2, 6, 2) };
            manageGw.Click += (s, e) =>
            {
                string keepId = SelectedGatewayId();
                string keepRelay = SelectedWakeRelayId();
                var dlg = new GatewaysWindow(_store) { Owner = this };
                dlg.ShowDialog();
                ReloadGateways(keepId);
                ReloadWakeRelays(keepRelay);
            };
            gwRow.Children.Add(manageGw);
            _gatewayRow = Row(4, L("Gateway"), gwRow);
            _screensRow.AddRange(Row(5, L("Screens"), _screens));

            // 2569A: Wake-on-LAN MAC address, optional wake-before-connect, and optional SSH relay
            var wakePanel = new StackPanel();
            wakePanel.Children.Add(_mac);
            wakePanel.Children.Add(_wakeFirst);
            Row(6, L("MAC address"), wakePanel);
            _wakeRelayRow.AddRange(Row(7, L("Wake through"), _wakeRelay));

            panel.Children.Add(grid);
            panel.Children.Add(_screenDrawing);

            ReloadGateways(editing?.GatewayId);
            ReloadWakeRelays(editing?.WakeRelayGatewayId);

            // 2562A: Per-computer device sharing choices for RDP (clipboard & sound on; sensitive devices & drives off)
            _devicesPanel.Children.Add(new TextBlock { Text = L("Share with this computer"), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) });
            var devWrap = new WrapPanel();
            devWrap.Children.Add(_devClipboard);
            devWrap.Children.Add(_devAudio);
            devWrap.Children.Add(_devMic);
            devWrap.Children.Add(_devPrinters);
            devWrap.Children.Add(_devSmartCards);
            devWrap.Children.Add(_devUsb);
            _devicesPanel.Children.Add(devWrap);
            if (_devDrives.Count > 0)
            {
                _devicesPanel.Children.Add(new TextBlock { Text = L("Drives"), Opacity = 0.85, Margin = new Thickness(0, 6, 0, 2) });
                _devicesPanel.Children.Add(_devDrivesWrap);
            }
            panel.Children.Add(_devicesPanel);
            panel.Children.Add(_passwordNote);
            UpdateProtocolVisibility();

            // 2570A + 2571A: On-demand LAN discovery and .rdp file import
            var toolsRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
            if (editing == null)
            {
                _lookBtn.Click += (s, e) => LookOnNetwork();
                toolsRow.Children.Add(_lookBtn);
            }
            var importBtn = new Button { Content = L("Import .rdp file..."), Padding = new Thickness(8, 3, 8, 3) };
            importBtn.Click += (s, e) => PickRdpFile();
            toolsRow.Children.Add(importBtn);
            panel.Children.Add(toolsRow);
            panel.Children.Add(_scanStatus);

            if (editing == null)
            {
                foreach (var c in store.Data.Computers)
                    _foundKeys.Add(c.Protocol + "|" + c.Address);
                _foundSection.Children.Add(new TextBlock { Text = L("Found: tick the ones to add"), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 10, 0, 4) });
                _foundSection.Children.Add(new ScrollViewer { Content = _foundList, MaxHeight = 200, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
                // 16 Dec 2026: a found computer that is the same Tailscale computer as one already saved (a name and an
                // address for it) is not offered again
                var peers = Tailscale.Read();
                int sameAsSaved = 0;
                foreach (var f in RemoteImport.FindAll())
                {
                    var peer = peers?.FirstOrDefault(p => p.Matches(f.Computer.Address));
                    if (peer != null && store.Data.Computers.Any(c => c.Protocol == f.Computer.Protocol && peer.Matches(c.Address)))
                    {
                        sameAsSaved++;
                        continue;
                    }
                    AddFoundItem(f.Computer, L(f.Source));
                }
                if (sameAsSaved > 0)
                {
                    _scanStatus.Text = L("{0} found under another address are already added (same Tailscale computer).", sameAsSaved);
                    _scanStatus.Visibility = Visibility.Visible;
                }
                panel.Children.Add(_foundSection);
            }

            panel.Children.Add(_problem);
            var ok = new Button { Content = editing == null ? L("Add") : L("Save"), IsDefault = true, MinWidth = 80, Margin = new Thickness(0, 0, 8, 0) };
            ok.Click += (s, e) => Save();
            var cancel = new Button { Content = L("Cancel"), IsCancel = true, MinWidth = 80 };
            cancel.Click += (s, e) => Close();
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

        private string SelectedWakeRelayId() =>
            _wakeRelay.SelectedIndex > 0 && _wakeRelay.SelectedIndex - 1 < _wakeRelayIds.Count
                ? _wakeRelayIds[_wakeRelay.SelectedIndex - 1]
                : null;

        private void BuildDriveCheckboxes(IEnumerable<string> selectedDrives)
        {
            _devDrives.Clear();
            _devDrivesWrap.Children.Clear();
            var picked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (selectedDrives != null)
                foreach (var d in selectedDrives)
                {
                    string norm = NormalizeDriveKey(d);
                    if (norm != null) picked.Add(norm);
                }

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (var di in DriveInfo.GetDrives())
                {
                    string key = NormalizeDriveKey(di.Name);
                    if (key == null || !seen.Add(key)) continue;
                    string label = key;
                    try
                    {
                        if (!di.IsReady && !picked.Contains(key)) continue;
                        if (di.IsReady && !string.IsNullOrWhiteSpace(di.VolumeLabel))
                            label = $"{key} ({di.VolumeLabel})";
                    }
                    catch { if (!picked.Contains(key)) continue; }
                    AddDriveCheckbox(key, label, picked.Contains(key));
                }
            }
            catch { }

            foreach (var missing in picked.OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
                if (seen.Add(missing))
                    AddDriveCheckbox(missing, missing, true);
        }

        private void AddDriveCheckbox(string key, string label, bool isChecked)
        {
            var box = new CheckBox
            {
                Content = label,
                IsChecked = isChecked,
                Margin = new Thickness(0, 2, 12, 2),
            };
            AutomationProperties.SetName(box, L("Share drive {0}", label));
            _devDrives.Add((box, key));
            _devDrivesWrap.Children.Add(box);
        }

        private void ApplyDrives(IEnumerable<string> drives)
        {
            var picked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (drives != null)
                foreach (var d in drives)
                {
                    string norm = NormalizeDriveKey(d);
                    if (norm != null) picked.Add(norm);
                }
            var present = new HashSet<string>(_devDrives.Select(x => x.drive), StringComparer.OrdinalIgnoreCase);
            foreach (var (box, drive) in _devDrives)
                box.IsChecked = picked.Contains(drive);
            foreach (var extra in picked.OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
                if (!present.Contains(extra))
                    AddDriveCheckbox(extra, extra, true);
        }

        private static string NormalizeDriveKey(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            string s = raw.Trim().TrimEnd('\\');
            if (s.Length == 1 && char.IsLetter(s[0])) return char.ToUpperInvariant(s[0]) + ":";
            if (s.Length == 2 && char.IsLetter(s[0]) && s[1] == ':') return char.ToUpperInvariant(s[0]) + ":";
            return null;
        }

        private void ReloadWakeRelays(string selectId)
        {
            _wakeRelay.Items.Clear();
            _wakeRelayIds.Clear();
            _wakeRelay.Items.Add(L("Local network"));
            int pick = 0;
            foreach (var gw in _store.Data.Gateways)
            {
                if (!gw.IsSshJump) continue;
                _wakeRelayIds.Add(gw.Id);
                _wakeRelay.Items.Add(gw.DisplayName);
                if (string.Equals(gw.Id, selectId, StringComparison.OrdinalIgnoreCase))
                    pick = _wakeRelayIds.Count;
            }
            _wakeRelay.SelectedIndex = pick;
            var vis = _wakeRelayIds.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            foreach (var el in _wakeRelayRow) el.Visibility = vis;
        }

        private void AddFoundItem(RemoteComputer pc, string source)
        {
            string key = pc.Protocol + "|" + pc.Address;
            if (!_foundKeys.Add(key)) return;
            string where = string.IsNullOrWhiteSpace(pc.User) ? pc.Address : L("{0} at {1}", pc.User, pc.Address);
            string kind = pc.Kind == MachineKind.Ssh ? "SSH"
                : pc.Kind == MachineKind.Vnc ? "VNC"
                : pc.Kind == MachineKind.Quadrum ? "Quadrum"
                : L("Remote Desktop");
            var box = new CheckBox
            {
                Content = L("{0}  ({1}: {2}; from {3})", pc.Name, kind, where, source),
                Margin = new Thickness(0, 2, 0, 2),
            };
            _found.Add((box, pc));
            _foundList.Children.Add(box);
            _foundSection.Visibility = Visibility.Visible;
        }

        private void LookOnNetwork()
        {
            try { _scanCts?.Cancel(); _scanCts?.Dispose(); } catch { }
            _scanCts = new CancellationTokenSource();
            var ct = _scanCts.Token;
            _lookBtn.IsEnabled = false;
            _scanStatus.Text = L("Looking on this network...");
            _scanStatus.Visibility = Visibility.Visible;

            _ = Task.Run(async () =>
            {
                List<DiscoveredLanComputer> results;
                try
                {
                    results = await LanDiscovery.DiscoverAsync(ct: ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException) { return; }
                catch { results = new List<DiscoveredLanComputer>(); }

                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (!IsLoaded) return;
                    _lookBtn.IsEnabled = true;
                    int added = 0;
                    foreach (var item in results)
                    {
                        string proto = string.IsNullOrWhiteSpace(item.Protocol) ? "rdp" : item.Protocol.ToLowerInvariant();
                        string addr = item.Address;
                        int port = 0;
                        if (proto == "ssh" && item.Port > 0 && item.Port != 22) port = item.Port;
                        else if (proto == "rdp" && item.Port > 0 && item.Port != 3389) addr = $"{addr}:{item.Port}";
                        else if (proto == "vnc" && item.Port > 0 && item.Port != 5900) addr = $"{addr}:{item.Port}";
                        var pc = new RemoteComputer
                        {
                            Name = item.Name,
                            Address = addr,
                            Protocol = proto,
                            Port = port,
                        };
                        int before = _found.Count;
                        AddFoundItem(pc, item.Source);
                        if (_found.Count > before) added++;
                    }
                    _scanStatus.Text = added > 0
                        ? L("Found {0} computer(s) on this network.", added)
                        : L("No other computers announced themselves on this network.");
                    _scanStatus.Visibility = Visibility.Visible;
                }));
            });
        }

        private void PickRdpFile()
        {
            var dlg = new OpenFileDialog
            {
                Title = L("Import .rdp file"),
                Filter = L("Remote Desktop files (*.rdp)|*.rdp"),
            };
            if (dlg.ShowDialog(this) == true) LoadRdpFile(dlg.FileName);
        }

        private void OnRdpDragOver(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop)
                && e.Data.GetData(DataFormats.FileDrop) is string[] files
                && files.Any(f => f.EndsWith(".rdp", StringComparison.OrdinalIgnoreCase)))
            {
                e.Effects = DragDropEffects.Copy;
                e.Handled = true;
            }
        }

        private void OnRdpDrop(object sender, DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            if (!(e.Data.GetData(DataFormats.FileDrop) is string[] files)) return;
            string rdp = files.FirstOrDefault(f => f.EndsWith(".rdp", StringComparison.OrdinalIgnoreCase));
            if (rdp == null) return;
            e.Handled = true;
            LoadRdpFile(rdp);
        }

        private void LoadRdpFile(string path)
        {
            try
            {
                string text = File.ReadAllText(path);
                string fallbackName = Path.GetFileNameWithoutExtension(path);
                var pc = RemoteParse.RdpFileWithGateway(text, fallbackName, out string gwHost);
                if (pc == null)
                {
                    _problem.Text = L("Could not read a remote computer address from that .rdp file.");
                    _problem.Visibility = Visibility.Visible;
                    return;
                }
                _problem.Visibility = Visibility.Collapsed;
                _name.Text = pc.Name ?? "";
                _address.Text = pc.Address ?? "";
                _user.Text = pc.User ?? "";
                _protocol.SelectedIndex = 0;

                var dev = pc.Devices ?? new RemoteDeviceOptions();
                _devClipboard.IsChecked = dev.Clipboard;
                _devAudio.IsChecked = dev.AudioPlayback;
                _devMic.IsChecked = dev.Microphone;
                _devPrinters.IsChecked = dev.Printers;
                _devSmartCards.IsChecked = dev.SmartCards;
                _devUsb.IsChecked = dev.Usb;
                ApplyDrives(dev.Drives);

                string mode = (pc.Screens?.Mode ?? "this").Trim().ToLowerInvariant();
                _screens.SelectedIndex = mode == "all" ? 1 : mode == "selected" ? 2 : 0;
                if (mode == "selected") _screenDrawing.SetSelectedIndices(pc.Screens?.MonitorIndices);
                UpdateProtocolVisibility();

                _pendingGatewayHost = null;
                if (!string.IsNullOrWhiteSpace(gwHost))
                {
                    var match = _store.Data.Gateways.FirstOrDefault(g => g.IsRdGateway && string.Equals(g.Host, gwHost, StringComparison.OrdinalIgnoreCase));
                    if (match != null)
                    {
                        ReloadGateways(match.Id);
                    }
                    else
                    {
                        _pendingGatewayHost = gwHost;
                        _scanStatus.Text = L("RD Gateway from file: {0} (will be added when you save).", gwHost);
                        _scanStatus.Visibility = Visibility.Visible;
                    }
                }
                else
                {
                    _scanStatus.Text = L("Loaded settings from {0}. Password is never imported.", Path.GetFileName(path));
                    _scanStatus.Visibility = Visibility.Visible;
                }
            }
            catch (Exception ex)
            {
                _problem.Text = ex.Message;
                _problem.Visibility = Visibility.Visible;
            }
        }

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
            bool isTailRemote = _protocol.SelectedIndex == 4;
            bool showScreens = isRdp || isQuadrum;
            _devicesPanel.Visibility = isRdp ? Visibility.Visible : Visibility.Collapsed;
            // TailRemote's page signs in through the tailnet: no user name, and no gateway in front of its certificate
            foreach (var el in _userRow.Concat(_gatewayRow)) el.Visibility = isTailRemote ? Visibility.Collapsed : Visibility.Visible;
            _passwordNote.Text = isTailRemote
                ? L("TailRemote must run on that computer. Roda opens its page in your browser: https://<Tailscale name>:7443. Use the Tailscale name or address, with :port only when TailRemote uses another port.")
                : L("No password here: Windows asks for it when you connect, and keeps it in Credential Manager if you tick \"Remember me\".");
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
                : _protocol.SelectedIndex == 4 ? "tailremote"
                : "rdp";
            if (typed && protocol == "tailremote")
            {
                try { ClientPrograms.TailRemoteLink(new RemoteComputer { Protocol = protocol, Address = _address.Text }, null); }
                catch (ArgumentException)
                {
                    _problem.Text = L("Type the computer's Tailscale name or address, like laptop or laptop.tail1234.ts.net, with :port only when it is not 7443. A link with a token (TailRemote's LAN mode) is not kept: Roda keeps no secrets.");
                    _problem.Visibility = Visibility.Visible;
                    return;
                }
            }

            string formattedMac = null;
            if (typed && !string.IsNullOrWhiteSpace(_mac.Text))
            {
                if (!WakeOnLan.TryParseMac(_mac.Text, out byte[] macBytes))
                {
                    _problem.Text = L("That MAC address does not look right. Use six pairs of hex digits, like 00:11:22:33:44:55.");
                    _problem.Visibility = Visibility.Visible;
                    return;
                }
                formattedMac = WakeOnLan.FormatMac(macBytes);
            }

            string gatewayId = protocol == "tailremote" ? null : SelectedGatewayId();
            string wakeRelayId = SelectedWakeRelayId();
            _store.Update(d =>
            {
                if (typed)
                {
                    if (gatewayId == null && !string.IsNullOrWhiteSpace(_pendingGatewayHost) && protocol == "rdp")
                    {
                        var existingGw = d.Gateways.FirstOrDefault(g => g.IsRdGateway && string.Equals(g.Host, _pendingGatewayHost, StringComparison.OrdinalIgnoreCase));
                        if (existingGw == null)
                        {
                            existingGw = new RemoteGateway { Name = _pendingGatewayHost, Kind = "rdg", Host = _pendingGatewayHost };
                            d.Gateways.Add(existingGw);
                        }
                        gatewayId = existingGw.Id;
                    }
                    var pc = _editing != null ? d.Computers.FirstOrDefault(c => c.Id == _editing.Id) : null;
                    if (pc == null)
                    {
                        pc = new RemoteComputer();
                        d.Computers.Add(pc);
                    }
                    string address = _address.Text.Trim();
                    string user = string.IsNullOrWhiteSpace(_user.Text) || protocol == "tailremote" ? null : _user.Text.Trim();
                    // a changed address, user or kind no longer matches the alias or .rdp file it came from
                    if (pc.Protocol != protocol || pc.Address != address || pc.User != user) { pc.SshAlias = null; pc.RdpFile = null; }
                    if (pc.Protocol != protocol) pc.OpenWith = null;
                    pc.Address = address;
                    pc.Name = string.IsNullOrWhiteSpace(_name.Text) ? address : _name.Text.Trim();
                    pc.User = user;
                    pc.Protocol = protocol;
                    pc.GatewayId = gatewayId;
                    pc.MacAddress = formattedMac;
                    pc.WakeBeforeConnect = _wakeFirst.IsChecked == true;
                    pc.WakeRelayGatewayId = wakeRelayId;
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
                            Drives = _devDrives.Where(x => x.box.IsChecked == true).Select(x => x.drive).ToList(),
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

    /// <summary>2976A, 2977A, 2981A: adds or edits a database (SQL Server, PostgreSQL) or a file server (FTP, FTPS, SFTP,
    /// WebDAV, SMB). It holds what a program needs to find the entry and never a password.</summary>
    internal sealed class AddServerWindow : Window
    {
        private static AddServerWindow _open;

        private readonly MachinesStore _store;
        private readonly RemoteComputer _editing;
        private readonly string[] _protocols;
        private readonly TextBox _name = new TextBox { Width = 260 };
        private readonly ComboBox _kind = new ComboBox { Width = 260 };
        private readonly TextBox _server = new TextBox { Width = 260 };
        private readonly TextBox _port = new TextBox { Width = 80, HorizontalAlignment = HorizontalAlignment.Left };
        private readonly TextBox _path = new TextBox { Width = 260 };
        private readonly TextBox _user = new TextBox { Width = 260 };
        private readonly List<FrameworkElement> _portRow = new List<FrameworkElement>();
        private readonly TextBlock _note = new TextBlock { TextWrapping = TextWrapping.Wrap, Opacity = 0.75, Margin = new Thickness(0, 6, 0, 0) };
        private readonly TextBlock _problem = new TextBlock { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap };

        public static void ShowFor(MachinesStore store, bool database, RemoteComputer editing = null)
        {
            if (_open != null)
            {
                if (_open._editing == editing && _open._protocols == (database ? ServerProtocols.Databases : ServerProtocols.Files)) { _open.Activate(); return; }
                _open.Close();
            }
            _open = new AddServerWindow(store, database, editing);
            _open.Closed += (s, e) => _open = null;
            _open.Show();
        }

        private AddServerWindow(MachinesStore store, bool database, RemoteComputer editing)
        {
            _store = store;
            _editing = editing;
            _protocols = database ? ServerProtocols.Databases : ServerProtocols.Files;
            Title = database ? (editing == null ? L("Add a database") : L("Edit database")) : (editing == null ? L("Add a file server") : L("Edit file server"));
            SetResourceReference(StyleProperty, "RodaDialogWindow");
            SizeToContent = SizeToContent.WidthAndHeight;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ShowInTaskbar = true;
            Topmost = true;

            foreach (var protocol in _protocols) _kind.Items.Add(ServerProtocols.Mark(protocol));
            int at = editing == null ? 0 : Array.IndexOf(_protocols, editing.Protocol?.ToLowerInvariant());
            _kind.SelectedIndex = Math.Max(0, at);
            _kind.SelectionChanged += (s, e) => ShowKind();
            _name.Text = editing?.Name ?? "";
            _server.Text = editing?.Address ?? "";
            _port.Text = editing != null && editing.Port > 0 ? editing.Port.ToString() : "";
            _path.Text = editing?.Path ?? "";
            _user.Text = editing?.User ?? "";

            var panel = new StackPanel { Margin = new Thickness(14), MaxWidth = 460 };
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            int row = 0;
            List<FrameworkElement> Row(string label, FrameworkElement content)
            {
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var l = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 4, 12, 4) };
                Grid.SetRow(l, row);
                grid.Children.Add(l);
                content.Margin = new Thickness(0, 4, 0, 4);
                Grid.SetRow(content, row);
                Grid.SetColumn(content, 1);
                grid.Children.Add(content);
                row++;
                return new List<FrameworkElement> { l, content };
            }
            Row(L("Name in Roda"), _name);
            Row(L("Kind"), _kind);
            Row(L("Server"), _server);
            _portRow.AddRange(Row(L("Port (empty: the usual one)"), _port));
            Row(database ? L("Database") : L("Folder or share"), _path);
            Row(L("User name"), _user);
            panel.Children.Add(grid);
            panel.Children.Add(_note);
            panel.Children.Add(_problem);

            var ok = new Button { Content = editing == null ? L("Add") : L("Save"), IsDefault = true, MinWidth = 80, Margin = new Thickness(0, 0, 8, 0) };
            ok.Click += (s, e) => Save();
            var cancel = new Button { Content = L("Cancel"), IsCancel = true, MinWidth = 80 };
            cancel.Click += (s, e) => Close();
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
            buttons.Children.Add(ok);
            buttons.Children.Add(cancel);
            panel.Children.Add(buttons);
            Content = panel;
            ShowKind();
            Loaded += (s, e) => _server.Focus();
        }

        private string Protocol => _protocols[Math.Max(0, _kind.SelectedIndex)];

        private void ShowKind()
        {
            // a share is reached on Windows' own port: the port row does not apply
            foreach (var el in _portRow) el.Visibility = Protocol == "smb" ? Visibility.Collapsed : Visibility.Visible;
            _note.Text = Protocol == "sqlserver"
                ? L("No password here: the program asks for it. An empty user name means your Windows sign-in.")
                : L("No password here: the program asks for it when it opens.");
        }

        private void Save()
        {
            string server = _server.Text.Trim();
            int port = 0;
            string problem = server.Length == 0 ? L("Type the server's address.")
                : _port.Text.Trim().Length > 0 && Protocol != "smb" && (!int.TryParse(_port.Text.Trim(), out port) || port < 1 || port > 65535) ? L("The port is a number from 1 to 65535.")
                : null;
            if (problem != null)
            {
                _problem.Text = problem;
                _problem.Visibility = Visibility.Visible;
                return;
            }
            string protocol = Protocol;
            string path = string.IsNullOrWhiteSpace(_path.Text) ? null : _path.Text.Trim();
            string user = string.IsNullOrWhiteSpace(_user.Text) ? null : _user.Text.Trim();
            string name = string.IsNullOrWhiteSpace(_name.Text) ? (path == null ? server : server + " / " + path) : _name.Text.Trim();
            _store.Update(d =>
            {
                var pc = _editing != null ? d.Computers.FirstOrDefault(c => c.Id == _editing.Id) : null;
                if (pc == null)
                {
                    pc = new RemoteComputer();
                    d.Computers.Add(pc);
                }
                if (pc.Protocol != protocol) pc.OpenWith = null;
                pc.Protocol = protocol;
                pc.Name = name;
                pc.Address = server;
                pc.Port = protocol == "smb" ? 0 : port;
                pc.Path = path;
                pc.User = user;
            });
            Close();
        }
    }

    /// <summary>2935D: adds or edits a Citrix (ICA) entry: an .ica file or a Workspace address. Windows opens it with what is
    /// installed for it; Roda holds no password.</summary>
    internal sealed class AddIcaWindow : Window
    {
        private static AddIcaWindow _open;

        private readonly MachinesStore _store;
        private readonly RemoteComputer _editing;
        private readonly TextBox _name = new TextBox { Width = 260 };
        private readonly TextBox _address = new TextBox { Width = 260 };
        private readonly TextBlock _problem = new TextBlock { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap };

        public static void ShowFor(MachinesStore store, RemoteComputer editing = null)
        {
            if (_open != null)
            {
                if (_open._editing == editing) { _open.Activate(); return; }
                _open.Close();
            }
            _open = new AddIcaWindow(store, editing);
            _open.Closed += (s, e) => _open = null;
            _open.Show();
        }

        private AddIcaWindow(MachinesStore store, RemoteComputer editing)
        {
            _store = store;
            _editing = editing;
            Title = editing == null ? L("Add a Citrix entry") : L("Edit Citrix entry");
            SetResourceReference(StyleProperty, "RodaDialogWindow");
            SizeToContent = SizeToContent.WidthAndHeight;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ShowInTaskbar = true;
            Topmost = true;
            _name.Text = editing?.Name ?? "";
            _address.Text = editing?.Address ?? "";

            var panel = new StackPanel { Margin = new Thickness(14), MaxWidth = 460 };
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            int row = 0;
            void Row(string label, FrameworkElement content, FrameworkElement extra = null)
            {
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var l = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 4, 12, 4) };
                Grid.SetRow(l, row);
                grid.Children.Add(l);
                content.Margin = new Thickness(0, 4, 0, 4);
                Grid.SetRow(content, row);
                Grid.SetColumn(content, 1);
                grid.Children.Add(content);
                if (extra != null)
                {
                    extra.Margin = new Thickness(6, 4, 0, 4);
                    Grid.SetRow(extra, row);
                    Grid.SetColumn(extra, 2);
                    grid.Children.Add(extra);
                }
                row++;
            }
            var browse = new Button { Content = L("Browse..."), MinWidth = 70 };
            browse.Click += (s, e) =>
            {
                var dialog = new Microsoft.Win32.OpenFileDialog { Filter = L("Citrix files") + " (*.ica)|*.ica", CheckFileExists = true };
                if (dialog.ShowDialog(this) == true) _address.Text = dialog.FileName;
            };
            Row(L("Name in Roda"), _name);
            Row(L("File or address"), _address, browse);
            panel.Children.Add(grid);
            panel.Children.Add(new TextBlock { Text = L("An .ica file, or the address of your Citrix Workspace (https://...). Windows opens it with Citrix Workspace or your browser. No password here."), TextWrapping = TextWrapping.Wrap, Opacity = 0.75, Margin = new Thickness(0, 6, 0, 0) });
            panel.Children.Add(_problem);

            var ok = new Button { Content = editing == null ? L("Add") : L("Save"), IsDefault = true, MinWidth = 80, Margin = new Thickness(0, 0, 8, 0) };
            ok.Click += (s, e) => Save();
            var cancel = new Button { Content = L("Cancel"), IsCancel = true, MinWidth = 80 };
            cancel.Click += (s, e) => Close();
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
            buttons.Children.Add(ok);
            buttons.Children.Add(cancel);
            panel.Children.Add(buttons);
            Content = panel;
            Loaded += (s, e) => _address.Focus();
        }

        private void Save()
        {
            string address = _address.Text.Trim();
            try { ClientPrograms.IcaTarget(new RemoteComputer { Address = address }, _ => true); }
            catch (ArgumentException)
            {
                _problem.Text = L("Type an .ica file or an address that starts with https://.");
                _problem.Visibility = Visibility.Visible;
                return;
            }
            string fallback = address.EndsWith(".ica", StringComparison.OrdinalIgnoreCase) ? System.IO.Path.GetFileNameWithoutExtension(address) : address;
            string name = string.IsNullOrWhiteSpace(_name.Text) ? fallback : _name.Text.Trim();
            _store.Update(d =>
            {
                var pc = _editing != null ? d.Computers.FirstOrDefault(c => c.Id == _editing.Id) : null;
                if (pc == null)
                {
                    pc = new RemoteComputer();
                    d.Computers.Add(pc);
                }
                pc.Protocol = "ica";
                pc.Name = name;
                pc.Address = address;
            });
            Close();
        }
    }
}
#endif
