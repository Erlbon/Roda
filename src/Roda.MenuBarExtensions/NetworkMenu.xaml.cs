// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// Code for the menu-bar network item. The Windows calls are in NetworkService and DriverFinder, the rules in NetworkLogic.

using Roda.ActionCentre;
using Roda.Common;
using Roda.Common.Localization;
using ManagedShell.Common.Logging;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Roda.MenuBarExtensions
{
    public partial class NetworkMenu : UserControl
    {
        private const double Unlit = 0.3;

        private NetworkService _svc;
        private DispatcherTimer _coalesce;
        private System.Net.NetworkInformation.NetworkInterface _ledLink;
        private readonly ActivityLed _sent = new ActivityLed(), _received = new ActivityLed();
        private WifiState _wifi = new WifiState { Availability = WifiAvailability.Error };
        private List<WiredLink> _wired = new List<WiredLink>();
        private InternetCheck _check;
        private WifiNetwork _pending;
        private bool _pendingHidden;
        private bool _checkingInternet;
        private bool _refreshing, _refreshAgain, _busy, _detailsOpen, _filling;
        private bool _hotspotReading, _hotspotSwitching;
        private DateTime _hotspotSince;   // when the switch was flipped, for the seconds beside the wheel
        private bool _listBlocked;   // the last list read was refused (location is off); kept over header-only refreshes

        public NetworkMenu()
        {
            InitializeComponent();
            Roda.Common.PanelColumn.Follow(NetworkMenuItem);   // 2360A (7 Dec 2026): opens in the action centre's column
            airplaneSwitch.Checked += airplaneSwitch_Changed;
            airplaneSwitch.Unchecked += airplaneSwitch_Changed;
            hotspotSwitch.Checked += hotspotSwitch_Changed;
            hotspotSwitch.Unchecked += hotspotSwitch_Changed;
#if !RODAPE
            airplaneSwitch.SetResourceReference(FocusVisualStyleProperty, "RodaSwitchFocus");
            hotspotSwitch.SetResourceReference(FocusVisualStyleProperty, "RodaSwitchFocus");
#endif
        }

        private void UserControl_Loaded(object sender, RoutedEventArgs e)
        {
            if (_svc != null) return;
            _svc = new NetworkService();
            _svc.Changed += Service_Changed;
            // many changes come in a burst (an address, then a gateway, then a scan): read the state once after them
            _coalesce = new DispatcherTimer(TimeSpan.FromMilliseconds(400), DispatcherPriority.Background, Coalesce_Tick, Dispatcher);
            _coalesce.Stop();
            Roda.Common.EverySecond.Start(LedTick_Tick);
            Roda.Common.EverySecond.Start(HotspotTick_Tick);

            btnMore.Visibility = RodaShellRole.IsPE && File.Exists(WifiWindowScript) ? Visibility.Visible : Visibility.Collapsed;
            btnSettings.Visibility = RodaShellRole.IsPE ? Visibility.Collapsed : Visibility.Visible;
            Refresh(false);
        }

        private void UserControl_Unloaded(object sender, RoutedEventArgs e)
        {
            _coalesce?.Stop();
            _coalesce = null;
            Roda.Common.EverySecond.Stop(LedTick_Tick);
            Roda.Common.EverySecond.Stop(HotspotTick_Tick);
            PutLedsOut();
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

        #region Reading and showing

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
                    List<WifiNetwork> nets = null;
                    bool blocked = false;
                    if (withList && wifi.Availability == WifiAvailability.Ok && !wifi.RadioOff)
                        nets = svc.GetNetworks(wifi.InterfaceGuid, out blocked);
                    return (wired, wifi, nets, blocked);
                });
                _wired = r.wired;
                _wifi = r.wifi;
                if (r.nets != null) _listBlocked = r.blocked;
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

        /// <summary>Once a second while the wired icon shows: each LED from its byte counter. A lit one pulses slowly (21 Dec
        /// 2026: held steadily lit, a line in use never moved).</summary>
        private void LedTick_Tick(object sender, EventArgs e)
        {
            if (wiredIcon.Visibility != Visibility.Visible || _ledLink == null)
            {
                PutLedsOut();
                return;
            }
            try
            {
                var stats = _ledLink.GetIPStatistics();
                DateTime now = DateTime.Now;
                Pulse(ledSent, _sent.Read(stats.BytesSent, now));
                Pulse(ledReceived, _received.Read(stats.BytesReceived, now));
            }
            catch (System.Net.NetworkInformation.NetworkInformationException)
            {
                _ledLink = null;   // the adapter went away; the next refresh finds it again
            }
        }

        private static void Pulse(UIElement led, bool lit)
        {
            if (led.HasAnimatedProperties != lit) Roda.Common.EndlessAnimation.Run(led, OpacityProperty, lit ? Roda.ActionCentre.PanelWindow.SlowBlink : null);
        }

        private void PutLedsOut()
        {
            Pulse(ledSent, false);
            Pulse(ledReceived, false);
        }

        private WiredLink WorkingWired => _wired.Count > 0 && _wired[0].Working ? _wired[0] : null;

        /// <summary>The link the top of the dropdown is about: a working wired link, else the Wi-Fi, else a failed wired link.</summary>
        private LinkInfo PrimaryLink
        {
            get
            {
                if (WorkingWired != null) return WorkingWired;
                if (_wifi.Connected && _wifi.Link != null) return _wifi.Link;
                return _wired.Count > 0 ? _wired[0] : null;
            }
        }

        /// <summary>1177A / 1180A: a working wired link wins (the Ethernet icon), then Wi-Fi with its bars, else the crossed-out Wi-Fi.</summary>
        private void ShowIcon()
        {
            WiredLink w = WorkingWired;
            if (w != null)
            {
                if (_ledLink?.Id != w.Id)
                    _ledLink = Array.Find(System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces(), ni => ni.Id == w.Id);
                wiredIcon.Visibility = Visibility.Visible;
                wifiIcon.Visibility = Visibility.Collapsed;
                string wiredTip = $"{w.Label}: {w.Address}";
                if (_wifi.Connected) wiredTip += $"\nWi-Fi: {_wifi.Name}";
                NetworkMenuItem.ToolTip = wiredTip + AutoTranslate.Text("\nClick for networks.");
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
                string wifiTip = _wifi.LocationBlocked ? $"Wi-Fi: {_wifi.Name}" : $"Wi-Fi: {_wifi.Ssid} ({_wifi.Signal}%)";
                if (_wifi.Link?.Address != null) wifiTip += "\n" + _wifi.Link.Address;
                NetworkMenuItem.ToolTip = wifiTip + AutoTranslate.Text("\nClick for networks.");
            }
            else
            {
                arc1.Opacity = arc2.Opacity = arc3.Opacity = Unlit;
                crossLine.Visibility = _wifi.Busy ? Visibility.Collapsed : Visibility.Visible;
                NetworkMenuItem.ToolTip = AutoTranslate.Text(_wifi.Busy ? "Wi-Fi: connecting..." : "Not connected.\nClick for networks.");
            }
        }

        private string InternetText()
        {
            if (_checkingInternet) return "internet: checking...";
            if (_check == null) return null;
            switch (_check.Web)
            {
                case NetworkLogic.WebResult.Ok: return "internet: yes";
                case NetworkLogic.WebResult.SignInPage: return "internet: sign-in page";
                default: return "internet: no";
            }
        }

        private static string Join(params string[] parts)
        {
            List<string> keep = new List<string>();
            foreach (string p in parts) if (!string.IsNullOrEmpty(p)) keep.Add(AutoTranslate.Text(p));   // the line as a whole is in no language table
            return string.Join("  \u00B7  ", keep);
        }

        /// <summary>The top of the dropdown and the wired list.</summary>
        private void ShowTexts()
        {
            WiredLink ww = WorkingWired;
            if (ww != null)
            {
                titleText.Text = AutoTranslate.Text($"{ww.Label}: connected");
                detailText.Text = Join(ww.Address, $"gateway {ww.Gateway}", InternetText());
            }
            else if (_wifi.Connected)
            {
                LinkInfo l = _wifi.Link;
                titleText.Text = $"Wi-Fi: {_wifi.Name}";
                detailText.Text = Join(l?.Address ?? "no address yet", l?.SelfAssigned == true ? "the router did not answer" : null,
                                       l?.Gateway != null ? $"gateway {l.Gateway}" : null, _wifi.LocationBlocked ? null : $"signal {_wifi.Signal}%", InternetText());
            }
            else if (_wired.Count > 0)
            {
                WiredLink f = _wired[0];
                titleText.Text = AutoTranslate.Text($"{f.Label}: no address");
                detailText.Text = Join(f.Address ?? "none", "the router did not answer", InternetText());
            }
            else
            {
                titleText.Text = AutoTranslate.Text(_wifi.Busy ? "Wi-Fi: connecting..." : "Not connected");
                detailText.Text = Join("No wired link and no Wi-Fi network", InternetText());
            }

            // 1192A: where it stops, and the buttons for it
            string diag = _checkingInternet ? null : _check?.Line;
            diagText.Text = diag ?? "";
            diagText.Visibility = string.IsNullOrEmpty(diag) ? Visibility.Collapsed : Visibility.Visible;

            LinkInfo primary = PrimaryLink;
            btnSignIn.Visibility = !_checkingInternet && _check?.Web == NetworkLogic.WebResult.SignInPage ? Visibility.Visible : Visibility.Collapsed;
            btnPublicDns.Visibility = primary != null && !_checkingInternet && _check?.NamesResolve == false && !primary.PublicDnsSet
                ? Visibility.Visible : Visibility.Collapsed;
            btnRouterDns.Visibility = primary != null && primary.PublicDnsSet ? Visibility.Visible : Visibility.Collapsed;

            // 1193A: details, closed by default
            btnDetails.Visibility = primary != null ? Visibility.Visible : Visibility.Collapsed;
            btnDetails.Content = _detailsOpen ? "Hide details" : "Details";
            string more = primary?.DetailsLine();
            moreText.Text = more ?? "";
            moreText.Visibility = _detailsOpen && !string.IsNullOrEmpty(more) ? Visibility.Visible : Visibility.Collapsed;

            // 1190A: each wired link with Renew address, amber when the address failed
            wiredList.Children.Clear();
            foreach (WiredLink w in _wired)
            {
                DockPanel row = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
                Button renew = new Button
                {
                    Content = "Renew address",
                    Tag = w,
                    Margin = new Thickness(6, 0, 0, 0),
                    ToolTip = $"ipconfig /release and /renew for {w.ConnectionName}",
                    Style = (Style)FindResource(w.NoAddress ? "FlyoutButtonHot" : "FlyoutButton")
                };
                renew.Click += RenewWired_Click;
                DockPanel.SetDock(renew, Dock.Right);
                row.Children.Add(renew);
                TextBlock t = new TextBlock { Text = w.Line, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
                t.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");
                t.SetResourceReference(TextBlock.FontFamilyProperty, "GlobalFontFamily");
                row.Children.Add(t);
                wiredList.Children.Add(row);
            }
            wiredSection.Visibility = _wired.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        /// <summary>1180A, 1197A, 1198A: when there is no Wi-Fi to show, the dropdown says which case it is and what to press.</summary>
        private void ShowWifiSection(List<WifiNetwork> nets)
        {
            bool ok = _wifi.Availability == WifiAvailability.Ok;
            btnRescan.Content = ok && !_wifi.RadioOff ? "Rescan" : "Look again";
            btnRescan.ToolTip = ok ? "Look for Wi-Fi networks again" : "Check for a Wi-Fi adapter and the Wi-Fi service again";
            btnDisconnect.Visibility = ok && _wifi.Connected ? Visibility.Visible : Visibility.Collapsed;
            btnNearby.Visibility = ok && !_wifi.RadioOff ? Visibility.Visible : Visibility.Collapsed;
            btnRadioOn.Visibility = Visibility.Collapsed;
            btnFindDriver.Visibility = Visibility.Collapsed;
            btnLocation.Visibility = Visibility.Collapsed;

            // the connected Wi-Fi's own row (1190A)
            if (ok && _wifi.Connected && _wifi.Link != null)
            {
                wifiLinkText.Text = _wifi.Name + ": " + _wifi.Link.AddressText;
                btnRenewWifi.Style = (Style)FindResource(_wifi.Link.NoAddress ? "FlyoutButtonHot" : "FlyoutButton");
                wifiLinkRow.Visibility = Visibility.Visible;
            }
            else wifiLinkRow.Visibility = Visibility.Collapsed;

            string message = null;
            if (!ok)
            {
                message = _wifi.Message ?? "Wi-Fi is not available.";
                if (_wifi.Availability == WifiAvailability.NoAdapter && RodaShellRole.IsPE)
                {
                    message += " It may only be missing its driver.";
                    btnFindDriver.Visibility = Visibility.Visible;
                }
            }
            else if (_wifi.RadioOffHardware)
            {
                message = "Wi-Fi is switched off by the laptop's Wi-Fi key, switch or airplane-mode key. Press the key or slide the switch, then Look again.";
            }
            else if (_wifi.RadioOffSoftware)
            {
                message = "Wi-Fi is switched off in software.";
                btnRadioOn.Visibility = Visibility.Visible;
            }
            else if (_wifi.LocationBlocked || _listBlocked)
            {
                message = NetworkService.LocationBlockedText;
                btnLocation.Visibility = RodaShellRole.IsPE ? Visibility.Collapsed : Visibility.Visible;
            }

            if (message != null)
            {
                wifiMessage.Text = AutoTranslate.Text(message);
                wifiMessage.Visibility = Visibility.Visible;
                wifiActions.Visibility = btnRadioOn.Visibility == Visibility.Visible || btnFindDriver.Visibility == Visibility.Visible
                                         || btnLocation.Visibility == Visibility.Visible
                    ? Visibility.Visible : Visibility.Collapsed;
                lstNetworks.ItemsSource = null;
                lstNetworks.Visibility = Visibility.Collapsed;
                btnHidden.Visibility = Visibility.Collapsed;
                if (!_pendingHidden) HideKeyPanel();
                return;
            }

            wifiActions.Visibility = Visibility.Collapsed;
            lstNetworks.Visibility = Visibility.Visible;
            btnHidden.Visibility = Visibility.Visible;
            if (nets == null)
            {
                // header-only refresh: the list stays as it is; a message from an earlier state (Wi-Fi off) goes
                if (lstNetworks.Items.Count > 0) wifiMessage.Visibility = Visibility.Collapsed;
                else { wifiMessage.Text = AutoTranslate.Text("Looking for networks..."); wifiMessage.Visibility = Visibility.Visible; }
                return;
            }
            lstNetworks.ItemsSource = nets;
            if (nets.Count == 0)
            {
                wifiMessage.Text = AutoTranslate.Text("No Wi-Fi networks found yet. Rescan looks again.");
                wifiMessage.Visibility = Visibility.Visible;
            }
            else wifiMessage.Visibility = Visibility.Collapsed;
        }

        #endregion

        #region Opening, scanning, the internet check

        private void NetworkMenu_SubmenuOpened(object sender, RoutedEventArgs e)
        {
            if (!ReferenceEquals(e.OriginalSource, NetworkMenuItem)) return;
            ShellLogger.Debug("Network: dropdown opening");
            if (!_busy) statusText.Visibility = Visibility.Collapsed;
            if (_pending == null && !_pendingHidden) HideKeyPanel();
            // the list Windows holds already; it scans only on Rescan (the owner, 14 Dec 2026: "we don't have to scan for
            // networks unless we hit a button")
            Refresh(true);
            CheckInternet();
            ShowAirplane(Roda.ActionCentre.AirplaneMode.IsOn() == true);
            UpdateHotspot();
        }

        /// <summary>Puts the switch where airplane mode is; the radios are left alone.</summary>
        internal void ShowAirplane(bool on)
        {
            _filling = true;
            airplaneSwitch.IsChecked = on;
            _filling = false;
        }

        /// <summary>Works airplane mode; a test counts the calls instead.</summary>
        internal Func<bool, bool> SetAirplane = Roda.ActionCentre.AirplaneMode.Set;

        // 3139B: Windows does not document the switch, so when it refuses Windows' own airplane mode page opens
        private void airplaneSwitch_Changed(object sender, RoutedEventArgs e)
        {
            if (_filling) return;
            bool wanted = airplaneSwitch.IsChecked == true;
            if (!SetAirplane(wanted))
            {
                ShowAirplane(!wanted);
                try { Process.Start(new ProcessStartInfo("ms-settings:network-airplanemode") { UseShellExecute = true }); }
                catch (Exception ex) { ShowStatus($"Could not open Windows' airplane mode page: {ex.Message}"); }
            }
        }

        /// <summary>While the dropdown is open: a phone that joins shows at once, and so does Windows turning an unused hotspot off.</summary>
        private void HotspotTick_Tick(object sender, EventArgs e)
        {
            if (_hotspotSwitching) ShowHotspotSeconds();
            else if (NetworkMenuItem.IsSubmenuOpen && hotspotSection.Visibility == Visibility.Visible) UpdateHotspot();
        }

        private void ShowHotspotSeconds() => hotspotSeconds.Text = $"{(int)(DateTime.Now - _hotspotSince).TotalSeconds} s";

        private async void UpdateHotspot()
        {
            if (_hotspotReading || _hotspotSwitching) return;
            _hotspotReading = true;
            HotspotState state = await Task.Run(ReadHotspot);
            _hotspotReading = false;
            if (!_hotspotSwitching) ShowHotspot(state);   // flipped while it was read: the flip shows the state itself
        }

        /// <summary>Puts the switch where the hotspot is, with its name, password and devices; the hotspot is left alone.</summary>
        internal void ShowHotspot(HotspotState state)
        {
            hotspotSection.Visibility = state == null ? Visibility.Collapsed : Visibility.Visible;
            if (state == null) return;
            _filling = true;
            hotspotSwitch.IsChecked = state.On;
            _filling = false;
            hotspotSwitch.IsEnabled = state.On || state.Problem == null;
            hotspotText.Text = state.On
                ? AutoTranslate.Text($"Name: {state.Name}") + "\n" + AutoTranslate.Text($"Password: {state.Password}") + "\n"
                  + AutoTranslate.Text($"{state.Connected} of {state.Most} devices connected")
                : AutoTranslate.Text(state.Problem ?? "");
            hotspotText.Visibility = hotspotText.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            btnHotspotSettings.Visibility = state.On ? Visibility.Visible : Visibility.Collapsed;
        }

        /// <summary>Read and work the hotspot; a test puts its own here.</summary>
        internal Func<HotspotState> ReadHotspot = Hotspot.Read;
        internal Func<bool, Task<string>> SetHotspot = Hotspot.SetAsync;

        private async void hotspotSwitch_Changed(object sender, RoutedEventArgs e)
        {
            if (_filling || _hotspotSwitching) return;
            _hotspotSwitching = true;
            _hotspotSince = DateTime.Now;
            ShowHotspotSeconds();
            hotspotWait.Visibility = Visibility.Visible;
            string problem = await SetHotspot(hotspotSwitch.IsChecked == true);
            HotspotState state = await Task.Run(ReadHotspot);
            _hotspotSwitching = false;
            hotspotWait.Visibility = Visibility.Collapsed;
            ShowHotspot(state);
            ShowStatus(problem);
        }

        private void btnHotspotSettings_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Process.Start(new ProcessStartInfo("ms-settings:network-mobilehotspot") { UseShellExecute = true });
                NetworkMenuItem.IsSubmenuOpen = false;
            }
            catch (Exception ex)
            {
                ShowStatus($"Could not open Windows' network settings: {ex.Message}");
            }
        }

        private void StartScan()
        {
            NetworkService svc = _svc;
            if (svc == null) return;
            Task.Run(() =>
            {
                WifiState s = svc.GetWifiState();
                if (s.Availability == WifiAvailability.Ok && !s.RadioOff) svc.Scan(s.InterfaceGuid);
            });
        }

        /// <summary>1181C / 1192A: once each time the dropdown opens, and after each repair step.</summary>
        private async void CheckInternet()
        {
            if (_checkingInternet) return;
            _checkingInternet = true;
            ShowTexts();
            try { _check = await NetworkService.CheckInternetAsync(PrimaryLink?.Gateway); }
            finally
            {
                _checkingInternet = false;
                ShowTexts();
            }
        }

        #endregion

        #region Joining, the key box, Forget, hidden networks

        private static bool FromButton(object source, DependencyObject stopAt)
        {
            DependencyObject d = source as DependencyObject;
            while (d != null && !ReferenceEquals(d, stopAt))
            {
                if (d is Button) return true;
                d = d is Visual || d is System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
            }
            return false;
        }

        private void NetworkItem_Click(object sender, MouseButtonEventArgs e)
        {
            if (!(sender is ListViewItem item) || !(item.DataContext is WifiNetwork net)) return;
            if (FromButton(e.OriginalSource, item)) return; // the row's Forget button handles its own click
            e.Handled = true;
            Join(net);
        }

        private void NetworkItem_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Enter && e.Key != Key.Space) return;
            if (!(sender is ListViewItem item) || !(item.DataContext is WifiNetwork net)) return;
            if (FromButton(e.OriginalSource, item)) return;
            e.Handled = true;
            Join(net);
        }

        private void Join(WifiNetwork net)
        {
            if (_busy) return;
            if (net.Connected) { ShowStatus($"Connected to {net.Ssid} already."); return; }
            if (!net.CanJoin) { ShowStatus(NetworkLogic.CannotJoinReason(net.Kind)); return; }
            if (NetworkLogic.NeedsKey(net.Kind) && !net.HasProfile) { OpenKeyPanel(net, null, false); return; }
            Connect(net, null, false, false);
        }

        private async void Connect(WifiNetwork net, string key, bool remember, bool hidden)
        {
            NetworkService svc = _svc;
            if (svc == null || _busy) return;
            _busy = true;
            btnConnect.IsEnabled = false;
            ShowStatus($"Connecting to {net.Ssid} ...");
            try
            {
                NetworkService.Result r = await svc.ConnectAsync(_wifi.InterfaceGuid, net, key, remember, hidden);
                ShowStatus(r.Message);
                if (r.AskKey) OpenKeyPanel(net, r.Message, hidden);
                else if (r.Ok) HideKeyPanel();
                if (r.Ok) CheckInternet();
            }
            catch (Exception ex)
            {
                ShellLogger.Error($"Network: connect failed: {ex.Message}");
                ShowStatus($"Could not connect: {ex.Message}");
            }
            finally
            {
                _busy = false;
                btnConnect.IsEnabled = true;
                Refresh(NetworkMenuItem.IsSubmenuOpen);
            }
        }

        private void OpenKeyPanel(WifiNetwork net, string message, bool hidden)
        {
            _pending = net;
            _pendingHidden = hidden;
            namePanel.Visibility = hidden ? Visibility.Visible : Visibility.Collapsed;
            if (hidden && net != null) nameBox.Text = net.Ssid;
            else if (hidden) nameBox.Text = "";
            keyLabel.Text = message ?? (hidden ? "A network that does not broadcast its name:" : $"Key for {net.Ssid}:");
            keyBox.Password = "";
            keyPlain.Text = "";
            chkRemember.IsChecked = false; // 1196A: off by default
            chkRemember.Visibility = RodaShellRole.IsPE && NetworkService.CanRememberOnStick() ? Visibility.Visible : Visibility.Collapsed;
            keyPanel.Visibility = Visibility.Visible;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (!NetworkMenuItem.IsSubmenuOpen) return;
                Control box = hidden && string.IsNullOrEmpty(nameBox.Text) ? nameBox
                            : chkShowKey.IsChecked == true ? (Control)keyPlain : keyBox;
                box.Focusable = true;
                box.Focus();
                Keyboard.Focus(box);
                keyPanel.BringIntoView();
            }), DispatcherPriority.Background);
        }

        private void HideKeyPanel()
        {
            _pending = null;
            _pendingHidden = false;
            keyBox.Password = "";
            keyPlain.Text = "";
            nameBox.Text = "";
            keyPanel.Visibility = Visibility.Collapsed;
        }

        private string TypedKey() => chkShowKey.IsChecked == true ? keyPlain.Text : keyBox.Password;

        private void btnConnect_Click(object sender, RoutedEventArgs e)
        {
            bool remember = chkRemember.Visibility == Visibility.Visible && chkRemember.IsChecked == true;
            if (_pendingHidden)
            {
                // 1195A: name and key typed; no key = an open network
                string name = nameBox.Text.Trim();
                if (name.Length == 0) { ShowStatus("Type the network's name."); return; }
                byte[] bytes = Encoding.UTF8.GetBytes(name);
                if (bytes.Length > 32) { ShowStatus("A Wi-Fi network name is at most 32 bytes long."); return; }
                string key = TypedKey();
                WifiNetwork net = new WifiNetwork
                {
                    Ssid = name,
                    SsidBytes = bytes,
                    Kind = string.IsNullOrEmpty(key) ? WifiKind.Open : WifiKind.Personal
                };
                Connect(net, string.IsNullOrEmpty(key) ? null : key, remember, true);
                return;
            }
            if (_pending == null) return;
            Connect(_pending, TypedKey(), remember, false);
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

        private void btnHidden_Click(object sender, RoutedEventArgs e)
        {
            if (_busy) return;
            OpenKeyPanel(null, null, true);
        }

        private void ForgetButton_Click(object sender, RoutedEventArgs e)
        {
            e.Handled = true;
            if (!((sender as FrameworkElement)?.DataContext is WifiNetwork net) || _svc == null || _busy) return;
            ShowStatus(_svc.Forget(_wifi.InterfaceGuid, net));
            if (ReferenceEquals(_pending, net)) HideKeyPanel();
            Refresh(true);
        }

        private void btnDisconnect_Click(object sender, RoutedEventArgs e)
        {
            NetworkService svc = _svc;
            if (svc == null || _busy) return;
            ShowStatus(svc.Disconnect(_wifi.InterfaceGuid));
            _check = null;
            Refresh(true);
        }

        private void btnRescan_Click(object sender, RoutedEventArgs e)
        {
            // "Look again" too: GetWifiState opens the Wi-Fi service again when it was not there before
            if (!_busy) statusText.Visibility = Visibility.Collapsed;
            Refresh(true);
            StartScan();
            CheckInternet();
        }

        #endregion

        #region Repairs: renew, Repair, DNS, sign-in page, radio, driver

        /// <summary>Runs one slow job off the UI thread with a status line, then reads everything again.</summary>
        private async void RunJob(string startText, Func<string> job, bool recheck = true)
        {
            if (_busy) return;
            _busy = true;
            ShowStatus(startText);
            try
            {
                string result = await Task.Run(job);
                ShowStatus(result);
            }
            catch (Exception ex)
            {
                ShellLogger.Error($"Network: {startText} failed: {ex.Message}");
                ShowStatus(ex.Message);
            }
            finally
            {
                _busy = false;
                Refresh(NetworkMenuItem.IsSubmenuOpen);
                if (recheck) CheckInternet();
            }
        }

        private void RenewWired_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as Button)?.Tag is WiredLink w)
                RunJob("Renewing the address of " + w.ConnectionName + " ...", () => NetworkService.RenewAddress(w));
        }

        private void btnRenewWifi_Click(object sender, RoutedEventArgs e)
        {
            LinkInfo l = _wifi.Link;
            if (l != null) RunJob("Renewing the Wi-Fi address ...", () => NetworkService.RenewAddress(l));
        }

        /// <summary>1191A: flush DNS, renew, rejoin Wi-Fi, check the internet; one line per step.</summary>
        private async void btnRepair_Click(object sender, RoutedEventArgs e)
        {
            NetworkService svc = _svc;
            if (svc == null || _busy) return;
            _busy = true;
            List<string> lines = new List<string>();
            void Step(string s) { lines.Add(s); ShowStatus(string.Join("\n", lines)); }
            try
            {
                LinkInfo primary = PrimaryLink;
                bool wifiPrimary = primary != null && WorkingWired == null && _wifi.Connected;
                WifiState wifi = _wifi;

                Step("Emptying the DNS cache ...");
                lines[lines.Count - 1] = await Task.Run(() => NetworkService.FlushDns());
                ShowStatus(string.Join("\n", lines));

                if (primary != null)
                {
                    Step("Renewing the address of " + primary.ConnectionName + " ...");
                    lines[lines.Count - 1] = await Task.Run(() => NetworkService.RenewAddress(primary));
                    ShowStatus(string.Join("\n", lines));
                }
                if (wifiPrimary)
                {
                    Step("Rejoining " + wifi.Name + " ...");
                    NetworkService.Result r = await Task.Run(() => svc.Rejoin(wifi.InterfaceGuid, wifi.ProfileName, wifi.Ssid));
                    lines[lines.Count - 1] = r.Message;
                    ShowStatus(string.Join("\n", lines));
                }

                Step("Checking the internet ...");
                _checkingInternet = true;
                ShowTexts();
                InternetCheck c = await NetworkService.CheckInternetAsync(PrimaryLink?.Gateway);
                _check = c;
                _checkingInternet = false;
                lines[lines.Count - 1] = c.Ok ? "Internet: yes." : "Internet: still no. " + c.Line;
                ShowStatus(string.Join("\n", lines));
            }
            catch (Exception ex)
            {
                ShellLogger.Error($"Network: repair failed: {ex.Message}");
                Step("Repair stopped: " + ex.Message);
            }
            finally
            {
                _checkingInternet = false;
                _busy = false;
                Refresh(NetworkMenuItem.IsSubmenuOpen);
                ShowTexts();
            }
        }

        private void btnPublicDns_Click(object sender, RoutedEventArgs e)
        {
            LinkInfo l = PrimaryLink;
            if (l != null) RunJob("Setting public DNS on " + l.ConnectionName + " ...", () => NetworkService.SetPublicDns(l, true));
        }

        private void btnRouterDns_Click(object sender, RoutedEventArgs e)
        {
            LinkInfo l = PrimaryLink;
            if (l != null) RunJob("Going back to the router's DNS on " + l.ConnectionName + " ...", () => NetworkService.SetPublicDns(l, false));
        }

        private void btnDetails_Click(object sender, RoutedEventArgs e)
        {
            _detailsOpen = !_detailsOpen;
            ShowTexts();
        }

        /// <summary>1192A: Microsoft's address that a sign-in page catches; the browser shows the sign-in page.</summary>
        private void btnSignIn_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Process.Start(new ProcessStartInfo(NetworkLogic.SignInUrl) { UseShellExecute = true });
                NetworkMenuItem.IsSubmenuOpen = false;
            }
            catch (Exception ex)
            {
                ShellLogger.Info($"Network: no browser for the sign-in page: {ex.Message}");
                ShowStatus($"There is no web browser to open it with. Open {NetworkLogic.SignInUrl} in a browser to sign in.");
            }
        }

        private void btnRadioOn_Click(object sender, RoutedEventArgs e)
        {
            NetworkService svc = _svc;
            Guid g = _wifi.InterfaceGuid;
            if (svc != null) RunJob("Turning Wi-Fi on ...", () => svc.TurnRadioOn(g), false);
        }

        /// <summary>1198A: find a driver for the adapter in the PC's own Windows and load it (RodaPE).</summary>
        private void btnFindDriver_Click(object sender, RoutedEventArgs e)
        {
            RunJob("Looking for a driver in this PC's Windows (this can take a little while) ...", () =>
            {
                DriverFinder.Outcome o = DriverFinder.FindAndLoad();
                if (o.Loaded)
                {
                    System.Threading.Thread.Sleep(3000); // give the adapter a moment to appear
                    o.Lines.Add("Looking again for the Wi-Fi adapter.");
                }
                return o.Text;
            }, false);
        }

        #endregion

        #region Other windows

        /// <summary>Ianitor's Wi-Fi window on the stick (X:\Windows\Web\Ianitor).</summary>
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
                ShowStatus($"Could not open the Wi-Fi window: {ex.Message}");
            }
        }

        /// <summary>3032A: the Wi-Fi scanner in a window of its own.</summary>
        private void btnNearby_Click(object sender, RoutedEventArgs e)
        {
            NetworkMenuItem.IsSubmenuOpen = false;
            WifiScannerWindow.Open();
        }

        private void btnLocation_Click(object sender, RoutedEventArgs e)
        {
            string problem = NetworkService.OpenLocationSettings();
            if (problem == null) NetworkMenuItem.IsSubmenuOpen = false;
            else ShowStatus(problem);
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
                ShowStatus($"Could not open Windows' network settings: {ex.Message}");
            }
        }

        #endregion

        private void ShowStatus(string text)
        {
            statusText.Text = text;
            statusText.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
        }
    }
}
