// Roda addition (7 Dec 2026, 1942A step 1: cards 1930A-1936B, 1943A, 1947A, 1949A, 1951B). Licensed under the Apache
// License 2.0, like the rest of this tree. Desktop build only: the menu bar adds it under #if !RODAPE.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using ManagedShell.Common.Logging;
using Roda.Common;
using Roda.Machines;
using static Roda.Machines.MachinesText;

namespace Roda.MenuBar
{
    /// <summary>The word menu "Machines" on the left of the menu bar, after Places (1930A). One service is shared by
    /// the menu bars of every screen; each bar builds its own menu from the service's last reading when it opens.</summary>
    internal sealed class MachinesMenu
    {
        private readonly MenuItem _root;
        private readonly Dictionary<string, MachineLine> _lines = new Dictionary<string, MachineLine>();

        /// <summary>The shared service (MachinesHost), started by the first menu bar; the search box uses it too.</summary>
        public static MachinesService Service
        {
            get
            {
                var svc = MachinesHost.Start(RodaPaths.DataFolder, PostAlert);
                svc.QuadrumTheme ??= () => Settings.Instance.Theme;
                return svc;
            }
        }

        // the Machines texts in Roda's chosen language (texts.json); the Roda.Machines library has no Roda.Common
        static MachinesMenu()
        {
            MachinesText.Translate = Roda.Common.Localization.DisplayString.Translate;
            QuadrumLauncher.ResolveExe = () =>
            {
                var part = Roda.MenuBar.Spokes.SpokeManager.Instance.Find("quadrum");
                var place = Roda.MenuBar.Spokes.SpokeManager.Instance.PlaceOf(part);
                return place.There && !string.IsNullOrEmpty(place.Folder)
                    ? System.IO.Path.Combine(place.Folder, QuadrumLauncher.ExeName)
                    : null;
            };
        }

        public MenuItem Root => _root;

