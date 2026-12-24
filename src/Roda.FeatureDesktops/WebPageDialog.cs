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
            Roda.Common.ButtonLook.Use(this);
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
            // 8 Dec 2026 (Erlend: "Reload for web feature page can't be changed"): greyed while the page opens in the browser,
            // and now it says why, on hover and in the hint below
            const string reloadWhy = "Roda can reload a page only in its own window. Untick \"My browser\" to set Reload.";
            ToolTipService.SetShowOnDisabled(_reload, true);
            void ShowReload()
            {
                bool inBrowser = _browser.IsChecked == true;
                _reload.IsEnabled = !inBrowser;
                _reload.ToolTip = inBrowser ? reloadWhy : null;
            }
            _browser.Checked += (s, e) => ShowReload();   // not Click: a screen reader's toggle raises none
            _browser.Unchecked += (s, e) => ShowReload();
            ShowReload();

            var hint = new TextBlock { Text = "Unticked, the page opens in Roda's own window. Ticked, in your browser's app window.", Opacity = 0.65, TextWrapping = TextWrapping.Wrap, MaxWidth = 440, Margin = new Thickness(0, 2, 0, 0) };
            var reloadHint = new TextBlock { Text = reloadWhy, Opacity = 0.65, TextWrapping = TextWrapping.Wrap, MaxWidth = 440, Margin = new Thickness(0, 2, 0, 0) };
            reloadHint.Visibility = _browser.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            _browser.Checked += (s, e) => reloadHint.Visibility = Visibility.Visible;
            _browser.Unchecked += (s, e) => reloadHint.Visibility = Visibility.Collapsed;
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
            under.Children.Add(reloadHint);
            under.Children.Add(_error);
            under.Children.Add(buttons);
            outer.Children.Add(under);
            Content = outer;
            Loaded += (s, e) => { _address.Focus(); Keyboard.Focus(_address); _address.SelectAll(); };
        }

        private bool _checking;

        private async void Done()
        {
            // 12 Dec 2026, card 2833: an async void's error goes to nobody, so it has its own guard; the dialog stays
            // open and usable
            try { await DoneCore(); }
            catch (System.Exception ex)
            {
                _checking = false;
                System.Diagnostics.Trace.WriteLine("Web page dialog: " + ex);
            }
        }

        private async System.Threading.Tasks.Task DoneCore()
        {
            if (_checking) return;
            string address = WebRules.Normalise(_address.Text);
            if (address == null)
            {
                ShowError("That is not a web address. Type one like grafana.home/d/house or https://yr.no.");
                return;
            }

            // 8 Dec 2026: a bare name ("vg") is kept only when it is a machine on this network; otherwise the whole
            // name is looked for (vg.no, vg.com) and offered, never saved as http://vg/
            string bare = WebRules.BareHostToCheck(address);
            if (bare != null)
            {
                _checking = true;
                ShowError($"Looking for \"{bare}\"...", checking: true);
                (bool onNetwork, string found) = await LookUpAsync(bare);
                _checking = false;
                if (!onNetwork)
                {
                    if (found != null)
                    {
                        _address.Text = WebRules.WithHost(address, found) ?? found;
                        ShowError($"There is no \"{bare}\" on your network. Did you mean {found}? It is filled in above: press OK to use it.");
                    }
                    else
                    {
                        ShowError($"There is no \"{bare}\" on your network or the internet. Type the whole address, like vg.no or https://yr.no.");
                    }
                    return;
                }
                _error.Visibility = Visibility.Collapsed;
            }

            if (!IsVisible) return;   // Cancel closed the dialog during the name check: the page must stay as it was
            _page.Address = address;
            _page.Name = string.IsNullOrWhiteSpace(_name.Text) ? null : _name.Text.Trim();
            _page.InBrowser = _browser.IsChecked == true;
            _page.ReloadMinutes = _reload.SelectedItem is ComboBoxItem item && item.Tag is int m && !_page.InBrowser ? m : 0;
            DialogResult = true;
        }

        private void ShowError(string text, bool checking = false)
        {
            _error.Text = text;
            _error.Foreground = checking ? System.Windows.SystemColors.GrayTextBrush : System.Windows.Media.Brushes.Firebrick;
            _error.Visibility = Visibility.Visible;
        }

        /// <summary>Whether a bare name ("vg") is a machine Windows can find, and if not, the site it is short for (vg.no,
        /// vg.com), or null.</summary>
        public static async System.Threading.Tasks.Task<(bool OnNetwork, string Found)> LookUpAsync(string bare)
        {
            if (await Resolves(bare)) return (true, null);
            foreach (string guess in WebRules.FullNameGuesses(bare, System.Globalization.RegionInfo.CurrentRegion.TwoLetterISORegionName))
                if (await Resolves(guess)) return (false, guess);
            return (false, null);
        }

        /// <summary>Whether Windows can find the name (on the network or the internet), within three seconds.</summary>
        public static async System.Threading.Tasks.Task<bool> Resolves(string host)
        {
            try
            {
                var lookup = System.Net.Dns.GetHostAddressesAsync(host);
                if (await System.Threading.Tasks.Task.WhenAny(lookup, System.Threading.Tasks.Task.Delay(3000)) != lookup) return false;
                return lookup.Result.Length > 0;
            }
            catch (System.Exception) { return false; }
        }
    }
}
#endif
