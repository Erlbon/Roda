// Roda addition (10 Dec 2026, 2630A, 2638C-2640A). Licensed under the Apache License 2.0, like the rest of this tree.
// The QEMU machine's Settings window, and QEMU settings (which QEMU Roda uses, "Get Roda's QEMU").
#if !RODAPE
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Roda.Common;
using Roda.Machines;
using static Roda.Machines.MachinesText;

namespace Roda.MenuBar
{
    /// <summary>Two-column rows of a small dialog, as the other Machines windows lay them out.</summary>
    internal sealed class DialogRows
    {
        public Grid Grid { get; } = new Grid();

        public DialogRows()
        {
            Grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        }

        public List<FrameworkElement> Row(string label, FrameworkElement content)
        {
            int r = Grid.RowDefinitions.Count;
            Grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var l = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 4, 12, 4) };
            Grid.SetRow(l, r);
            Grid.Children.Add(l);
            content.Margin = new Thickness(0, 4, 0, 4);
            Grid.SetRow(content, r);
            Grid.SetColumn(content, 1);
            Grid.Children.Add(content);
            return new List<FrameworkElement> { l, content };
        }

        public static Window Dialog(Window w, string title)
        {
            w.Title = title;
            w.SetResourceReference(FrameworkElement.StyleProperty, "RodaDialogWindow");
            w.SizeToContent = SizeToContent.WidthAndHeight;
            w.ResizeMode = ResizeMode.NoResize;
            w.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            w.ShowInTaskbar = true;
            w.Topmost = true;
            return w;
        }

        public static TextBlock Hint(string text) =>
            new TextBlock { Text = text, Opacity = 0.75, Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap, MaxWidth = 440 };
    }

    /// <summary>A QEMU machine's Settings (10 Dec 2026): memory, processors, the kind of system inside (2639A), the
    /// network and its ports (2640A), the CD and the driver CD (2639A), and "Make it whole" (2638C). Changes apply at
    /// the next start; a saved machine comes back with the hardware it was saved with.</summary>
    internal sealed class QemuMachineSettingsWindow : Window
    {
        private static readonly Dictionary<string, QemuMachineSettingsWindow> Open = new Dictionary<string, QemuMachineSettingsWindow>();
        private static readonly int[] MemoryGb = { 1, 2, 4, 8, 16, 32 };
        private static readonly string[] GuestValues = { "linux", "windows", "other" };

        private readonly Machine _m;
        private readonly QemuMachineConfig _c;
        private readonly TextBox _name = new TextBox { Width = 300 };
        private readonly ComboBox _memory = new ComboBox { Width = 300 };
        private readonly ComboBox _cpu = new ComboBox { Width = 300 };
        private readonly ComboBox _guest = new ComboBox { Width = 300 };
        private readonly ComboBox _network = new ComboBox { Width = 300 };
        private readonly TextBox _ports = new TextBox { Width = 300 };
        private readonly TextBox _cd = new TextBox { Width = 222, IsReadOnly = true };
        private readonly TextBox _driverCd = new TextBox { Width = 222, IsReadOnly = true };
        private readonly TextBlock _problem = new TextBlock { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 8, 0, 0), TextWrapping = TextWrapping.Wrap, MaxWidth = 440 };

        public static void ShowFor(Machine m)
        {
            if (Open.TryGetValue(m.Id, out var w)) { w.Activate(); return; }
            var c = QemuMachineConfig.Load(m.QemuFolder);
            if (c == null)
            {
                RodaMessage.Show(L("The machine.json of {0} could not be read.", m.DisplayName), L("Machines"), RodaMessageImage.Error);
                return;
            }
            w = new QemuMachineSettingsWindow(m, c);
            Open[m.Id] = w;
            w.Closed += (s, e) => Open.Remove(m.Id);
            w.Show();
        }

        private QemuMachineSettingsWindow(Machine m, QemuMachineConfig c)
        {
            _m = m;
            _c = c;
            DialogRows.Dialog(this, L("Settings of {0}", m.DisplayName));

            _name.Text = c.Name;
            foreach (var gb in MemoryGb) _memory.Items.Add(L("{0} GB", gb));
            int memIndex = Array.IndexOf(MemoryGb, c.MemoryMb / 1024);
            if (memIndex < 0) { _memory.Items.Add(L("{0} MB", c.MemoryMb)); memIndex = _memory.Items.Count - 1; }
            _memory.SelectedIndex = memIndex;
            for (int i = 1; i <= Math.Max(Math.Max(1, Environment.ProcessorCount), c.Processors); i++) _cpu.Items.Add(i.ToString());
            _cpu.SelectedItem = c.Processors.ToString();
            _guest.Items.Add(L("Linux or another system with virtio drivers"));
            _guest.Items.Add(L("Windows (devices Windows knows: AHCI disk, Intel network card)"));
            _guest.Items.Add(L("Other"));
            _guest.SelectedIndex = Math.Max(0, Array.IndexOf(GuestValues, (c.Guest ?? "linux").ToLowerInvariant()));
            _network.Items.Add(L("QEMU's built-in network (no driver, no administrator rights)"));
            _network.Items.Add(L("No network"));
            _network.SelectedIndex = c.HasNetwork ? 0 : 1;
            _ports.Text = QemuMachineConfig.PortsText(c.Ports);
            _ports.ToolTip = L("Ports of this PC passed to the machine, for example 2222 to 22 (SSH) or udp 5353 to 53. Only this PC can use them.");
            _cd.Text = c.Cd ?? "";
            _driverCd.Text = c.DriverCd ?? "";

            var rows = new DialogRows();
            rows.Row(L("Name"), _name);
            rows.Row(L("Memory"), _memory);
            rows.Row(L("Processors"), _cpu);
            rows.Row(L("System inside"), _guest);
            rows.Row(L("Network"), _network);
            rows.Row(L("Ports passed through"), _ports);
            rows.Row(L("CD"), FileRow(_cd, L("A disc for the CD drive"), () => Path.GetDirectoryName(_cd.Text)));
            rows.Row(L("Driver CD"), FileRow(_driverCd, L("A driver disc (for example virtio-win)"), () => RodaDrive.Drivers));
            rows.Row(L("Firmware"), new TextBlock { Text = c.IsModern ? L("Modern (UEFI)") : L("Older systems (BIOS)"), VerticalAlignment = VerticalAlignment.Center });

            var panel = new StackPanel { Margin = new Thickness(14) };
            panel.Children.Add(rows.Grid);

            // 2638C: an existing disk stays where it is, under a thin overlay; "Make it whole" copies it in
            if (!string.IsNullOrEmpty(c.BaseDisk))
            {
                panel.Children.Add(new TextBlock { Text = L("The disk reads from {0}, which is left as it is; changes are kept in this machine's folder.", c.BaseDisk), TextWrapping = TextWrapping.Wrap, MaxWidth = 440, Margin = new Thickness(0, 10, 0, 4) });
                var whole = new Button { Content = L("Make it whole"), HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(10, 2, 10, 2) };
                string why = m.State != MachineState.Off ? L("Shut the machine down first.")
                    : m.Snapshots != null && m.Snapshots.Count > 0 ? L("Delete the snapshots first: they would still need the original disk.") : null;
                whole.IsEnabled = why == null;
                whole.ToolTip = why ?? L("Copies what it needs from the original into the machine's own disk, so the original is no longer needed.");
                ToolTipService.SetShowOnDisabled(whole, true);
                whole.Click += (s, e) =>
                {
                    Close();
                    MachinesMenu.Service.QemuAction(m, MachineState.Saving, "Could not make the disk of {0} whole", install => Qemu.MakeWhole(m, install));
                };
                panel.Children.Add(whole);
            }

            panel.Children.Add(DialogRows.Hint(m.State == MachineState.Saved ? L("Changes apply after its saved state is used: it comes back with the hardware it was saved with.")
                : m.State == MachineState.Off ? L("Changes apply at the next start.") : L("Changes apply at the next start, after it is shut down.")));
            panel.Children.Add(DialogRows.Hint(L("Its folder: {0}", m.QemuFolder)));
            panel.Children.Add(_problem);
            var ok = new Button { Content = L("Save"), IsDefault = true, MinWidth = 80, Margin = new Thickness(0, 0, 8, 0) };
            ok.Click += (s, e) => SaveSettings();
            var cancel = new Button { Content = L("Cancel"), IsCancel = true, MinWidth = 80 };
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
            buttons.Children.Add(ok);
            buttons.Children.Add(cancel);
            panel.Children.Add(buttons);
            Content = panel;
        }

        private FrameworkElement FileRow(TextBox box, string title, Func<string> startFolder)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(box);
            var browse = new Button { Content = "...", Width = 32, Margin = new Thickness(6, 0, 0, 0) };
            browse.Click += (s, e) =>
            {
                var dlg = new Microsoft.Win32.OpenFileDialog { Title = title, Filter = $"{L("Discs")} (*.iso)|*.iso" };
                try { string start = startFolder(); if (!string.IsNullOrEmpty(start) && Directory.Exists(start)) dlg.InitialDirectory = start; } catch { }
                if (dlg.ShowDialog(this) == true) box.Text = dlg.FileName;
            };
            var clear = new Button { Content = "x", Width = 26, Margin = new Thickness(4, 0, 0, 0), ToolTip = L("Take the disc out") };
            clear.Click += (s, e) => box.Text = "";
            row.Children.Add(browse);
            row.Children.Add(clear);
            box.ToolTip = box.Text;
            box.TextChanged += (s, e) => box.ToolTip = box.Text;
            return row;
        }

        private void SaveSettings()
        {
            var ports = QemuMachineConfig.ParsePorts(_ports.Text, out string problem);
            if (ports == null) { Problem(problem); return; }
            if (string.IsNullOrWhiteSpace(_name.Text)) { Problem(L("Give the machine a name.")); return; }
            var c = QemuMachineConfig.Load(_m.QemuFolder) ?? _c;   // a snapshot name set meanwhile is kept
            c.Name = _name.Text.Trim();
            int memIndex = _memory.SelectedIndex;
            if (memIndex >= 0 && memIndex < MemoryGb.Length) c.MemoryMb = MemoryGb[memIndex] * 1024;
            c.Processors = int.Parse((string)_cpu.SelectedItem);
            c.Guest = GuestValues[Math.Max(0, _guest.SelectedIndex)];
            c.Network = _network.SelectedIndex == 1 ? "none" : "user";
            c.Ports = ports;
            c.Cd = string.IsNullOrWhiteSpace(_cd.Text) ? null : _cd.Text;
            c.DriverCd = string.IsNullOrWhiteSpace(_driverCd.Text) ? null : _driverCd.Text;
            try
            {
                c.Save(_m.QemuFolder);
            }
            catch (Exception ex)
            {
                Problem(ex.Message);
                return;
            }
            MachinesMenu.Service.Refresh();
            Close();
        }

        private void Problem(string text)
        {
            _problem.Text = text;
            _problem.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    /// <summary>QEMU settings (2630A): which QEMU Roda uses and what it can do; another QEMU on the PC can be picked,
    /// and Roda's own can be fetched from a release of Erlbon/qemu, only on a yes after the size is shown.</summary>
    internal sealed class QemuSettingsWindow : Window
    {
        private static QemuSettingsWindow _open;
        private readonly StackPanel _info = new StackPanel();
        private readonly TextBlock _status = new TextBlock { TextWrapping = TextWrapping.Wrap, MaxWidth = 460, Margin = new Thickness(0, 8, 0, 0), Visibility = Visibility.Collapsed };
        private readonly Button _get = new Button { Content = L("Get Roda's QEMU..."), Padding = new Thickness(10, 2, 10, 2), Margin = new Thickness(0, 0, 8, 0) };
        private readonly Button _pick = new Button { Content = L("Use another QEMU..."), Padding = new Thickness(10, 2, 10, 2), Margin = new Thickness(0, 0, 8, 0) };
        private readonly Button _reset = new Button { Content = L("Use Roda's own"), Padding = new Thickness(10, 2, 10, 2) };

        public static void ShowFor()
        {
            if (_open != null) { _open.Activate(); return; }
            _open = new QemuSettingsWindow();
            _open.Closed += (s, e) => _open = null;
            _open.Show();
        }

        private QemuSettingsWindow()
        {
            DialogRows.Dialog(this, L("QEMU settings"));
            var panel = new StackPanel { Margin = new Thickness(14), MinWidth = 420 };
            panel.Children.Add(_info);
            var buttons = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
            buttons.Children.Add(_get);
            buttons.Children.Add(_pick);
            buttons.Children.Add(_reset);
            panel.Children.Add(buttons);
            panel.Children.Add(_status);
            panel.Children.Add(DialogRows.Hint(L("QEMU is a program of its own (GPL-2.0): Roda starts it and talks to it, and never changes it. Roda's QEMU is our build with the fixes that let Windows save machines and take snapshots of running ones.")));
            var close = new Button { Content = L("Close"), IsCancel = true, MinWidth = 80, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
            panel.Children.Add(close);
            Content = panel;
            _get.Click += (s, e) => GetRodasQemu();
            _pick.Click += (s, e) => Pick();
            _reset.Click += (s, e) => { MachinesMenu.Service.Store.Update(d => d.QemuPath = null); Fill(); };
            Fill();
        }

        private void Fill()
        {
            _info.Children.Clear();
            string chosen = MachinesMenu.Service.Store.Data.QemuPath;
            var q = QemuFinder.Find(chosen);
            if (q == null)
            {
                _info.Children.Add(new TextBlock { Text = L("There is no QEMU on this PC yet."), FontWeight = FontWeights.SemiBold });
                _info.Children.Add(DialogRows.Hint(L("Get Roda's QEMU puts it in {0}. A QEMU already on the PC can be picked instead.", RodaDrive.Qemu)));
            }
            else
            {
                var rows = new DialogRows();
                string from = q.Source == "roda" ? L("Roda's own") : q.Source == "chosen" ? L("picked here") : L("found on this PC");
                rows.Row(L("QEMU"), new TextBlock { Text = q.Exe, TextWrapping = TextWrapping.Wrap, MaxWidth = 340 });
                rows.Row(L("Version"), new TextBlock { Text = $"{q.Version} ({from})", TextWrapping = TextWrapping.Wrap, MaxWidth = 340 });
                rows.Row(L("Speed"), new TextBlock { Text = q.HasWhpx && Whpx.IsAvailable() ? L("Windows Hypervisor Platform (full speed)") : q.HasWhpx ? L("Windows Hypervisor Platform is off: QEMU's own emulator, slow") : L("This QEMU has no Windows Hypervisor Platform: slow") });
                rows.Row(L("Window"), new TextBlock { Text = q.HasGtk ? L("QEMU's own window") : q.HasSdl ? L("QEMU's own window (SDL)") : L("none") });
                rows.Row(L("SPICE viewer"), new TextBlock { Text = QemuFinder.FindSpiceViewer(q) ?? L("none on this PC") });
                rows.Row(L("Modern machines"), new TextBlock { Text = q.UefiCode != null ? L("yes (UEFI firmware found)") : L("no: this QEMU has no UEFI firmware") });
                rows.Row("qemu-img", new TextBlock { Text = q.Img ?? L("missing: Roda cannot make disks or snapshots of machines that are off") });
                _info.Children.Add(rows.Grid);
                if (chosen != null && !string.Equals(chosen, q.Exe, StringComparison.OrdinalIgnoreCase))
                {
                    _info.Children.Add(DialogRows.Hint(L("The QEMU picked here is gone ({0}); this one is used meanwhile.", chosen)));
                }
            }
            _reset.Visibility = chosen != null ? Visibility.Visible : Visibility.Collapsed;
        }

        private void Pick()
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Title = L("A QEMU on this PC"), Filter = "qemu-system-x86_64.exe|qemu-system-x86_64.exe" };
            if (dlg.ShowDialog(this) != true) return;
            if (QemuFinder.Probe(dlg.FileName) == null)
            {
                Status(L("That QEMU did not answer (it may need its DLLs beside it)."));
                return;
            }
            MachinesMenu.Service.Store.Update(d => d.QemuPath = dlg.FileName);
            Status(null);
            Fill();
        }

        // 2630A: shows the size, and downloads only on a yes
        private async void GetRodasQemu()
        {
            _get.IsEnabled = false;
            Status(L("Looking up the latest release of Roda's QEMU..."));
            try
            {
                var release = await QemuRelease.LatestAsync();
                if (release == null)
                {
                    Status(L("Roda's QEMU is not published yet. Pick a QEMU on this PC meanwhile."));
                    return;
                }
                string size = release.Size > 0 ? L("{0} MB", Math.Round(release.Size / 1048576.0)) : L("unknown size");
                bool yes = MessageBox.Show(this, L("Download Roda's QEMU {0} ({1}) from github.com/{2} into {3}?", release.Tag, size, QemuRelease.Repository, RodaDrive.Qemu),
                    Title, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
                if (!yes) { Status(null); return; }
                var progress = new Progress<double>(p => Status(L("Downloading: {0} %", Math.Round(p * 100))));
                string exe = await QemuRelease.DownloadAsync(release, progress);
                MachinesMenu.Service.Store.Update(d => d.QemuPath = null);
                Status(L("Roda's QEMU is in {0}.", Path.GetDirectoryName(exe)));
                Fill();
            }
            catch (Exception ex)
            {
                Status(L("Roda's QEMU could not be fetched: {0}", ex.Message));
            }
            finally
            {
                _get.IsEnabled = true;
            }
        }

        private void Status(string text)
        {
            _status.Text = text ?? "";
            _status.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
        }
    }
}
#endif
