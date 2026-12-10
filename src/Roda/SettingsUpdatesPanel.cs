using ManagedShell.Common.Helpers;
using ManagedShell.Common.Logging;
using Roda.Common;
using Roda.Common.Localization;
using Roda.Common.Updates;
#if !RODAPE
using Roda.Updates;
#endif
using System;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;

namespace Roda
{
    // Roda addition (7 Dec 2026, 2315C-2320A): Settings' own "Updates" page (first a section on Advanced; Erlend 7 Dec: its
    // own page), built in code so the XAML keeps one host panel (pnlUpdates). Two buttons and nothing that runs by itself (card 411 stands): "Check for updates" asks
    // GitHub and shows the answer here (2316A); "Update now" is greyed until a check found something newer (2317A),
    // then downloads the setup with progress, checks it (2319A), asks once and runs it silently (2318A). A Roda that was
    // unzipped rather than installed gets "Open the release page" in its place (2320A). The Roda menu's "Check for
    // updates" opens this page (2315C).
    public partial class SettingsUI
    {
#if !RODAPE
        private static DateTime? _lastLooked;              // this session only; Roda keeps no update state on disk
        private static ReleaseInfo _found;                 // the newer release the last check found, or null
        private TextBlock _txtUpdateNewest, _txtUpdateStatus, _txtUpdateLooked;
        private Button _btnCheck, _btnUpdate;
        private CancellationTokenSource _updateCancel;
        private StackPanel _pnlPartUpdates;                // the parts' share of the answer (2624A, SettingsSpokesPanel.cs)
#endif

        private void loadUpdates()
        {
#if RODAPE
            TabUpdates.Visibility = Visibility.Collapsed;   // a PE is rebuilt, not updated
            return;
#else
            bool installed = RodaUpdater.InstalledWithSetup;
            string how = installed
                ? DisplayString.Translate("installed with the setup")
                : string.Format(DisplayString.Translate("unzipped into {0}"), RodaUpdater.RunningFrom.TrimEnd('\\'));
            pnlUpdates.Children.Add(new TextBlock
            {
                Text = string.Format(DisplayString.Translate("This Roda: {0} ({1})"), RodaUpdater.RunningVersion, how),
                Margin = new Thickness(5, 2, 5, 2),
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = 460,
            });

            _txtUpdateNewest = new TextBlock { Margin = new Thickness(5, 2, 5, 2), TextWrapping = TextWrapping.Wrap, MaxWidth = 460, Visibility = Visibility.Collapsed };
            pnlUpdates.Children.Add(_txtUpdateNewest);

            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(5, 4, 5, 2) };
            _btnCheck = new Button { Content = "Check for updates", Padding = new Thickness(10, 2, 10, 2), ToolTip = "Asks GitHub for the newest Roda and every part. Roda never looks by itself." };
            _btnCheck.Click += async (s, e) => await checkForUpdates();
            row.Children.Add(_btnCheck);

            if (installed)
            {
                _btnUpdate = new Button { Content = "Update now", Padding = new Thickness(10, 2, 10, 2), Margin = new Thickness(6, 0, 0, 0), IsEnabled = false,
                    ToolTip = "Downloads the newer setup, checks it, and after one question runs it: Roda closes, updates and starts again." };
                _btnUpdate.Click += async (s, e) => await updateNow();
            }
            else
            {
                _btnUpdate = new Button { Content = "Open the release page", Padding = new Thickness(10, 2, 10, 2), Margin = new Thickness(6, 0, 0, 0),
                    ToolTip = "This Roda was unzipped into a folder of your own, so the new zip is fetched by hand." };
                _btnUpdate.Click += (s, e) => ShellHelper.StartProcess(_found?.PageUrl ?? UpdateRules.ReleasesPage);
            }
            row.Children.Add(_btnUpdate);

            _txtUpdateLooked = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0), Opacity = 0.8 };
            row.Children.Add(_txtUpdateLooked);
            pnlUpdates.Children.Add(row);

            _txtUpdateStatus = new TextBlock { Margin = new Thickness(5, 2, 5, 8), TextWrapping = TextWrapping.Wrap, MaxWidth = 460, Opacity = 0.8 };
            if (!installed)
                _txtUpdateStatus.Text = DisplayString.Translate("This Roda was unzipped, not installed with the setup, so it cannot update itself: fetch the new zip from the release page.");
            pnlUpdates.Children.Add(_txtUpdateStatus);

            // Spoke Manager (10 Dec 2026, 2624A): the same check covers every part; their answer shows here
            _pnlPartUpdates = new StackPanel { Orientation = Orientation.Vertical, Margin = new Thickness(5, 0, 5, 8), Visibility = Visibility.Collapsed };
            pnlUpdates.Children.Add(_pnlPartUpdates);

            showUpdateState();
            showPartUpdates();
