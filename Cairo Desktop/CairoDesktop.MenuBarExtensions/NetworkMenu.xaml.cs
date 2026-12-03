// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// Code for the menu-bar network item. The Windows calls are in NetworkService, the rules in NetworkLogic.

using CairoDesktop.Common;
using ManagedShell.Common.Logging;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace CairoDesktop.MenuBarExtensions
{
    public partial class NetworkMenu : UserControl
    {
        private const double Unlit = 0.3;

        private NetworkService _svc;
        private DispatcherTimer _coalesce;
        private WifiState _wifi = new WifiState { Availability = WifiAvailability.Error };
        private List<WiredLink> _wired = new List<WiredLink>();
        private WifiNetwork _pending;
        private bool? _internet;
        private bool _checkingInternet;
        private bool _refreshing, _refreshAgain, _connecting;

        public NetworkMenu()
        {
            InitializeComponent();
        }

        private void UserControl_Loaded(object sender, RoutedEventArgs e)
        {
            if (_svc != null) return;
            _svc = new NetworkService();
            _svc.Changed += Service_Changed;
            // many changes come in a burst (an address, then a gateway, then a scan): read the state once after them
            _coalesce = new DispatcherTimer(TimeSpan.FromMilliseconds(400), DispatcherPriority.Background, Coalesce_Tick, Dispatcher);
            _coalesce.Stop();

            btnMore.Visibility = RodaShellRole.IsPE && File.Exists(WifiWindowScript) ? Visibility.Visible : Visibility.Collapsed;
            btnSettings.Visibility = RodaShellRole.IsPE ? Visibility.Collapsed : Visibility.Visible;
            Refresh(false);
        }

        private void UserControl_Unloaded(object sender, RoutedEventArgs e)
        {
            _coalesce?.Stop();
            _coalesce = null;
            if (_svc != null)
            {
                _svc.Changed -= Service_Changed;
                _svc.Dispose();
                _svc = null;
            }
        }

        private void Service_Changed(object sender, EventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (_coalesce == null) return;
                _coalesce.Stop();
                _coalesce.Start();
            }));
        }

        private void Coalesce_Tick(object sender, EventArgs e)
        {
            _coalesce?.Stop();
            Refresh(NetworkMenuItem.IsSubmenuOpen);
        }

        /// <summary>Reads wired links and the Wi-Fi state off the UI thread, then shows them; with the list when the dropdown is open.</summary>
        private async void Refresh(bool withList)
        {
            if (_refreshing) { _refreshAgain = true; return; }
            NetworkService svc = _svc;
            if (svc == null) return;
            _refreshing = true;
            try
            {
                var r = await Task.Run(() =>
                {
                    List<WiredLink> wired = NetworkService.GetWiredLinks();
                    WifiState wifi = svc.GetWifiState();
                    List<WifiNetwork> nets = withList && wifi.Availability == WifiAvailability.Ok ? svc.GetNetworks(wifi.InterfaceGuid) : null;
                    return (wired, wifi, nets);
                });
                _wired = r.wired;
                _wifi = r.wifi;
                ShowIcon();
                ShowTexts();
                ShowWifiSection(r.nets);
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"Network: refresh failed: {ex.Message}");
            }
            finally
            {
                _refreshing = false;
                if (_refreshAgain)
                {
                    _refreshAgain = false;
                    Refresh(NetworkMenuItem.IsSubmenuOpen);
                }
            }
        }

        /// <summary>1177A / 1180A: wired wins (the Ethernet icon), then Wi-Fi with its bars, else the crossed-out Wi-Fi.</summary>
        private void ShowIcon()
        {
            if (_wired.Count > 0)
            {
                wiredIcon.Visibility = Visibility.Visible;
                wifiIcon.Visibility = Visibility.Collapsed;
                WiredLink w = _wired[0];
                NetworkMenuItem.ToolTip = w.Label + ": " + w.Address + (_wifi.Connected ? "\nWi-Fi: " + _wifi.Ssid : "") + "\nClick for networks.";
                return;
            }

            wiredIcon.Visibility = Visibility.Collapsed;
            wifiIcon.Visibility = Visibility.Visible;
            if (_wifi.Connected)
            {
                int bars = NetworkLogic.Bars(_wifi.Signal);
                arc1.Opacity = bars >= 1 ? 1 : Unlit;
                arc2.Opacity = bars >= 2 ? 1 : Unlit;
                arc3.Opacity = bars >= 3 ? 1 : Unlit;
                crossLine.Visibility = Visibility.Collapsed;
                NetworkMenuItem.ToolTip = "Wi-Fi: " + _wifi.Ssid + " (" + _wifi.Signal + "%)" +
                                          (_wifi.Address != null ? "\n" + _wifi.Address : "") + "\nClick for networks.";
            }
            else
            {
                arc1.Opacity = arc2.Opacity = arc3.Opacity = Unlit;
                crossLine.Visibility = _wifi.Busy ? Visibility.Collapsed : Visibility.Visible;
                NetworkMenuItem.ToolTip = _wifi.Busy ? "Wi-Fi: connecting..." : "Not connected.\nClick for networks.";
            }
        }

        private string InternetText()
        {
            if (_checkingInternet) return "internet: checking...";
            if (_internet == true) return "internet: yes";
            if (_internet == false) return "internet: no";
            return null;
        }

        private static string Join(params string[] parts)
        {
            List<string> keep = new List<string>();
            foreach (string p in parts) if (!string.IsNullOrEmpty(p)) keep.Add(p);
            return string.Join("  \u00B7  ", keep);
        }

        /// <summary>The top of the dropdown (1181C: link, address, gateway, internet) and the wired list.</summary>
        private void ShowTexts()
        {
            if (_wired.Count > 0)
            {
                WiredLink w = _wired[0];
                titleText.Text = w.Label + ": connected";
                detailText.Text = Join(w.Address, "gateway " + w.Gateway, InternetText());
            }
            else if (_wifi.Connected)
            {
                titleText.Text = "Wi-Fi: " + _wifi.Ssid;
                detailText.Text = Join(_wifi.Address ?? "no address yet", _wifi.Gateway != null ? "gateway " + _wifi.Gateway : null,
                                       "signal " + _wifi.Signal + "%", InternetText());
            }
            else
            {
                titleText.Text = _wifi.Busy ? "Wi-Fi: connecting..." : "Not connected";
                detailText.Text = Join("No wired link and no Wi-Fi network", InternetText());
            }

            wiredList.Children.Clear();
            foreach (WiredLink w in _wired)
            {
                wiredList.Children.Add(new TextBlock
                {
                    Text = w.Line,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 1, 0, 1)
                });
            }
            foreach (TextBlock t in wiredList.Children)
            {
                t.SetResourceReference(TextBlock.ForegroundProperty, "SearchResultText");
                t.SetResourceReference(TextBlock.FontFamilyProperty, "GlobalFontFamily");
            }
            wiredSection.Visibility = _wired.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        /// <summary>1180A: when there is no Wi-Fi to show, the dropdown says which case it is.</summary>
        private void ShowWifiSection(List<WifiNetwork> nets)
        {
            bool ok = _wifi.Availability == WifiAvailability.Ok;
            btnRescan.Content = ok ? "Rescan" : "Look again";
            btnRescan.ToolTip = ok ? "Look for Wi-Fi networks again" : "Check for a Wi-Fi adapter and the Wi-Fi service again";
            btnDisconnect.Visibility = ok && _wifi.Connected ? Visibility.Visible : Visibility.Collapsed;

            if (!ok)
            {
                wifiMessage.Text = _wifi.Message ?? "Wi-Fi is not available.";
                wifiMessage.Visibility = Visibility.Visible;
                lstNetworks.ItemsSource = null;
                lstNetworks.Visibility = Visibility.Collapsed;
                HideKeyPanel();
                return;
            }

            lstNetworks.Visibility = Visibility.Visible;
            if (nets == null) return; // header-only refresh: the list stays as it is
            lstNetworks.ItemsSource = nets;
            if (nets.Count == 0)
            {
                wifiMessage.Text = "No Wi-Fi networks found yet. Rescan looks again.";
                wifiMessage.Visibility = Visibility.Visible;
            }
            else wifiMessage.Visibility = Visibility.Collapsed;
        }

        private void NetworkMenu_SubmenuOpened(object sender, RoutedEventArgs e)
        {
            if (!ReferenceEquals(e.OriginalSource, NetworkMenuItem)) return;
            ShellLogger.Debug("Network: dropdown opening");
            if (!_connecting) statusText.Visibility = Visibility.Collapsed;
            if (_pending == null) HideKeyPanel();
            Refresh(true);
            StartScan();
            CheckInternet();
        }

        private void StartScan()
        {
            NetworkService svc = _svc;
            if (svc == null) return;
            Task.Run(() =>
            {
                WifiState s = svc.GetWifiState();
                if (s.Availability == WifiAvailability.Ok) svc.Scan(s.InterfaceGuid);
            });
        }

        /// <summary>1181C: once each time the dropdown opens.</summary>
        private async void CheckInternet()
        {
            if (_checkingInternet) return;
            _checkingInternet = true;
            ShowTexts();
            try { _internet = await NetworkService.CheckInternetAsync(); }
            finally
            {
                _checkingInternet = false;
                ShowTexts();
            }
        }

        private void NetworkItem_Click(object sender, MouseButtonEventArgs e)
        {
            if (!(sender is ListViewItem item) || !(item.DataContext is WifiNetwork net)) return;
            e.Handled = true;
            if (_connecting) return;
            if (net.Connected) { ShowStatus("Connected to " + net.Ssid + " already."); return; }
            if (!net.CanJoin) { ShowStatus(NetworkLogic.CannotJoinReason(net.Kind)); return; }
            if (net.Kind == WifiKind.Personal && !net.HasProfile) { OpenKeyPanel(net, null); return; }
            Connect(net, null);
        }

        private async void Connect(WifiNetwork net, string key)
        {
            NetworkService svc = _svc;
            if (svc == null || _connecting) return;
            _connecting = true;
            btnConnect.IsEnabled = false;
            ShowStatus("Connecting to " + net.Ssid + " ...");
            try
            {
                NetworkService.Result r = await svc.ConnectAsync(_wifi.InterfaceGuid, net, key);
                ShowStatus(r.Message);
                if (r.AskKey) OpenKeyPanel(net, r.Message);
                else HideKeyPanel();
                if (r.Ok)
                {
                    _internet = null;
                    CheckInternet();
                }
            }
            catch (Exception ex)
            {
                ShellLogger.Error($"Network: connect failed: {ex.Message}");
                ShowStatus("Could not connect: " + ex.Message);
            }
            finally
            {
                _connecting = false;
                btnConnect.IsEnabled = true;
                Refresh(NetworkMenuItem.IsSubmenuOpen);
            }
        }

        private void OpenKeyPanel(WifiNetwork net, string message)
        {
            _pending = net;
            keyLabel.Text = message ?? ("Key for " + net.Ssid + ":");
            keyBox.Password = "";
            keyPlain.Text = "";
            keyPanel.Visibility = Visibility.Visible;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (!NetworkMenuItem.IsSubmenuOpen) return;
                Control box = chkShowKey.IsChecked == true ? (Control)keyPlain : keyBox;
                box.Focusable = true;
                box.Focus();
                Keyboard.Focus(box);
            }), DispatcherPriority.Background);
        }

        private void HideKeyPanel()
        {
            _pending = null;
            keyBox.Password = "";
            keyPlain.Text = "";
            keyPanel.Visibility = Visibility.Collapsed;
        }

        private string TypedKey() => chkShowKey.IsChecked == true ? keyPlain.Text : keyBox.Password;

        private void btnConnect_Click(object sender, RoutedEventArgs e)
        {
            if (_pending == null) return;
            Connect(_pending, TypedKey());
        }

        private void btnCancelKey_Click(object sender, RoutedEventArgs e)
        {
            HideKeyPanel();
            statusText.Visibility = Visibility.Collapsed;
        }

        private void keyBox_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                btnConnect_Click(sender, e);
                e.Handled = true;
            }
            else if (e.Key == Key.Escape)
            {
                HideKeyPanel();
                e.Handled = true;
            }
        }

        private void chkShowKey_Changed(object sender, RoutedEventArgs e)
        {
            if (keyBox == null || keyPlain == null) return;
            bool show = chkShowKey.IsChecked == true;
            if (show) keyPlain.Text = keyBox.Password;
            else keyBox.Password = keyPlain.Text;
            keyPlain.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            keyBox.Visibility = show ? Visibility.Collapsed : Visibility.Visible;
        }

        private void btnDisconnect_Click(object sender, RoutedEventArgs e)
        {
            NetworkService svc = _svc;
            if (svc == null) return;
            ShowStatus(svc.Disconnect(_wifi.InterfaceGuid));
            _internet = null;
            Refresh(true);
        }

        private void btnRescan_Click(object sender, RoutedEventArgs e)
        {
            // "Look again" too: GetWifiState opens the Wi-Fi service again when it was not there before
            statusText.Visibility = Visibility.Collapsed;
            Refresh(true);
            StartScan();
            CheckInternet();
        }

        /// <summary>Ianitor's Wi-Fi window on the stick (X:\Windows\Web\Ianitor), for Forget and the details (1178B).</summary>
        private static string WifiWindowScript =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Web", "Ianitor", "ianitor-wifi.ps1");

        private void btnMore_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string script = WifiWindowScript;
                string folder = Path.GetDirectoryName(script);
                string sys32 = Environment.GetFolderPath(Environment.SpecialFolder.System);
                string runVbs = Path.Combine(folder, "ianitor-run.vbs");
                ProcessStartInfo psi;
                if (File.Exists(runVbs))
                    // the windowless launcher the Ianitor build uses for its own tools
                    psi = new ProcessStartInfo(Path.Combine(sys32, "wscript.exe"), "//B //NoLogo \"" + runVbs + "\" \"" + script + "\"");
                else
                    psi = new ProcessStartInfo(Path.Combine(sys32, "WindowsPowerShell", "v1.0", "powershell.exe"),
                        "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"" + script + "\"");
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                Process.Start(psi);
                NetworkMenuItem.IsSubmenuOpen = false;
            }
            catch (Exception ex)
            {
                ShellLogger.Error($"Network: could not open the Wi-Fi window: {ex.Message}");
                ShowStatus("Could not open the Wi-Fi window: " + ex.Message);
            }
        }

        private void btnSettings_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Process.Start(new ProcessStartInfo("ms-settings:network-status") { UseShellExecute = true });
                NetworkMenuItem.IsSubmenuOpen = false;
            }
            catch (Exception ex)
            {
                ShowStatus("Could not open Windows' network settings: " + ex.Message);
            }
        }

        private void ShowStatus(string text)
        {
            statusText.Text = text;
            statusText.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
        }
    }
}
