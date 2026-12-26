// Roda addition (new file, 16 Dec 2026). Licensed under the Apache License 2.0.
// The Programs menu's Install page ("Install programs"): the menu keeps its own columns and categories, and shows Roda's
// recommended programs in them with a tick box on each row, instead of a window of its own. Desktop build only.

using Roda.AppGrabber;
using Roda.Common.Localization;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
#if !RODAPE
using Roda.Programs;
#endif

namespace Roda.MenuBar
{
    public partial class ProgramsMenu
    {
        /// <summary>True on the category columns while the menu is in install mode; inherited by every row in them.</summary>
        public static readonly DependencyProperty InstallingProperty = DependencyProperty.RegisterAttached(
            "Installing", typeof(bool), typeof(ProgramsMenu), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.Inherits));

        public static bool GetInstalling(DependencyObject d) => (bool)d.GetValue(InstallingProperty);
        public static void SetInstalling(DependencyObject d, bool value) => d.SetValue(InstallingProperty, value);

        private bool _installing;

#if !RODAPE
        private IReadOnlyList<ProgramOffer> _offers = Array.Empty<ProgramOffer>();
        private List<ProgramOffer> _shown = new List<ProgramOffer>();   // the offers the search and the filters let through
        private bool _installBusy;   // programs are being installed: Install waits
        private bool _scanning;      // the PC's programs are being read: Install waits, except for web apps (3912B), which need no scan
        private string _installStatus = "";

        /// <summary>The buttons act on the press: the menu item around the menu takes the click.</summary>
        private void WireInstallBar()
        {
            void OnPress(UIElement element, Action action)
            {
                element.PreviewMouseLeftButtonDown += (s, e) => { e.Handled = true; action(); };
                // the mouse press is handled above, so a Click comes only from the keyboard (3463)
                if (element is System.Windows.Controls.Button key) key.Click += (s, e) => { e.Handled = true; action(); };
            }

            OnPress(btnInstallBack, EndInstalling);
            OnPress(btnInstallRun, () => _ = InstallTickedAsync());
            OnPress(tglOpenOnly, () => Flip(tglOpenOnly));
            OnPress(tglClassic, () => TickTier("classic"));
            OnPress(tglChoice, () => TickTier("choice"));
            // OnPress wires Click for a Button only: on these ToggleButtons Space and a screen reader's toggle act through Checked and Unchecked
            RoutedEventHandler openOnly = (s, e) => { if (!_settingTicks) RebuildGroups(); };
            tglOpenOnly.Checked += openOnly;
            tglOpenOnly.Unchecked += openOnly;
            foreach ((ToggleButton button, string stamp) in new[] { (tglClassic, "classic"), (tglChoice, "choice") })
            {
                RoutedEventHandler tier = (s, e) => { if (!_settingTicks) TickTier(stamp); };
                button.Checked += tier;
                button.Unchecked += tier;
            }
            // like edit mode, it ends when the menu closes, unless programs are being installed (their window takes the keyboard)
            IsVisibleChanged += (s, e) =>
            {
                if (e.NewValue is bool shown && !shown && _installing && !_installBusy && !_scanning) EndInstalling();
            };
        }

        private bool _settingTicks;   // set while the code ticks the three buttons itself: that must not work them again

        private void Flip(ToggleButton button)
        {
            _settingTicks = true;
            button.IsChecked = button.IsChecked != true;
            _settingTicks = false;
            RebuildGroups();
        }

        private void BeginInstalling()
        {
            if (_editing) editToggle.IsChecked = false;
            _installing = true;
            _installBusy = false;
            _scanning = false;
            ShowPage();
            SetInstalling(programsScroller, true);
            topList.ItemTemplate = (DataTemplate)FindResource("OfferTileTemplate");
            _settingTicks = true;
            tglOpenOnly.IsChecked = false;
            _settingTicks = false;
            _installStatus = "";
            txtSearch.Text = "";
            try
            {
                _offers = ProgramOffer.Read();
            }
            catch (Exception ex)
            {
                _offers = Array.Empty<ProgramOffer>();
                _installStatus = ProgramsText.F("Could not read the programs: {0}", ex.Message);
            }
            _webLine = new WebAddressLine();
            MarkWebAppsInstalled();
            RebuildGroups();
            if (_offers.Count > 0) _ = MarkInstalledAsync(_offers);
        }

        private void EndInstalling()
        {
            _installing = false;
            _offers = Array.Empty<ProgramOffer>();
            _shown = new List<ProgramOffer>();
            SetInstalling(programsScroller, false);
            topList.ItemsSource = null;
            topList.ItemTemplate = (DataTemplate)FindResource("TopTileTemplate");
            _tiles = new List<ProgramsMenuTile>();
            ShowPage();
            txtSearch.Text = "";
            _builtFrom = null;
            RebuildGroups();
        }

