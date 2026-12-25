using Roda.Common;
using Roda.Common.Localization;
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using NativeMethods = ManagedShell.Interop.NativeMethods;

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
            NativeMethods.SetForegroundWindow(Handle);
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
                if (popup != null) popup.StaysOpen = false;   // a click outside closes it: opened by code, it is not in the menu mode that does that for the bar's menus
                _powerTools.IsSubmenuOpen = true;
                // Esc reaches the menu only when a line has the keyboard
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
            PowerTool("Device Manager", "devmgmt.msc");
            PowerTool("Disk Management", "diskmgmt.msc");
            AdminTool("Services", "services", "services.msc");
            PowerTool("Registry Editor", "regedit.exe");
            PowerTool("Task Scheduler", "taskschd.msc");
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
                var icon = new System.Windows.Shapes.Path
                {
                    Data = System.Windows.Media.Geometry.Parse(RodaMenuIcon(id)), Width = 16, Height = 16, StrokeThickness = 1.2, Stretch = System.Windows.Media.Stretch.None,
                    StrokeLineJoin = System.Windows.Media.PenLineJoin.Round, StrokeStartLineCap = System.Windows.Media.PenLineCap.Round, StrokeEndLineCap = System.Windows.Media.PenLineCap.Round,
                    Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center,
                };
                icon.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "MenuItemForeground");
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

        private void PowerTool(string label, string file, bool admin = false)
        {
            MenuItem line = RodaMenuLine(null, AutoTranslate.Text(label));
            line.Click += (s, e) => StartTool(file, admin);
            _powerTools.Items.Add(line);
        }

        // Roda addition (24 Dec 2026, cards 4274A 4285A): Services and Event Viewer open a page of Spoke-Aedilis (the
        // administration tools), or come to the page if the Spoke is already open. The Spoke takes its look and language
        // from Roda's settings file. Where the Spoke is not (RodaPE carries none) or does not start, Windows' own tool opens.
        private void AdminTool(string label, string page, string windowsTool)
        {
            MenuItem line = RodaMenuLine(null, AutoTranslate.Text(label));
            line.Click += (s, e) => StartAdminTool(page, windowsTool);
            _powerTools.Items.Add(line);
        }

        private static void StartAdminTool(string page, string windowsTool)
        {
            var spokes = Roda.MenuBar.Spokes.SpokeManager.Instance;
            var part = spokes.Find("aedilis");
            var place = spokes.PlaceOf(part);
            if (place.There)
            {
                try
                {
                    Process.Start(new ProcessStartInfo(Path.Combine(place.Folder, part.Check), $"{page} --settings \"{RodaPaths.SettingsFile}\"") { UseShellExecute = true, WorkingDirectory = place.Folder });
                    return;
                }
                catch (System.ComponentModel.Win32Exception)
                {
                    // it does not start: Windows' own tool opens below
                }
            }
            StartTool(windowsTool, false);
        }

        private void PowerCommand(string id, string label)
        {
            var info = _commandService.Commands.FirstOrDefault(c => c.Identifier == id);
            if (info == null || !info.IsAvailable) return;
            MenuItem line = RodaMenuLine(null, AutoTranslate.Text(label));
            line.Click += (s, e) => _commandService.InvokeCommand(id);
            _powerTools.Items.Add(line);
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