#endif
        }

#if !RODAPE
        private void showUpdateState()
        {
            _txtUpdateLooked.Text = _lastLooked == null
                ? DisplayString.Translate("Last looked: never")
                : string.Format(DisplayString.Translate("Last looked: {0}"), _lastLooked.Value.ToString("HH:mm"));
            if (_btnUpdate != null && RodaUpdater.InstalledWithSetup)
                _btnUpdate.IsEnabled = _found != null && _found.Setup != null;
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
            if (_btnSpokesCheck != null) _btnSpokesCheck.IsEnabled = false;
            _txtUpdateStatus.Text = DisplayString.Translate("Asking GitHub...");
            if (_txtSpokesStatus != null) _txtSpokesStatus.Text = DisplayString.Translate("Asking GitHub...");
            var (release, error) = await RodaUpdater.CheckAsync();
            try
            {
                await Roda.MenuBar.Spokes.SpokeManager.Instance.CheckAsync(release?.Release);
            }
            catch (Exception e)
            {
                ShellLogger.Warning($"Updates: the parts could not be looked up: {e.Message}");
            }
            if (_txtSpokesStatus != null) _txtSpokesStatus.Text = "";
            _lastLooked = DateTime.Now;
            _btnCheck.IsEnabled = true;
            if (_btnSpokesCheck != null) _btnSpokesCheck.IsEnabled = true;
            if (release == null)
            {
                _found = null;
                showNewest(null);
                _txtUpdateStatus.Text = string.Format(DisplayString.Translate("Could not look for updates: {0}."), DisplayString.Translate(error));
            }
            else
            {
                _found = UpdateRules.IsNewer(RodaUpdater.RunningVersion, release.Version) ? release : null;
                showNewest(release);
                _txtUpdateStatus.Text = RodaUpdater.InstalledWithSetup ? "" : DisplayString.Translate("This Roda was unzipped, not installed with the setup, so it cannot update itself: fetch the new zip from the release page.");
            }
            showUpdateState();
            showPartUpdates();
            showSpokes();
        }

        private async System.Threading.Tasks.Task updateNow()
        {
            var release = _found;
            if (release?.Setup == null) return;
            _btnCheck.IsEnabled = false;
            _btnUpdate.IsEnabled = false;
            _updateCancel = new CancellationTokenSource();
            string what = string.Format(DisplayString.Translate("Downloading {0} ({1}) from github.com/Erlbon/Roda to {2}"),
                release.Setup.Name, UpdateRules.SizeText(release.Setup.Size), RodaUpdater.DownloadFolder);
            _txtUpdateStatus.Text = what + "...";
            var progress = new Progress<int>(p => _txtUpdateStatus.Text = $"{what}... {p}%");
            var (path, error) = await RodaUpdater.DownloadAsync(release, progress, _updateCancel.Token);
            if (path == null)
            {
                _txtUpdateStatus.Text = string.Format(DisplayString.Translate("Not updated: {0}."), DisplayString.Translate(error));
                _btnCheck.IsEnabled = true;
                showUpdateState();
                return;
            }
            _txtUpdateStatus.Text = string.Format(DisplayString.Translate("{0} is downloaded and matches SHA256SUMS.txt."), release.Setup.Name);

            RodaMessage.ShowOkCancel(this,
                string.Format(DisplayString.Translate("Roda closes now, updates to {0} and starts again in a few seconds."), release.Version),
                DisplayString.Translate("Update Roda"),
                RodaMessageImage.Default,
                DisplayString.Translate("Go on"),
                DisplayString.Translate("Cancel"),
                result =>
                {
                    if (result == true)
                    {
                        if (!RodaUpdater.RunSetup(path))
                            _txtUpdateStatus.Text = DisplayString.Translate("Not updated: the setup could not be started.");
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

        /// <summary>Shows the Updates page (for the Roda menu's "Check for updates", 2315C).</summary>
        public void ShowUpdates()
        {
            if (TabUpdates.Visibility == Visibility.Visible) TabUpdates.IsSelected = true;
        }
    }
}