        /// <summary>4221, 4222: what belongs to the page on show, the programs or Install.</summary>
        private void ShowPage()
        {
            Visibility install = _installing ? Visibility.Visible : Visibility.Collapsed;
            Visibility programs = _installing ? Visibility.Collapsed : Visibility.Visible;
            installHead.Visibility = installBar.Visibility = installFoot.Visibility = install;
            viewSwitch.Visibility = btnAddPrograms.Visibility = editFoot.Visibility = programs;
            programsScroller.ScrollToTop();
        }

        #region Web apps by address (4223)
        private WebAddressLine _webLine;

        /// <summary>The address line of the Web apps box.</summary>
        public sealed class WebAddressLine : System.ComponentModel.INotifyPropertyChanged
        {
            public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged;
            private string _address = "", _message = "";
            public string Address { get => _address; set { _address = value; Changed(nameof(Address)); } }
            public string Message { get => _message; set { _message = value; Changed(nameof(Message)); } }
            public bool IsBusy { get; set; }
            private void Changed(string name) => PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(name));
        }

        private void webAdd_Click(object sender, RoutedEventArgs e)
        {
            e.Handled = true;
            _ = AddWebAddressAsync();
        }

        private void webAddress_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == System.Windows.Input.Key.Enter)
            {
                e.Handled = true;
                _ = AddWebAddressAsync();
            }
            else if (e.Key == System.Windows.Input.Key.Escape && _webLine.Address.Length > 0)
            {
                e.Handled = true;
                _webLine.Address = "";
            }
        }

        private async Task AddWebAddressAsync()
        {
            WebAddressLine line = _webLine;
            if (line.IsBusy || string.IsNullOrWhiteSpace(line.Address)) return;
            line.IsBusy = true;
            line.Message = AutoTranslate.Text("Looking at the site...");
            try
            {
                (bool added, string message) = await AddWebApp(line.Address);
                line.Message = message;
                if (added)
                {
                    line.Address = "";
                    ForgetMissingWebApps();   // the same site under a new name replaces its old shortcut
                    MarkWebAppsInstalled();
                }
            }
            catch (Exception ex)
            {
                line.Message = ex.Message;
            }
            line.IsBusy = false;
        }

        private void MarkWebAppsInstalled()
        {
            foreach (ProgramOffer web in _offers.Where(o => o.IsWeb && Roda.Machines.WebAppShortcuts.Find(o.WebAddress) != null)) web.SetInstalled();   // 3912B
        }
        #endregion

        /// <summary>The list shows at once; reading the PC's programs takes several seconds, and only the "installed"
        /// marks wait for it.</summary>
        private async Task MarkInstalledAsync(IReadOnlyList<ProgramOffer> offers)
        {
            _scanning = true;
            _installStatus = ProgramsText.L("Looking at the programs on this PC...");
            UpdateInstallBar();
            string status;
            try
            {
                status = await ProgramOffer.MarkInstalledAsync(offers);
            }
            catch (Exception ex)
            {
                status = ProgramsText.F("Could not read the programs: {0}", ex.Message);
            }
            if (!ReferenceEquals(offers, _offers)) return;   // the mode ended, or began again, meanwhile
            _scanning = false;
            _installStatus = status;
            UpdateInstallBar();   // the rows mark themselves, where they are (4222)
        }

        private async Task InstallTickedAsync()
        {
            List<ProgramOffer> picked = _offers.Where(o => o.IsTicked).ToList();
            if (picked.Count == 0 || _installBusy || _scanning && picked.Any(o => !o.IsWeb)) return;
            _installBusy = true;
            _installStatus = picked.Count == 1
                ? ProgramsText.F("Installing {0}...", picked[0].Name)
                : ProgramsText.F("Installing {0} programs...", picked.Count);
            UpdateInstallBar();
            try
            {
                // 3912B: a web app is only added to the menu; the programs go through Spoke-Capio
                int webDone = 0;
                foreach (ProgramOffer web in picked.Where(o => o.IsWeb))
                {
                    await Roda.Machines.WebAppShortcuts.AddAsync(web.Name, web.WebAddress);
                    web.SetInstalled();
                    webDone++;
                }
                List<ProgramOffer> programs = picked.Where(o => !o.IsWeb).ToList();
                (int done, int failed, bool reboot) = programs.Count > 0 ? await ProgramOffer.InstallAsync(programs) : (0, 0, false);
                done += webDone;
                _installStatus = failed == 0 ? ProgramsText.F("{0} installed.", done) : ProgramsText.F("{0} installed, {1} not.", done, failed);
                if (reboot) _installStatus += " " + ProgramsText.L("Restart Windows to finish.");
            }
            catch (Exception ex)
            {
                _installStatus = ex.Message;
            }
            _installBusy = false;
            if (!_installing) return;
            if (!IsVisible) EndInstalling();   // closed meanwhile: the progress window has said how it went
            else UpdateInstallBar();
        }

        /// <summary>A click on a row ticks or unticks it; the menu stays open.</summary>
        private void offerRow_Click(object sender, RoutedEventArgs e)
        {
            e.Handled = true;
            if (!(sender is MenuItem item) || !(item.DataContext is ProgramOffer offer)) return;
            offer.IsTicked = !offer.IsTicked;
            UpdateInstallBar();
        }

        /// <summary>A heading's click in install mode ticks every program under it still on offer, or unticks them when
        /// all are ticked. False outside install mode.</summary>
        private bool TickOffers(ProgramsMenuHeading heading)
        {
            if (!_installing || heading.IsFolded) return false;   // a folded heading unfolds, as outside install mode
            IEnumerable<object> rows = heading is ProgramsMenuSection section
                ? section.Groups.SelectMany(g => g.Category.Cast<object>())
                : ((ProgramsMenuGroup)heading).Category.Cast<object>();
            List<ProgramOffer> open = rows.OfType<ProgramOffer>().Where(o => !o.IsInstalled).ToList();
            bool tick = open.Any(o => !o.IsTicked);
            foreach (ProgramOffer o in open) o.IsTicked = tick;
            UpdateInstallBar();
            return true;
        }

        /// <summary>A tier's button ticks every program of that tier on show and still on offer, or unticks them when all
        /// are ticked.</summary>
        private void TickTier(string stamp)
        {
            List<ProgramOffer> rows = InTier(stamp);
            bool tick = rows.Any(o => !o.IsTicked);
            foreach (ProgramOffer o in rows) o.IsTicked = tick;
            UpdateInstallBar();
        }

        private List<ProgramOffer> InTier(string stamp) => _shown.Where(o => !o.IsInstalled && o.Entry.Stamps.Contains(stamp)).ToList();

        private void UpdateInstallBar()
        {
            int ticked = _offers.Count(o => o.IsTicked);
            txtInstallRun.Text = ticked == 0 ? AutoTranslate.Text("Install")
                : ticked == 1 ? AutoTranslate.Text("Install 1 program")
                : string.Format(AutoTranslate.Text("Install {0} programs"), ticked);
            btnInstallRun.IsEnabled = !_installBusy && ticked > 0 && (!_scanning || _offers.Where(o => o.IsTicked).All(o => o.IsWeb));
            foreach ((ToggleButton button, string stamp) in new[] { (tglClassic, "classic"), (tglChoice, "choice") })
            {
                List<ProgramOffer> rows = InTier(stamp);
                button.IsEnabled = rows.Count > 0;
                _settingTicks = true;
                button.IsChecked = rows.Count > 0 && rows.All(o => o.IsTicked);
                _settingTicks = false;
            }
            txtInstallStatus.Text = _installStatus.ReplaceLineEndings(" ");
            txtInstallStatus.ToolTip = _installStatus.Length > 0 ? _installStatus : null;
            txtInstallHint.Text = AutoTranslate.Text("Tick the programs to install, or click a heading to tick all of it.") + " "
                  + AutoTranslate.Text("They come from winget's catalogue, or from Chocolatey when winget has no way to install them. Installing accepts each program's licence terms.") + " "
                  + AutoTranslate.Text("A web app is only added to the menu: nothing is downloaded.");
        }

        /// <summary>The offers in the menu's own categories, in the menu's order: the programs the search and the filters
        /// let through, under the same headings, boxes and finer headings the menu shows its programs under.</summary>
        private bool RebuildOffers()
        {
            string[] words = (txtSearch.Text ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
            bool openOnly = tglOpenOnly.IsChecked == true;
            _shown = _offers.Where(o => (!openOnly || RecommendedList.IsOpenSource(o.Licence))
                && words.All(w => string.Join(" ", o.Name, o.Note, o.Licence, o.Entry.Id, o.Entry.Choco).Contains(w, StringComparison.CurrentCultureIgnoreCase)))
                .ToList();

            // the very best on top, as the menu keeps your own programs there; a search shows everything in the columns
            List<ProgramOffer> best = words.Length > 0 ? new List<ProgramOffer>()
                : _shown.Where(o => o.IsPick).OrderByDescending(o => o.IsPickAndClassic).ThenBy(o => o.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            List<ProgramOffer> rest = _shown.Except(best).ToList();

            double widest = WorkWidth() - 40;
            int maxColumns = Math.Max(1, (int)(widest / ColumnWidth));
            int guess = maxColumns;
            _topScrolls = false;
            for (int round = 0; round < 2; round++)
            {
                _topHeight = TopHeightFor(best.Count, 0, TopWidthFor(guess, widest), false);
                SetMaxHeight();
                _columns = CategoryColumns(OfferSections(rest), programsScroller.MaxHeight - 8, maxColumns);
                guess = Math.Max(1, _columns.Count);
            }
            _topHeight = TopHeightFor(best.Count, 0, TopWidthFor(guess, widest), false);
            PlaceTop(TopWidthFor(guess, widest));

            topPanel.Visibility = best.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            topPanel.Width = TopWidthFor(guess, widest) - 8;
            topGroups.Orientation = Orientation.Vertical;
            usedPanel.Visibility = Visibility.Collapsed;
            installFoot.MaxWidth = TopWidthFor(guess, widest);   // a long status is cut short, not the menu made wider
            txtTopHint.Visibility = Visibility.Visible;
            txtTopHint.Text = AutoTranslate.Text("The very best of the list. Click a program to tick it.");
            topList.ItemsSource = best;
            leftOutPanel.Visibility = Visibility.Collapsed;
            txtNoPrograms.Visibility = Visibility.Collapsed;
            resultsScroller.Visibility = Visibility.Collapsed;
            programsScroller.Visibility = Visibility.Visible;
            _builtFrom = null;
            KeepFocusOutOf(groupedProgramsList);
            groupedProgramsList.ItemsSource = _columns;
            UpdateInstallBar();
            return false;
        }

        private List<ProgramsMenuSection> OfferSections(List<ProgramOffer> offers)
        {
            List<Category> menu = Grabber.CategoryList.Where(c => c.Type == AppCategoryType.Standard).ToList();
            int Place(string column)
            {
                int at = menu.FindIndex(c => string.Equals(c.Name, column, StringComparison.OrdinalIgnoreCase));
                return column.Length == 0 ? int.MaxValue : at < 0 ? int.MaxValue - 1 : at;
            }

            var sections = new List<ProgramsMenuSection>();
            foreach (var column in offers.GroupBy(o => o.Column, StringComparer.OrdinalIgnoreCase).OrderBy(g => Place(g.Key)))
            {
                List<ProgramOffer> inColumn = column.ToList();
                Category cat = menu.FirstOrDefault(c => string.Equals(c.Name, column.Key, StringComparison.OrdinalIgnoreCase));
                var section = new ProgramsMenuSection
                {
                    Heading = cat?.DisplayName ?? inColumn[0].Heading,
                    Key = column.Key.Length == 0 ? "Other" : column.Key,
                    Icon = IconFor(column.Key),
                    WebLine = inColumn[0].IsWeb ? _webLine : null,
                };

                if (inColumn.Count <= FinerGroupsAbove)
                {
                    section.Groups.Add(new ProgramsMenuGroup { Title = "", Icon = IconFor(""), Category = inColumn, TitleVisibility = Visibility.Collapsed });
                    sections.Add(section);
                    continue;
                }

                var finerCodes = FreedesktopCategories.FinerOf(column.Key).Select(c => c.Code).ToList();
                CategoryInfo FinerOfOffer(ProgramOffer o)
                {
                    string code = finerCodes.FirstOrDefault(c => o.Entry.Categories.Contains(c, StringComparer.OrdinalIgnoreCase));
                    return code == null ? null : FreedesktopCategories.Get(code);
                }
                foreach (var finer in inColumn.GroupBy(FinerOfOffer).OrderBy(g => g.Key == null ? -1 : g.Key.Order))
                {
                    string title = finer.Key == null ? "" : FreedesktopCategories.DisplayName(finer.Key.Code);
                    section.Groups.Add(new ProgramsMenuGroup
                    {
                        Title = title,
                        Icon = IconFor(""),
                        Category = finer.ToList(),
                        TitleVisibility = title.Length > 0 ? Visibility.Visible : Visibility.Collapsed,
                        Finer = finer.Key?.Code,
                    });
                }
                sections.Add(section);
            }
            return MarkFolded(sections);
        }
#else
        private void WireInstallBar() { }
        private void offerRow_Click(object sender, RoutedEventArgs e) => e.Handled = true;
        private void webAdd_Click(object sender, RoutedEventArgs e) => e.Handled = true;
        private void webAddress_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e) { }
        private bool TickOffers(ProgramsMenuHeading heading) => false;
        private bool RebuildOffers() => false;
#endif
    }
}
