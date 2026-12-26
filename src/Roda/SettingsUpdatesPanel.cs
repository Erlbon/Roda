using ManagedShell.Common.Helpers;
using ManagedShell.Common.Logging;
using Roda.Common;
using Roda.Common.Localization;
using Roda.Common.Updates;
#if !RODAPE
using Roda.Updates;
#endif
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace Roda
{
    // Roda addition (7 Dec 2026, 2315C-2320A): Roda's own share of "Roda and its parts" (3011A), built in code: Roda's
    // row (pnlUpdates) and the pinned bar under it (pnlUpdatesBar); the parts' rows between them come from SettingsSpokesPanel.cs,
    // and those of the Android apps with an update from SettingsAndroidPanel.cs.
    // Roda looks once a day by itself (3024A, UpdateLook.cs) and "Check now" asks GitHub at once (2316A); nothing
    // downloads without a question. Roda's "Update" shows once something newer is found (2317A), downloads the setup
    // with progress, checks it (2319A), asks once and runs it silently (2318A). A Roda that was unzipped rather than
    // installed gets "Open the release page" in its place (2320A). The Roda menu's "Roda x is ready" opens this page.
    public partial class SettingsUI
    {
#if !RODAPE
        private static ReleaseInfo _goBack;                // the release "Go back" would take (11 Dec 2026), or null
        private TextBlock _txtUpdateNewest, _txtUpdateStatus, _txtUpdateLooked, _txtGoBack;
        private Button _btnCheck, _btnUpdate, _btnGoBack, _btnUpdateAll;
        private StackPanel _rowGoBack;
#endif

        private void loadUpdates()
        {
#if !RODAPE
            bool installed = RodaUpdater.InstalledWithSetup;
            string how = installed
                ? DisplayString.Translate("installed with the setup")
                : string.Format(DisplayString.Translate("unzipped into {0}"), RodaUpdater.RunningFrom.TrimEnd('\\'));

            // 3011A: Roda's row comes first, laid out like a part's row, with its one button on the right
            var grid = new Grid { Margin = new Thickness(5, 4, 5, 4) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var left = new StackPanel { Orientation = Orientation.Vertical, HorizontalAlignment = HorizontalAlignment.Left };
            left.Children.Add(new TextBlock { Text = "Roda", FontWeight = FontWeights.SemiBold });
            left.Children.Add(new TextBlock
            {
                Text = string.Format(DisplayString.Translate("This Roda: {0} ({1})"), RodaUpdater.RunningVersion, how),
                TextWrapping = TextWrapping.Wrap,
            });
            _txtUpdateNewest = new TextBlock { TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };
            left.Children.Add(_txtUpdateNewest);
            _txtUpdateStatus = new TextBlock { TextWrapping = TextWrapping.Wrap, Opacity = 0.8 };
            if (!installed)
                _txtUpdateStatus.Text = DisplayString.Translate("This Roda was unzipped, not installed with the setup, so it cannot update itself. Download the new zip from the release page.");
            left.Children.Add(_txtUpdateStatus);
            grid.Children.Add(left);

            if (installed)
            {
                _btnUpdate = new Button { Content = "Update", Padding = new Thickness(10, 2, 10, 2),
                    ToolTip = "Downloads the newer setup, checks it, and after one question runs it: Roda closes, updates and starts again." };
                _btnUpdate.Click += async (s, e) => await updateNow();
            }
            else
            {
                _btnUpdate = new Button { Content = "Open the release page", Padding = new Thickness(10, 2, 10, 2),
                    ToolTip = "You unzipped this Roda into a folder of your own, so you download the new zip yourself." };
                _btnUpdate.Click += (s, e) => ShellHelper.StartProcess(UpdateLook.Found?.PageUrl ?? UpdateRules.ReleasesPage);
            }
            _btnUpdate.VerticalAlignment = VerticalAlignment.Top;
            _btnUpdate.Margin = new Thickness(10, 0, 0, 0);
            Grid.SetColumn(_btnUpdate, 1);
            grid.Children.Add(_btnUpdate);
            pnlUpdates.Children.Add(new Border
            {
                Child = grid,
                BorderThickness = new Thickness(0, 0, 0, 1),
                BorderBrush = new SolidColorBrush(Color.FromArgb(40, 128, 128, 128)),
                Padding = new Thickness(0, 2, 0, 4),
            });

            // 11 Dec 2026, after WSA-Next's roll back: "Go back to 0.4.700", shown once a check found an older release
            // with a setup. Installed Rodas only, like "Update"; it runs the older setup the same way.
            if (installed)
            {
                _rowGoBack = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(5, 0, 5, 8), Visibility = Visibility.Collapsed };
                _btnGoBack = new Button { Padding = new Thickness(10, 2, 10, 2),
                    ToolTip = "Downloads the earlier setup, checks it, and after one question runs it: Roda closes, goes back and starts again. Your settings stay." };
                _btnGoBack.Click += async (s, e) => await installRelease(_goBack, back: true);
                _rowGoBack.Children.Add(_btnGoBack);
                _txtGoBack = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0), Opacity = 0.8 };
                _rowGoBack.Children.Add(_txtGoBack);
                pnlUpdates.Children.Add(_rowGoBack);
            }

            // 3011A: one "Update all" (parts first, Roda last), "Check now", and when Roda last looked; 3921A: pinned under Roda's row
            var foot = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(5, 8, 5, 2) };
            _btnUpdateAll = new Button { Padding = new Thickness(10, 2, 10, 2), Margin = new Thickness(0, 0, 6, 0),
                ToolTip = "Updates every part and every Android app with a newer version, then Roda itself (it closes and starts again)." };
            _btnUpdateAll.Click += async (s, e) => await updateAllParts(includeRoda: true);
            foot.Children.Add(_btnUpdateAll);
            _btnCheck = new Button { Content = "Check now", Padding = new Thickness(10, 2, 10, 2), ToolTip = "Asks GitHub for the newest Roda and every part now, and F-Droid for the Android apps you have. Roda also looks once a day by itself." };
            _btnCheck.Click += async (s, e) => await checkForUpdates();
            foot.Children.Add(_btnCheck);
            var auto = new CheckBox { Content = "Check once a day", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0), IsChecked = _settings.AutoCheckUpdates,
                ToolTip = "Roda asks GitHub for a newer Roda and its parts once a day and after each start. Untick to look only when you press Check now." };
            var install = new CheckBox { Content = "Install updates by itself", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0),
                IsChecked = _settings.AutoInstallUpdates, IsEnabled = _settings.AutoCheckUpdates,
                ToolTip = "When Roda starts and finds a newer Roda, it downloads it, checks it, and installs it: Roda closes and starts again. Not when Roda is your desktop. Off unless you tick it." };
            install.Checked += (s, e) => _settings.AutoInstallUpdates = true;
            install.Unchecked += (s, e) => _settings.AutoInstallUpdates = false;
            auto.Checked += (s, e) => { _settings.AutoCheckUpdates = true; install.IsEnabled = true; };
            auto.Unchecked += (s, e) => { _settings.AutoCheckUpdates = false; install.IsChecked = false; install.IsEnabled = false; };
            foot.Children.Add(auto);
            foot.Children.Add(install);
            _txtUpdateLooked = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0), Opacity = 0.8 };
            foot.Children.Add(_txtUpdateLooked);
            pnlUpdatesBar.Children.Add(foot);

            // 3921A: the bar slides down with the page's scroll, so it stays in view above the parts
            barUpdates.Visibility = Visibility.Visible;
            barUpdates.RenderTransform = new TranslateTransform();
            ScrollViewer pageScroll = null;
            barUpdates.Loaded += (s, e) =>
            {
                if (pageScroll != null) return;
                for (DependencyObject d = barUpdates; d != null && pageScroll == null; d = VisualTreeHelper.GetParent(d))
                    pageScroll = d as ScrollViewer;
                if (pageScroll == null) return;
                pageScroll.ScrollChanged += (s2, e2) => ((TranslateTransform)barUpdates.RenderTransform).Y = pageScroll.VerticalOffset;
            };

            if (UpdateLook.Newest != null) showNewest(UpdateLook.Newest);
            showUpdateState();
