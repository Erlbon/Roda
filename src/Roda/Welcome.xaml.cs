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
            this.KeepInWorkArea();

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
        /// 2010 2033A 2038B (7 Dec 2026): "Light and dark bars follow the time of day", a tick of its own. At its default
        /// (unticked beside Explorer, ticked as the shell, DayCycle.IsOn); a click writes it.
        /// </summary>
        private void AddSunClockLine()
        {
            chkBarsFollowDay.IsChecked = DayCycle.IsOn(_settings.BarsFollowDay, EnvironmentHelper.IsAppRunningAsShell);
            chkBarsFollowDay.Checked += (s, e) => _settings.BarsFollowDay = true;
            chkBarsFollowDay.Unchecked += (s, e) => _settings.BarsFollowDay = false;
        }

        /// <summary>
        /// 2010 2000A 2038B (7 Dec 2026): "Use Roda's wheel as the wallpaper", unticked beside Explorer (nothing changes
        /// unless ticked), ticked as the shell. The note says what Roda does with Windows' wallpaper.
        /// </summary>
        private void AddWallpaperLine()
        {
            bool shell = EnvironmentHelper.IsAppRunningAsShell;
            chkWheelWallpaper.IsChecked = DayCycle.IsOn(_settings.WheelWallpaper, shell);
            chkWheelWallpaper.Checked += (s, e) => _settings.WheelWallpaper = true;
            chkWheelWallpaper.Unchecked += (s, e) => _settings.WheelWallpaper = false;
            txtWheelNote.Text = shell ? DisplayString.sSetup_WheelShell : DisplayString.sSetup_WheelBeside;
#if !RODAPE
            AddGetWallpapers();
#endif
        }

#if !RODAPE
        /// <summary>
        /// 2672C (10 Dec 2026): Roda's wallpapers are a part of their own, no longer in the setup, so a Roda without them
        /// offers "Get Roda's wallpapers" first; the tick waits until they are here. Fetched as the Spokes page's Add
        /// does: looked up, one question with the size, then downloaded and checked (SpokeManager). An install that has
        /// them keeps them and sees nothing new.
        /// </summary>
        private void AddGetWallpapers()
        {
            if (Roda.DynamicDesktop.Wallpaper.WheelPictureFiles.AreThere) return;
            var manager = Roda.MenuBar.Spokes.SpokeManager.Instance;
            var part = manager.Find("wallpapers");
            if (part == null) return;

            chkWheelWallpaper.IsEnabled = false;
            var get = new Button { Style = (Style)FindResource("RodaButtonStyle"), Content = DisplayString.Translate("Get Roda's wallpapers"), HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(10, 2, 10, 2), Margin = new Thickness(0, 0, 0, 6) };
            var status = new TextBlock { Style = TryFindResource("SetupNote") as Style, Text = DisplayString.Translate("Roda's wheel needs its pictures (about 4 MB from github.com/Erlbon/Roda); nothing is downloaded until you press the button.") };
            pnlWallpaper.Children.Insert(0, status);
            pnlWallpaper.Children.Insert(0, get);
            get.Click += async (s, e) =>
            {
                get.IsEnabled = false;
                try
                {
                    status.Text = DisplayString.Translate("Asking GitHub...");
                    var lookup = await manager.LookUpAsync(part);
                    if (lookup.Error != null)
                    {
                        status.Text = string.Format(DisplayString.Translate("Could not look it up: {0}."), DisplayString.Translate(lookup.Error));
                        return;
                    }
                    if (lookup.Release == null || lookup.File == null)
                    {
                        status.Text = DisplayString.Translate("Roda's wallpapers are not released yet. Roda and its parts, in Roda settings, can get them later.");
                        return;
                    }
                    // 2773: the first part put in the Roda folder asks where that is, once
                    if (manager.InRodaFolder(part) && !Roda.MenuBar.RodaFolderQuestion.EnsureChosen(this)) { status.Text = ""; return; }
                    var answer = new System.Threading.Tasks.TaskCompletionSource<bool>();
                    RodaMessage.ShowOkCancel(this,
                        string.Format(DisplayString.Translate("Download {0} {1} ({2}) from github.com/{3} and put it in {4}?"),
                            part.ShownName, lookup.Release.Version?.ToString() ?? lookup.Release.Tag, Roda.Common.Updates.UpdateRules.SizeText(lookup.File.Size), lookup.Release.Repository, manager.FolderOf(part)),
                        DisplayString.Translate("Add a part"), RodaMessageImage.Default, DisplayString.Translate("Download"), DisplayString.Translate("Cancel"),
                        result => answer.TrySetResult(result == true));
                    if (!await answer.Task) { status.Text = ""; return; }
                    string what = string.Format(DisplayString.Translate("Downloading {0}"), part.ShownName);
                    var progress = new Progress<double>(p => status.Text = $"{what}... {Math.Round(p * 100)} %");
                    string error = await manager.InstallAsync(part, progress);
                    if (error != null)
                    {
                        status.Text = string.Format(DisplayString.Translate("Not put in place: {0}."), DisplayString.Translate(error));
                        return;
                    }
                    Roda.DynamicDesktop.Wallpaper.WheelPictureFiles.Reset();
                    pnlWallpaper.Children.Remove(get);
                    status.Text = DisplayString.Translate("Roda's wallpapers are in place.");
                    chkWheelWallpaper.IsEnabled = true;
                }
                finally
                {
                    get.IsEnabled = true;
                }
            };
        }
#endif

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

        private void cboLangSelect_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            // Roda change (6 Dec 2026, 2027A): no restart at the pick. The language is saved at once, and Roda restarts
            // in it once, when "Start using Roda" is pressed (Close or Esc: from Roda's next start).
            if (_loading || !(cboLangSelect.SelectedValue is string picked) || picked == _settings.Language) return;
            _settings.Language = picked;
            // the note about the restart is the one text in the language just picked (the rest of the window keeps its language until the restart)
            AutoTranslate.SetKeep(txtLanguageNote, true);
            txtLanguageNote.Text = DisplayString.In(picked, nameof(DisplayString.sSetup_LanguageAtStart));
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
