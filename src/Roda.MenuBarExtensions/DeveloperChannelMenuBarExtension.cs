// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// 14 Dec 2026, cards 2851, 2815A, 3056A. Desktop build only (RodaPE never has the developer channel).
// While the developer channel is on, an amber icon pulses slowly on the menu bar
// (21 Dec 2026; it was a tag with words); one click switches the channel off.
#if !RODAPE
using Roda.ActionCentre;
using Roda.Application.Interfaces;
using Roda.Common;
using Roda.Infrastructure.ObjectModel;
using System.Windows;
using System.Windows.Controls;

namespace Roda.MenuBarExtensions
{
    class DeveloperChannelMenuBarExtension : UserControlMenuBarExtension
    {
        private readonly Settings _settings;

        public DeveloperChannelMenuBarExtension(Settings settings) => _settings = settings;

        public override UserControl StartControl(IMenuBar host)
        {
            var icon = BarObjectUi.CreateIcon(StatusIcons.Terminal, 18, "RodaIconAmber");
            var tip = new StackPanel();
            tip.Children.Add(new TextBlock { Text = "Developer channel on", FontWeight = FontWeights.SemiBold });
            tip.Children.Add(new TextBlock { Text = "Any program you run can control Roda through this channel. Click to switch it off." });
            var item = new MenuItem { Header = new Border { Child = icon, Margin = new Thickness(10, 0, 10, 0) }, ToolTip = tip };
            System.Windows.Automation.AutomationProperties.SetName(item, "Developer channel on");
            ToolTipService.SetPlacement(item, System.Windows.Controls.Primitives.PlacementMode.Bottom);
            item.SetResourceReference(FrameworkElement.StyleProperty, "RodaMenuItemButtonMenuStyle");
            item.Click += (s, e) => _settings.EnableDeveloperTools = false;

            var menu = new Menu();
            menu.SetResourceReference(FrameworkElement.StyleProperty, "RodaMenuBarMainContainerStyle");
            menu.Items.Add(item);
            var control = new UserControl { Content = menu };
            Roda.Common.FlatMenuButton.Box(item);

            void Show()
            {
                bool on = _settings.EnableDeveloperTools;
                control.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
                Roda.Common.EndlessAnimation.Run(icon, UIElement.OpacityProperty, on ? PanelWindow.ChannelBlink : null);
            }
            System.ComponentModel.PropertyChangedEventHandler follow = (s, e) =>
            {
                if (e.PropertyName == nameof(Settings.EnableDeveloperTools)) control.Dispatcher.BeginInvoke(new System.Action(Show));
            };
            control.Loaded += (s, e) => { _settings.PropertyChanged += follow; Show(); };
            control.Unloaded += (s, e) => { _settings.PropertyChanged -= follow; Roda.Common.EndlessAnimation.Run(icon, UIElement.OpacityProperty, null); };
            Show();
            return control;
        }
    }
}
#endif
