// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// 14 Dec 2026, cards 2851, 2815A, 3056A. Desktop build only (RodaPE never has the developer channel).
// While the developer channel is on, an amber tag with words sits on the menu bar; one click switches the channel off.
#if !RODAPE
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
            var text = new TextBlock { Text = "Developer channel on", Margin = new Thickness(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            text.SetResourceReference(TextBlock.ForegroundProperty, Roda.Common.IconFrame.HasGlyph ? "RodaIconInk" : "RodaBarAmber");   // on a plate the amber is unreadable
            var item = new MenuItem { Header = text, ToolTip = "Any program you run can control Roda through this channel. Click to switch it off." };
            item.SetResourceReference(FrameworkElement.StyleProperty, "RodaMenuItemButtonMenuStyle");
            item.Click += (s, e) => _settings.EnableDeveloperTools = false;

            var menu = new Menu();
            menu.SetResourceReference(FrameworkElement.StyleProperty, "RodaMenuBarMainContainerStyle");
            menu.Items.Add(item);
            var control = new UserControl { Content = menu };
            Roda.Common.FlatMenuButton.Apply(item);

            void Show() => control.Visibility = _settings.EnableDeveloperTools ? Visibility.Visible : Visibility.Collapsed;
            System.ComponentModel.PropertyChangedEventHandler follow = (s, e) =>
            {
                if (e.PropertyName == nameof(Settings.EnableDeveloperTools)) control.Dispatcher.BeginInvoke(new System.Action(Show));
            };
            control.Loaded += (s, e) => { _settings.PropertyChanged += follow; Show(); };
            control.Unloaded += (s, e) => _settings.PropertyChanged -= follow;
            Show();
            return control;
        }
    }
}
#endif
