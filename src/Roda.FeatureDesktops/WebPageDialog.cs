// Roda addition (new file, 7 Dec 2026, 2276A, 2282B, 2283B). Licensed under the Apache License 2.0.
// The small box for adding a page to a Web page desktop or changing one, the same from Settings and from the bar's
// menu: address, name on the bar, "My browser (my sign-ins and extensions)" and "Reload every". Not in RodaPE.

#if !RODAPE
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Roda.FeatureDesktops
{
    public sealed class WebPageDialog : Window
    {
        private readonly WebPage _page;
        private readonly TextBox _address = new TextBox { Width = 320 };
        private readonly TextBox _name = new TextBox { Width = 320 };
        private readonly CheckBox _browser = new CheckBox { Content = "My browser (my sign-ins and extensions)" };
        private readonly ComboBox _reload = new ComboBox { Width = 160 };
        private readonly TextBlock _error = new TextBlock { Foreground = System.Windows.Media.Brushes.Firebrick, Visibility = Visibility.Collapsed, Margin = new Thickness(0, 6, 0, 0) };

        public WebPageDialog(WebPage page, string title)
        {
            _page = page;
            Title = title;
            SizeToContent = SizeToContent.WidthAndHeight;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ShowInTaskbar = false;
            Topmost = true;

            var grid = new Grid { Margin = new Thickness(14) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            int row = 0;
            void Row(string label, UIElement value)
            {
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var l = new TextBlock { Text = label, Margin = new Thickness(0, 4, 12, 4), VerticalAlignment = VerticalAlignment.Center };
                Grid.SetRow(l, row);
                grid.Children.Add(l);
                if (value is FrameworkElement fe) { fe.Margin = new Thickness(0, 4, 0, 4); fe.HorizontalAlignment = HorizontalAlignment.Left; }
                Grid.SetRow(value, row);
                Grid.SetColumn(value, 1);
                grid.Children.Add(value);
                row++;
            }

            _address.Text = page.Address ?? "";
            _name.Text = page.Name ?? "";
            _browser.IsChecked = page.InBrowser;
            foreach (int m in WebRules.ReloadChoices) _reload.Items.Add(new ComboBoxItem { Content = WebRules.ReloadText(m), Tag = m });
            _reload.SelectedIndex = System.Math.Max(0, WebRules.ReloadChoices.ToList().IndexOf(page.ReloadMinutes));

            Row("Address", _address);
            Row("Name on the bar", _name);
            Row("Open it in", _browser);
            Row("Reload", _reload);
            _browser.Click += (s, e) => _reload.IsEnabled = _browser.IsChecked != true;
            _reload.IsEnabled = !page.InBrowser;

            var hint = new TextBlock { Text = "Unticked, the page opens in Roda's own window. Ticked, in your browser's app window.", Opacity = 0.65, TextWrapping = TextWrapping.Wrap, MaxWidth = 440, Margin = new Thickness(0, 2, 0, 0) };
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
            var ok = new Button { Content = "OK", IsDefault = true, MinWidth = 80, Margin = new Thickness(0, 0, 8, 0) };
            var cancel = new Button { Content = "Cancel", IsCancel = true, MinWidth = 80 };
            ok.Click += (s, e) => Done();
            buttons.Children.Add(ok);
            buttons.Children.Add(cancel);

            var outer = new StackPanel { Margin = new Thickness(0, 0, 0, 14) };
            outer.Children.Add(grid);
            var under = new StackPanel { Margin = new Thickness(14, 0, 14, 0) };
            under.Children.Add(hint);
            under.Children.Add(_error);
            under.Children.Add(buttons);
            outer.Children.Add(under);
            Content = outer;
            Loaded += (s, e) => { _address.Focus(); Keyboard.Focus(_address); _address.SelectAll(); };
        }

        private void Done()
        {
            string address = WebRules.Normalise(_address.Text);
            if (address == null)
            {
                _error.Text = "That is not a web address. Type one like grafana.home/d/house or https://yr.no.";
                _error.Visibility = Visibility.Visible;
                return;
            }
            _page.Address = address;
            _page.Name = string.IsNullOrWhiteSpace(_name.Text) ? null : _name.Text.Trim();
            _page.InBrowser = _browser.IsChecked == true;
            _page.ReloadMinutes = _reload.SelectedItem is ComboBoxItem item && item.Tag is int m && !_page.InBrowser ? m : 0;
            DialogResult = true;
        }
    }
}
#endif
