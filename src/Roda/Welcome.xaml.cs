using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Roda.AppGrabber;
using Roda.Application.Interfaces;
using Roda.Common;
using Roda.Common.Localization;
using ManagedShell.Common.Helpers;

namespace Roda
{
    /// <summary>
    /// Roda change (6 Dec 2026, 2003-2014): the "Set up Roda" page, Roda's first run in place of Cairo's tour.
    /// </summary>
    public partial class Welcome : Window
    {
        private readonly IAppGrabber _appGrabber;
        private readonly IRodaApplication _rodaApplication;
        private readonly IThemeService _themeService;
        private readonly Settings _settings;

        private string _initialLanguage = "en_US";
        private bool _loading;

        public Welcome(IRodaApplication rodaApplication, IAppGrabber appGrabber, IThemeService themeService, Settings settings)
        {
            _appGrabber = appGrabber;
            _rodaApplication = rodaApplication;
            _themeService = themeService;
            _settings = settings;

            InitializeComponent();

            _loading = true;
            LoadLanguages();
            LoadThemes();
            chkFollowWindows.IsChecked = _settings.FollowWindowsMode;
            chkFollowWindows.Checked += (s, e) => _settings.FollowWindowsMode = true;
            chkFollowWindows.Unchecked += (s, e) => _settings.FollowWindowsMode = false;
            _loading = false;

            AddSunClockLine();
            AddWallpaperLine();
            ShowPinsLine();
            ShowWhatChanged();

            // RodaPE change (2 Dec 2026, card 416): closing the wizard any way (X, Alt+F4) also ends the first run,
            // so it does not come back at every start.
            // Roda change (6 Dec 2026, 2008 2027A): the Close button, Esc and "Start using Roda" end it the same way; a
            // new language now restarts Roda after the page, so the page no longer comes back for it.
            Closed += (sender, e) => _settings.IsFirstRun = false;
        }

        #region The lines

        private void LoadLanguages()
        {
            _initialLanguage = _settings.Language;

            cboLangSelect.DisplayMemberPath = "Key";
            cboLangSelect.SelectedValuePath = "Value";

            foreach (KeyValuePair<string, string> lang in DisplayString.Languages)
            {
                cboLangSelect.Items.Add(lang);
            }

            cboLangSelect.SelectedValue = _settings.Language;
        }

        private void LoadThemes()
        {
            foreach (string theme in _themeService.GetThemes())
            {
                cboTheme.Items.Add(theme);
            }
            cboTheme.SelectedItem = ThemeNames.ToDisplay(_settings.Theme);
        }

        /// <summary>
        /// HOOK (2010; 1995D, 1997A): "Switch at sunrise and sunset" with a town picked from a list (or coordinates),
        /// and "At fixed times" as the other choice, worked out by Roda itself with no location service. Roda has no
        /// sun clock yet, so the line is not shown. When it is built, add its controls to pnlSunClock here, already at
        /// their default (off).
        /// </summary>
        private void AddSunClockLine()
        {
        }

        /// <summary>
        /// HOOK (2010; 2000A): "Use Roda's wheel as the wallpaper", unticked beside Explorer (nothing changes unless
        /// ticked); as the shell the wheel is already the default and Windows' wallpaper is one click away. Roda does not
        /// ship its wallpapers yet (1995D, 1999A), so the line is not shown. When they ship, add the tick to pnlWallpaper
        /// here, unticked when !EnvironmentHelper.IsAppRunningAsShell.
        /// </summary>
        private void AddWallpaperLine()
        {
        }

        /// <summary>2014: the Windows taskbar's pins are copied into the app bar's pins on the first start (the Programs
        /// list does it when it has no file yet); the line says so when there were any.</summary>
        private void ShowPinsLine()
        {
            if (_appGrabber?.QuickLaunch != null && _appGrabber.QuickLaunch.Count > 0 && _settings.EnableAppBar)
            {
                txtPins.Visibility = Visibility.Visible;
            }
        }

        /// <summary>2011: what Roda changes, and only the ways back that exist (Exit Roda beside Explorer; as the shell
        /// the Start-menu item, Roda Settings and the uninstaller). 1859A's "Start Explorer for this session" is not built:
        /// add it here when it is.</summary>
        private void ShowWhatChanged()
        {
            if (EnvironmentHelper.IsAppRunningAsShell)
            {
                txtChanged.Text = DisplayString.sSetup_ChangedShell;
                txtWaysBack.Text = DisplayString.sSetup_WaysBackShell;
            }
            else
            {
                txtChanged.Text = DisplayString.sSetup_ChangedBeside;
                txtWaysBack.Text = DisplayString.sSetup_WaysBackBeside;
            }
        }

        #endregion

        #region Changes

        private void cboLangSelect_DropDownClosed(object sender, EventArgs e)
        {
            // Roda change (6 Dec 2026, 2027A): no restart at the pick. The language is saved at once, and Roda restarts
            // in it once, when "Start using Roda" is pressed (Close or Esc: from Roda's next start).
            if (!(cboLangSelect.SelectedValue is string picked) || picked == _settings.Language) return;
            _settings.Language = picked;
            txtLanguageNote.Visibility = _settings.Language != _initialLanguage ? Visibility.Visible : Visibility.Collapsed;
        }

        /// <summary>The theme picked here is also the theme for Windows' present mode, so ticking "Follow Windows" keeps
        /// it (a light theme goes in the "when light" list, any other in the "when dark" list).</summary>
        private void cboTheme_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading || !(cboTheme.SelectedItem is string picked)) return;
            if (ThemeNames.ToDisplay(_settings.Theme) == picked) return;
            string saved = ThemeNames.ToSaved(picked, false);
            if (ThemeNames.IsLight(picked)) _settings.ThemeWhenLight = saved;
            else _settings.ThemeWhenDark = saved;
            _settings.Theme = saved;
        }

        #endregion

        #region Buttons and keys

        private void btnStart_Click(object sender, RoutedEventArgs e)
        {
            bool newLanguage = _settings.Language != _initialLanguage;
            Close();   // ends the first run
            if (newLanguage)
            {
                _rodaApplication?.RestartRoda();   // 2027A: the one restart, in the new language
            }
        }

        private void btnClose_Click(object sender, RoutedEventArgs e) => Close();

        private void btnWhatIsWhere_Click(object sender, RoutedEventArgs e)
        {
            WhatIsWhere.ShowOne(_settings);
            Close();
        }

        private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            // 2008: Esc closes, unless a list is open (Esc then only closes the list)
            if (e.Key == Key.Escape && !cboLangSelect.IsDropDownOpen && !cboTheme.IsDropDownOpen)
            {
                e.Handled = true;
                Close();
            }
        }

        private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed && e.OriginalSource is Border)
            {
                try { DragMove(); } catch (InvalidOperationException) { }
            }
        }

        #endregion
    }
}
