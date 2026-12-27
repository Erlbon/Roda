using Roda.Common;
using Roda.Common.Localization;
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace Roda.MenuBar
{
    // Roda addition (22 Dec 2026, cards 3986A 3988A 3989B 3990B 3991B 3992A): Roda's own power-user menu, in place of
    // Windows' Win+X menu (which Windows does not show when Roda is the shell). A wide menu in titled boxes, three columns,
    // drawn by MenuBoxes like the Roda menu, so it follows the blur setting; a foot row of the five power actions.
    // It has no word on the bar: an invisible item after the Roda button opens it. Win+X and the "Power tools" line in the
    // Roda menu's Tools box open it in the middle of the screen the pointer is on (the primary screen's bar answers);
    // a right-click on the Roda button opens it under the button.
    public partial class MenuBar
    {
        /// <summary>Opens the primary screen's power tools menu; set by that bar.</summary>
        public static Action OpenPowerToolsOnPrimary;

        private MenuItem _powerTools;

        private void setupPowerTools()
        {
            if (_powerTools != null || !(RodaMenu.Parent is Menu left)) return;
            _powerTools = new MenuItem { Name = "PowerToolsMenu", Width = 1, Opacity = 0, IsHitTestVisible = false, Focusable = false };
            System.Windows.Automation.AutomationProperties.SetName(_powerTools, "Power tools");
            MenuBoxes.SetOn(_powerTools, true);
            MenuBoxes.SetColumns(_powerTools, 3);
            MenuBoxes.SetMaxColumns(_powerTools, 3);
            _powerTools.Items.Add(new MenuItem());   // so it opens as a menu; filled on opening
            _powerTools.SubmenuOpened += (s, e) => { if (e.OriginalSource == _powerTools) fillPowerTools(); };
            _powerTools.PreviewKeyDown += (s, e) =>
            {
                if (e.Key != System.Windows.Input.Key.Escape || !_powerTools.IsSubmenuOpen) return;
                _powerTools.IsSubmenuOpen = false;
                e.Handled = true;
            };
            left.Items.Insert(left.Items.IndexOf(RodaMenu) + 1, _powerTools);

            RodaMenu.PreviewMouseRightButtonUp += (s, e) => { e.Handled = true; openPowerTools(false); };
            if (Screen.Primary) OpenPowerToolsOnPrimary = () => openPowerTools(true);
        }

        /// <summary>The flyouts' button: Roda's cut-corner RodaButton in the theme's font at 13.</summary>
        private static readonly Lazy<Style> FootButtonStyleLazy = new Lazy<Style>(() =>
            (Style)new ResourceDictionary { Source = new Uri("pack://application:,,,/Roda.Common;component/Flyout.xaml") }["FlyoutButton"]);
        private static Style FootButtonStyle => FootButtonStyleLazy.Value;

        private PlacementMode? _powerToolsBelow;

        /// <summary>Under the Roda button (the right-click), or, for Win+X and the Tools line, in the middle of the screen
        /// the pointer is on (22 Dec 2026, the owner). The menu is this bar's item's drop-down, so the middle is set by moving
        /// its popup; where the theme's menu has no such popup it opens under the button.</summary>
        private void openPowerTools(bool centred)
        {
            MenuKeyboard.Take(_powerTools);
            UnAutoHideBeforeAction(() =>
            {
                _powerTools.ApplyTemplate();
                var popup = _powerTools.Template?.FindName("SubMenuPopup", _powerTools) as Popup;
                if (popup != null)
                {
                    _powerToolsBelow ??= popup.Placement;
                    if (!centred) popup.Placement = _powerToolsBelow.Value;
                    else
                    {
                        System.Drawing.Rectangle work = System.Windows.Forms.Screen.FromPoint(System.Windows.Forms.Cursor.Position).WorkingArea;
                        popup.Placement = PlacementMode.Custom;
                        popup.CustomPopupPlacementCallback = (popupSize, targetSize, offset) =>
                        {
                            double scale = PresentationSource.FromVisual(_powerTools).CompositionTarget.TransformToDevice.M11;
                            Point target = _powerTools.PointToScreen(new Point(0, 0));
                            double x = (work.Left + work.Width / 2.0 - popupSize.Width * scale / 2 - target.X) / scale;
                            double y = (work.Top + work.Height / 2.0 - popupSize.Height * scale / 2 - target.Y) / scale;
                            return new[] { new CustomPopupPlacement(new Point(x, y), PopupPrimaryAxis.None) };
                        };
                    }
                }
                _powerTools.IsSubmenuOpen = true;
                // Esc and a click outside reach the menu only when a line has the keyboard
                Dispatcher.BeginInvoke(new Action(() => _powerTools.Items.OfType<MenuItem>().FirstOrDefault(i => i.Focusable && i.IsEnabled)?.Focus()), System.Windows.Threading.DispatcherPriority.Input);
            });
        }

        private void fillPowerTools()
        {
            _powerTools.Items.Clear();

            _powerTools.Items.Add(RodaMenuTitle("Command line"));
            PowerTool("Terminal", TerminalPath());
            PowerTool("Terminal (Admin)", AdministratorTerminal(), true);
            string prompt = Path.Combine(Environment.SystemDirectory, "cmd.exe");
            PowerTool("Windows PowerShell", WindowsPowerShell);
            PowerTool("Windows PowerShell (Admin)", WindowsPowerShell, true);
            PowerTool("Command Prompt", prompt);
            PowerTool("Command Prompt (Admin)", prompt, true);

            _powerTools.Items.Add(RodaMenuTitle("Settings and system"));
            PowerTool("Power Options", "powercfg.cpl");
            PowerTool("Control Panel", "control.exe");
            PowerTool("Apps and Features", "appwiz.cpl");
            PowerTool("System", "sysdm.cpl");
            PowerTool("Network Connections", "ncpa.cpl");
            AdminTool("Device Manager", "devices", "devmgmt.msc");
            PowerTool("Disk Management", "diskmgmt.msc");
            AdminTool("Services", "services", "services.msc");
            AdminTool("Registry Editor", "registry", "regedit.exe");
            AdminTool("Task Scheduler", "tasks", "taskschd.msc");
            PowerTool("Windows Firewall", "wf.msc");

            _powerTools.Items.Add(RodaMenuTitle("Monitor and manage"));
            PowerCommand("StartTaskManager", "Task Manager");
            AdminTool("Event Viewer", "events", "eventvwr.msc");
            PowerTool("Computer Management", "compmgmt.msc");
            PowerCommand("CheckThisPc", "Check this PC");
            PowerCommand("OpenStartupList", "Startup list");
            PowerCommand("OpenPrinters", "Printers");
            PowerCommand("OpenFirewall", "Firewall");
            PowerCommand("OpenQuarantine", "Quarantine");
            PowerCommand("ShowRunDialog", "Run");
            PowerTool("Resource Monitor", "resmon.exe");
            PowerTool("Performance Monitor", "perfmon.msc");
            PowerTool("System Information", "msinfo32.exe");

            var buttons = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var (id, label) in new[] { ("Lock", "Lock"), ("LogOff", "Sign out"), ("Sleep", "Sleep"), ("Restart", "Restart"), ("ShutDown", "Shut down") })
            {
                var info = _commandService.Commands.FirstOrDefault(c => c.Identifier == id);
                if (info == null || !info.IsAvailable) continue;
                var content = new StackPanel { Orientation = Orientation.Horizontal };
                var icon = MenuLineIcon(RodaMenuIcon(id));
                icon.Margin = new Thickness(0, 0, 6, 0);
                icon.VerticalAlignment = VerticalAlignment.Center;
                content.Children.Add(icon);
                content.Children.Add(new TextBlock { Text = AutoTranslate.Text(label), VerticalAlignment = VerticalAlignment.Center });
                var button = new Button { Content = content, Padding = new Thickness(12, 3, 12, 3), Margin = new Thickness(0, 0, 6, 0), Style = FootButtonStyle };
                button.Click += (s, e) => { _powerTools.IsSubmenuOpen = false; _commandService.InvokeCommand(id); };
                buttons.Children.Add(button);
            }
            if (buttons.Children.Count == 0) return;
            var foot = new MenuItem { Header = buttons, StaysOpenOnClick = true, Focusable = false };
            MenuBoxes.SetFoot(foot, true);
            _powerTools.Items.Add(foot);
        }

        /// <summary>A window with a shield in its corner.</summary>
        private const string AdministratorWindow = "M9,13.5 h-7.5 v-11 h13 v5 M12.8,9.4 l2.2,0.9 v1.8 c0,1.4 -1,2.4 -2.2,2.8 c-1.2,-0.4 -2.2,-1.4 -2.2,-2.8 v-1.8 z";

        /// <summary>The icon of a line in the power tools menu (card 4325A), on a 16 x 16 square like the Roda menu's.</summary>
        private static string PowerToolIcon(string label)
        {
            switch (label)
            {
                case "Terminal": return "M1.5,2.5 h13 v11 h-13 z M1.5,5.5 h13 M4,7.5 l2,2 l-2,2 M7.5,11.5 h3";
                case "Terminal (Admin)": return AdministratorWindow + " M1.5,5.5 h13 M4,7.5 l2,2 l-2,2";
                case "Windows PowerShell": return "M1.5,2.5 h13 v11 h-13 z M4,9.5 v-4.5 h1.5 a1.3,1.3 0 0 1 0,2.6 h-1.5 M10.8,5.3 c-0.5,-0.5 -2.4,-0.5 -2.4,0.8 c0,1.4 2.5,0.8 2.5,2.2 c0,1.4 -2,1.4 -2.6,0.8";
                case "Windows PowerShell (Admin)": return AdministratorWindow + " M4,9 v-4 h1.4 a1.2,1.2 0 0 1 0,2.4 h-1.4 M9.9,5.2 c-0.5,-0.4 -2.1,-0.4 -2.1,0.7 c0,1.2 2.2,0.8 2.2,2 c0,1.2 -1.8,1.2 -2.3,0.7";
                case "Command Prompt": return "M1.5,2.5 h13 v11 h-13 z M6.4,5.5 a1.9,2.1 0 1 0 0,3 M8.5,5.8 h.01 M8.5,8.5 h.01 M10.4,4.8 l1.7,4.4";
                case "Command Prompt (Admin)": return AdministratorWindow + " M6.4,5.3 a1.8,2 0 1 0 0,2.8 M8.4,5.5 h.01 M8.4,8 h.01 M10.2,4.6 l1.2,3";
                case "Power Options": return "M1.50,10.00 A6.5,6.5 0 0 1 2.46,6.60 M3.78,5.06 A6.5,6.5 0 0 1 6.98,3.58 M9.02,3.58 A6.5,6.5 0 0 1 12.22,5.06 M13.54,6.60 A6.5,6.5 0 0 1 14.50,10.00 M8,6.5 a3.5,3.5 0 1 1 -0.01,0 z M8,10 L6.9,7.3";
                case "Control Panel": return "M1.5,2.5 h13 v11 h-13 z M4.8,5 v6 M3.8,9 h2 M8,5 v6 M7,6.7 h2 M11.2,5 v6 M10.2,9 h2";
                case "Apps and Features": return "M2.5,2.5 h4 v4 h-4 z M9.5,2.5 h4 v4 h-4 z M2.5,9.5 h4 v4 h-4 z M9.5,11.5 h4";
                case "System": return "M1.5,3.5 h8 v6 h-8 z M3.5,12.5 h4 M5.5,9.5 v3 M11.5,2.5 h3 v10 h-3 z";
                case "Network Connections": return "M2,4 h12 v8 h-3 v2 h-6 v-2 h-3 z M5,6.5 v1.5 M8,6.5 v1.5 M11,6.5 v1.5";
                case "Device Manager": return "M4.5,4.5 h7 v7 h-7 z M6.5,4.5 v-3 M9.5,4.5 v-3 M6.5,14.5 v-3 M9.5,14.5 v-3 M4.5,6.5 h-3 M4.5,9.5 h-3 M14.5,6.5 h-3 M14.5,9.5 h-3";
                case "Disk Management": return "M1.5,8.5 h13 v5 h-13 z M1.5,8.5 l2,-5 h9 l2,5 M6.5,8.5 v5 M11,11 h1.5";
                case "Services": return "M5.22,2.84 L5.31,1.28 L7.09,1.28 L7.18,2.84 L8.62,3.67 L10.02,2.97 L10.90,4.51 L9.60,5.37 L9.60,7.03 L10.90,7.89 L10.02,9.43 L8.62,8.73 L7.18,9.56 L7.09,11.12 L5.31,11.12 L5.22,9.56 L3.78,8.73 L2.38,9.43 L1.50,7.89 L2.80,7.03 L2.80,5.37 L1.50,4.51 L2.38,2.97 L3.78,3.67 z M6.2,4.6 a1.6,1.6 0 1 1 -0.01,0 z M12.16,10.50 L12.43,9.51 L13.35,9.76 L13.08,10.75 L13.65,11.32 L14.64,11.05 L14.89,11.97 L13.90,12.24 L13.69,13.02 L14.42,13.74 L13.74,14.42 L13.02,13.69 L12.24,13.90 L11.97,14.89 L11.05,14.64 L11.32,13.65 L10.75,13.08 L9.76,13.35 L9.51,12.43 L10.50,12.16 L10.71,11.38 L9.98,10.66 L10.66,9.98 L11.38,10.71 z";
                case "Registry Editor": return "M2.5,1.5 h4 v3 h-4 z M4.5,4.5 v8.5 h4 M4.5,7.5 h4 M8.5,6 h5 v3 h-5 z M8.5,11.5 h5 v3 h-5 z";
                case "Task Scheduler": return "M6.5,13.5 h-5 v-10 h12 v3 M1.5,6.5 h7 M4.5,1.5 v3 M10.5,1.5 v3 M11.5,8 a3.5,3.5 0 1 1 -0.01,0 z M11.5,9.8 v1.7 h1.5";
                case "Windows Firewall": return "M1.5,3.5 h13 v9 h-13 z M1.5,6.5 h13 M1.5,9.5 h13 M8,3.5 v3 M5,6.5 v3 M11,6.5 v3 M8,9.5 v3";
                case "Task Manager": return RodaMenuIcon("StartTaskManager");
                case "Event Viewer": return "M1.5,2.5 h13 v11 h-13 z M4.5,5 v3.5 M4.5,11 h.01 M7.5,5.5 h4.5 M7.5,8 h4.5 M7.5,10.5 h4.5";
                case "Computer Management": return Roda.MenuBar.ProgramsMenu.ToolboxIcon;
                case "Check this PC": return RodaMenuIcon("CheckThisPc");
                case "Startup list": return RodaMenuIcon("OpenStartupList");
                case "Printers": return "M4.5,6 v-4.5 h7 v4.5 M4.5,11.5 h-3 v-5.5 h13 v5.5 h-3 M4.5,9.5 h7 v5 h-7 z";
                case "Firewall": return "M1.5,8.5 h13 v6 h-13 z M1.5,11.5 h13 M8,8.5 v3 M5,11.5 v3 M11,11.5 v3 M6.4,6.4 c-2.6,-1.9 0.6,-3.2 0.5,-5.4 c2.3,0.7 5,3.4 2.7,5.4";
                case "Quarantine": return "M1.5,2.5 h13 v3 h-13 z M2.5,5.5 v8 h11 v-8 M8,7.6 a1.1,1.1 0 1 0 0.01,0 z M8,9.8 v1.4";
                case "Run": return RodaMenuIcon("ShowRunDialog");
                case "Resource Monitor": return "M1.5,13.5 h13 M2.5,13.5 v-4 h2.5 v4 M6.75,13.5 v-11 h2.5 v11 M11,13.5 v-7 h2.5 v7";
                case "Performance Monitor": return "M2.5,2 v11.5 h12 M4.5,10.5 l3,-4 l2.5,2.5 l4,-5.5";
                case "System Information": return "M1.5,2.5 h13 v8 h-13 z M5.5,13.5 h5 M8,10.5 v3 M8,6.3 v2.2 M8,4.5 h.01";
                default: throw new ArgumentOutOfRangeException(nameof(label));
            }
        }

        private void PowerLine(string label, Action open)
        {
            MenuItem line = RodaMenuLine(null, AutoTranslate.Text(label));
            line.Icon = MenuLineIcon(PowerToolIcon(label));
            line.Click += (s, e) => open();
            _powerTools.Items.Add(line);
        }

        private void PowerTool(string label, string file, bool admin = false) => PowerLine(label, () => StartTool(file, admin));

        // Roda addition (24 Dec 2026, cards 4274A 4285A): Services, Event Viewer, Task Scheduler, Device Manager and
        // Registry Editor open a page of Spoke-Aedilis (the administration tools), or come to the page if the Spoke is already open. The Spoke takes its look and language
        // from Roda's settings file. Where the Spoke is not (RodaPE carries none) or does not start, or fails right after
        // it started, Windows' own tool opens.
        private void AdminTool(string label, string page, string windowsTool) => PowerLine(label, () => StartAdminTool(page, windowsTool));

        private static async void StartAdminTool(string page, string windowsTool)
        {
            var spokes = Roda.MenuBar.Spokes.SpokeManager.Instance;
            var part = spokes.Find("aedilis");
            var place = spokes.PlaceOf(part);
            if (place.There)
            {
                try
                {
                    using var started = Process.Start(new ProcessStartInfo(Path.Combine(place.Folder, part.Check), $"{page} --settings \"{RodaPaths.SettingsFile}\"") { UseShellExecute = true, WorkingDirectory = place.Folder });
                    if (started == null || !await FailsWithin(started, TimeSpan.FromSeconds(30))) return;
                }
                catch (System.ComponentModel.Win32Exception)
                {
                    // it does not start: Windows' own tool opens below
                }
            }
            StartTool(windowsTool, false);
        }

        /// <summary>Whether a program ends with an error before the time is up. Ending with 0 is no error: a second start does so
        /// when it has handed the page to the window that is already open.</summary>
        internal static async Task<bool> FailsWithin(Process program, TimeSpan time)
        {
            using var limit = new CancellationTokenSource(time);
            try
            {
                await program.WaitForExitAsync(limit.Token);
                return program.ExitCode != 0;
            }
            catch (OperationCanceledException)
            {
                return false;   // still running
            }
        }

        private void PowerCommand(string id, string label)
        {
            var info = _commandService.Commands.FirstOrDefault(c => c.Identifier == id);
            if (info == null || !info.IsAvailable) return;
            PowerLine(label, () => _commandService.InvokeCommand(id));
        }

        private static void StartTool(string file, bool admin)
        {
            try
            {
                Process.Start(new ProcessStartInfo(file) { UseShellExecute = true, Verb = admin ? "runas" : "open" });
            }
            catch (System.ComponentModel.Win32Exception)
            {
                // Windows' own prompt was answered No, or this PC lacks the tool: nothing to open
            }
        }

        private static string WindowsPowerShell => Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");

        private static string StoreAliases => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "WindowsApps");

        /// <summary>Windows Terminal where it is installed, else PowerShell.</summary>
        private static string TerminalPath()
        {
            string wt = Path.Combine(StoreAliases, "wt.exe");
            return File.Exists(wt) ? wt : WindowsPowerShell;
        }

        /// <summary>The same for an administrator: the installed app by its id, not wt.exe, because the user can write to that
        /// folder. Windows Terminal starts itself as administrator this way too.</summary>
        private static string AdministratorTerminal()
        {
            string app = new[] { "Microsoft.WindowsTerminal_8wekyb3d8bbwe", "Microsoft.WindowsTerminalPreview_8wekyb3d8bbwe" }
                .FirstOrDefault(package => File.Exists(Path.Combine(StoreAliases, package, "wt.exe")));
            return app == null ? WindowsPowerShell : @"shell:AppsFolder\" + app + "!App";
        }
    }
}