        public MachinesMenu()
        {
            _root = new MenuItem { Name = "MachinesMenu" };
            _root.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);
            var header = new StackPanel { Orientation = Orientation.Horizontal };
            // a small screen, drawn like the other left-side menus' icons; shown when the theme shows them
            var icon = new Path
            {
                Data = Geometry.Parse("M2.7,2.5 h10.6 a1.2,1.2 0 0 1 1.2,1.2 v5.6 a1.2,1.2 0 0 1 -1.2,1.2 h-10.6 a1.2,1.2 0 0 1 -1.2,-1.2 v-5.6 a1.2,1.2 0 0 1 1.2,-1.2 z M5.5,13.5 h5 M8,10.5 v3"),
                StrokeThickness = 1.3, Width = 16, Height = 16, Stretch = Stretch.None, SnapsToDevicePixels = true,
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0),
            };
            icon.SetBinding(Shape.StrokeProperty, new System.Windows.Data.Binding("Foreground") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.FindAncestor, typeof(MenuItem), 1) });
            icon.SetResourceReference(UIElement.VisibilityProperty, "MenuHeaderIconVisibility");
            header.Children.Add(icon);
            header.Children.Add(new TextBlock { Text = L("Machines"), VerticalAlignment = VerticalAlignment.Center });
            _root.Header = header;
            _root.Items.Add(new MenuItem());   // so it opens as a menu; filled on opening
            _root.SubmenuOpened += (s, e) => { if (e.OriginalSource == _root) Open(); };
            _root.SubmenuClosed += (s, e) => { if (e.OriginalSource == _root) Service.Updated -= OnUpdated; };
        }

        private void Open()
        {
            Build(Service.Current);
            Service.Updated -= OnUpdated;
            Service.Updated += OnUpdated;
            Service.Refresh();   // a fresh reading, WSL included; the menu follows when it comes
        }

        private void OnUpdated(object sender, EventArgs e) => _root.Dispatcher.BeginInvoke(new Action(() =>
        {
            if (!_root.IsSubmenuOpen) return;
            var snap = Service.Current;
            var ids = Shown(snap).Select(m => m.Id).ToList();
            bool sameLines = ids.Count == _lines.Count && ids.All(_lines.ContainsKey);
            if (sameLines)
            {
                foreach (var m in Shown(snap)) _lines[m.Id].Update(m);   // in place: an open submenu stays open
            }
            else if (!_root.Items.OfType<MenuItem>().Any(i => i.IsSubmenuOpen))
            {
                Build(snap);
            }
        }));

        private static IEnumerable<Machine> Shown(MachinesSnapshot snap)
        {
            bool showHidden = Service.Store.Data.ShowHidden;
            return snap.All.Where(m => showHidden || !m.Hidden);
        }

        // ---- building ----

        private void Build(MachinesSnapshot snap)
        {
            _root.Items.Clear();
            _lines.Clear();
            bool tags = EngineTags.ShowTags(snap.All);
            var data = Service.Store.Data;

            // his own folders first (1951B): each a submenu with its machines, whatever their kind
            foreach (var folder in data.Folders)
            {
                var folderItem = new MenuItem { Header = folder.Replace("_", "__") };
                foreach (var m in Shown(snap).Where(m => string.Equals(m.Folder, folder, StringComparison.OrdinalIgnoreCase)))
                {
                    folderItem.Items.Add(Line(m, tags));
                }
                if (folderItem.Items.Count == 0) folderItem.Items.Add(new MenuItem { Header = L("Empty: right-click a machine to move it here"), IsEnabled = false });
                folderItem.ContextMenu = FolderContextMenu(folder);
                _root.Items.Add(folderItem);
            }
            if (data.Folders.Count > 0) _root.Items.Add(new Separator());

            bool NotInFolder(Machine m) => string.IsNullOrEmpty(m.Folder);

            // Virtual machines: Hyper-V, QEMU and Windows Sandbox in one list (1947A)
            var vms = snap.VirtualMachines.Concat(snap.QemuMachines).Concat(snap.Sandbox != null ? new[] { snap.Sandbox } : Array.Empty<Machine>()).ToList();
            bool qemuCan = snap.Qemu != null || snap.WhpxOn || snap.QemuMachines.Count > 0;
            if (snap.Qemu == null && snap.QemuMachines.Count == 0 && snap.HyperV == HyperVAvailability.NotInstalled)
            {
                // 2676B (11 Dec 2026): with neither QEMU nor Hyper-V the group's items stay hidden; one greyed line says
                // what machines need, and "Get Roda's QEMU..." opens the Spokes page at QEMU (2628A), where Add asks first
                Section(L("Virtual machines"));
                foreach (var m in vms.Where(NotInFolder)) _root.Items.Add(Line(m, tags));
                _root.Items.Add(Note(L("Machines need Roda's QEMU or Hyper-V")));
                var get = new MenuItem { Header = L("Get Roda's QEMU...") };
                get.Click += (s, e) => Roda.MenuBar.Spokes.SpokeManager.ShowPage?.Invoke("qemu");
                _root.Items.Add(get);
            }
            else if (snap.HyperV != HyperVAvailability.NotInstalled || vms.Count > 0 || qemuCan)
            {
                Section(L("Virtual machines"));
                foreach (var m in vms.Where(NotInFolder)) _root.Items.Add(Line(m, tags));
                if (qemuCan && !snap.WhpxOn)
                {
                    // as 1935A: say so, and offer to switch it on (administrator rights once; then a restart)
                    _root.Items.Add(Note(L("Windows Hypervisor Platform is off: QEMU machines run slowly")));
                    var on = new MenuItem { Header = L("Switch on Windows Hypervisor Platform...") };
                    on.Click += (s, e) => SwitchOnWhpx();
                    _root.Items.Add(on);
                }
                if (snap.HyperV == HyperVAvailability.NoAccess)
                {
                    // 1935A: say so, and offer to allow it (administrator rights once; then sign out and in)
                    if (snap.HyperVWaitsForSignIn)
                    {
                        _root.Items.Add(Note(L("Hyper-V: sign out and in again to use it")));
                    }
                    else
                    {
                        _root.Items.Add(Note(L("Your account may not use Hyper-V")));
                        var allow = new MenuItem { Header = L("Allow my account to use Hyper-V...") };
                        allow.Click += (s, e) => AllowHyperV();
                        _root.Items.Add(allow);
                    }
                }
                else if (snap.HyperV == HyperVAvailability.Ready && snap.VirtualMachines.Count == 0)
                {
                    _root.Items.Add(Note(L("No Hyper-V machines yet")));
                }
                if (snap.HyperV == HyperVAvailability.Ready || qemuCan)
                {
                    var make = new MenuItem { Header = L("New machine from a disk or disc...") };   // 1948B, 2116A, 2637A
                    make.Click += (s, e) => NewMachineWindow.ShowFor();
                    _root.Items.Add(make);
                }
                if (qemuCan)
                {
                    var addFolder = new MenuItem { Header = L("Add a machine folder...") };   // 2631A
                    addFolder.Click += (s, e) => AddQemuFolder();
                    _root.Items.Add(addFolder);
                    var qemuSettings = new MenuItem { Header = L("QEMU settings...") };   // 2630A
                    qemuSettings.Click += (s, e) => QemuSettingsWindow.ShowFor();
                    _root.Items.Add(qemuSettings);
                }
                if (snap.HyperV != HyperVAvailability.NotInstalled && System.IO.File.Exists(HyperV.ManagerPath))
                {
                    var manager = new MenuItem { Header = L("Hyper-V Manager") };
                    manager.Click += (s, e) => Run(() => HyperV.OpenManager(), L("Hyper-V Manager"));
                    _root.Items.Add(manager);
                }
            }

            // WSL (1949A: other programs' distributions hidden, with "Show hidden ones")
            if (snap.Wsl.Count > 0)
            {
                if (_root.Items.Count > 0) _root.Items.Add(new Separator());
                Section("WSL");
                foreach (var m in snap.Wsl.Where(m => (data.ShowHidden || !m.Hidden) && NotInFolder(m))) _root.Items.Add(Line(m, false));
                int hidden = snap.Wsl.Count(m => m.Hidden);
                if (hidden > 0)
                {
                    var toggle = new MenuItem { Header = data.ShowHidden ? L("Hide other programs' ones") : L("Show hidden ones ({0})", hidden), StaysOpenOnClick = true };
                    toggle.ToolTip = L("Distributions that belong to other programs, such as Docker Desktop's");
                    toggle.Click += (s, e) => Service.Store.Update(d => d.ShowHidden = !d.ShowHidden);
                    _root.Items.Add(toggle);
                }
            }

            // Remote computers (1934B), and "Add a remote computer..." always (1930A: alone when the menu is empty)
            if (_root.Items.Count > 0) _root.Items.Add(new Separator());
            if (snap.Remote.Count > 0)
            {
                Section(L("Remote computers"));
                foreach (var m in snap.Remote.Where(NotInFolder)) _root.Items.Add(Line(m, false));
            }
            var add = new MenuItem { Header = L("Add a remote computer...") };
            add.Click += (s, e) => AddRemoteComputerWindow.ShowFor(Service.Store);
            _root.Items.Add(add);
        }

        private void Section(string title) =>
            _root.Items.Add(new MenuItem
            {
                Header = new TextBlock { Text = title, FontWeight = FontWeights.Bold, Opacity = 0.65, FontSize = 11, FontFamily = RodaFonts.Small },
                IsEnabled = false,
                Focusable = false,
            });

        private static MenuItem Note(string text) =>
            new MenuItem { Header = new TextBlock { Text = text, FontStyle = FontStyles.Italic, Opacity = 0.75 }, IsEnabled = false };

        private MenuItem Line(Machine m, bool tags)
        {
            var line = new MachineLine(this, m, tags);
            _lines[m.Id] = line;
            return line.Item;
        }

        internal void Close() => _root.IsSubmenuOpen = false;

        /// <summary>Developer tools: open, close or state. State gives the lines as shown and the open menu's window
        /// (for "picture window:&lt;hwnd&gt;").</summary>
        internal object Control(string action, Action open)
        {
            switch ((action ?? "state").ToLowerInvariant())
            {
                case "open": if (!_root.IsSubmenuOpen) open(); break;
                case "close": Close(); break;
                case "state": break;
                default: throw new ArgumentException("machines: open, close or state.");
            }
            long hwnd = 0;
            if (_root.IsSubmenuOpen && _root.Items.Count > 0 && _root.Items[0] is Visual first &&
                PresentationSource.FromVisual(first) is System.Windows.Interop.HwndSource source)
            {
                hwnd = source.Handle.ToInt64();
            }
            var snap = Service.Current;
            return new
            {
                open = _root.IsSubmenuOpen,
                menuWindow = hwnd,
                hyperV = snap.HyperV.ToString(),
                lines = _root.Items.OfType<MenuItem>().Select(i => HeaderText(i)).Where(t => t.Length > 0).ToArray(),
                machines = snap.All.Select(m => new { m.Id, name = m.DisplayName, state = m.State.ToString(), m.Hidden, m.Folder }).ToArray(),
            };
        }

        private static string HeaderText(MenuItem i)
        {
            if (i.Header is string s) return s;
            if (i.Header is TextBlock tb) return tb.Text;
            if (i.Header is Panel p) return string.Join(" ", p.Children.OfType<TextBlock>().Select(t => t.Text).Where(t => !string.IsNullOrEmpty(t)));
            return "";
        }

        internal static void Run(Action action, string what)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                ShellLogger.Error($"Machines menu: {what}: {ex.Message}");
                RodaMessage.Show(L("{0} did not open: {1}", what, ex.Message), L("Machines"), RodaMessageImage.Error);
            }
        }

        private static void AllowHyperV()
        {
            System.Threading.Tasks.Task.Run(() =>
            {
                bool done = HyperV.AllowThisAccount();
                System.Windows.Application.Current?.Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (done)
                    {
                        RodaMessage.Show(L("Your account is now in Hyper-V Administrators. Windows reads this when you sign in: sign out and in again, and your virtual machines will show in the Machines menu."), L("Machines"), RodaMessageImage.Default);
                    }
                    Service.Refresh();
                }));
            });
        }

        private static void SwitchOnWhpx()
        {
            System.Threading.Tasks.Task.Run(() =>
            {
                bool done = Whpx.SwitchOn();
                System.Windows.Application.Current?.Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (done) RodaMessage.Show(L("Windows Hypervisor Platform is switched on. Restart the PC to use it; QEMU machines then run at full speed."), L("Machines"), RodaMessageImage.Default);
                    Service.Refresh();
                }));
            });
        }

        // 2631A: a machine folder from elsewhere (another drive, a copy from another PC)
        private static void AddQemuFolder()
        {
            var dlg = new Microsoft.Win32.OpenFolderDialog { Title = L("A machine folder (with machine.json in it)") };
            if (dlg.ShowDialog() != true) return;
            string folder = dlg.FolderName;
            if (!System.IO.File.Exists(System.IO.Path.Combine(folder, QemuMachineConfig.FileName)))
            {
                RodaMessage.Show(L("There is no machine.json in {0}: it is not a machine folder made by Roda.", folder), L("Machines"), RodaMessageImage.Warning);
                return;
            }
            if (System.IO.Path.Combine(folder, QemuMachineConfig.QmpName).Length > 107)
            {
                RodaMessage.Show(L("The folder's path is too long for QEMU's control file (at most about 100 characters). Move the folder higher up, for example into {0}.", RodaDrive.Machines), L("Machines"), RodaMessageImage.Warning);
                return;
            }
            Service.Store.Update(d => { if (!d.QemuFolders.Contains(folder, StringComparer.OrdinalIgnoreCase)) d.QemuFolders.Add(folder); });
        }

        // ---- right-click: Rename..., Move to a folder, Remove (1951B, 1847C) ----

        internal ContextMenu LineContextMenu(Machine m)
        {
            var menu = new ContextMenu();
            var rename = new MenuItem { Header = L("Rename...") };
            rename.Click += (s, e) => Rename(m);
            menu.Items.Add(rename);

            var move = new MenuItem { Header = L("Move to folder") };
            foreach (var folder in Service.Store.Data.Folders)
            {
                var f = folder;
                var item = new MenuItem { Header = f.Replace("_", "__"), IsCheckable = true, IsChecked = string.Equals(m.Folder, f, StringComparison.OrdinalIgnoreCase) };
                item.Click += (s, e) => Service.Store.Update(d => d.FolderOf[m.Id] = f);
                move.Items.Add(item);
            }
            if (move.Items.Count > 0) move.Items.Add(new Separator());
            var newFolder = new MenuItem { Header = L("New folder...") };
            newFolder.Click += (s, e) =>
            {
                Close();
                string name = TextPrompt.Ask(L("New folder"), L("Name of the folder (for example Work or Home lab):"), "");
                if (string.IsNullOrWhiteSpace(name)) return;
                Service.Store.Update(d => { d.Folders.Add(name.Trim()); d.FolderOf[m.Id] = name.Trim(); });
            };
            move.Items.Add(newFolder);
            if (!string.IsNullOrEmpty(m.Folder))
            {
                var outOf = new MenuItem { Header = L("Out of the folder") };
                outOf.Click += (s, e) => Service.Store.Update(d => d.FolderOf.Remove(m.Id));
                move.Items.Add(outOf);
            }
            menu.Items.Add(move);

            if (m.IsRemote)
            {
                var edit = new MenuItem { Header = L("Edit...") };
                edit.Click += (s, e) => { Close(); AddRemoteComputerWindow.ShowFor(Service.Store, m.Remote); };
                menu.Items.Add(edit);
                var remove = new MenuItem { Header = L("Remove from the list") };
                remove.Click += (s, e) =>
                {
                    Remote.ForgetRdpFile(m.Remote);
                    Service.Store.Update(d => { d.Computers.RemoveAll(c => c.Id == m.Remote.Id); d.FolderOf.Remove(m.Id); });
                };
                menu.Items.Add(remove);
            }
            if (m.Kind == MachineKind.Qemu && m.AddedFolder)
            {
                // only Roda's list changes: the folder and its machine stay as they are
                var remove = new MenuItem { Header = L("Remove from the list (the folder stays)") };
                remove.Click += (s, e) => Service.Store.Update(d => { d.QemuFolders.RemoveAll(f => string.Equals(f, m.QemuFolder, StringComparison.OrdinalIgnoreCase)); d.FolderOf.Remove(m.Id); });
                menu.Items.Add(remove);
            }
            return menu;
        }

        private ContextMenu FolderContextMenu(string folder)
        {
            var menu = new ContextMenu();
            var rename = new MenuItem { Header = L("Rename folder...") };
            rename.Click += (s, e) =>
            {
                Close();
                string name = TextPrompt.Ask(L("Rename folder"), L("New name:"), folder);
                if (string.IsNullOrWhiteSpace(name) || name == folder) return;
                Service.Store.Update(d =>
                {
                    int i = d.Folders.FindIndex(f => f == folder);
                    if (i >= 0) d.Folders[i] = name.Trim();
                    foreach (var key in d.FolderOf.Where(p => p.Value == folder).Select(p => p.Key).ToList()) d.FolderOf[key] = name.Trim();
                });
            };
            menu.Items.Add(rename);
            var remove = new MenuItem { Header = L("Remove folder (its machines stay)") };
            remove.Click += (s, e) => Service.Store.Update(d => d.Folders.Remove(folder));
            menu.Items.Add(remove);
            return menu;
        }

        private void Rename(Machine m)
        {
            Close();
            if (m.IsRemote)
            {
                string name = TextPrompt.Ask(L("Rename"), L("Name in Roda for {0}:", m.InternalName), m.DisplayName);
                if (name == null) return;
                Service.Store.Update(d => { var c = d.Computers.FirstOrDefault(x => x.Id == m.Remote.Id); if (c != null) c.Name = name.Trim(); });
                return;
            }
            string rodaName = TextPrompt.Ask(L("Rename"), L("Name in Roda for {0} ({1} keeps its own name; empty = use it):", m.InternalName, EngineWord(m)), m.RodaName ?? "");
            if (rodaName == null) return;
            Service.Store.Update(d =>
            {
                if (string.IsNullOrWhiteSpace(rodaName)) d.RodaNames.Remove(m.Id);
                else d.RodaNames[m.Id] = rodaName.Trim();
            });
        }

        internal static string EngineWord(Machine m) => m.Kind switch
        {
            MachineKind.HyperV => "Hyper-V",
            MachineKind.Wsl => "WSL",
            MachineKind.Sandbox => L("Windows Sandbox"),
            MachineKind.Ssh => "SSH",
            MachineKind.Qemu => "QEMU",
            MachineKind.Vnc => "VNC",
            MachineKind.Quadrum => "Quadrum",
            _ => L("Remote Desktop"),
        };

        // ---- 1936B alerts into the action centre ----

        private static void PostAlert(MachineAlert alert)
        {
            System.Windows.Application.Current?.Dispatcher.BeginInvoke(new Action(() =>
            {
                try
                {
                    ShellLogger.Info($"Machines: {alert.Title}: {alert.Message}");
                    bool customAction = !string.IsNullOrEmpty(alert.ActionText) && alert.Action != null;
                    Roda.ActionCentre.ActionCentreHost.Instance?.Center.Post(new Roda.ActionCentre.Alert
                    {
                        Key = alert.Key,
                        Source = L("Machines"),
                        Title = alert.Title,
                        Message = alert.Message,
                        Colour = alert.IsFailure ? Roda.ActionCentre.AlertColour.Red : Roda.ActionCentre.AlertColour.Yellow,
                        // 2560A / 1936B: Reconnect on dropped Quadrum sessions; else 2628A "Get it..." for missing parts
                        ActionText = customAction ? alert.ActionText
                            : alert.GetPart != null && Roda.MenuBar.Spokes.SpokeManager.ShowPage != null ? L("Get it...") : null,
                        Act = customAction ? alert.Action
                            : alert.GetPart == null ? null : () => Roda.MenuBar.Spokes.SpokeManager.ShowPage?.Invoke(alert.GetPart),
                    });
                }
                catch (Exception ex)
                {
                    ShellLogger.Warning($"Machines: could not post an alert: {ex.Message}");
                }
            }));
        }
    }

    /// <summary>One machine's line: a dot for its state, its name, a tag for the engine (1947A), and while it is
    /// starting a Stop button (1931A). A plain click connects; the submenu opens on hover.</summary>
    internal sealed class MachineLine
    {
        private readonly MachinesMenu _menu;
        private readonly Ellipse _dot = new Ellipse { Width = 8, Height = 8, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        private readonly TextBlock _name = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
        private readonly TextBlock _state = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Opacity = 0.6, Margin = new Thickness(10, 0, 0, 0), FontWeight = FontWeights.Normal };
        private readonly Button _stop = new Button { Content = L("Stop"), Padding = new Thickness(6, 0, 6, 0), Margin = new Thickness(10, 0, 0, 0), FontSize = 11, FontFamily = RodaFonts.Small, VerticalAlignment = VerticalAlignment.Center, Focusable = false };
        private Machine _m;

        public MenuItem Item { get; }

        public MachineLine(MachinesMenu menu, Machine m, bool tags)
        {
            _menu = menu;
            Item = new MenuItem();
            var header = new DockPanel { LastChildFill = false, MinWidth = 220 };
            header.Children.Add(_dot);
            header.Children.Add(_name);
            if (tags && !string.IsNullOrEmpty(m.Engine))
            {
                header.Children.Add(new Border
                {
                    Child = new TextBlock { Text = m.Engine, FontSize = 10, FontFamily = RodaFonts.Small, FontWeight = FontWeights.Normal },
                    BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(3), Padding = new Thickness(4, 0, 4, 0),
                    Margin = new Thickness(8, 0, 0, 0), Opacity = 0.7, VerticalAlignment = VerticalAlignment.Center,
                    BorderBrush = new SolidColorBrush(Color.FromArgb(0x99, 0x99, 0x99, 0x99)),
                });
            }
            header.Children.Add(_state);
            header.Children.Add(_stop);
            _stop.Click += (s, e) => { e.Handled = true; MachinesMenu.Service.StopStarting(_m); _menu.Close(); };
            Item.Header = header;

            // a plain click on the line itself connects; clicks inside its submenu or on Stop are their own
            Item.PreviewMouseLeftButtonUp += (s, e) =>
            {
                if (e.OriginalSource is DependencyObject d && OwnLine(d) && !InsideButton(d))
                {
                    e.Handled = true;
                    _menu.Close();
                    MachinesMenu.Service.Connect(_m);
                }
            };
            Item.PreviewMouseLeftButtonDown += (s, e) =>
            {
                if (e.OriginalSource is DependencyObject d && OwnLine(d) && !InsideButton(d)) e.Handled = true;
            };
            Item.ContextMenuOpening += (s, e) =>
            {
                if (e.OriginalSource is DependencyObject d && !OwnLine(d)) return;
                Item.ContextMenu = _menu.LineContextMenu(_m);
            };
            Item.ContextMenu = new ContextMenu();   // replaced on opening
            Update(m);
        }

        private bool OwnLine(DependencyObject d)
        {
            for (var cur = d; cur != null; cur = VisualTreeHelper.GetParent(cur) ?? LogicalTreeHelper.GetParent(cur))
            {
                if (cur is MenuItem mi) return mi == Item;
            }
            return false;
        }

        private static bool InsideButton(DependencyObject d)
        {
            for (var cur = d; cur != null && !(cur is MenuItem); cur = VisualTreeHelper.GetParent(cur)) if (cur is Button) return true;
            return false;
        }

        public void Update(Machine m)
        {
            _m = m;
            _name.Text = m.DisplayName;
            Item.ToolTip = Tip(m);
            _dot.Fill = DotBrush(m.State);
            // a remote computer has a dot only while a Remote Desktop or SSH window to it is open (10 Dec 2026)
            _dot.Visibility = m.IsRemote && !m.IsConnected ? Visibility.Hidden : Visibility.Visible;
            _state.Text = m.IsConnected ? L("connected") : StateWord(m.State);
            _state.Visibility = string.IsNullOrEmpty(_state.Text) ? Visibility.Collapsed : Visibility.Visible;
            _stop.Visibility = m.State == MachineState.Starting && m.Kind != MachineKind.Wsl ? Visibility.Visible : Visibility.Collapsed;
            BuildSubmenu(m);
        }

        private static string Tip(Machine m)
        {
            string what = MachinesMenu.EngineWord(m);
            string tip = m.DisplayName != m.InternalName ? $"{m.InternalName} ({what})" : what;
            if (m.IsConnected && (m.Kind == MachineKind.Rdp || m.Kind == MachineKind.Vnc || m.Kind == MachineKind.Quadrum)) return tip + Environment.NewLine + L("Connected: click to show the window");
            if (m.IsConnected) return tip + Environment.NewLine + L("Connected: click to open another SSH session");
            if (m.IsRemote) return tip;
            return tip + Environment.NewLine + (m.State == MachineState.Off || m.State == MachineState.Saved ? L("Click to connect (starts it first)") : L("Click to connect"));
        }

        private static Brush DotBrush(MachineState s) => s switch
        {
            MachineState.Running => new SolidColorBrush(Color.FromRgb(0x3F, 0xB9, 0x50)),
            MachineState.Starting or MachineState.Stopping or MachineState.Saving => new SolidColorBrush(Color.FromRgb(0xE3, 0xA0, 0x08)),
            MachineState.Saved or MachineState.Paused => new SolidColorBrush(Color.FromRgb(0x4A, 0x90, 0xE2)),
            _ => new SolidColorBrush(Color.FromArgb(0x80, 0x90, 0x90, 0x90)),
        };

        private static string StateWord(MachineState s) => s switch
        {
            MachineState.Starting => L("starting"),
            MachineState.Stopping => L("stopping"),
            MachineState.Saving => L("saving"),
            MachineState.Saved => L("saved"),
            MachineState.Paused => L("paused"),
            _ => "",
        };

        private void BuildSubmenu(Machine m)
        {
            Item.Items.Clear();
            void Add(string text, Action act, bool enabled = true)
            {
                var mi = new MenuItem { Header = L(text), IsEnabled = enabled };   // each English text below is looked up
                mi.Click += (s, e) => { e.Handled = true; _menu.Close(); act(); };
                Item.Items.Add(mi);
            }
            var svc = MachinesMenu.Service;
            switch (m.Kind)
            {
                case MachineKind.HyperV:
                    Add("Connect", () => svc.Connect(m));
                    if (m.State == MachineState.Starting)
                    {
                        Add("Stop", () => svc.StopStarting(m));
                        break;
                    }
                    Item.Items.Add(new Separator());
                    if (m.State == MachineState.Off || m.State == MachineState.Saved) Add("Start", () => svc.StartOnly(m));
                    bool up = m.State == MachineState.Running || m.State == MachineState.Paused;
                    Add("Shut down", () => svc.ShutDown(m), m.State == MachineState.Running);
                    Add("Save", () => svc.Save(m), up);
                    Add("Turn off...", () => ConfirmTurnOff(m), up || m.State == MachineState.Stopping || m.State == MachineState.Saving);
                    break;
                case MachineKind.Sandbox:
                    Add("Connect", () => svc.Connect(m));
                    if (m.State == MachineState.Off) Add("Start", () => svc.StartOnly(m));
                    else Add("Stop", () => ConfirmSandboxStop(m));
                    break;
                case MachineKind.Qemu:
                    BuildQemuSubmenu(m, Add);
                    break;
                case MachineKind.Wsl:
                    Add("Connect", () => svc.Connect(m));
                    Add("Stop", () => svc.ShutDown(m), m.State != MachineState.Off);
                    Add("Open its files", () => MachinesMenu.Run(() => Wsl.OpenFiles(m), L("The files of {0}", m.DisplayName)));
                    break;
                default:
                    if (m.IsConnected && (m.Kind == MachineKind.Rdp || m.Kind == MachineKind.Vnc || m.Kind == MachineKind.Quadrum)) Add("Show the open connection", () => svc.Connect(m));
                    else Add(m.Kind == MachineKind.Ssh ? "Connect with SSH"
                        : m.Kind == MachineKind.Vnc ? "Connect with VNC"
                        : m.Kind == MachineKind.Quadrum ? "Connect with Quadrum"
                        : "Connect with Remote Desktop", () => svc.Connect(m));
                    break;
            }
        }

        // A QEMU machine (10 Dec 2026): QEMU's own window (2633A), Shut down, Save, Turn off (1933A, 2635A), its
        // snapshots (2636A), Settings, and its folder (2631A).
        private void BuildQemuSubmenu(Machine m, Action<string, Action, bool> add)
        {
            var svc = MachinesMenu.Service;
            bool up = m.State == MachineState.Running || m.State == MachineState.Paused;
            bool off = m.State == MachineState.Off || m.State == MachineState.Saved;
            add(up ? "Show its window" : "Connect", () => svc.Connect(m), true);
            if (m.State == MachineState.Starting)
            {
                add("Stop", () => svc.StopStarting(m), true);
                return;
            }
            bool spice = up && m.SpicePort > 0 && QemuFinder.FindSpiceViewer(svc.Current.Qemu) != null;
            if (spice) add("Open in SPICE viewer", () => svc.OpenSpiceViewer(m), true);
            if (up && m.VncPort >= 5900) add("Open in Quadrum", () => svc.OpenQemuInQuadrum(m), true);
            Item.Items.Add(new Separator());
            if (off) add("Start", () => svc.StartOnly(m), true);
            if (m.State == MachineState.Saved) add("Start fresh...", () => ConfirmStartFresh(m), true);
            add("Shut down", () => svc.ShutDown(m), m.State == MachineState.Running);
            var save = new MenuItem { Header = L("Save"), IsEnabled = up && m.SaveBlocked == null };
            if (m.SaveBlocked != null) { save.ToolTip = L("QEMU cannot save this machine: {0}", m.SaveBlocked); ToolTipService.SetShowOnDisabled(save, true); }
            save.Click += (s, e) => { e.Handled = true; _menu.Close(); svc.Save(m); };
            Item.Items.Add(save);
            add("Turn off...", () => ConfirmTurnOff(m), up || m.State == MachineState.Stopping || m.State == MachineState.Saving);
            Item.Items.Add(new Separator());
            Item.Items.Add(SnapshotsMenu(m));
            add("Settings...", () => QemuMachineSettingsWindow.ShowFor(m), true);
            add("Open its folder", () => MachinesMenu.Run(() => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(m.QemuFolder) { UseShellExecute = true })?.Dispose(), L("The folder of {0}", m.DisplayName)), true);
        }

        // 2636A: "Take a snapshot..." at the top, then the snapshots newest first, each with "Go back to this one..."
        // (asks first), Rename and "Delete...".
        private MenuItem SnapshotsMenu(Machine m)
        {
            var svc = MachinesMenu.Service;
            var menu = new MenuItem { Header = L("Snapshots") };
            bool up = m.State == MachineState.Running || m.State == MachineState.Paused;
            void Add(MenuItem parent, string text, Action act, bool enabled = true, string tip = null)
            {
                var mi = new MenuItem { Header = text, IsEnabled = enabled };
                if (tip != null) { mi.ToolTip = tip; ToolTipService.SetShowOnDisabled(mi, true); }
                mi.Click += (s, e) => { e.Handled = true; _menu.Close(); act(); };
                parent.Items.Add(mi);
            }
            string takeTip = m.State == MachineState.Saved ? L("Start the machine first: it is saved.")
                : up && m.SaveBlocked != null ? L("QEMU cannot save this machine: {0}", m.SaveBlocked) : null;
            Add(menu, L("Take a snapshot..."), () => TakeSnapshot(m), takeTip == null && (up || m.State == MachineState.Off), takeTip);
            var list = m.Snapshots ?? new List<QemuSnapshot>();
            if (list.Count > 0) menu.Items.Add(new Separator());
            foreach (var snapshot in list)
            {
                var s = snapshot;
                string when = s.Taken.ToString("d MMM HH:mm");
                var item = new MenuItem { Header = L("{0}  ({1})", s.Name.Replace("_", "__"), when) };
                if (!s.HasRunningState) item.ToolTip = L("Taken while the machine was off: going back to it needs the machine off.");
                Add(item, L("Go back to this one..."), () => ConfirmGoBack(m, s), m.State != MachineState.Saved && (s.HasRunningState || m.State == MachineState.Off));
                Add(item, L("Rename..."), () =>
                {
                    string name = TextPrompt.Ask(L("Rename snapshot"), L("Name of the snapshot:"), s.Name);
                    if (name != null) { Qemu.RenameSnapshot(m, s, name); svc.Refresh(); }
                });
                Add(item, L("Delete..."), () => ConfirmDeleteSnapshot(m, s), m.State != MachineState.Saved);
                menu.Items.Add(item);
            }
            if (m.Snapshots == null) menu.Items.Add(new MenuItem { Header = new TextBlock { Text = L("Reading the snapshots..."), FontStyle = FontStyles.Italic, Opacity = 0.75 }, IsEnabled = false });
            return menu;
        }

        private static void TakeSnapshot(Machine m)
        {
            string name = TextPrompt.Ask(L("Take a snapshot"), L("Name of the snapshot of {0}:", m.DisplayName), L("Snapshot {0}", DateTime.Now.ToString("d MMM HH:mm")));
            if (name == null) return;
            MachinesMenu.Service.QemuAction(m, MachineState.Saving, "Could not take a snapshot of {0}", install => Qemu.TakeSnapshot(m, install, name));
        }

        private static void ConfirmGoBack(Machine m, QemuSnapshot s) =>
            RodaMessage.ShowOkCancel(L("Go back to \"{0}\"? {1} becomes as it was then; anything done since is lost, unless you take a snapshot of it first.", s.Name, m.DisplayName),
                L("Snapshots"), RodaMessageImage.Warning, L("Go back"), null,
                result => { if (result == true) MachinesMenu.Service.QemuAction(m, MachineState.Starting, "Could not go back to a snapshot of {0}", install => Qemu.GoBack(m, install, s)); });

        private static void ConfirmDeleteSnapshot(Machine m, QemuSnapshot s) =>
            RodaMessage.ShowOkCancel(L("Delete the snapshot \"{0}\" of {1}? The machine as it is now is not changed.", s.Name, m.DisplayName),
                L("Snapshots"), RodaMessageImage.Warning, L("Delete"), null,
                result => { if (result == true) MachinesMenu.Service.QemuAction(m, m.State, "Could not delete a snapshot of {0}", install => Qemu.DeleteSnapshot(m, install, s)); });

        // 2635A: a saved state that does not come back is kept until he says to start without it
        private static void ConfirmStartFresh(Machine m) =>
            RodaMessage.ShowOkCancel(L("Start {0} fresh? Its saved state is thrown away: it starts as after a power cut, and anything not saved inside it is lost.", m.DisplayName),
                L("Start fresh"), RodaMessageImage.Warning, L("Start fresh"), null, result => { if (result == true) MachinesMenu.Service.StartFresh(m); });

        // 1933A: Turn off asks first (unsaved work inside is lost)
        private static void ConfirmTurnOff(Machine m) =>
            RodaMessage.ShowOkCancel(L("Turn off {0}? This is like pulling the plug: anything not saved inside the machine is lost. Shut down lets it close properly.", m.DisplayName),
                L("Turn off"), RodaMessageImage.Warning, L("Turn off"), null, result => { if (result == true) MachinesMenu.Service.TurnOff(m); });

        // the sandbox forgets everything when it stops, so this asks too
        private static void ConfirmSandboxStop(Machine m) =>
            RodaMessage.ShowOkCancel(L("Stop Windows Sandbox? Everything inside it is deleted when it stops."),
                L("Windows Sandbox"), RodaMessageImage.Warning, L("Stop"), null, result => { if (result == true) MachinesMenu.Service.ShutDown(m); });
    }
}
#endif
