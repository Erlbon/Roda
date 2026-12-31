// Roda addition (new file, 22 Dec 2026). Licensed under the Apache License 2.0.
// Facebook's, Instagram's, Slack's or Microsoft's own sign-in page, for an account in SoMe. Roda reads no field on it: it waits until the site
// shows its home page to a signed-in person and keeps that session (WebSignIn). The page is opened in private, so it
// neither takes over nor ends a sign-in in one of Roda's web pages. Not in RodaPE.

#if !RODAPE
using System;
using System.Linq;
using System.Text.Json;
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
    public sealed class WebSignInWindow : Window
    {
        private readonly WebView2 _view = new WebView2();
        private readonly DispatcherTimer _look = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };

        /// <summary>The signed-in session; null when the window was closed before there was one.</summary>
        public string Session { get; private set; }

        private readonly WebSignIn _signIn;

        public WebSignInWindow(string title, WebSignIn signIn)
        {
            _signIn = signIn;
            Title = title;
            Width = 720;
            Height = 760;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            SetResourceReference(StyleProperty, "RodaDialogWindow");
            _view.Margin = new Thickness(6, 0, 6, 6);   // the engine's window would lie over the edges that resize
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
                // Slack opens the workspace in a new window, where Look would not see it
                if (_signIn.Script != null)
                    _view.CoreWebView2.NewWindowRequested += (s, e) =>
                    {
                        e.Handled = true;
                        _view.CoreWebView2.Navigate(e.Uri);
                    };
                _view.CoreWebView2.Navigate(_signIn.Page);
                _look.Start();
            }
            catch (Exception ex)
            {
                ShellLogger.Warning(_signIn.Site + " sign-in: no engine: " + ex.Message);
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
                var cookies = await _view.CoreWebView2.CookieManager.GetCookiesAsync(_signIn.Page);
                string token = _signIn.Script == null ? null
                    : JsonSerializer.Deserialize<string>(await _view.CoreWebView2.ExecuteScriptAsync(_signIn.Script));
                string session = _signIn.Session(_view.CoreWebView2.Source, cookies.Select(c => (c.Name, c.Value)), token);
                // Not enabled any more: closed, or an earlier look has taken the session
                if (session == null || !_look.IsEnabled) return;
                _look.Stop();
                Session = session;
                Close();
            }
            catch (Exception ex) { ShellLogger.Warning(_signIn.Site + " sign-in: " + ex.Message); }
        }
    }
}
#endif
