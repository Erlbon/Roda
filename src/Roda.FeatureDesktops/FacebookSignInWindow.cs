// Roda addition (new file, 22 Dec 2026). Licensed under the Apache License 2.0.
// Facebook's own sign-in page, for a Messenger account in SoMe. Roda reads no field on it: it waits until Facebook shows
// its home page to a signed-in person and keeps that session (FacebookSession). The page is opened in private, so it
// neither takes over nor ends a Facebook sign-in in one of Roda's web pages. Not in RodaPE.

#if !RODAPE
using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using ManagedShell.Common.Logging;
using Roda.Common.Garrio;

namespace Roda.FeatureDesktops
{
    public sealed class FacebookSignInWindow : Window
    {
        private readonly WebView2 _view = new WebView2();
        private readonly DispatcherTimer _look = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };

        /// <summary>The signed-in session; null when the window was closed before there was one.</summary>
        public string Session { get; private set; }

        public FacebookSignInWindow(string title)
        {
            Title = title;
            Width = 720;
            Height = 760;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Content = _view;
            _look.Tick += async (s, e) => await Look();
            Loaded += async (s, e) => await Open();
            Closed += (s, e) =>
            {
                _look.Stop();
                _view.Dispose();
            };
        }

        private async Task Open()
        {
            try
            {
                CoreWebView2Environment env = await WebPageWindow.Engine();
                CoreWebView2ControllerOptions options = env.CreateCoreWebView2ControllerOptions();
                options.IsInPrivateModeEnabled = true;
                await _view.EnsureCoreWebView2Async(env, options);
                _view.CoreWebView2.Navigate(FacebookSession.SignInPage);
                _look.Start();
            }
            catch (Exception ex)
            {
                ShellLogger.Warning("Facebook sign-in: no engine: " + ex.Message);
                Content = new TextBlock
                {
                    Text = $"Edge's web engine (WebView2) could not be started: {ex.Message}",
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(20),
                };
            }
        }

        private async Task Look()
        {
            try
            {
                var cookies = await _view.CoreWebView2.CookieManager.GetCookiesAsync(FacebookSession.SignInPage);
                string session = FacebookSession.From(_view.CoreWebView2.Source, cookies.Select(c => (c.Name, c.Value)));
                // Not enabled any more: closed, or an earlier look has taken the session
                if (session == null || !_look.IsEnabled) return;
                _look.Stop();
                Session = session;
                Close();
            }
            catch (Exception ex) { ShellLogger.Warning("Facebook sign-in: " + ex.Message); }
        }
    }
}
#endif
