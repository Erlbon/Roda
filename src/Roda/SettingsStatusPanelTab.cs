using System.Windows;
using System.Windows.Controls;

namespace Roda
{
    // Roda addition (9 Dec 2026, Erlend: "we need a separate side panel menu"): the "Status panel" page, after Menu Bar.
    // The lines for the status panel's big clock (2548C), faces (2554A-2557A) and task list (2550A) used to sit in the
    // Menu Bar page's Clock group, where nobody looked for them. The page is built in code (the lines are in
    // SettingsClockPanel.cs: buildBigClock, buildTasksFile), so SettingsUI.xaml stays as it is.
    // 10 Dec 2026 (2641A): the whole Clock group (format ticks, faces, counts, world clocks, working day, calendar files,
    // checks, timer buttons) moved here from the Menu Bar page, under a "Clock" heading, since the menu bar clock is
    // retired into the status panel's block; the block's "Clock settings..." opens this page.
    public partial class SettingsUI
    {
        private readonly StackPanel pnlStatus = new StackPanel { Orientation = Orientation.Vertical };
        private readonly StackPanel pnlClock = new StackPanel { Orientation = Orientation.Vertical };

        internal TabItem TabStatusPanel { get; private set; }

        private void loadStatusPanelTab()
        {
            if (!(TabMenuBar.Parent is TabControl tabs)) return;
            buildBigClock();
            var heading = new TextBlock { Text = "Clock" };
            heading.SetResourceReference(StyleProperty, "SettingGroupHeader");
            pnlStatus.Children.Add(heading);
            pnlStatus.Children.Add(pnlClock);
            TabStatusPanel = new TabItem { Header = "Status panel", Content = new ScrollViewer { Content = pnlStatus, VerticalScrollBarVisibility = ScrollBarVisibility.Auto } };
            tabs.Items.Insert(tabs.Items.IndexOf(TabMenuBar) + 1, TabStatusPanel);
        }
    }
}
