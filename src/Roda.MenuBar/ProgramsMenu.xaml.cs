using Roda.AppGrabber;
using Roda.Common;
using Roda.Common.Localization;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Roda.MenuBar
{
    /// <summary>
    /// Interaction logic for ProgramsMenu.xaml
    /// </summary>
    public partial class ProgramsMenu : UserControl
    {
        public MenuBar MenuBar;

        bool hasLoaded;

        public ProgramsMenu()
        {
            InitializeComponent();
        }

        // RodaPE change (1 Dec 2026, Programs menu B): the menu is one grouped list, rebuilt from the category list
        // whenever a category or a program in it is added, removed or moved. See ProgramsMenu.xaml.
        // Roda change (8 Dec 2026, 2370C): the menu is built at start, hidden (Prepare, called by the menu bar), and the
        // programs come from the shared list in AppGrabberService, read once in the background, so the first open is
        // instant. Nothing is read when the menu opens.
        private void UserControl_Loaded(object sender, RoutedEventArgs e)
        {
            Prepare();
            SetMaxHeight();
        }

        /// <summary>Builds the menu's content ahead of its first open (2370C). Safe to call more than once.</summary>
        public void Prepare()
        {
            if (MenuBar?._appGrabber == null || hasLoaded)
            {
                return;
            }

            hasLoaded = true;
            var grabber = MenuBar._appGrabber;
            grabber.CategoryList.CollectionChanged += (s, args) => RebuildSoon();
            grabber.CategoryList.CategoryChanged += (s, args) => RebuildSoon();
#if !RODAPE
            // card 485: the search box, and every installed program from the shared list
            searchRow.Visibility = Visibility.Visible;
            IsVisibleChanged += ProgramsMenu_IsVisibleChanged;
            grabber.InstalledAppsChanged += (s, args) => Dispatcher.BeginInvoke(new Action(TakeInstalled));
            if (grabber.InstalledApps != null) TakeInstalled();
#endif
            RebuildGroups();
            BuildHidden();
        }

        /// <summary>Lays the content out once while the menu is closed, so its parts exist before the first open.</summary>
        private void BuildHidden()
        {
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle, new Action(() =>
            {
                if (IsVisible) return;
                try
                {
                    Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                    Arrange(new Rect(DesiredSize));
                }
                catch (Exception ex)
                {
                    ManagedShell.Common.Logging.ShellLogger.Debug($"ProgramsMenu: could not build the menu ahead of its first open: {ex.Message}");
                }
            }));
        }

        private bool _rebuildQueued;

        /// <summary>Rebuilds once after a burst of changes (a sorting moves many programs at once).</summary>
        private void RebuildSoon()
        {
            if (_rebuildQueued) return;
            _rebuildQueued = true;
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, new Action(() =>
            {
                _rebuildQueued = false;
                RebuildGroups();
                if (!IsVisible) BuildHidden();
            }));
        }

        public sealed class ProgramsMenuGroup
        {
            public string Title { get; set; }
            public Geometry Icon { get; set; }
            // Roda change (card 485): any list of programs (a category, or the installed programs of "All programs")
            public System.Collections.IEnumerable Category { get; set; }
            public Visibility TitleVisibility { get; set; }
        }

        #region All programs and search (Roda, card 485, question 450C)
        private static readonly TimeSpan RecentlyInstalledFor = TimeSpan.FromDays(7);
        private const int MaxResults = 30;
        private List<ApplicationInfo> _installed = new List<ApplicationInfo>();   // programs, for All programs
        private List<ApplicationInfo> _findable = new List<ApplicationInfo>();    // programs and helpers, for the search
        private List<ApplicationInfo> _recent = new List<ApplicationInfo>();

        /// <summary>Takes the shared list (2370C): programs for "All programs", programs and helpers for the search
        /// (2380B: Uninstall, Help and readme shortcuts are not in the menu, but the search finds them).</summary>
        private void TakeInstalled()
        {
            var all = MenuBar?._appGrabber?.InstalledApps;
            if (all == null) return;
            _findable = all.ToList();
            _installed = all.Where(a => !a.IsHelper).ToList();
            var installed = _installed;
            System.Threading.Tasks.Task.Run(() =>
            {
                var recent = new List<ApplicationInfo>();
                DateTime since = DateTime.UtcNow - RecentlyInstalledFor;
                foreach (var app in installed)
                {
                    if (app.IsStoreApp || string.IsNullOrEmpty(app.Path)) continue;
                    try
                    {
                        if (System.IO.File.Exists(app.Path) && System.IO.File.GetCreationTimeUtc(app.Path) > since) recent.Add(app);
                    }
                    catch { }
                }
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (!ReferenceEquals(installed, _installed)) return;
                    _recent = recent;
                    RebuildSoon();
                }));
            });
            RebuildSoon();
            if (!string.IsNullOrEmpty(txtSearch.Text)) UpdateResults();
        }

        private void ProgramsMenu_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (!(e.NewValue is bool visible) || !visible) return;
            txtSearch.Text = "";
            SetMaxHeight();
            // after the menu has taken the keyboard, so typing right after the Windows key lands in the box
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, new Action(() =>
            {
                txtSearch.Focus();
                Keyboard.Focus(txtSearch);
            }));
        }

        private void txtSearch_TextChanged(object sender, TextChangedEventArgs e) => UpdateResults();

        private void UpdateResults()
        {
            string query = (txtSearch.Text ?? "").Trim();
            txtSearchHint.Visibility = txtSearch.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            if (query.Length == 0)
            {
                resultsList.ItemsSource = null;
                resultsScroller.Visibility = Visibility.Collapsed;
                RebuildGroups();
                return;
            }

            var favourites = MenuBar._appGrabber.CategoryList
                .Where(c => c.Type == AppCategoryType.Standard || c.Type == AppCategoryType.Uncategorized)
                .SelectMany(c => c);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var results = favourites.Concat(_findable)
                .Where(a => a?.Name != null && a.Name.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0)
                .Where(a => seen.Add(a.Name + "|" + (a.Target ?? a.Path)))
                .OrderBy(a => a.IsHelper ? 1 : 0)
                .ThenBy(a => a.Name.StartsWith(query, StringComparison.CurrentCultureIgnoreCase) ? 0 : 1)
                .ThenBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase)
                .Take(MaxResults)
                .ToList();

            resultsList.ItemsSource = results;
            txtNoResults.Visibility = results.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            SetMaxHeight();
            resultsScroller.MaxHeight = programsScroller.MaxHeight;
            resultsScroller.Visibility = Visibility.Visible;
            programsScroller.Visibility = Visibility.Collapsed;
            txtNoPrograms.Visibility = Visibility.Collapsed;
        }

        private void txtSearch_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            switch (e.Key)
            {
                case Key.Enter:
                    if (resultsList.ItemsSource is List<ApplicationInfo> results && results.Count > 0)
                    {
                        e.Handled = true;
                        MenuBar.ProgramsMenu.IsSubmenuOpen = false;
                        MenuBar._appGrabber.LaunchProgram(results[0]);
                    }
                    break;
                case Key.Escape:
                    if (txtSearch.Text.Length > 0)
                    {
                        e.Handled = true;
                        txtSearch.Text = "";
                    }
                    break;
                case Key.Down:
                    e.Handled = true;
                    txtSearch.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));
                    break;
            }
        }
        #endregion

        public sealed class ProgramsMenuSection
        {
            public string Heading { get; set; }
            public Geometry Icon { get; set; }
            public List<ProgramsMenuGroup> Groups { get; } = new List<ProgramsMenuGroup>();
            /// <summary>Rows of the section, for packing the columns: its heading, group headings and programs.</summary>
            internal double Height { get; set; }
        }

        /// <summary>Roda addition (8 Dec 2026, 2375B): one column of the menu, holding one or more sections.</summary>
        public sealed class ProgramsMenuColumn
        {
            public List<ProgramsMenuSection> Sections { get; } = new List<ProgramsMenuSection>();
            public Thickness Divider { get; set; }
            public double MaxHeight { get; set; } = double.PositiveInfinity;
        }

        // Drawn icons (16 x 16, stroke only, the RodaBar style), chosen by the heading's words or its freedesktop name.
        private static readonly Dictionary<string, string> IconPaths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            // sections
            { "rescue", "M8,1.5 A6.5,6.5 0 1 1 7.99,1.5 z M8,5 v6 M5,8 h6" },
            { "temp work", "M1.5,5.5 h13 v8 h-13 z M5.5,5.5 v-2.5 h5 v2.5 M1.5,9 h13" },
            { "install", "M8,1.5 v8 M4.5,6.5 L8,10 L11.5,6.5 M1.5,11 v3 h13 v-3" },
            // groups
            { "component and os testing", "M1,8.5 h3 l2,-5 l3,9 l2,-4 h4" },
            { "data retrieval", "M2.5,3.5 h11 v9 h-11 z M2.5,9.5 h11 M11,11 h0.5" },
            { "repair", "M10.5,1.5 a3.5,3.5 0 0 0 -3,5 L2,12 l2,2 l5.5,-5.5 a3.5,3.5 0 0 0 5,-3 l-2,2 l-2,-0.5 l-0.5,-2 z" },
            { "files", "M1.5,3.5 h5 l1.5,1.5 h6.5 v8.5 h-13 z" },
            { "remote", "M1.5,2.5 h13 v8 h-13 z M5,14 h6 M8,10.5 v3.5 M5.5,7 l2.5,-2.5 l2.5,2.5" },
            { "internet", "M8,1.5 A6.5,6.5 0 1 1 7.99,1.5 z M1.5,8 h13 M8,1.5 c-3,3.5 -3,9.5 0,13 M8,1.5 c3,3.5 3,9.5 0,13" },
            // Roda addition (8 Dec 2026, 2375B): freedesktop's main categories
            { "AudioVideo", "M1.5,3.5 h13 v9 h-13 z M6.5,5.5 v5 l4,-2.5 z" },
            { "Development", "M5,4 L1.5,8 L5,12 M11,4 L14.5,8 L11,12 M9.5,2.5 L6.5,13.5" },
            { "Education", "M1,6 L8,2.5 L15,6 L8,9.5 z M4,7.5 v3.5 c2,2 6,2 8,0 v-3.5 M14,6.5 v4" },
            { "Game", "M2.5,5.5 h11 a2,2 0 0 1 2,2 v2 a2,2 0 0 1 -2,2 h-11 a2,2 0 0 1 -2,-2 v-2 a2,2 0 0 1 2,-2 z M4,8.5 h3 M5.5,7 v3 M10.5,8 h0.5 M12.5,9.5 h0.5" },
            { "Graphics", "M1.5,2.5 h13 v11 h-13 z M1.5,11 l4,-4 l3,3 l2,-2 l4,4 M10.5,5.5 h0.5" },
            { "Network", "M8,1.5 A6.5,6.5 0 1 1 7.99,1.5 z M1.5,8 h13 M8,1.5 c-3,3.5 -3,9.5 0,13 M8,1.5 c3,3.5 3,9.5 0,13" },
            { "Office", "M3.5,1.5 h6 l3,3 v10 h-9 z M9.5,1.5 v3 h3 M5.5,7.5 h5 M5.5,9.5 h5 M5.5,11.5 h3" },
            { "Science", "M6,1.5 h4 M7,1.5 v4.5 L2.5,13.5 h11 L9,6 v-4.5 M4.5,10 h7" },
            { "Settings", "M2,4 h12 M2,8 h12 M2,12 h12 M5,2.5 v3 M10,6.5 v3 M7,10.5 v3" },
            { "System", "M10.5,1.5 a3.5,3.5 0 0 0 -3,5 L2,12 l2,2 l5.5,-5.5 a3.5,3.5 0 0 0 5,-3 l-2,2 l-2,-0.5 l-0.5,-2 z" },
            { "Utility", "M1.5,5.5 h13 v8 h-13 z M5.5,5.5 v-2.5 h5 v2.5 M1.5,9 h13" },
            { "HealthFitness", "M8,13.5 C3,10 1.5,7.5 1.5,5.5 a3,3 0 0 1 6.5,-1 a3,3 0 0 1 6.5,1 c0,2 -1.5,4.5 -6.5,8 z" },
            { "", "M1.5,2.5 h13 v11 h-13 z M1.5,5.5 h13" }
        };

        private static Geometry IconFor(string words)
        {
            if (!IconPaths.TryGetValue(words ?? "", out string data))
            {
                data = IconPaths[""];
            }

            Geometry g = Geometry.Parse(data);
            g.Freeze();
            return g;
        }

        private const double WorkAreaMargin = 40; // room below the menu inside the work area
        private const double ColumnWidth = 250;

        // Roda addition (8 Dec 2026, 2375B): the rows' heights, to fill the columns evenly within the screen's height
        private const double SectionHeadingHeight = 30;
        private const double GroupHeadingHeight = 24;
        private const double ProgramHeight = 24;
        private const double SectionGap = 8;

        /// <summary>2376C: a category's finer categories become grey group headings only when it has more than eight
        /// programs.</summary>
        private const int FinerGroupsAbove = 8;

        private void SetMaxHeight()
        {
            try
            {
                double workHeight = SystemParameters.WorkArea.Height;
                if (MenuBar?.Screen != null && MenuBar.DpiScale > 0)
                {
                    workHeight = MenuBar.Screen.WorkingArea.Height / MenuBar.DpiScale;
                }
                programsScroller.MaxHeight = Math.Max(200, workHeight - WorkAreaMargin - (searchRow.Visibility == Visibility.Visible ? 36 : 0));
            }
            catch
            {
                programsScroller.MaxHeight = 700;
            }
        }

        private double WorkWidth()
        {
            try
            {
                if (MenuBar?.Screen != null && MenuBar.DpiScale > 0) return MenuBar.Screen.WorkingArea.Width / MenuBar.DpiScale;
                return SystemParameters.WorkArea.Width;
            }
            catch
            {
                return 1366;
            }
        }

        private void RebuildGroups()
        {
            if (MenuBar?._appGrabber == null) return;
            var sections = new List<ProgramsMenuSection>();

            // RodaPE change (2 Dec 2026, card 429): the menu's height follows the screen's work area (was a fixed 700 px,
            // taller than the room on a 768 px screen)
            SetMaxHeight();

            Category uncategorized = null;
            foreach (Category cat in MenuBar._appGrabber.CategoryList)
            {
                // RodaPE change (2 Dec 2026, card 429): a program dropped on Programs goes to Uncategorized, which the
                // grouped menu never showed; it is now its own section (last) whenever it has entries.
                if (cat.Type == AppCategoryType.Uncategorized && cat.Count > 0)
                {
                    uncategorized = cat;
                    continue;
                }

                if (cat.Type != AppCategoryType.Standard || !cat.ShowInMenu || cat.Count == 0)
                {
                    continue;
                }

                // Roda addition (8 Dec 2026, 2375B 2376C): a group named by its freedesktop category is a section of its
                // own, with its finer categories as grey group headings when it has more than eight programs
                if (FreedesktopCategories.IsColumn(cat.Name))
                {
                    sections.Add(CategorySection(cat));
                    continue;
                }

                string name = cat.Name ?? "";
                string heading = name;
                string title = "";
                int split = name.IndexOf(": ", StringComparison.Ordinal);
                if (split > 0)
                {
                    heading = name.Substring(0, split).Trim();
                    title = name.Substring(split + 2).Trim();
                }

                ProgramsMenuSection section = sections.Find(x => x.Heading == heading);
                if (section == null)
                {
                    section = new ProgramsMenuSection
                    {
                        Heading = heading,
                        Icon = IconFor(heading)
                    };
                    sections.Add(section);
                }

                section.Groups.Add(new ProgramsMenuGroup
                {
                    Title = title,
                    Icon = IconFor(title),
                    Category = cat,
                    TitleVisibility = title.Length > 0 ? Visibility.Visible : Visibility.Collapsed
                });
            }

            // 2379A: "Uncategorized" stays, at the end
            if (uncategorized != null)
            {
                var section = new ProgramsMenuSection
                {
                    Heading = uncategorized.DisplayName,
                    Icon = IconFor("")
                };
                section.Groups.Add(new ProgramsMenuGroup
                {
                    Title = "",
                    Icon = IconFor(""),
                    Category = uncategorized,
                    TitleVisibility = Visibility.Collapsed
                });
                sections.Add(section);
            }

            foreach (var s in sections)
            {
                s.Height = SectionHeadingHeight + SectionGap + s.Groups.Sum(g =>
                    (g.TitleVisibility == Visibility.Visible ? GroupHeadingHeight : 0) + ProgramHeight * CountOf(g.Category));
            }

            // 2375B: the sections stacked in the fewest columns that fit the screen's height, filled evenly
            var columns = new List<ProgramsMenuColumn>();
            if (sections.Count > 0)
            {
                double room = programsScroller.MaxHeight - 8;
                bool hasAll = false;
#if !RODAPE
                hasAll = _installed.Count > 0;
#endif
                int maxColumns = Math.Max(1, (int)((WorkWidth() - 40) / ColumnWidth) - (hasAll ? 1 : 0));
                foreach (List<int> packed in ColumnPacker.Pack(sections.Select(s => s.Height).ToList(), room, maxColumns))
                {
                    var column = new ProgramsMenuColumn { Divider = new Thickness(columns.Count == 0 ? 0 : 1, 0, 0, 0) };
                    column.Sections.AddRange(packed.Select(i => sections[i]));
                    columns.Add(column);
                }
            }

#if !RODAPE
            // Roda change (2 Dec 2026, card 485, question 450C): after your own categories (the Favourites part), a last
            // column with every installed program, kept up to date by itself, "Recently installed" (7 days) on top.
            // Roda change (8 Dec 2026, 2375B): it scrolls by itself, so the category columns keep within the screen.
            if (_installed.Count > 0)
            {
                var all = new ProgramsMenuSection
                {
                    Heading = "All programs",
                    Icon = IconFor("")
                };
                if (_recent.Count > 0)
                {
                    all.Groups.Add(new ProgramsMenuGroup
                    {
                        Title = "Recently installed",
                        Icon = IconFor("install"),
                        Category = _recent,
                        TitleVisibility = Visibility.Visible
                    });
                }
                all.Groups.Add(new ProgramsMenuGroup
                {
                    Title = _recent.Count > 0 ? "A to Z" : "",
                    Icon = IconFor(""),
                    Category = _installed,
                    TitleVisibility = _recent.Count > 0 ? Visibility.Visible : Visibility.Collapsed
                });
                var allColumn = new ProgramsMenuColumn
                {
                    Divider = new Thickness(columns.Count == 0 ? 0 : 1, 0, 0, 0),
                    MaxHeight = Math.Max(200, programsScroller.MaxHeight - 8)
                };
                allColumn.Sections.Add(all);
                columns.Add(allColumn);
            }
#endif

            groupedProgramsList.ItemsSource = columns;
            // Roda change (card 485): while a search is shown, the grouped list stays hidden
            bool searching = !string.IsNullOrEmpty(txtSearch.Text);
            txtNoPrograms.Visibility = columns.Count == 0 && !searching ? Visibility.Visible : Visibility.Collapsed;
            programsScroller.Visibility = columns.Count == 0 || searching ? Visibility.Collapsed : Visibility.Visible;
        }

        private static int CountOf(System.Collections.IEnumerable list) =>
            list is System.Collections.ICollection c ? c.Count : list?.Cast<object>().Count() ?? 0;

        /// <summary>A section for a freedesktop main category's group: one list, or, above eight programs, a grey group
        /// heading per finer category (programs without one first, under no heading) (2376C).</summary>
        private static ProgramsMenuSection CategorySection(Category cat)
        {
            var section = new ProgramsMenuSection
            {
                Heading = cat.DisplayName,
                Icon = IconFor(cat.Name)
            };

            if (cat.Count <= FinerGroupsAbove)
            {
                section.Groups.Add(new ProgramsMenuGroup { Title = "", Icon = IconFor(""), Category = cat, TitleVisibility = Visibility.Collapsed });
                return section;
            }

            var byFiner = cat.GroupBy(a => FreedesktopCategories.Get(a.SubCategory) is CategoryInfo f && f.Code != cat.Name ? f : null)
                             .OrderBy(g => g.Key == null ? -1 : g.Key.Order);
            foreach (var g in byFiner)
            {
                string title = g.Key == null ? "" : FreedesktopCategories.DisplayName(g.Key.Code);
                section.Groups.Add(new ProgramsMenuGroup
                {
                    Title = title,
                    Icon = IconFor(""),
                    Category = g.ToList(),
                    TitleVisibility = title.Length > 0 ? Visibility.Visible : Visibility.Collapsed
                });
            }
            return section;
        }

        #region Context menu
        private void ctxProgramsItem_Opened(object sender, RoutedEventArgs e)
        {
            ContextMenu menu = sender as ContextMenu;

            foreach (Control item in menu.Items)
            {
                ApplicationInfo app = item.DataContext as ApplicationInfo;

#if RODAPE
                // RodaPE change (2 Dec 2026, card 443): "Open as administrator", "Run as different user" and "Properties"
                // need UAC and shell dialogs a PE does not have (everything already runs as SYSTEM): hidden in the PE build.
                if (item.Name == "miProgramsItemAdmin" || item.Name == "miProgramsItemRunAs" ||
                    item.Name == "miProgramsItemProperties" || item.Name == "sepProgramsItemProperties")
                {
                    item.Visibility = Visibility.Collapsed;
                    continue;
                }
#endif
                // Roda change (2 Dec 2026, card 485): a program from "All programs" or a search is in no category of
                // yours. It can be added to one (the "Change category" submenu, renamed), not renamed or removed.
                bool inCategory = app?.Category != null;
                if (item is MenuItem mItem && item.Name == "miProgramsChangeCategory")
                    mItem.Header = inCategory ? DisplayString.sProgramsMenu_ChangeCategory : "Add to a category";
                if (!inCategory && item is MenuItem rItem &&
                    (Equals(rItem.Header, DisplayString.sInterface_Rename) || Equals(rItem.Header, DisplayString.sProgramsMenu_RemoveFromMenu)))
                {
                    item.Visibility = Visibility.Collapsed;
                    continue;
                }
                if (inCategory && item is MenuItem sItem &&
                    (Equals(sItem.Header, DisplayString.sInterface_Rename) || Equals(sItem.Header, DisplayString.sProgramsMenu_RemoveFromMenu)))
                {
                    item.Visibility = Visibility.Visible;
                }

                switch (item.Name)
                {
                    case "miProgramsItemAdmin":
                        item.Visibility = app.AllowRunAsAdmin ? Visibility.Visible : Visibility.Collapsed;
                        break;
                    case "miProgramsItemRunAs":
                        item.Visibility = KeyboardUtilities.IsKeyDown(System.Windows.Forms.Keys.ShiftKey) && !app.IsStoreApp ? Visibility.Visible : Visibility.Collapsed;
                        break;
                    default:
                        break;
                }
            }
        }

        private void programsMenu_Open(object sender, RoutedEventArgs e)
        {
            MenuItem item = (MenuItem)sender;
            ApplicationInfo app = item.DataContext as ApplicationInfo;

            MenuBar._appGrabber.LaunchProgram(app);
        }

        private void programsMenu_OpenAsAdmin(object sender, RoutedEventArgs e)
        {
            MenuItem item = (MenuItem)sender;
            ApplicationInfo app = item.DataContext as ApplicationInfo;

            MenuBar._appGrabber.LaunchProgramAdmin(app);
        }

        private void programsMenu_OpenRunAs(object sender, RoutedEventArgs e)
        {
            MenuItem item = (MenuItem)sender;
            ApplicationInfo app = item.DataContext as ApplicationInfo;

            MenuBar._appGrabber.LaunchProgramVerb(app, "runasuser");
        }

        // RodaPE change (2 Dec 2026, card 413): programsMenu_AddToQuickLaunch removed with its menu item

        private void programsMenu_Rename(object sender, RoutedEventArgs e)
        {
            MenuItem item = (MenuItem)sender;
            ApplicationInfo app = item.DataContext as ApplicationInfo;

            MenuBar._appGrabber.RenameAppDialog(app, (bool? result) =>
            {
                MenuBar.OpenProgramsMenu();
            });
        }

        private void programsMenu_Remove(object sender, RoutedEventArgs e)
        {
            MenuItem item = (MenuItem)sender;
            ApplicationInfo app = item.DataContext as ApplicationInfo;

            MenuBar._appGrabber.RemoveAppConfirm(app, (bool? result) =>
            {
                MenuBar.OpenProgramsMenu();
            });
        }

        private void programsMenu_Properties(object sender, RoutedEventArgs e)
        {
            MenuItem item = (MenuItem)sender;
            ApplicationInfo app = item.DataContext as ApplicationInfo;

            MenuBar._appGrabber.ShowAppProperties(app);
        }

        private void miProgramsChangeCategory_SubmenuOpened(object sender, RoutedEventArgs e)
        {
            MenuItem mi = sender as MenuItem;
            ApplicationInfo ai = mi.DataContext as ApplicationInfo;
            mi.Items.Clear();

            // Dynamically add existing categories
            foreach (Category cat in MenuBar._appGrabber.CategoryList)
            {
                if (cat.Type == 0 && cat != ai.Category)
                {
                    MenuItem newItem = new MenuItem();
                    newItem.Header = cat.DisplayName;

                    object[] appNewCat = new object[] { ai, cat };
                    newItem.DataContext = appNewCat;

                    newItem.Click += new RoutedEventHandler(miProgramsChangeCategory_Click);
                    mi.Items.Add(newItem);
                }
            }

            // Add separated option to add new category
            if (mi.Items.Count > 0)
            {
                mi.Items.Add(new Separator());
            }

            MenuItem addCategoryItem = new MenuItem();
            addCategoryItem.Header = DisplayString.sProgramsMenu_AddToNewCategory;
            addCategoryItem.Click += miProgramsAddCategory_Click;
            addCategoryItem.DataContext = ai;

            mi.Items.Add(addCategoryItem);
        }

        private void miProgramsChangeCategory_Click(object sender, RoutedEventArgs e)
        {
            MenuItem mi = sender as MenuItem;
            object[] appNewCat = mi.DataContext as object[];
            ApplicationInfo ai = appNewCat[0] as ApplicationInfo;
            Category newCat = appNewCat[1] as Category;

            ai.Category?.Remove(ai);   // Roda (card 485): a program from All programs is in no category yet
            ai.SubCategory = null;     // Roda (8 Dec 2026, 2382C): moved by hand; recorded, never undone
            ai.IsNew = false;
            newCat.Add(ai);
            ProgramSorter.RecordMove(ai, newCat.Name);

            MenuBar._appGrabber.Save();
        }

        private void miProgramsAddCategory_Click(object sender, RoutedEventArgs e)
        {
            MenuItem mi = sender as MenuItem;
            ApplicationInfo ai = mi.DataContext as ApplicationInfo;

            Common.MessageControls.Input inputControl = new Common.MessageControls.Input();
            inputControl.Initialize(DisplayString.sAppGrabber_Untitled);

            RodaMessage.ShowControl(DisplayString.sProgramsMenu_AddCategoryInfo,
                DisplayString.sProgramsMenu_AddCategoryTitle,
                RodaMessageImage.Default,
                inputControl,
                DisplayString.sInterface_OK,
                DisplayString.sInterface_Cancel,
                (bool? result) => {
                    if (result == true)
                    {
                        Category newCat = new Category(inputControl.Text);
                        MenuBar._appGrabber.CategoryList.Add(newCat);

                        ai.Category?.Remove(ai);   // Roda (card 485)
                        ai.SubCategory = null;     // Roda (8 Dec 2026, 2382C): a hand move, recorded
                        ai.IsNew = false;
                        newCat.Add(ai);
                        ProgramSorter.RecordMove(ai, newCat.Name);

                        MenuBar._appGrabber.Save();
                    }

                    MenuBar.OpenProgramsMenu();
                });
        }
        #endregion

        #region Category context menu
        private void ContextMenu_Opened(object sender, RoutedEventArgs e)
        {
            ContextMenu menu = sender as ContextMenu;
            Category category = menu.DataContext as Category;

            bool enableItems = category.Type <= 0;

            foreach (Control item in menu.Items)
            {
                item.IsEnabled = enableItems;

                if (item is MenuItem mi)
                {
                    if ((string)mi.CommandParameter == "MoveUp" && category.ParentCategoryList.IndexOf(category) <= CategoryList.MIN_CATEGORIES)
                    {
                        item.IsEnabled = false;
                    }
                    else if ((string)mi.CommandParameter == "MoveDown" && category.ParentCategoryList.IndexOf(category) >= category.ParentCategoryList.Count - 1)
                    {
                        item.IsEnabled = false;
                    }
                }
            }
        }
        
        private void categoryMenu_Rename(object sender, RoutedEventArgs e)
        {
            MenuItem menuItem = sender as MenuItem;
            Category category = menuItem.DataContext as Category;

            Common.MessageControls.Input inputControl = new Common.MessageControls.Input();
            inputControl.Initialize(category.Name);

            RodaMessage.ShowControl(string.Format(DisplayString.sProgramsMenu_RenameCategoryInfo, category.DisplayName),
                string.Format(DisplayString.sProgramsMenu_RenameTitle, category.DisplayName),
                RodaMessageImage.Default,
                inputControl,
                DisplayString.sInterface_Rename,
                DisplayString.sInterface_Cancel,
                (bool? result) => {
                    if (result == true)
                    {
                        ProgramSorter.RenameMoves(category.Name, inputControl.Text);   // Roda (8 Dec 2026, 2382C)
                        category.Name = inputControl.Text;
                        MenuBar._appGrabber.Save();
                    }

                    MenuBar.OpenProgramsMenu();
                });
        }

        private void categoryMenu_Delete(object sender, RoutedEventArgs e)
        {
            MenuItem menuItem = sender as MenuItem;
            Category category = menuItem.DataContext as Category;
            CategoryList catList = category.ParentCategoryList;

            RodaMessage.ShowOkCancel(string.Format(DisplayString.sProgramsMenu_DeleteCategoryInfo, category.DisplayName, MenuBar._appGrabber.CategoryList.GetSpecialCategory(AppCategoryType.All)),
                string.Format(DisplayString.sProgramsMenu_DeleteCategoryTitle, category.DisplayName),
                RodaMessageImage.Warning,
                DisplayString.sInterface_Yes,
                DisplayString.sInterface_No,
                (bool? result) => {
                    if (result == true)
                    {
                        catList.Remove(category);
                        MenuBar._appGrabber.Save();
                    }

                    MenuBar.OpenProgramsMenu();
                });
        }

        private void categoryMenu_MoveUp(object sender, RoutedEventArgs e)
        {
            MenuItem menuItem = sender as MenuItem;
            Category category = menuItem.DataContext as Category;
            CategoryList catList = category.ParentCategoryList;

            catList.MoveCategory(category, -1);
            MenuBar._appGrabber.Save();
        }

        private void categoryMenu_MoveDown(object sender, RoutedEventArgs e)
        {
            MenuItem menuItem = sender as MenuItem;
            Category category = menuItem.DataContext as Category;
            CategoryList catList = category.ParentCategoryList;

            catList.MoveCategory(category, 1);
            MenuBar._appGrabber.Save();
        }
        #endregion
    }
}
