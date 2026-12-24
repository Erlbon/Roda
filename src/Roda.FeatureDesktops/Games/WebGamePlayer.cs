// Roda addition (new file, 21 Dec 2026, cards 3950-3954; 3703A, 3706A). Licensed under the Apache License 2.0.
// One web game in its tab: Edge's web engine (WebView2) shows the package's page from a host name that only this view
// knows, since the games do not work as file:// pages. No page outside the package is shown in it: a link that leads out
// opens in the browser. What a game's own page asks for from elsewhere (a picture, a script, a request) is not blocked.

#if !RODAPE
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ManagedShell.Common.Logging;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace Roda.FeatureDesktops.Games
{
    internal sealed class WebGamePlayer : Grid, IDisposable
    {
        private readonly WebView2 _view = new WebView2();
        private readonly string _host, _folder, _page;
        private bool _started, _closed, _muted;

        /// <summary>The game links to its help: a page of the package, to be shown beside the game so it is not lost.</summary>
        public event Action<string> HelpAsked;

        public bool Muted
        {
            set
            {
                _muted = value;
                if (_view.CoreWebView2 != null) _view.CoreWebView2.IsMuted = value;
            }
        }

        public WebGamePlayer(string partId, string folder, string page)
        {
            _host = partId + ".roda.example";
            _folder = folder;
            _page = page;
            Background = ConsoleLibraryView.Back;
            Children.Add(_view);
            Focusable = true;   // the tab gives the game the keyboard, so it can be played at once
            GotKeyboardFocus += (s, e) => { if (e.NewFocus == this) _view.Focus(); };
            Loaded += async (s, e) => await Start();
        }

        public void Dispose()
        {
            _closed = true;
            _view.Dispose();
        }

        private async System.Threading.Tasks.Task Start()
        {
            if (_started) return;
            _started = true;
            try
            {
                CoreWebView2Environment env = await WebPageWindow.Engine();
                CoreWebView2ControllerOptions options = env.CreateCoreWebView2ControllerOptions();
                options.ProfileName = "Games";   // the games' saves, and their light or dark, apart from the web pages'
                if (!_closed) await _view.EnsureCoreWebView2Async(env, options);
            }
            catch (Exception ex)
            {
                if (_closed) return;
                ShellLogger.Warning("Games: no web engine: " + ex.Message);
                Children.Clear();
                Children.Add(new TextBlock { Text = $"Edge's web engine (WebView2) could not be started: {ex.Message}", Foreground = ConsoleLibraryView.Text, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(28) });
                return;
            }
            if (_closed) return;
            CoreWebView2 core = _view.CoreWebView2;
            core.Settings.AreDefaultContextMenusEnabled = false;   // the games use the right button
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.AreBrowserAcceleratorKeysEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.SetVirtualHostNameToFolderMapping(_host, _folder, CoreWebView2HostResourceAccessKind.Deny);
            // a game opens in Roda's light or dark unless the person has chosen a look inside the games
            core.Profile.PreferredColorScheme = Roda.Common.ThemeNames.IsLight(Roda.Common.Settings.Instance.Theme)
                ? CoreWebView2PreferredColorScheme.Light : CoreWebView2PreferredColorScheme.Dark;
            core.IsMuted = _muted;
            core.NavigationStarting += (s, e) =>
            {
                if (!Ours(e.Uri, out string path))
                {
                    e.Cancel = true;
                    if (e.IsUserInitiated) WebPageWindow.OpenElsewhere(e.Uri);
                }
                else if (path.StartsWith("doc/", StringComparison.Ordinal) && !_page.StartsWith("doc/", StringComparison.Ordinal))
                {
                    e.Cancel = true;
                    HelpAsked?.Invoke(path);
                }
            };
            core.NewWindowRequested += (s, e) =>
            {
                if (Ours(e.Uri, out _)) return;
                e.Handled = true;
                if (e.IsUserInitiated) WebPageWindow.OpenElsewhere(e.Uri);
            };
            core.PermissionRequested += (s, e) => e.State = CoreWebView2PermissionState.Deny;
            core.DownloadStarting += (s, e) => e.Cancel = true;
            core.NavigationCompleted += (s, e) => { if (IsVisible) _view.Focus(); };
            core.Navigate($"https://{_host}/{_page}");
        }

        private bool Ours(string address, out string path)
        {
            path = null;
            if (!Uri.TryCreate(address, UriKind.Absolute, out Uri u) || !string.Equals(u.Host, _host, StringComparison.OrdinalIgnoreCase)) return false;
            path = u.AbsolutePath.TrimStart('/');
            return true;
        }
    }
}
#endif
