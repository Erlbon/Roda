// Roda addition (21 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree. Desktop build only.
// The word menu "Tasks" on the left of the menu bar, after Machines: a task manager in the Programs menu's form. The panel
// is the content; the reader of the CPU, memory and disk load is held from the moment the menu is on the bar, so the
// graphs already hold the last minute when it opens.
#if !RODAPE
using System.Windows;
using System.Windows.Controls;
using ManagedShell.Common.Helpers;
using Roda.Common;
using Roda.Common.Localization;
using Roda.InfoStamp;

namespace Roda.MenuBar
{
    internal sealed class TaskMenu
    {
        private readonly MenuItem _root;
        private readonly TaskPanel _panel;
        private bool _holding;
        private readonly HotKey _hotKey;

        public MenuItem Root => _root;

        public TaskMenu()
        {
            _root = new MenuItem { Name = "TaskMenu", StaysOpenOnClick = true };
            _root.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);

            // as the Programs menu: one plain line holding the whole panel
            MenuBoxes.SetOn(_root, true);
            _root.SetResourceReference(ItemsControl.ItemContainerStyleProperty, "RodaMenuItemContainerStyle");
            _panel = new TaskPanel(() => { Close(); ShellHelper.StartTaskManager(); }, () => { Close(); TaskWindow.ShowFor(); });
            var host = new MenuItem { StaysOpenOnClick = true, Header = _panel };
            System.Windows.Automation.AutomationProperties.SetName(host, "Tasks");
            MenuBoxes.SetPlain(host, true);
            _root.Items.Add(host);

            // Roda's own key for the window (3173B); Windows may keep Ctrl+Shift+Esc for itself, then the menu's button is the way in
            _hotKey = HotKeyManager.RegisterHotKey(new[] { "Ctrl", "Shift", nameof(System.Windows.Input.Key.Escape) }, _ => TaskWindow.ShowFor(), "Tasks");

            _root.ToolTipOpening += (s, e) =>
            {
                double[] now = LoadBars.Now();
                _root.ToolTip = string.Format(DisplayString.Translate("Tasks: CPU {0}, memory {1}, disk {2}"),
                    TaskPanel.Percent(now[0]), TaskPanel.Percent(now[1]), TaskPanel.Percent(now[2]));
            };
            _root.SubmenuOpened += (s, e) => { if (e.OriginalSource == _root) _panel.Open(); };
            _root.SubmenuClosed += (s, e) => { if (e.OriginalSource == _root) _panel.Close(); };
        }

        /// <summary>On the bar: the load reader runs. Off the bar, or the bar gone: it lets go.</summary>
        public void Hold(bool on)
        {
            if (on == _holding) return;
            _holding = on;
            if (on) SystemLoad.Instance.Acquire(); else SystemLoad.Instance.Release();
        }

        public void Detach()
        {
            Hold(false);
            HotKeyManager.UnregisterHotKey(_hotKey);
            _panel.Close();
        }

        private void Close() => _root.IsSubmenuOpen = false;
    }
}
#endif
