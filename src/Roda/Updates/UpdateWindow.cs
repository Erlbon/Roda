// Roda addition (26 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
// Dedicated Update window: shows Roda's newest release and any ready parts, inline release notes, a real progress bar,
// a Cancel button, and a minimal "Updating Roda..." splash window while the silent installer swaps files.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Roda.Common;
using Roda.Common.Localization;
using Roda.Common.Spokes;
using Roda.Common.Updates;
using Roda.MenuBar.Spokes;

namespace Roda.Updates
{
    public sealed class UpdateWindow : Window
    {
        private static UpdateWindow _open;

        private readonly Settings _settings;
        private readonly TextBlock _title;
        private readonly TextBlock _status;
        private readonly TextBox _notes;
        private readonly ProgressBar _progress;
        private readonly Button _btnPrimary;
        private readonly Button _btnCancel;
        private readonly Button _btnClose;
        private CancellationTokenSource _cts;
        private bool _busy;

        public static void ShowSingle(Settings settings)
        {
            if (_open != null)
            {
                _open.Refresh();
                if (_open.WindowState == WindowState.Minimized) _open.WindowState = WindowState.Normal;
                _open.Activate();
                return;
            }
            _open = new UpdateWindow(settings);
            _open.Closed += (s, e) => _open = null;
            _open.Show();
        }

        private UpdateWindow(Settings settings)
        {
            _settings = settings;
            Title = DisplayString.Translate("Roda updates");
            Width = 480;
            MinHeight = 260;
            MaxHeight = 560;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ShowInTaskbar = true;

            SetResourceReference(BackgroundProperty, "SettingsWindowBackground");
            SetResourceReference(ForegroundProperty, "SettingsText");
            FontFamily = RodaFonts.Text;

            var root = new Border
            {
                Padding = new Thickness(18),
                BorderThickness = new Thickness(1),
            };
            root.SetResourceReference(Border.BorderBrushProperty, "SettingsButtonBorder");

            var stack = new StackPanel { Orientation = Orientation.Vertical };

            _title = new TextBlock
            {
                FontSize = RodaFonts.LargeSize,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 6),
                TextWrapping = TextWrapping.Wrap,
            };
            stack.Children.Add(_title);

            // Thin double rule per 2723
            var rule = new Border
            {
                Height = 3,
                BorderThickness = new Thickness(0, 1, 0, 1),
                Margin = new Thickness(0, 0, 0, 10),
            };
            rule.SetResourceReference(Border.BorderBrushProperty, "SettingsButtonBorder");
            stack.Children.Add(rule);

            _notes = new TextBox
            {
                IsReadOnly = true,
                TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                MaxHeight = 180,
                MinHeight = 60,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8),
                Margin = new Thickness(0, 0, 0, 12),
                FontSize = RodaFonts.MediumSize,
            };
            _notes.SetResourceReference(StyleProperty, "RodaTextBox");
            stack.Children.Add(_notes);

            _progress = new ProgressBar
            {
                Height = 10,
                Minimum = 0,
                Maximum = 100,
                Value = 0,
                Visibility = Visibility.Collapsed,
                Margin = new Thickness(0, 0, 0, 6),
            };
            stack.Children.Add(_progress);

