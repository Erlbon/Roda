// Roda addition (new file, 24 Dec 2026, card 4277A). Licensed under the Apache License 2.0. Desktop build only.
// The Printers window: the printers, which one is the default, and what waits at each, with Pause and Cancel. A printer that has
// run out of paper or has a jam says so on its row. What it shows and does is PrintersModel's (Roda.ActionCentre), which
// talks to Windows' print service on background threads; this file draws it, ticks the waiting clocks and asks for a fresh
// look every few seconds while the window is open. Adding a printer opens Windows' own page.

using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Threading;
using ManagedShell.Common.Logging;
using Roda.ActionCentre.Printers;
using Roda.Common;
using Roda.Common.Loading;
using Roda.Common.Localization;
using Roda.Common.WindowsSettings;

namespace Roda
{
    public partial class PrintersWindow : Window
    {
        private static PrintersWindow _open;

        private readonly PrintersModel _model;
        private readonly WaitLine _listing = new WaitLine();
        private readonly DispatcherTimer _clock = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        private readonly DispatcherTimer _poll = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        private DateTime _listingSince;
        private bool _listingShown;

        public static void ShowOne()
        {
            if (_open != null)
            {
                _open.Activate();
                return;
            }
            _open = new PrintersWindow(new SpoolerPrintSystem());
            _open.Closed += (s, e) => _open = null;
            _open.Show();
            _open.Activate();
        }

        private PrintersWindow(IPrintSystem printSystem)
        {
            InitializeComponent();
            ButtonLook.Use(this);
            this.KeepInWorkArea();
            Title = AutoTranslate.Text("Printers");
            AutomationProperties.SetName(PrinterList, Title);
            _model = new PrintersModel(printSystem);
            Root.DataContext = _model;
            ListingHost.Children.Insert(0, _listing);
            _model.PropertyChanged += ModelChanged;
            _clock.Tick += (s, e) =>
            {
                _model.Tick();
                ShowListingWait();
            };
            _poll.Tick += async (s, e) => await _model.RefreshAsync();
            Closed += (s, e) =>
            {
                _clock.Stop();
                _poll.Stop();
            };
            _poll.Start();
            _ = _model.RefreshAsync();
        }

        private void ModelChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(PrintersModel.IsListing))
            {
                if (_model.IsListing)
                {
                    _listingSince = DateTime.UtcNow;
                    ShowListingWait();
                }
                else if (_listingShown)
                {
                    _listing.End("");
                    _listingShown = false;
                }
            }
            else if (e.PropertyName == nameof(PrintersModel.AnyWorking))
            {
                _clock.IsEnabled = _model.AnyWorking;
            }
        }

        // with printers already on show, a look that is over in a second changes nothing on screen
        private void ShowListingWait()
        {
            if (!_model.IsListing || _listingShown) return;
            if (_model.Printers.Count > 0 && DateTime.UtcNow - _listingSince < TimeSpan.FromSeconds(1)) return;
            _listing.Begin(AutoTranslate.Text("Looking for printers"), since: _listingSince);
            _listingShown = true;
        }

        private async void SetDefault_Click(object sender, RoutedEventArgs e)
        {
            if (_model.Selected != null) await _model.SetDefaultAsync(_model.Selected);
        }

        private async void PausePrinter_Click(object sender, RoutedEventArgs e)
        {
            if (_model.Selected != null) await _model.PausePrinterAsync(_model.Selected);
        }

        private async void PauseDocument_Click(object sender, RoutedEventArgs e)
        {
            if (_model.Selected != null && ((FrameworkElement)sender).DataContext is DocumentRow document)
                await _model.PauseDocumentAsync(_model.Selected, document);
        }

        private async void CancelDocument_Click(object sender, RoutedEventArgs e)
        {
            if (_model.Selected != null && ((FrameworkElement)sender).DataContext is DocumentRow document)
                await _model.CancelDocumentAsync(_model.Selected, document);
        }

        private void AddPrinter_Click(object sender, RoutedEventArgs e)
        {
            string page = WindowsSettingsPages.Find("printers").Target;
            try
            {
                Process.Start(new ProcessStartInfo(page) { UseShellExecute = true })?.Dispose();
            }
            catch (Exception ex)
            {
                ShellLogger.Error($"Printers window: unable to open {page}: {ex.Message}");
            }
        }

        private async void CheckAgain_Click(object sender, RoutedEventArgs e) => await _model.RefreshAsync();

        private void Close_Click(object sender, RoutedEventArgs e) => Close();

        private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                Close();
            }
        }

        private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed && e.OriginalSource is System.Windows.Controls.Border)
            {
                try { DragMove(); } catch (InvalidOperationException) { }
            }
        }
    }
}
