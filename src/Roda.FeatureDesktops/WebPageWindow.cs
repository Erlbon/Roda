// Roda addition (new file, 7 Dec 2026, 1966D, 1991B, 2275B-2285B). Licensed under the Apache License 2.0.
// Roda's own web window: one page of a Web page desktop, with Edge's web engine (WebView2), no frame, no address bar
// or tabs. All of Roda's pages share one engine and one profile in Roda's own folder (1991B, 2278A). Links to other
// sites open in the browser (2280B), downloads too (2285B). A page that cannot be reached shows Roda's own quiet page
// and tries again every 30 seconds (2281A); it may be reloaded on a timer (2282B). A site's question for the camera,
// microphone, location or notifications is asked in a strip at the top and remembered for the site (2284A). Pages not
// seen ask the engine to use less memory; they are never frozen (1991B). Not in RodaPE.

#if !RODAPE
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ManagedShell.Common.Logging;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace Roda.FeatureDesktops
{
    public sealed class WebPageWindow : Window
    {
        private static Task<CoreWebView2Environment> _environment;

        /// <summary>2278A: one engine and one profile for all of Roda's web pages, kept in Roda's own folder.</summary>
        public static string DataFolder => Roda.Places.RodaFolder.Web;

        internal static Task<CoreWebView2Environment> Engine()
        {
            if (_environment != null && (_environment.IsFaulted || _environment.IsCanceled))
                _environment = null;
            return _environment ??= CoreWebView2Environment.CreateAsync(null, DataFolder, new CoreWebView2EnvironmentOptions());
        }

        private readonly WebView2 _view = new WebView2();
        private readonly Grid _offline = new Grid { Visibility = Visibility.Collapsed };
        private readonly TextBlock _offlineTitle = new TextBlock { FontSize = Roda.Common.RodaFonts.MediumTitleSize, HorizontalAlignment = HorizontalAlignment.Center };
        private readonly TextBlock _offlineReason = new TextBlock { FontSize = Roda.Common.RodaFonts.MediumSize, Opacity = 0.7, HorizontalAlignment = HorizontalAlignment.Center, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, Margin = new Thickness(20, 6, 20, 12) };
        private readonly Border _askStrip = new Border { Visibility = Visibility.Collapsed, Padding = new Thickness(10, 5, 10, 5) };
        private readonly TextBlock _askText = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
        private readonly Queue<CoreWebView2PermissionRequestedEventArgs> _asks = new Queue<CoreWebView2PermissionRequestedEventArgs>();
        private CoreWebView2Deferral _askDeferral;
        private readonly DispatcherTimer _retry = new DispatcherTimer { Interval = WebRules.RetryAfter };
        private readonly DispatcherTimer _reload = new DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };
        private DateTime _lastLoaded = DateTime.Now;
        private string _going;   // where the window last set out to go
        private bool _seen = true;
        private bool _closed;

        public WebPage Page { get; }

        /// <summary>The site's icon changed (for the bar).</summary>
        public event Action<WebPageWindow> IconChanged;

        /// <summary>Ctrl and the mouse wheel changed the zoom; the host saves it with the page.</summary>
        public event Action<WebPageWindow> ZoomChanged;

        /// <summary>Whether the page could not be reached last time (the bar's hover line says so).</summary>
        public bool Unreachable { get; private set; }

        public ImageSource SiteIcon { get; private set; }

        public IntPtr Handle => new WindowInteropHelper(this).Handle;

        /// <param name="alone">3911A: a web app opened from the Programs menu, in a window of its own with Roda's frame,
        /// not placed by a feature screen's layout.</param>
        public WebPageWindow(WebPage page, bool alone = false)
        {
            Page = page;
            Title = page.Shown;
            Roda.Common.ButtonLook.Use(this);
            ShowInTaskbar = true;
            if (alone)
            {
                SetResourceReference(StyleProperty, "RodaWindow");
                Width = 1100;
                Height = 760;
                WindowStartupLocation = WindowStartupLocation.CenterScreen;
            }
            else
            {
                WindowStyle = WindowStyle.None;   // 1938D: no frame on a feature screen
                ResizeMode = ResizeMode.NoResize;
                ShowActivated = false;
                WindowStartupLocation = WindowStartupLocation.Manual;
                Width = 800;
                Height = 600;
            }
            var field = new SolidColorBrush(Color.FromRgb(0x0e, 0x14, 0x28));
            field.Freeze();
            Background = field;

            // the question strip (2284A) on top, the page under it; Roda's quiet page takes the page's place (a WPF
            // element cannot lie over the engine's window, so the engine is hidden while it shows)
            var root = new DockPanel { LastChildFill = true };
            _askStrip.Background = new SolidColorBrush(Color.FromRgb(0x2a, 0x3a, 0x66));
            var askRow = new StackPanel { Orientation = Orientation.Horizontal };
            _askText.Foreground = Brushes.White;
            askRow.Children.Add(_askText);
            askRow.Children.Add(StripButton("Allow", () => Answer(CoreWebView2PermissionState.Allow)));
            askRow.Children.Add(StripButton("Block", () => Answer(CoreWebView2PermissionState.Deny)));
            _askStrip.Child = askRow;
            DockPanel.SetDock(_askStrip, Dock.Top);
            root.Children.Add(_askStrip);

            var middle = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            _offlineTitle.Foreground = new SolidColorBrush(Color.FromRgb(0xe8, 0xec, 0xf6));
            _offlineReason.Foreground = new SolidColorBrush(Color.FromRgb(0x9a, 0xa6, 0xc4));
            middle.Children.Add(_offlineTitle);
            middle.Children.Add(_offlineReason);
            var tryNow = new Button { Content = "Try now", Padding = new Thickness(14, 3, 14, 3), HorizontalAlignment = HorizontalAlignment.Center };
            tryNow.Click += (s, e) => TryAgain();
            middle.Children.Add(tryNow);
            _offline.Children.Add(middle);

            var stack = new Grid();
            stack.Children.Add(_view);
            stack.Children.Add(_offline);
            root.Children.Add(stack);
            if (alone) root.Margin = new Thickness(6, 0, 6, 6);   // the engine's window would lie over the edges that resize
            Content = root;

            _retry.Tick += (s, e) => TryAgain();
            _reload.Tick += async (s, e) => await ReloadIfDue();
            Loaded += async (s, e) => await StartEngine();
            Closed += (s, e) =>
            {
                _closed = true;
                _retry.Stop();
                _reload.Stop();
                try { _askDeferral?.Complete(); } catch { }
                _askDeferral = null;
                _asks.Clear();
                try { _view.Dispose(); } catch { }
            };
        }

        private static Button StripButton(string text, Action click)
        {
            var b = new Button { Content = text, Padding = new Thickness(12, 1, 12, 1), Margin = new Thickness(0, 0, 6, 0) };
            b.Click += (s, e) => click();
            return b;
        }

        private async Task StartEngine()
        {
            try
            {
                CoreWebView2Environment env = await Engine();
                if (_closed) return;
                await _view.EnsureCoreWebView2Async(env);
                if (_closed) return;
            }
            catch (Exception ex)
            {
                if (_environment != null && (_environment.IsFaulted || _environment.IsCanceled))
                    _environment = null;
                if (_closed) return;
                ShellLogger.Warning("Web page: no engine: " + ex.Message);
                ShowOffline($"{Page.Shown} cannot be shown", $"Edge's web engine (WebView2) could not be started: {ex.Message}", retry: false);
                return;
            }
            if (_closed || _view.CoreWebView2 == null) return;
            CoreWebView2 core = _view.CoreWebView2;
            core.Settings.IsStatusBarEnabled = false;
            core.NavigationStarting += OnNavigationStarting;
            core.NavigationCompleted += OnNavigationCompleted;
            core.NewWindowRequested += OnNewWindowRequested;
            core.DownloadStarting += OnDownloadStarting;
            core.PermissionRequested += OnPermissionRequested;
            core.ContextMenuRequested += OnContextMenuRequested;
            core.FaviconChanged += async (s, e) => await ReadIcon();
            core.ProcessFailed += (s, e) => { ShellLogger.Warning("Web page: engine process failed: " + e.ProcessFailedKind); TryAgainSoon(); };
            _view.ZoomFactor = Page.Zoom > 0.2 && Page.Zoom < 5 ? Page.Zoom : 1.0;
            _view.ZoomFactorChanged += (s, e) => { Page.Zoom = Math.Round(_view.ZoomFactor, 2); ZoomChanged?.Invoke(this); };
            SetSeen(_seen);
            Go(Page.Address);
            if (Page.ReloadMinutes > 0) _reload.Start();
        }

        private void Go(string address)
        {
            if (_view.CoreWebView2 == null || string.IsNullOrEmpty(address)) return;
            _going = address;
            try { _view.CoreWebView2.Navigate(address); }
            catch (Exception ex) { ShowOffline($"{Page.Shown} cannot be shown", ex.Message, retry: false); }
        }

        #region Going places (2280B, 2285B)

        private void OnNavigationStarting(object sender, CoreWebView2NavigationStartingEventArgs e)
        {
            if (WebRules.Decide(Page.Address, e.Uri, e.IsUserInitiated, e.IsRedirected) == LinkVerdict.ToBrowser)
            {
                e.Cancel = true;
                OpenElsewhere(e.Uri);
                return;
            }
            _going = e.Uri;
        }

        private void OnNewWindowRequested(object sender, CoreWebView2NewWindowRequestedEventArgs e)
        {
            // a sign-in window talks back to the page that opened it: the engine opens it as its own small window
            if (WebRules.DecideNewWindow(e.Uri) == LinkVerdict.Stay) return;
            e.Handled = true;
            if (e.IsUserInitiated) OpenElsewhere(e.Uri);
        }

        private void OnDownloadStarting(object sender, CoreWebView2DownloadStartingEventArgs e)
        {
            // 2285B: the browser downloads it, by its own rules (and Accipio's)
            e.Cancel = true;
            e.Handled = true;
            OpenElsewhere(e.DownloadOperation.Uri);
        }

        /// <summary>The default browser (or mail client for mailto:) opens it; unsafe URI schemes are refused.</summary>
        public static void OpenElsewhere(string address)
        {
            if (string.IsNullOrEmpty(address) || !WebRules.IsSafeExternalScheme(address)) return;
            try
            {
                using Process p = Process.Start(new ProcessStartInfo(address) { UseShellExecute = true });
            }
            catch (Exception ex) { ShellLogger.Warning("Web page: a link did not open: " + ex.Message); }
        }

        #endregion

        #region Unreachable (2281A) and reloads (2282B)

        private void OnNavigationCompleted(object sender, CoreWebView2NavigationCompletedEventArgs e)
        {
            if (e.IsSuccess)
            {
                _lastLoaded = DateTime.Now;
                HideOffline();
                return;
            }
            switch (e.WebErrorStatus)
            {
                case CoreWebView2WebErrorStatus.OperationCanceled:
                    return;   // a link sent to the browser, or the page stopped itself
                case CoreWebView2WebErrorStatus.Unknown when e.HttpStatusCode > 0:
                    // the site answered with an error page of its own: shown as it is; a server fault is tried again
                    if (e.HttpStatusCode >= 500) TryAgainSoon();
                    return;
                // Unknown with no answer at all: a refused connection comes back so (trace, live test 7 Dec 2026)
            }
            string host = WebRules.HostOf(_going ?? Page.Address) ?? Page.Address;
            // two whole lines, so Roda's translation finds each
            ShowOffline($"{Page.Shown} cannot be reached",
                Reason(e.WebErrorStatus, host) + "\n" + $"Trying again every {(int)WebRules.RetryAfter.TotalSeconds} seconds.", retry: true);
        }

        public static string Reason(CoreWebView2WebErrorStatus s, string host) => s switch
        {
            CoreWebView2WebErrorStatus.HostNameNotResolved => $"{host}: the name was not found.",
            CoreWebView2WebErrorStatus.CannotConnect or CoreWebView2WebErrorStatus.ServerUnreachable => $"{host}: no answer.",
            CoreWebView2WebErrorStatus.Timeout => $"{host}: no answer in time.",
            CoreWebView2WebErrorStatus.Disconnected => $"{host}: no network.",
            CoreWebView2WebErrorStatus.Unknown => $"{host}: no answer.",   // a refused connection (a server that is down)
            CoreWebView2WebErrorStatus.ConnectionAborted or CoreWebView2WebErrorStatus.ConnectionReset => $"{host}: the connection broke.",
            CoreWebView2WebErrorStatus.CertificateCommonNameIsIncorrect or CoreWebView2WebErrorStatus.CertificateExpired
                or CoreWebView2WebErrorStatus.ClientCertificateContainsErrors or CoreWebView2WebErrorStatus.CertificateRevoked
                or CoreWebView2WebErrorStatus.CertificateIsInvalid => $"{host}: its certificate is not valid.",
            _ => $"{host}: it did not load ({s}).",
        };

        private void ShowOffline(string title, string reason, bool retry)
        {
            Unreachable = true;
            _offlineTitle.Text = title;
            _offlineReason.Text = reason;
            _offline.Visibility = Visibility.Visible;
            _view.Visibility = Visibility.Hidden;
            if (retry) TryAgainSoon();
        }

        private void HideOffline()
        {
            Unreachable = false;
            _retry.Stop();
            _offline.Visibility = Visibility.Collapsed;
            _view.Visibility = Visibility.Visible;
        }

        private void TryAgainSoon()
        {
            _retry.Stop();
            _retry.Start();
        }

        private void TryAgain()
        {
            _retry.Stop();
            if (_view.CoreWebView2 == null) { _ = StartEngine(); return; }
            Go(Unreachable ? (_going ?? Page.Address) : Page.Address);
        }

        /// <summary>The reload interval changed on the page (Settings or the bar's menu).</summary>
        public void ReloadSettingChanged()
        {
            if (Page.ReloadMinutes > 0) _reload.Start(); else _reload.Stop();
        }

        private async Task ReloadIfDue()
        {
            if (_view.CoreWebView2 == null || Unreachable) return;
            bool typing = false;
            if (IsActive)
            {
                try
                {
                    string r = await _view.CoreWebView2.ExecuteScriptAsync(
                        "(function(){var e=document.activeElement;return !!e&&(e.isContentEditable||/^(INPUT|TEXTAREA|SELECT)$/.test(e.tagName));})()");
                    typing = r == "true";
                }
                catch (Exception ex) { ShellLogger.Warning("Web page: typing check: " + ex.Message); }
            }
            if (WebRules.ReloadDue(Page.ReloadMinutes, _lastLoaded, DateTime.Now, typing)) Reload();
        }

        #endregion

        #region For the bar (2279A)

        public void Back()
        {
            if (_view.CoreWebView2 == null) return;
            if (_view.CoreWebView2.CanGoBack) _view.CoreWebView2.GoBack();
            else if (!string.Equals(_view.CoreWebView2.Source, Page.Address, StringComparison.OrdinalIgnoreCase)) Go(Page.Address);
        }

        public void Reload()
        {
            _lastLoaded = DateTime.Now;
            if (_view.CoreWebView2 == null || Unreachable) { TryAgain(); return; }
            _view.CoreWebView2.Reload();
        }

        /// <summary>The address now (it may have moved on from the page's own).</summary>
        public string Address => _view.CoreWebView2?.Source ?? Page.Address;

        /// <summary>The page was changed in Settings or from the bar: name, address, reload.</summary>
        public void PageChanged(bool addressChanged)
        {
            Title = Page.Shown;
            ReloadSettingChanged();
            if (addressChanged) Go(Page.Address);
        }

        /// <summary>1991B: a page not seen asks the engine to use less memory; it is never frozen.</summary>
        public void SetSeen(bool seen)
        {
            _seen = seen;
            if (_view.CoreWebView2 == null) return;
            try { _view.CoreWebView2.MemoryUsageTargetLevel = seen ? CoreWebView2MemoryUsageTargetLevel.Normal : CoreWebView2MemoryUsageTargetLevel.Low; }
            catch (Exception ex) { ShellLogger.Warning("Web page: memory level: " + ex.Message); }
        }

        public bool Seen => _seen;

        private async Task ReadIcon()
        {
            try
            {
                using Stream png = await _view.CoreWebView2.GetFaviconAsync(CoreWebView2FaviconImageFormat.Png);
                if (png == null || png.Length == 0) return;
                var img = new BitmapImage();
                img.BeginInit();
                img.CacheOption = BitmapCacheOption.OnLoad;
                img.StreamSource = png;
                img.DecodePixelWidth = 32;
                img.EndInit();
                img.Freeze();
                SiteIcon = img;
                IconChanged?.Invoke(this);
            }
            catch (Exception ex) { ShellLogger.Warning("Web page: icon: " + ex.Message); }
        }

        #endregion

        #region Questions from the site (2284A)

        private void OnPermissionRequested(object sender, CoreWebView2PermissionRequestedEventArgs e)
        {
            if (e.State != CoreWebView2PermissionState.Default) return;   // answered before, remembered for the site
            e.SavesInProfile = true;
            if (_askDeferral == null)
            {
                _askDeferral = e.GetDeferral();
                ShowAsk(e);
            }
            else _asks.Enqueue(e);
        }

        private CoreWebView2PermissionRequestedEventArgs _asking;

        private void ShowAsk(CoreWebView2PermissionRequestedEventArgs e)
        {
            _asking = e;
            _askText.Text = AskText(WebRules.HostOf(e.Uri) ?? e.Uri, e.PermissionKind);
            _askStrip.Visibility = Visibility.Visible;
        }

        /// <summary>The strip's question, a whole sentence for each kind, so Roda's translation finds it.</summary>
        public static string AskText(string site, CoreWebView2PermissionKind k) => k switch
        {
            CoreWebView2PermissionKind.Camera => $"{site} wants to use your camera.",
            CoreWebView2PermissionKind.Microphone => $"{site} wants to use your microphone.",
            CoreWebView2PermissionKind.Geolocation => $"{site} wants to know your location.",
            CoreWebView2PermissionKind.Notifications => $"{site} wants to show notifications.",
            CoreWebView2PermissionKind.ClipboardRead => $"{site} wants to read the clipboard.",
            _ => $"{site} asks for {k}.",
        };

        private void Answer(CoreWebView2PermissionState state)
        {
            if (_asking == null) return;
            _asking.State = state;
            _asking.Handled = true;
            CoreWebView2Deferral d = _askDeferral;
            _askDeferral = null;
            _asking = null;
            _askStrip.Visibility = Visibility.Collapsed;
            try { d?.Complete(); } catch (Exception ex) { ShellLogger.Warning("Web page: answer: " + ex.Message); }
            if (_asks.Count > 0)
            {
                CoreWebView2PermissionRequestedEventArgs next = _asks.Dequeue();
                try { _askDeferral = next.GetDeferral(); ShowAsk(next); }
                catch (Exception ex) { ShellLogger.Warning("Web page: next question: " + ex.Message); }
            }
        }

        public static string KindWords(CoreWebView2PermissionKind k) => k switch
        {
            CoreWebView2PermissionKind.Camera => "camera",
            CoreWebView2PermissionKind.Microphone => "microphone",
            CoreWebView2PermissionKind.Geolocation => "location",
            CoreWebView2PermissionKind.Notifications => "notifications",
            CoreWebView2PermissionKind.ClipboardRead => "clipboard",
            _ => k.ToString().ToLowerInvariant(),
        };

        /// <summary>What sites were allowed or blocked, from the shared profile (for Settings).</summary>
        public async Task<IReadOnlyList<CoreWebView2PermissionSetting>> Answers()
        {
            if (_view.CoreWebView2 == null) return Array.Empty<CoreWebView2PermissionSetting>();
            return await _view.CoreWebView2.Profile.GetNonDefaultPermissionSettingsAsync();
        }

        /// <summary>Forget an answer: the site asks again next time.</summary>
        public async Task Forget(CoreWebView2PermissionKind kind, string origin)
        {
            if (_view.CoreWebView2 == null) return;
            await _view.CoreWebView2.Profile.SetPermissionStateAsync(kind, origin, CoreWebView2PermissionState.Default);
        }

        #endregion

        private void OnContextMenuRequested(object sender, CoreWebView2ContextMenuRequestedEventArgs e)
        {
            try
            {
                CoreWebView2Environment env = _view.CoreWebView2.Environment;
                CoreWebView2ContextMenuItem copy = env.CreateContextMenuItem("Copy address of this page", null, CoreWebView2ContextMenuItemKind.Command);
                copy.CustomItemSelected += (s, a) => Dispatcher.BeginInvoke(new Action(() =>
                {
                    for (int i = 0; i < 6; i++)
                    {
                        try { Clipboard.SetDataObject(Address ?? "", true); break; }
                        catch (System.Runtime.InteropServices.ExternalException) when (i < 5) { System.Threading.Thread.Sleep(60); }
                        catch (Exception ex) { ShellLogger.Warning("Web page: copy: " + ex.Message); break; }
                    }
                }));
                e.MenuItems.Insert(Math.Min(3, e.MenuItems.Count), copy);
            }
            catch (Exception ex) { ShellLogger.Warning("Web page: menu: " + ex.Message); }
        }
    }
}
#endif
