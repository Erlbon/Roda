using System.Windows;
using System.Windows.Controls;

namespace Roda
{
    // Roda addition (7 Dec 2026, 1960C, 2165A, 2166A): the "Feature desktops" tab, after Desktop. The page itself is
    // built in Roda.FeatureDesktops (FeatureDesktopsPage); it is added here in code so SettingsUI.xaml stays as it is.
    // Not in RodaPE, and not when the feature desktops did not start.
    public partial class SettingsUI
    {
        internal TabItem TabFeatureDesktops { get; private set; }

        private void loadFeatureDesktops()
        {
#if !RODAPE
            Roda.FeatureDesktops.FeatureDesktopHost host = Roda.FeatureDesktops.FeatureDesktopHost.Instance;
            if (host == null || !(TabDesktop.Parent is TabControl tabs)) return;
            var page = new Roda.FeatureDesktops.FeatureDesktopsPage(host, TryFindResource("SettingGroupHeader") as Style);
            TabFeatureDesktops = new TabItem { Header = "Rooms", Content = page, Tag = "part", Visibility = Visibility.Collapsed };   // 3010A
            tabs.Items.Insert(tabs.Items.IndexOf(TabDesktop) + 1, TabFeatureDesktops);
#endif
        }
    }
}
