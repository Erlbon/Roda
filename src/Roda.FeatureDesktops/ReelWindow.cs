// Roda addition (new file, 22 Dec 2026). Licensed under the Apache License 2.0.
// A Facebook reel or video from a message in SoMe, played in a small window of Roda's own. It is opened in private and
// only when asked for, so Facebook hears nothing from a chat that is merely read. Once the link lands on the video's own
// address, Facebook's player takes its place; a link it cannot place stays Facebook's page. Not in RodaPE: a web view
// cannot draw inside SoMe's see-through window, hence a window of its own.

#if !RODAPE
using System;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using ManagedShell.Common.Logging;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace Roda.FeatureDesktops
{
    public sealed class ReelWindow : Window
    {
        private readonly WebView2 _view = new WebView2();

        public ReelWindow(string title, string link)
        {
            Title = title;
            Width = 400;
            Height = 740;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            SetResourceReference(StyleProperty, "RodaDialogWindow");
            _view.Margin = new Thickness(6, 0, 6, 6);   // the engine's window would lie over the edges that resize
            Content = _view;
            Loaded += async (s, e) => await Open(link);
            Closed += (s, e) => _view.Dispose();   // the sound stops with the window
        }

        /// <summary>The bare player for an address that names a video; null while it does not.</summary>
        public static string Player(string address) =>
            Uri.TryCreate(address, UriKind.Absolute, out var u) && u.Host.EndsWith("facebook.com", StringComparison.OrdinalIgnoreCase)
                && Regex.IsMatch(u.AbsolutePath, @"^/(reel|watch|[^/]+/videos)(/|$)") && Regex.IsMatch(u.PathAndQuery, @"\d{6,}")
                ? "https://www.facebook.com/plugins/video.php?show_text=false&autoplay=true&href=" + Uri.EscapeDataString(u.AbsoluteUri)
                : null;

        private async Task Open(string link)
        {
            try
            {
                CoreWebView2Environment env = await WebPageWindow.Engine();
                CoreWebView2ControllerOptions options = env.CreateCoreWebView2ControllerOptions();
                options.IsInPrivateModeEnabled = true;
                await _view.EnsureCoreWebView2Async(env, options);
                bool playing = false;
                _view.CoreWebView2.SourceChanged += (s, e) =>
                {
                    if (playing || Player(_view.CoreWebView2.Source) is not { } player) return;
                    playing = true;
                    _view.CoreWebView2.Navigate(player);
                };
                if (Player(link) is { } direct)
                {
                    playing = true;
                    _view.CoreWebView2.Navigate(direct);
                }
                else _view.CoreWebView2.Navigate(link);
            }
            catch (Exception ex)
            {
                ShellLogger.Warning("Reel: no engine: " + ex.Message);
                Content = new TextBlock
                {
                    Text = $"Edge's web engine (WebView2) could not be started: {ex.Message}",
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(20),
                };
            }
        }
    }
}
#endif
