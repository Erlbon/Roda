using Roda.Common;
using Roda.Common.Localization;
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using NativeMethods = ManagedShell.Interop.NativeMethods;

namespace Roda.MenuBar
{
    // Roda addition (22 Dec 2026, cards 3986A 3988A 3989B 3990B 3991B 3992A): Roda's own power-user menu, in place of
    // Windows' Win+X menu (which Windows does not show when Roda is the shell). A wide menu in titled boxes, three columns,
    // drawn by MenuBoxes like the Roda menu, so it follows the blur setting; a foot row of the five power actions.
    // It has no word on the bar: an invisible item after the Roda button opens it, from Win+X, a right-click on the Roda
    // button, and the "Power tools" line in the Roda menu's Tools box. The primary screen's bar answers Win+X.
    public partial class MenuBar
    {
        /// <summary>Opens the primary screen's power tools menu; set by that bar.</summary>
        public static Action OpenPowerToolsOnPrimary;

        private MenuItem _powerTools;

        private void setupPowerTools()
        {
            if (_powerTools != null || !(RodaMenu.Parent is Menu left)) return;
            _powerTools = new MenuItem { Name = "PowerToolsMenu", Width = 1, Opacity = 0, IsHitTestVisible = false, Focusable = false };
            MenuBoxes.SetOn(_powerTools, true);
            MenuBoxes.SetColumns(_powerTools, 3);
            MenuBoxes.SetMaxColumns(_powerTools, 3);
            _powerTools.Items.Add(new MenuItem());   // so it opens as a menu; filled on opening
            _powerTools.SubmenuOpened += (s, e) => { if (e.OriginalSource == _powerTools) fillPowerTools(); };
            left.Items.Insert(left.Items.IndexOf(RodaMenu) + 1, _powerTools);

            RodaMenu.PreviewMouseRightButtonUp += (s, e) => { e.Handled = true; openPowerTools(); };
            if (Screen.Primary) OpenPowerToolsOnPrimary = openPowerTools;
        }

        private void openPowerTools()
        {
            NativeMethods.SetForegroundWindow(Handle);
            UnAutoHideBeforeAction(() => _powerTools.IsSubmenuOpen = true);
        }

        private void fillPowerTools()
        {
            _powerTools.Items.Clear();

            _powerTools.Items.Add(RodaMenuTitle("Command line"));
            string terminal = TerminalPath();
            PowerTool("Terminal", terminal);
            PowerTool("Terminal (Admin)", terminal, true);
            PowerTool("Windows PowerShell", "powershell.exe");
            PowerTool("Windows PowerShell (Admin)", "powershell.exe", true);
            PowerTool("Command Prompt", "cmd.exe");
            PowerTool("Command Prompt (Admin)", "cmd.exe", true);

            _powerTools.Items.Add(RodaMenuTitle("Settings and system"));
            PowerTool("Power Options", "powercfg.cpl");
            PowerTool("Control Panel", "control.exe");
            PowerTool("Apps and Features", "appwiz.cpl");
            PowerTool("System", "sysdm.cpl");
            PowerTool("Network Connections", "ncpa.cpl");
            PowerTool("Device Manager", "devmgmt.msc");
            PowerTool("Disk Management", "diskmgmt.msc");
            PowerTool("Services", "services.msc");
            PowerTool("Registry Editor", "regedit.exe");
            PowerTool("Task Scheduler", "taskschd.msc");
            PowerTool("Windows Firewall", "wf.msc");

            _powerTools.Items.Add(RodaMenuTitle("Monitor and manage"));
            PowerCommand("StartTaskManager", "Task Manager");
            PowerTool("Event Viewer", "eventvwr.msc");
            PowerTool("Computer Management", "compmgmt.msc");
            PowerCommand("CheckThisPc", "Check this PC");
            PowerCommand("OpenStartupList", "Startup list");
            PowerCommand("ShowRunDialog", "Run");
            PowerTool("Resource Monitor", "resmon.exe");
            PowerTool("Performance Monitor", "perfmon.msc");
            PowerTool("System Information", "msinfo32.exe");

            var buttons = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var (id, label) in new[] { ("Lock", "Lock"), ("LogOff", "Sign out"), ("Sleep", "Sleep"), ("Restart", "Restart"), ("ShutDown", "Shut down") })
            {
                var info = _commandService.Commands.FirstOrDefault(c => c.Identifier == id);
                if (info == null || !info.IsAvailable) continue;
                var button = new Button { Content = AutoTranslate.Text(label), Padding = new Thickness(12, 3, 12, 3), Margin = new Thickness(0, 0, 6, 0), Style = (Style)FindResource("RodaButton") };
                button.Click += (s, e) => { _powerTools.IsSubmenuOpen = false; _commandService.InvokeCommand(id); };
                buttons.Children.Add(button);
            }
            if (buttons.Children.Count == 0) return;
            var foot = new MenuItem { Header = buttons, StaysOpenOnClick = true, Focusable = false };
            MenuBoxes.SetPlain(foot, true);
            _powerTools.Items.Add(foot);
        }

        private void PowerTool(string label, string file, bool admin = false)
        {
            MenuItem line = RodaMenuLine(null, AutoTranslate.Text(label));
            line.Click += (s, e) => StartTool(file, admin);
            _powerTools.Items.Add(line);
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

        /// <summary>Windows Terminal where it is installed, else PowerShell.</summary>
        private static string TerminalPath()
        {
            string wt = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "WindowsApps", "wt.exe");
            return File.Exists(wt) ? wt : "powershell.exe";
        }
    }
}