#endif
        }

#if !RODAPE
        private void showUpdateState()
        {
            DateTime? looked = _settings.UpdatesLookedAt;
            _txtUpdateLooked.Text = looked == null
                ? DisplayString.Translate("Roda has not looked yet; it looks once a day")
                : looked.Value.Date == DateTime.Today
                    ? string.Format(DisplayString.Translate("Roda looked today at {0}, as it does once a day"), looked.Value.ToString("HH:mm"))
                    : string.Format(DisplayString.Translate("Roda looked on {0}, as it does once a day"), looked.Value.ToString("d MMM HH:mm"));
            // 3011A: Roda's one button shows only when there is something to update to
            bool canUpdate = RodaUpdater.InstalledWithSetup ? UpdateLook.Found?.Setup != null : UpdateLook.Found != null;
            _btnUpdate.Visibility = canUpdate ? Visibility.Visible : Visibility.Collapsed;
            _btnUpdate.IsEnabled = _btnCheck.IsEnabled;
            showUpdateAll();
            if (_rowGoBack != null)
            {
                _rowGoBack.Visibility = _goBack != null ? Visibility.Visible : Visibility.Collapsed;
                if (_goBack != null)
                {
                    _btnGoBack.Content = string.Format(DisplayString.Translate("Go back to {0}"), _goBack.Version);
                    _btnGoBack.IsEnabled = _btnCheck.IsEnabled;
                    var from = RodaUpdater.UpdatedFrom;
                    _txtGoBack.Text = from != null && _goBack.Version.Equals(from)
                        ? string.Format(DisplayString.Translate("the version you had before, {0}"), _goBack.Published.ToLocalTime().ToString("d MMM yyyy"))
                        : string.Format(DisplayString.Translate("the release before this one, {0}"), _goBack.Published.ToLocalTime().ToString("d MMM yyyy"));
                }
            }
        }

        private void showNewest(ReleaseInfo release)
        {
            _txtUpdateNewest.Inlines.Clear();
            if (release == null) { _txtUpdateNewest.Visibility = Visibility.Collapsed; return; }
            bool newer = UpdateRules.IsNewer(RodaUpdater.RunningVersion, release.Version);
            string line = newer
                ? string.Format(DisplayString.Translate("Newest: {0}, {1}, newer than this Roda."), release.Version, release.Published.ToLocalTime().ToString("d MMM yyyy"))
                : string.Format(DisplayString.Translate("You have the newest Roda ({0})."), RodaUpdater.RunningVersion);
            _txtUpdateNewest.Inlines.Add(new Run(line + " "));
            var link = new Hyperlink(new Run(DisplayString.Translate("What is new"))) { ToolTip = release.PageUrl };
            link.Click += (s, e) => ShellHelper.StartProcess(release.PageUrl);
            if (newer) _txtUpdateNewest.Inlines.Add(link);
            if (newer && release.Setup != null && RodaUpdater.InstalledWithSetup)
                _txtUpdateNewest.Inlines.Add(new Run(" " + string.Format(DisplayString.Translate("Setup: {0}, {1}."), release.Setup.Name, UpdateRules.SizeText(release.Setup.Size))));
            if (newer && release.Setup == null && RodaUpdater.InstalledWithSetup)
                _txtUpdateNewest.Inlines.Add(new Run(" " + DisplayString.Translate("This release has no setup, so Roda cannot update from it.")));
            _txtUpdateNewest.Visibility = Visibility.Visible;
        }

        // 2624A: one check for Roda and every part (the Spokes page's button runs this same check)
        private async System.Threading.Tasks.Task checkForUpdates()
        {
            _btnCheck.IsEnabled = false;
            _txtUpdateStatus.Text = DisplayString.Translate("Asking GitHub...");
            Roda.MenuBar.AndroidRoomService.Instance?.LookForUpdates(asked: true);   // shows on its own rows
            var (release, error) = await UpdateLook.LookAsync(_settings);
            if (release != null && RodaUpdater.InstalledWithSetup)
            {
                var (back, backError) = await RodaUpdater.FindGoBackAsync();
                _goBack = back;
                if (backError != null) ShellLogger.Warning($"Updates: the release to go back to could not be found: {backError}");
            }
            _btnCheck.IsEnabled = true;
            if (release == null)
            {
                showNewest(null);
                _txtUpdateStatus.Text = string.Format(DisplayString.Translate("Could not look for updates: {0}."), DisplayString.Translate(error));
            }
            else
            {
                showNewest(release);
                _txtUpdateStatus.Text = RodaUpdater.InstalledWithSetup ? "" : DisplayString.Translate("This Roda was unzipped, not installed with the setup, so it cannot update itself. Download the new zip from the release page.");
            }
            showUpdateState();
            showSpokes();
        }

        private System.Threading.Tasks.Task updateNow(bool confirm = true) => installRelease(UpdateLook.Found, back: false, confirm: confirm);

        /// <summary>"Update now", and "Go back to ..." (<paramref name="back"/>): download the release's setup, check it,
        /// optionally ask once, and run it.</summary>
        private async System.Threading.Tasks.Task installRelease(ReleaseInfo release, bool back, bool confirm = true)
        {
            if (release?.Setup == null) return;
            _btnCheck.IsEnabled = false;
            _btnUpdate.IsEnabled = false;
            _btnUpdateAll.IsEnabled = false;   // showUpdateState gives it back
            if (_btnGoBack != null) _btnGoBack.IsEnabled = false;
            string what = string.Format(DisplayString.Translate("Downloading Roda {0} ({1})"),
                release.Version, UpdateRules.SizeText(release.Setup.Size));
            _txtUpdateStatus.Text = what + "...";
            var progress = new Progress<int>(p => _txtUpdateStatus.Text = $"{what}... {p}%");
            var (path, error) = await RodaUpdater.DownloadAsync(release, progress);
            if (path == null)
            {
                _txtUpdateStatus.Text = string.Format(DisplayString.Translate("Not updated: {0}."), DisplayString.Translate(error));
                _btnCheck.IsEnabled = true;
                showUpdateState();
                return;
            }
            _txtUpdateStatus.Text = string.Format(DisplayString.Translate("Roda {0} is downloaded and verified."), release.Version);

            if (!confirm)
            {
                var splash = new UpdatingSplash(release.Version);
                splash.Show();
                if (!RodaUpdater.RunSetup(path))
                {
                    splash.Close();
                    _txtUpdateStatus.Text = DisplayString.Translate("Not updated: the setup could not be started.");
                    _btnCheck.IsEnabled = true;
                    showUpdateState();
                }
                return;
            }

            RodaMessage.ShowOkCancel(this,
                back
                    ? string.Format(DisplayString.Translate("Roda closes now, goes back to {0} and starts again in a few seconds. Your settings stay, and Check for updates offers the newer Roda again."), release.Version)
                    : string.Format(DisplayString.Translate("Roda closes now, updates to {0} and starts again in a few seconds."), release.Version),
                DisplayString.Translate(back ? "Go back to an earlier Roda" : "Update Roda"),
                RodaMessageImage.Default,
                DisplayString.Translate("Go on"),
                DisplayString.Translate("Cancel"),
                result =>
                {
                    if (result == true)
                    {
                        var splash = new UpdatingSplash(release.Version);
                        splash.Show();
                        if (!RodaUpdater.RunSetup(path))
                        {
                            splash.Close();
                            _txtUpdateStatus.Text = DisplayString.Translate("Not updated: the setup could not be started.");
                            _btnCheck.IsEnabled = true;
                            showUpdateState();
                        }
                    }
                    else
                    {
                        _txtUpdateStatus.Text = DisplayString.Translate("Not updated: you cancelled. The downloaded setup is deleted when Roda starts next.");
                        _btnCheck.IsEnabled = true;
                        showUpdateState();
                    }
                });
        }
#endif

        /// <summary>Shows Roda and its parts (the Roda menu's "Roda x is ready", 3024A).</summary>
        public void ShowUpdates() => TabUpdates.IsSelected = true;

        public void CheckUpdatesNow()
        {
#if !RODAPE
            if (_btnCheck != null && _btnCheck.IsEnabled) _ = checkForUpdates();
#endif
        }
    }
}
