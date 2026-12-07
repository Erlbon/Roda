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
    /// "Make and start" makes the Hyper-V machine, starts it and opens VMConnect.</summary>
    internal sealed class NewMachineWindow : Window
    {
        private static NewMachineWindow _open;

        private readonly TextBox _file = new TextBox { Width = 250, IsReadOnly = true };
        private readonly TextBox _name = new TextBox { Width = 290 };
        private readonly ComboBox _memory = new ComboBox { Width = 290 };
        private readonly ComboBox _cpu = new ComboBox { Width = 290 };
        private readonly ComboBox _switch = new ComboBox { Width = 290 };
        private readonly ComboBox _generation = new ComboBox { Width = 290 };
        private readonly ComboBox _disk = new ComboBox { Width = 290 };
        private readonly ComboBox _secureBoot = new ComboBox { Width = 290 };
        private readonly TextBlock _problem = new TextBlock { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 8, 0, 0), TextWrapping = TextWrapping.Wrap, MaxWidth = 420 };
        private static readonly int[] MemoryGb = { 1, 2, 4, 8, 16, 32 };
        private static readonly int[] DiskGb = { 32, 64, 128, 256, 512 };
        private static readonly string[] SecureBootValues = { "Windows", "Linux", "Off" };   // what NewMachine takes
        private readonly Button _make = new Button { Content = L("Make and start"), IsDefault = true, MinWidth = 110, Margin = new Thickness(0, 0, 8, 0) };
        private readonly List<FrameworkElement> _diskRow = new List<FrameworkElement>();
        private readonly List<FrameworkElement> _secureRow = new List<FrameworkElement>();

        public static void ShowFor()
        {
            if (_open != null) { _open.Activate(); return; }
            _open = new NewMachineWindow();
            _open.Closed += (s, e) => _open = null;
            _open.Show();
            _open.Browse();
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

            // the lists show translated words; the values are taken by position (MemoryGb, DiskGb, SecureBootValues)
            foreach (var gb in MemoryGb) _memory.Items.Add(L("{0} GB", gb));
            _memory.SelectedIndex = Array.IndexOf(MemoryGb, 4);
            for (int i = 1; i <= Math.Max(1, Environment.ProcessorCount); i++) _cpu.Items.Add(i.ToString());
            _cpu.SelectedItem = Math.Min(2, Environment.ProcessorCount).ToString();
            foreach (var sw in NewMachine.Switches()) _switch.Items.Add(sw);
            _switch.Items.Add(L("No network"));   // always the last item
            _switch.SelectedIndex = 0;
            _generation.Items.Add(L("Generation 2 (UEFI)"));
            _generation.Items.Add(L("Generation 1 (BIOS; old disks and systems)"));
            _generation.SelectedIndex = 0;
            _generation.SelectionChanged += (s, e) => ShowRows();
            foreach (var gb in DiskGb) _disk.Items.Add(L("{0} GB, grows as it fills", gb));
            _disk.SelectedIndex = Array.IndexOf(DiskGb, 128);
            foreach (var v in SecureBootValues) _secureBoot.Items.Add(L(v));
            _secureBoot.SelectedIndex = 0;

            var browse = new Button { Content = "...", Width = 32, Margin = new Thickness(8, 0, 0, 0) };
            browse.Click += (s, e) => Browse();
            var fileRow = new StackPanel { Orientation = Orientation.Horizontal };
            fileRow.Children.Add(_file);
            fileRow.Children.Add(browse);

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
            Row(0, L("Disk or disc"), fileRow);
            Row(1, L("Name"), _name);
            Row(2, L("Memory"), _memory);
            Row(3, L("Processors"), _cpu);
            Row(4, L("Network"), _switch);
            Row(5, L("Kind"), _generation);
            _diskRow.AddRange(Row(6, L("New disk"), _disk));
            _secureRow.AddRange(Row(7, L("Secure Boot"), _secureBoot));

            var panel = new StackPanel { Margin = new Thickness(14) };
            panel.Children.Add(grid);
            panel.Children.Add(new TextBlock
            {
                Text = L("Made in Hyper-V's own folders; change anything later in Hyper-V Manager."),
                Opacity = 0.75, Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap, MaxWidth = 420,
            });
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

        private void ShowRows()
        {
            bool iso = NewMachine.IsIso(_file.Text);
            foreach (var e in _diskRow) e.Visibility = iso ? Visibility.Visible : Visibility.Collapsed;
            foreach (var e in _secureRow) e.Visibility = _generation.SelectedIndex == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void Problem(string text)
        {
            _problem.Text = text;
            _problem.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
        }

        private void Browse()
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = L("A disk or disc for the new machine"),
                Filter = L("Disks and discs") + " (*.vhdx;*.vhd;*.iso)|*.vhdx;*.vhd;*.iso|" + L("Other programs' disks, converted with qemu-img") + " (*.vmdk;*.qcow2;*.vdi;*.img;*.raw)|*.vmdk;*.qcow2;*.vdi;*.img;*.raw",
            };
            if (dlg.ShowDialog(this) != true) return;
            string file = dlg.FileName;
            Problem(null);
            bool converted = false;
            if (NewMachine.ConvertibleExtensions.Contains(System.IO.Path.GetExtension(file).ToLowerInvariant()))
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
            _name.Text = NewMachine.SuggestName(file, MachinesMenu.Service.Current.VirtualMachines.Select(m => m.InternalName));
            _generation.SelectedIndex = converted || NewMachine.GenerationFor(file) == 1 ? 1 : 0;
            _secureBoot.SelectedIndex = Math.Max(0, Array.IndexOf(SecureBootValues, NewMachine.GuessSecureBoot(file)));
            ShowRows();
        }

        private void Make()
        {
            string file = _file.Text;
            string name = _name.Text.Trim();
            if (string.IsNullOrEmpty(file) || !System.IO.File.Exists(file)) { Problem(L("Pick a disk or disc first.")); return; }
            if (name.Length == 0) { Problem(L("Give the machine a name.")); return; }
            if (MachinesMenu.Service.Current.VirtualMachines.Any(m => string.Equals(m.InternalName, name, StringComparison.OrdinalIgnoreCase)))
            {
                Problem(L("A machine with this name exists already."));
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
            _make.IsEnabled = false;
            _make.Content = L("Making...");
            Problem(null);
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
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        Problem(ex.Message);
                        _make.IsEnabled = true;
                        _make.Content = L("Make and start");
                    }));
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
            _protocol.SelectedIndex = editing?.Kind == MachineKind.Ssh ? 1 : 0;
            _name.Text = editing?.Name ?? "";
            _address.Text = editing?.Address ?? "";
            _user.Text = editing?.User ?? "";

            var panel = new StackPanel { Margin = new Thickness(14), MaxWidth = 460 };
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            void Row(int r, string label, FrameworkElement content)
            {
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var l = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 4, 12, 4) };
                Grid.SetRow(l, r);
                grid.Children.Add(l);
                content.Margin = new Thickness(0, 4, 0, 4);
                Grid.SetRow(content, r);
                Grid.SetColumn(content, 1);
                grid.Children.Add(content);
            }
            Row(0, L("Name in Roda"), _name);
            Row(1, L("Address"), _address);
            Row(2, L("User name"), _user);
            Row(3, L("Connect with"), _protocol);
            panel.Children.Add(grid);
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
            string protocol = _protocol.SelectedIndex == 1 ? "ssh" : "rdp";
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
                }
                d.Computers.AddRange(ticked);
            });
            Close();
        }
    }
}
#endif