            _status = new TextBlock
            {
                FontSize = RodaFonts.MediumSize,
                Opacity = 0.85,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 14),
            };
            stack.Children.Add(_status);

            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
            };

            _btnCancel = new Button
            {
                Content = DisplayString.Translate("Cancel"),
                MinWidth = 84,
                Padding = new Thickness(10, 4, 10, 4),
                Margin = new Thickness(0, 0, 8, 0),
                Visibility = Visibility.Collapsed,
            };
            _btnCancel.SetResourceReference(StyleProperty, "RodaButton");
            _btnCancel.Click += (s, e) => _cts?.Cancel();

            _btnClose = new Button
            {
                Content = DisplayString.Translate("Close"),
                MinWidth = 84,
                Padding = new Thickness(10, 4, 10, 4),
                Margin = new Thickness(0, 0, 8, 0),
                IsCancel = true,
            };
            _btnClose.SetResourceReference(StyleProperty, "RodaButton");
            _btnClose.Click += (s, e) => Close();

            _btnPrimary = new Button
            {
                MinWidth = 124,
                Padding = new Thickness(12, 4, 12, 4),
                IsDefault = true,
            };
            _btnPrimary.SetResourceReference(StyleProperty, "RodaButton");
            _btnPrimary.Click += async (s, e) => await OnPrimaryAsync();

            buttons.Children.Add(_btnCancel);
            buttons.Children.Add(_btnClose);
            buttons.Children.Add(_btnPrimary);
            stack.Children.Add(buttons);

            root.Child = stack;
            Content = root;

            Closing += (s, e) => _cts?.Cancel();
            Refresh();
        }

        private void Refresh()
        {
            var manager = SpokeManager.Instance;
            var roda = UpdateLook.Found;
            bool canInstallRoda = roda?.Setup != null && RodaUpdater.InstalledWithSetup;
            var parts = manager.UpdatesReady();

            if (canInstallRoda)
            {
                _title.Text = string.Format(DisplayString.Translate("Roda {0} is ready"), roda.Version);
                string body = string.IsNullOrWhiteSpace(roda.Release?.Body)
                    ? DisplayString.Translate("Release notes are not listed for this release.")
                    : roda.Release.Body.Trim();
                if (parts.Count > 0)
                {
                    body += "\n\n" + (parts.Count == 1
                        ? string.Format(DisplayString.Translate("Also updating 1 part: {0}"), parts[0].ShownName)
                        : string.Format(DisplayString.Translate("Also updating {0} parts: {1}"), parts.Count, string.Join(", ", parts.Select(p => p.ShownName)))) + SettingsUI.dotNetToo(parts);
                }
                _notes.Text = body;
                _status.Text = string.Format(DisplayString.Translate("Download size: {0}"),
                    UpdateRules.SizeText(roda.Setup.Size + parts.Sum(p => manager.StateOf(p).Size) + manager.DotNetWith(parts)));
                _btnPrimary.Content = DisplayString.Translate("Update & restart");
            }
            else if (parts.Count > 0)
            {
                _title.Text = parts.Count == 1
                    ? DisplayString.Translate("An update for a part is ready")
                    : string.Format(DisplayString.Translate("Updates for {0} parts are ready"), parts.Count);
                _notes.Text = (string.Join("\n", parts.Select(p =>
                {
                    var s = manager.StateOf(p);
                    return $"• {p.ShownName}: {(s.Status == PartStatus.UpdateReady ? $"{s.Installed} → " : "")}{s.Available} ({UpdateRules.SizeText(s.Size)})";
                })) + "\n" + SettingsUI.dotNetToo(parts).Trim()).TrimEnd();
                _status.Text = string.Format(DisplayString.Translate("Download size: {0}"),
                    UpdateRules.SizeText(parts.Sum(p => manager.StateOf(p).Size) + manager.DotNetWith(parts)));
                _btnPrimary.Content = DisplayString.Translate("Update parts");
            }
            else
            {
                _title.Text = string.Format("Roda {0}", RodaUpdater.RunningVersion);
                _notes.Text = !string.IsNullOrEmpty(SpokeManager.LastUpdateError)
                    ? string.Format(DisplayString.Translate("Could not look for updates: {0}."), DisplayString.Translate(SpokeManager.LastUpdateError))
                    : DisplayString.Translate("You have the latest Roda and installed parts.");
                _status.Text = SpokeManager.LastCheckedAt is DateTime dt
                    ? string.Format(DisplayString.Translate("Up to date · checked {0}"), dt.ToString("HH:mm"))
                    : DisplayString.Translate("Not checked yet");
                _btnPrimary.Content = DisplayString.Translate("Check now");
            }

            _btnPrimary.IsEnabled = !_busy;
            _btnCancel.Visibility = _busy ? Visibility.Visible : Visibility.Collapsed;
            _btnClose.Visibility = _busy ? Visibility.Collapsed : Visibility.Visible;
            if (!_busy) _progress.Visibility = Visibility.Collapsed;
        }

        private async Task OnPrimaryAsync()
        {
            if (_busy) return;
            var manager = SpokeManager.Instance;
            var roda = UpdateLook.Found;
            bool canInstallRoda = roda?.Setup != null && RodaUpdater.InstalledWithSetup;
            var parts = manager.UpdatesReady();

            if (!canInstallRoda && parts.Count == 0)
            {
                SetBusy(true, indeterminate: true, DisplayString.Translate("Checking for updates..."));
                await UpdateLook.LookAsync(_settings);
                SetBusy(false, indeterminate: false, null);
                Refresh();
                return;
            }

            _cts = new CancellationTokenSource();
            var token = _cts.Token;
            var failed = new List<string>();
            var reasons = new List<string>();
            bool declined = false;
            SetBusy(true, indeterminate: false, DisplayString.Translate("Starting update..."));

            try
            {
                for (int i = 0; i < parts.Count; i++)
                {
                    var part = parts[i];
                    token.ThrowIfCancellationRequested();
                    if (!await SettingsUI.StopIfRunning(this, part)) { declined = true; continue; }
                    _status.Text = string.Format(DisplayString.Translate("Downloading {0}"), part.ShownName) + "...";
                    var p = new Progress<double>(v =>
                    {
                        _progress.Value = Math.Clamp(v * 100, 0, 100);
                        _status.Text = $"{string.Format(DisplayString.Translate("Downloading {0}"), part.ShownName)}... {Math.Round(v * 100)}%";
                    });
                    string error = await manager.InstallAsync(part, p, token);
                    if (error == null) continue;
                    failed.Add(part.ShownName);
                    reasons.Add($"{part.ShownName}: {DisplayString.Translate(error)}");
                }

                if (canInstallRoda)
                {
                    token.ThrowIfCancellationRequested();
                    string what = string.Format(DisplayString.Translate("Downloading Roda {0} ({1})"), roda.Version, UpdateRules.SizeText(roda.Setup.Size));
                    _status.Text = what + "...";
                    _progress.Value = 0;
                    var p = new Progress<int>(pct =>
                    {
                        _progress.Value = Math.Clamp(pct, 0, 100);
                        _status.Text = $"{what}... {pct}%";
                    });
                    var (path, error) = await RodaUpdater.DownloadAsync(roda, p, token);
                    if (path == null)
                    {
                        SetBusy(false, indeterminate: false, string.Format(DisplayString.Translate("Not updated: {0}."), DisplayString.Translate(error)));
                        return;
                    }
                    if (failed.Count > 0)
                    {
                        var tcs = new TaskCompletionSource<bool>();
                        RodaMessage.ShowOkCancel(this,
                            string.Format(DisplayString.Translate("Some parts could not be updated: {0}. Update Roda now anyway?"), string.Join(", ", failed)),
                            DisplayString.Translate("Update Roda"),
                            RodaMessageImage.Default,
                            DisplayString.Translate("Update Roda"),
                            DisplayString.Translate("Cancel"),
                            r => tcs.TrySetResult(r == true));
                        bool proceed = await tcs.Task;
                        if (!proceed)
                        {
                            SetBusy(false, indeterminate: false, string.Format(DisplayString.Translate("Not updated: some parts failed ({0})."), string.Join(", ", failed)));
                            return;
                        }
                    }

                    var splash = new UpdatingSplash(roda.Version);
                    splash.Show();
                    if (!RodaUpdater.RunSetup(path))
                    {
                        splash.Close();
                        SetBusy(false, indeterminate: false, DisplayString.Translate("Not updated: the setup could not be started."));
                        return;
                    }
                    Hide();
                    return;
                }

                SetBusy(false, indeterminate: false, null);
                Refresh();   // writes its own status and notes, so the result goes after it
                if (failed.Count > 0)
                {
                    _status.Text = string.Format(DisplayString.Translate("Some parts could not be updated: {0}."), string.Join(", ", failed));
                    _notes.Text += "\n\n" + string.Join("\n", reasons);
                }
                else if (!declined) _status.Text = DisplayString.Translate("All selected updates are installed.");
            }
            catch (OperationCanceledException)
            {
                SetBusy(false, indeterminate: false, DisplayString.Translate("Update cancelled."));
                Refresh();
            }
            finally
            {
                _cts?.Dispose();
                _cts = null;
            }
        }

        private void SetBusy(bool busy, bool indeterminate, string text)
        {
            _busy = busy;
            _btnPrimary.IsEnabled = !busy;
            _btnCancel.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
            _btnClose.Visibility = busy ? Visibility.Collapsed : Visibility.Visible;
            _progress.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
            _progress.IsIndeterminate = indeterminate;
            if (!indeterminate && busy) _progress.Value = 0;
            if (text != null) _status.Text = text;
        }
    }

    /// <summary>Tiny topmost splash shown during the silent setup handoff so the desktop does not simply vanish.</summary>
    internal sealed class UpdatingSplash : Window
    {
        public UpdatingSplash(Version version)
        {
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            Topmost = true;
            ShowInTaskbar = false;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Width = 340;
            Height = 104;
            SetResourceReference(BackgroundProperty, "SettingsWindowBackground");
            SetResourceReference(ForegroundProperty, "SettingsText");
            FontFamily = RodaFonts.Text;

            var border = new Border
            {
                BorderThickness = new Thickness(1),
                Padding = new Thickness(18, 16, 18, 16),
            };
            border.SetResourceReference(Border.BorderBrushProperty, "RodaAccent");

            var panel = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            panel.Children.Add(new TextBlock
            {
                Text = string.Format(DisplayString.Translate("Updating Roda to {0}..."), version),
                FontSize = RodaFonts.LargeSize,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center,
            });
            panel.Children.Add(new TextBlock
            {
                Text = DisplayString.Translate("Roda will restart in a few seconds."),
                FontSize = RodaFonts.MediumSize,
                Opacity = 0.78,
                Margin = new Thickness(0, 6, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Center,
            });
            border.Child = panel;
            Content = border;
        }
    }
}
#endif
