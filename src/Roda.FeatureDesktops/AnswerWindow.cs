// Roda addition (13 Dec 2026, 3008A-3011A). Licensed under the Apache License 2.0.
// The whole answer of a finished job, in a window of its own (a new one for each answer, 3009B): a short header (the job's
// name, tool and model, when it ran) with the prompt folded under it (3010B), then the answer drawn from Markdown in
// Edge's web engine (WebView2, the engine Roda's web pages share). The page runs no script and loads nothing; a link
// opens in the browser (2280B). Esc closes it while the page is not holding the keyboard (the engine keeps its keys). Not in RodaPE.
#if !RODAPE
using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using ManagedShell.Common.Logging;
using Roda.Ai;
using Roda.Common;
using Roda.Common.Localization;
using static Roda.FeatureDesktops.RoomBar;

namespace Roda.FeatureDesktops
{
    public sealed class AnswerWindow : Window
    {
        private static readonly Brush Field = Frozen(Color.FromRgb(0x0e, 0x14, 0x28));
        private static readonly Brush Light = Frozen(Color.FromRgb(0xe8, 0xec, 0xf6));
        private static readonly Brush Muted = Frozen(Color.FromRgb(0x9a, 0xa6, 0xc4));

        private readonly WebView2 _view = new WebView2();
        private readonly JobEntry _job;
        private bool _shown;
        private bool _closed;

        public AnswerWindow(JobEntry job)
        {
            _job = job;
            SetResourceReference(StyleProperty, "RodaWindow");
            ButtonLook.Use(this);
            SetBinding(TitleProperty, new Binding { Source = job.Name });
            Width = 760;
            Height = 640;
            MinWidth = 360;
            MinHeight = 240;
            this.KeepInWorkArea();
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = Field;
            PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape) Close(); };

            var root = new DockPanel { LastChildFill = true };
            var head = new StackPanel { Margin = new Thickness(18, 10, 18, 4) };
            DockPanel.SetDock(head, Dock.Top);
            head.Children.Add(new TextBlock { Text = job.Name, FontSize = RodaFonts.LargeSize, FontWeight = FontWeights.SemiBold, Foreground = Light });
            AutoTranslate.SetKeep(head.Children[0], true);
            if (job.Parts.Count > 0) head.Children.Add(new TextBlock { Text = job.Parts[0], Foreground = Muted });
            string ran = Ran(job);
            if (ran != null) head.Children.Add(new TextBlock { Text = ran, Foreground = Muted });
            if (!string.IsNullOrWhiteSpace(job.FullPrompt))
            {
                var prompt = new TextBox
                {
                    Text = job.FullPrompt, IsReadOnly = true, TextWrapping = TextWrapping.Wrap, MaxHeight = 150, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    Background = Frozen(Color.FromRgb(0x14, 0x21, 0x3F)), Foreground = Light, BorderBrush = Frozen(Color.FromRgb(0x2a, 0x3a, 0x66)), Padding = new Thickness(5, 3, 5, 3), Margin = new Thickness(0, 4, 0, 2),
                };
                head.Children.Add(new Expander { Header = "Prompt", Foreground = Light, Margin = new Thickness(0, 4, 0, 0), Content = prompt });
            }
            root.Children.Add(head);
            root.Children.Add(_view);
            Content = root;

            Loaded += async (s, e) => await Start();
            Closed += (s, e) => { _closed = true; try { _view.Dispose(); } catch { } };
        }

        /// <summary>"Ran 02:41 to 03:12 (31 min)"; null when the job file has no start. Two whole sentences, so Roda's translation finds each.</summary>
        public static string Ran(JobEntry j)
        {
            if (j.Started == null || j.Ended == null) return null;
            string from = j.Started.Value.ToString("HH:mm", CultureInfo.InvariantCulture), to = j.Ended.Value.ToString("HH:mm", CultureInfo.InvariantCulture);
            int minutes = (int)Math.Round((j.Ended.Value - j.Started.Value).TotalMinutes);
            return minutes < 1 ? $"Ran {from} to {to}" : $"Ran {from} to {to} ({minutes} min)";
        }

        private async System.Threading.Tasks.Task Start()
        {
            try
            {
                await _view.EnsureCoreWebView2Async(await WebPageWindow.Engine());
            }
            catch (Exception ex)
            {
                ShellLogger.Warning("Answer window: no engine: " + ex.Message);
                if (_closed) return;
                // Edge's web engine could not start: the answer is still readable, as the text it was written in
                var plain = new TextBox
                {
                    Text = _job.AnswerText, IsReadOnly = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    Background = Field, Foreground = Light, BorderThickness = new Thickness(0), Padding = new Thickness(18, 8, 18, 8),
                };
                ((DockPanel)Content).Children.Remove(_view);
                ((DockPanel)Content).Children.Add(plain);
                return;
            }
            if (_closed || _view.CoreWebView2 == null) return;
            CoreWebView2 core = _view.CoreWebView2;
            core.Settings.IsScriptEnabled = false;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.NavigationStarting += (s, e) =>
            {
                if (!_shown) return;   // the answer itself
                e.Cancel = true;
                WebPageWindow.OpenElsewhere(e.Uri);
            };
            core.NavigationCompleted += (s, e) => _shown = true;
            core.NewWindowRequested += (s, e) =>
            {
                e.Handled = true;
                if (e.IsUserInitiated) WebPageWindow.OpenElsewhere(e.Uri);
            };
            core.NavigateToString(AnswerPage.Html(_job.AnswerText));
        }
    }
}
#endif
